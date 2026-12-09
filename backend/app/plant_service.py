"""Self-service profiles. Device locks are shared with pump dispatch and acknowledgements."""

from contextlib import AsyncExitStack
from datetime import timedelta

from sqlalchemy import select, text, update

from .db import utcnow
from .errors import ApiError
from .markers import target_png
from .models import READING_ORDER, Alert, Device, Plant, PumpCommand, readings
from .repository import summary


async def require_stopped(session, plant):
    """A timeout is uncertainty, never evidence that the relay is off."""
    if not plant.device_id:
        return
    commands = (
        await session.scalars(select(PumpCommand).where(PumpCommand.device_id == plant.device_id))
    ).all()
    stopped = max((c.done_at for c in commands if c.status == "done" and c.done_at), default=None)
    unsafe = any(
        c.status in ("sent", "accepted")
        or (c.status == "timeout" and (stopped is None or (c.acked_at or c.requested_at) >= stopped))
        for c in commands
    )
    latest = (
        await session.execute(
            select(readings.c.received_at, readings.c.time, readings.c.pump_on)
            .where(readings.c.device_id == plant.device_id)
            .order_by(*READING_ORDER)
            .limit(1)
        )
    ).first()
    unsafe |= bool(
        latest and latest.pump_on and (stopped is None or (latest.received_at or latest.time) >= stopped)
    )
    if unsafe:
        raise ApiError(
            409,
            "PUMP_NOT_STOPPED",
            "Chưa xác nhận bơm đã dừng. Hãy dùng Dừng bơm ở chi tiết cây, chờ xác nhận rồi thử lại.",
        )


async def available_devices(rt):
    async with rt.db.sessions() as session:
        used = select(Plant.device_id).where(Plant.archived_at.is_(None), Plant.device_id.is_not(None))
        return [
            dict(id=d.id)
            for d in (
                await session.scalars(select(Device).where(Device.id.not_in(used)).order_by(Device.id))
            ).all()
        ]


async def require_device(session, device_id, plant_id=None):
    if device_id is None:
        return
    device = await session.get(Device, device_id, with_for_update=True)
    if device is None:
        raise ApiError(422, "DEVICE_UNKNOWN", "Chỉ ghép cảm biến đã đăng ký với máy chủ.")
    bound = await session.scalar(
        select(Plant).where(
            Plant.device_id == device_id, Plant.archived_at.is_(None), Plant.id != (plant_id or "")
        )
    )
    if bound:
        raise ApiError(409, "DEVICE_ASSIGNED", "Cảm biến đã được ghép với cây khác. Hãy tải lại danh sách.")


async def create_plant(rt, payload):
    # One service key is one shared garden (ADR008); no new account/security semantics.
    async with rt.locks["plant-create"], rt.locks[payload.device_id]:
        async with rt.db.sessions() as session, session.begin():
            # Transaction-level advisory lock also protects multiple API instances/retries.
            await session.execute(text("SELECT pg_advisory_xact_lock(840081)"))
            previous = await session.scalar(
                select(Plant).where(Plant.create_request_id == payload.request_id)
            )
            if previous:
                if previous.archived_at:
                    raise ApiError(
                        409, "PLANT_ARCHIVED", "Yêu cầu này đã tạo một cây đã xóa. Hãy bắt đầu thêm cây mới."
                    )
                return await summary(session, previous, rt.settings)
            await require_device(session, payload.device_id)
            number = await session.scalar(text("SELECT nextval('plant_identity_seq')"))
            plant = Plant(
                id=f"plant-{number:02d}",
                marker_id=f"pot-{number:02d}",
                name=payload.name,
                species="tomato",
                device_id=payload.device_id,
                map_x=payload.map.x,
                map_y=payload.map.y,
                created_at=utcnow(),
                archived_at=None,
                create_request_id=payload.request_id,
                marker_png=target_png(f"pot-{number:02d}"),
                device_bound_at=utcnow() if payload.device_id else None,
            )
            session.add(plant)
            await session.flush()
            return await summary(session, plant, rt.settings)


async def change_plant(rt, plant_id, payload=None):
    async with rt.db.sessions() as session:
        old = await session.get(Plant, plant_id)
        if old is None or old.archived_at:
            if old and payload is None:
                return dict(id=plant_id, archived=True)
            raise ApiError(404, "PLANT_NOT_FOUND", "Không tìm thấy cây.")
        old_device = old.device_id
    keys = sorted(
        {
            "profile:" + plant_id,
            old_device or "unbound:" + plant_id,
            (payload.device_id if payload else None) or "unbound:" + plant_id,
        }
    )
    async with AsyncExitStack() as stack:
        for key in keys:
            await stack.enter_async_context(rt.locks[key])
        async with rt.db.sessions() as session, session.begin():
            plant = await session.get(Plant, plant_id, with_for_update=True)
            if plant is None or plant.archived_at:
                if plant and payload is None:
                    return dict(id=plant_id, archived=True)  # DELETE retry is safe.
                raise ApiError(404, "PLANT_NOT_FOUND", "Không tìm thấy cây.")
            if plant.device_id != old_device:
                raise ApiError(409, "PLANT_CHANGED", "Cây vừa thay đổi. Hãy tải lại và thử lại.")
            # Lock the device row like PumpService, including cross-process dispatch.
            if old_device:
                await session.get(Device, old_device, with_for_update=True)
            if payload is None or payload.device_id != old_device:
                await require_stopped(session, plant)
            if payload is None:
                plant.archived_at = utcnow()
                return dict(id=plant_id, archived=True)
            await require_device(session, payload.device_id, plant_id)
            if plant.device_id != payload.device_id:
                bound_at = utcnow()
                if plant.device_bound_at is not None:
                    # Never reuse a binding token if the host clock stalls or steps backward.
                    bound_at = max(bound_at, plant.device_bound_at + timedelta(microseconds=1))
                plant.device_bound_at = bound_at
                # Preserve the history, but end the old sensor's active conditions.
                await session.execute(
                    update(Alert)
                    .where(Alert.plant_id == plant_id, Alert.resolved_at.is_(None))
                    .values(resolved_at=plant.device_bound_at)
                )
            plant.name, plant.device_id = payload.name, payload.device_id
            plant.map_x, plant.map_y = payload.map.x, payload.map.y
            await session.flush()
            return await summary(session, plant, rt.settings)
