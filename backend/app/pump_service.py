import logging
import math
from collections import defaultdict, deque
from datetime import timedelta
from uuid import UUID, uuid4

from sqlalchemy import select

from .db import iso, utcnow
from .errors import ApiError
from .models import Device, PumpCommand
from .repository import get_plant, is_online

log = logging.getLogger(__name__)


def timeout_at(command, ack_timeout):
    if command.status == "sent":
        return command.requested_at + timedelta(seconds=ack_timeout)
    if command.status == "accepted":
        return command.acked_at + timedelta(seconds=(command.duration_s or 0) + 10)
    return None


def guard(action, online, active, stopped_at, now, cooldown):
    if not online:
        raise ApiError(503, "DEVICE_OFFLINE", "Thiết bị đang ngoại tuyến.")
    if action == "off":
        return
    if active:
        raise ApiError(409, "PUMP_BUSY", "Bơm đang xử lý lệnh trước.", 1)
    if stopped_at and (now - stopped_at).total_seconds() < cooldown:
        retry = math.ceil(cooldown - (now - stopped_at).total_seconds())
        raise ApiError(409, "PUMP_COOLDOWN", "Bơm đang trong thời gian nghỉ.", retry)


def rate_limit(recent, now):
    while recent and (now - recent[0]).total_seconds() >= 60:
        recent.popleft()
    if len(recent) >= 6:
        raise ApiError(
            429, "RATE_LIMITED", "Gửi lệnh quá nhanh.", math.ceil(60 - (now - recent[0]).total_seconds())
        )
    recent.append(now)


def apply_ack(command, device_id, ack, now, ack_timeout=5):
    """Receipt-time state machine. Terminal duplicates cannot extend cooldown."""
    if command.device_id != device_id or command.status in ("done", "rejected"):
        return False
    deadline = timeout_at(command, ack_timeout)
    if deadline and now >= deadline:
        command.status = "timeout"
    status = ack.status
    if status == "accepted":
        if command.status != "sent" or command.action != "on":
            return False
        command.status, command.acked_at = "accepted", max(now, command.requested_at)
    elif status == "rejected":
        if command.status != "sent":
            return False
        command.status, command.reason = "rejected", ack.reason
        command.acked_at = max(now, command.requested_at)
    else:
        if command.action == "off" and (ack.ran_s != 0 or ack.stop_reason != "off_cmd"):
            return False
        command.status, command.ran_s, command.stop_reason = "done", ack.ran_s, ack.stop_reason
        command.done_at = max(now, command.acked_at or command.requested_at)
    return True


def command_binding(command):
    if command.binding_known:
        return {"device_id": command.device_id, "device_bound_at": iso(command.device_bound_at)}
    return None


def serialized(command):
    return {
        "cmd_id": str(command.id),
        "binding": command_binding(command),
        **{
            k: getattr(command, k)
            for k in (
                "plant_id",
                "action",
                "duration_s",
                "source",
                "status",
                "reason",
                "stop_reason",
                "ran_s",
            )
        },
        **{k: iso(getattr(command, k)) for k in ("requested_at", "acked_at", "done_at")},
    }


def event(command):
    return dict(
        type="pump",
        cmd_id=str(command.id),
        plant_id=command.plant_id,
        binding=command_binding(command),
        status=command.status,
        reason=command.reason,
        stop_reason=command.stop_reason,
        acked_at=iso(command.acked_at),
        done_at=iso(command.done_at),
    )


