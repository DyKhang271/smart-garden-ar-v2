import asyncio
import json
import logging
import re
from datetime import datetime, timedelta, timezone

import aiomqtt
from pydantic import TypeAdapter, ValidationError
from sqlalchemy import select
from sqlalchemy.dialects.postgresql import insert

from . import alerts
from .db import iso, utcnow
from .models import Device, Plant, readings
from .repository import summary
from .schemas import PumpAck, Status, Telemetry

log = logging.getLogger(__name__)
TOPIC = re.compile(r"^sg/v1/devices/([a-z0-9-]{3,32})/(telemetry|status|cmd/pump/ack)$")
ACK = TypeAdapter(PumpAck)


def reading_time(ts, received):
    if ts is None:
        return received
    # DTO permits arbitrarily large integers. Compare exact integer microseconds
    # before converting to datetime; never coerce an untrusted ts into float.
    epoch = datetime(1970, 1, 1, tzinfo=timezone.utc)
    received_us = (received - epoch) // timedelta(microseconds=1)
    if abs(ts * 1000000 - received_us) > 300000000:
        return received
    return datetime.fromtimestamp(ts, timezone.utc)


class ReceiptQueue(asyncio.Queue):
    def put_nowait(self, message):
        # aiomqtt calls this on MQTT receipt, before waiting behind earlier messages.
        message.received_at = utcnow()
        super().put_nowait(message)


class MqttService:
    def __init__(self, runtime):
        self.rt = runtime
        self.connected = False
        self.client = None
        self.invalid_payloads = 0

    async def run(self):
        delay = 1
        while True:
            try:
                cfg = self.rt.settings
                async with aiomqtt.Client(
                    cfg.mqtt_host,
                    cfg.mqtt_port,
                    username=cfg.mqtt_backend_user,
                    password=cfg.mqtt_backend_password.get_secret_value(),
                    identifier="sg-v2-backend",
                    keepalive=15,
                    timeout=5,
                    queue_type=ReceiptQueue,
                    max_queued_incoming_messages=1024,
                    tls_params=aiomqtt.TLSParameters(ca_certs=cfg.mqtt_tls_ca) if cfg.mqtt_tls_ca else None,
                ) as client:
                    self.client = client
                    for suffix in ("telemetry", "status", "cmd/pump/ack"):
                        await client.subscribe("sg/v1/devices/+/" + suffix)
                    self.connected, delay = True, 1
                    async for message in client.messages:
                        try:
                            await self.handle(
                                str(message.topic), message.payload, received_at=message.received_at
                            )
                        except Exception as exc:
                            # Never log payload, URL, credentials, or SQL bind parameters.
                            log.warning("MQTT processing failed type=%s", type(exc).__name__)
            except asyncio.CancelledError:
                raise
            except Exception as exc:
                log.warning("MQTT disconnected type=%s retry=%s", type(exc).__name__, delay)
            finally:
                self.connected, self.client = False, None
            await asyncio.sleep(delay)
            delay = min(delay * 2, 30)

    async def publish(self, device_id, payload):
        if not self.connected or self.client is None:
            raise ConnectionError("MQTT disconnected")
        await self.client.publish(
            f"sg/v1/devices/{device_id}/cmd/pump", json.dumps(payload), qos=1, retain=False
        )

    async def handle(self, topic, raw, *, received_at=None):
        now = received_at or utcnow()
        match = TOPIC.fullmatch(topic)
        if not match:
            return
        device_id, kind = match.groups()
        try:
            if len(raw) > 4096:
                raise ValueError("payload too large")
            # JSON parser must not accept NaN/Infinity as valid JSON.
            data = json.loads(
                raw, parse_constant=lambda _: (_ for _ in ()).throw(ValueError("nonfinite JSON"))
            )
            payload = (
                Telemetry.model_validate(data)
                if kind == "telemetry"
                else Status.model_validate(data)
                if kind == "status"
                else ACK.validate_python(data)
            )
        except (ValidationError, ValueError, TypeError, UnicodeError):
            self.invalid_payloads += 1
            log.warning("invalid MQTT payload device=%s count=%d", device_id, self.invalid_payloads)
            return
        if kind == "cmd/pump/ack":
            await self.rt.pump.on_ack(device_id, payload, received_at=now)
            return
        context, plant_id = None, None
        async with self.rt.locks[device_id]:
            async with self.rt.db.sessions() as session, session.begin():
                before = await session.get(Device, device_id)
                previous_online = before.online if before else False
                values = dict(
                    id=device_id, online=payload.online if kind == "status" else True, last_seen=now
                )
                if kind == "telemetry":
                    values["fw"] = payload.fw
                else:
                    values.update(
                        {k: v for k, v in payload.model_dump(exclude_unset=True).items() if k != "online"}
                    )
                statement = insert(Device).values(**values)
                await session.execute(
                    statement.on_conflict_do_update(
                        index_elements=[Device.id], set_={k: v for k, v in values.items() if k != "id"}
                    )
                )
                if kind == "telemetry":
                    body = payload.model_dump(exclude={"ts", "fw"})
                    await session.execute(
                        insert(readings).values(
                            time=reading_time(payload.ts, now), received_at=now, device_id=device_id, **body
                        )
                    )
                # Refresh a preexisting identity after Core upsert.
                if before:
                    await session.refresh(before)
                plant = await session.scalar(
                    select(Plant).where(Plant.device_id == device_id, Plant.archived_at.is_(None))
                )
                events = []
                if plant and (not plant.device_bound_at or now >= plant.device_bound_at):
                    plant_id = plant.id
                    current_online = values["online"]
                    if current_online != previous_online:
                        events.append(
                            dict(
                                type="device_status",
                                device_id=device_id,
                                plant_id=plant.id,
                                device_bound_at=iso(plant.device_bound_at),
                                online=current_online,
                                time=iso(now),
                            )
                        )
                    if kind == "telemetry":
                        state = await summary(session, plant, self.rt.settings, now)
                        events.append(
                            {
                                "type": "reading",
                                "plant_id": plant.id,
                                "device_bound_at": state["device_bound_at"],
                                **{k: state[k] for k in ("latest", "health", "device_online")},
                            }
                        )
                    alert_events, context = await alerts.update(session, plant, now, current_online)
                    events.extend(alert_events)
                elif not plant:
                    log.info("unmapped device=%s", device_id)
            for item in events:
                self.rt.hub.broadcast(item)
        if kind == "telemetry" and context and plant_id:
            await alerts.act(self.rt, plant_id, context)