class PumpService:
    def __init__(self, runtime):
        self.rt = runtime
        self.rates = defaultdict(deque)

    async def request(self, plant_id, payload, source="app", *, expected_binding=None):
        confirmation = payload.expected_binding if source == "app" and payload.action == "on" else None
        async with self.rt.db.sessions() as session:
            plant = await get_plant(session, plant_id)
            device_id = plant.device_id
        if not device_id:
            if confirmation is not None:
                raise ApiError(409, "PLANT_CHANGED", "Cảm biến đã thay đổi. Hãy tải lại cây.")
            raise ApiError(503, "DEVICE_OFFLINE", "Cây chưa ghép cảm biến.")
        async with self.rt.locks[device_id]:
            now = utcnow()
            async with self.rt.db.sessions() as session, session.begin():
                plant = await get_plant(session, plant_id)
                if plant.device_id != device_id:
                    raise ApiError(409, "PLANT_CHANGED", "Cảm biến đã thay đổi. Hãy tải lại cây.")
                device = await session.get(Device, device_id, with_for_update=True)
                await session.refresh(plant)
                binding = (plant.device_id, plant.device_bound_at)
                if (
                    plant.archived_at
                    or plant.device_id != device_id
                    or (source == "auto" and expected_binding != binding)
                ):
                    raise ApiError(409, "PLANT_CHANGED", "Cây đã thay đổi. Hãy tải lại.")
                if source == "app" and payload.action == "on":
                    # Omission is only safe for a device on its never-changed legacy binding.
                    if confirmation is None and plant.device_bound_at is not None:
                        raise ApiError(
                            409,
                            "PLANT_CHANGED",
                            "Hãy cập nhật ứng dụng và xác nhận lại cảm biến trước khi tưới.",
                        )
                    if confirmation is not None and (
                        confirmation.device_id != plant.device_id
                        or confirmation.device_bound_at != iso(plant.device_bound_at)
                    ):
                        raise ApiError(409, "PLANT_CHANGED", "Cảm biến đã thay đổi. Hãy tải lại cây.")
                active = await session.scalar(
                    select(PumpCommand)
                    .where(
                        PumpCommand.device_id == device_id,
                        PumpCommand.action == "on",
                        PumpCommand.status.in_(["sent", "accepted"]),
                    )
                    .limit(1)
                )
                # Timeout has no done_at in v1. Keep a conservative, persistent stop bound
                # from request/accept deadlines, also across API restart.
                history = (
                    await session.scalars(
                        select(PumpCommand).where(
                            PumpCommand.device_id == device_id,
                            PumpCommand.action == "on",
                            PumpCommand.status.in_(["done", "timeout"]),
                        )
                    )
                ).all()
                stops = [
                    c.done_at
                    if c.status == "done"
                    else (
                        c.acked_at + timedelta(seconds=(c.duration_s or 0) + 10)
                        if c.acked_at
                        else c.requested_at + timedelta(seconds=self.rt.settings.pump_ack_timeout_s + 30)
                    )
                    for c in history
                ]
                guard(
                    payload.action,
                    self.rt.mqtt.connected
                    and is_online(device, now, self.rt.settings.device_offline_after_s),
                    active,
                    max(stops, default=None),
                    now,
                    self.rt.settings.pump_cooldown_s,
                )
                if payload.action == "on":
                    if payload.duration_s > self.rt.settings.pump_max_s:
                        raise ApiError(422, "VALIDATION", "Thời lượng bơm vượt giới hạn.")
                    recent = self.rates[plant_id]
                    rate_limit(recent, now)
                command = PumpCommand(
                    id=uuid4(),
                    plant_id=plant_id,
                    device_id=device_id,
                    binding_known=True,
                    device_bound_at=plant.device_bound_at,
                    action=payload.action,
                    duration_s=payload.duration_s,
                    source=source,
                    status="sent",
                    requested_at=now,
                )
                session.add(command)
            self.rt.hub.broadcast(event(command))
            body = dict(cmd_id=str(command.id), action=payload.action)
            if payload.action == "on":
                body["duration_s"] = payload.duration_s
            try:
                await self.rt.mqtt.publish(device_id, body)
            except Exception:
                # QoS1 publish may have reached the broker: never retry with a new ID.
                log.warning("pump publish uncertain device=%s cmd=%s", device_id, command.id)
                raise ApiError(
                    503, "MQTT_UNAVAILABLE", "Không xác nhận được gửi lệnh; hãy kiểm tra trạng thái."
                )
            return {"cmd_id": str(command.id), "status": "sent", "binding": command_binding(command)}

    async def on_ack(self, device_id, ack, *, received_at=None):
        received_at = received_at or utcnow()
        async with self.rt.locks[device_id]:
            async with self.rt.db.sessions() as session, session.begin():
                command = await session.get(PumpCommand, UUID(ack.cmd_id), with_for_update=True)
                if not command:
                    log.info("ignored ack device=%s cmd=%s", device_id, ack.cmd_id)
                    return
                previous = command.status
                applied = apply_ack(command, device_id, ack, received_at, self.rt.settings.pump_ack_timeout_s)
                if not applied and command.status == previous:
                    log.info("ignored ack device=%s cmd=%s", device_id, ack.cmd_id)
                    return
            self.rt.hub.broadcast(event(command))

    async def timeouts(self):
        async with self.rt.db.sessions() as session:
            devices = (
                await session.scalars(
                    select(PumpCommand.device_id)
                    .where(PumpCommand.status.in_(["sent", "accepted"]))
                    .distinct()
                )
            ).all()
        for device_id in devices:
            async with self.rt.locks[device_id]:
                async with self.rt.db.sessions() as session, session.begin():
                    commands = (
                        await session.scalars(
                            select(PumpCommand)
                            .where(
                                PumpCommand.device_id == device_id,
                                PumpCommand.status.in_(["sent", "accepted"]),
                            )
                            .with_for_update()
                        )
                    ).all()
                    changed = []
                    for command in commands:
                        if utcnow() >= timeout_at(command, self.rt.settings.pump_ack_timeout_s):
                            command.status = "timeout"
                            changed.append(event(command))
                for item in changed:
                    self.rt.hub.broadcast(item)
