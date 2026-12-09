import asyncio
import logging
from collections import defaultdict
from datetime import timedelta

from sqlalchemy import select

from . import alerts
from .db import Database, iso, utcnow
from .diagnosis_service import DiagnosisService
from .models import Device, Plant
from .mqtt_service import MqttService
from .pump_service import PumpService
from .ws_hub import WsHub

log = logging.getLogger(__name__)


class Runtime:
    def __init__(self, settings):
        self.settings = settings
        self.db = Database(settings.database_url.get_secret_value())
        self.locks = defaultdict(asyncio.Lock)
        self.hub = WsHub()
        self.mqtt = MqttService(self)
        self.pump = PumpService(self)
        self.diagnosis = DiagnosisService(self)
        self.now = utcnow
        self.tasks = []

    async def offline(self):
        cutoff = utcnow() - timedelta(seconds=self.settings.device_offline_after_s)
        async with self.db.sessions() as session:
            ids = (
                await session.scalars(
                    select(Device.id).where(Device.online.is_(True), Device.last_seen < cutoff)
                )
            ).all()
        for device_id in ids:
            async with self.locks[device_id]:
                async with self.db.sessions() as session, session.begin():
                    device = await session.get(Device, device_id, with_for_update=True)
                    if not device.online or device.last_seen >= cutoff:
                        continue
                    device.online = False
                    plant = await session.scalar(
                        select(Plant).where(Plant.device_id == device_id, Plant.archived_at.is_(None))
                    )
                    events = []
                    if plant:
                        now = utcnow()
                        events.append(
                            dict(
                                type="device_status",
                                device_id=device_id,
                                plant_id=plant.id,
                                device_bound_at=iso(plant.device_bound_at),
                                online=False,
                                time=iso(now),
                            )
                        )
                        created, _ = await alerts.update(session, plant, now, False)
                        events.extend(created)
                for event in events:
                    self.hub.broadcast(event)

    async def periodic(self, action, interval):
        while True:
            try:
                await action()
            except Exception as exc:
                log.warning("watcher failed action=%s type=%s", action.__name__, type(exc).__name__)
            await asyncio.sleep(interval)

    async def ping(self):
        self.hub.broadcast({"type": "ping"})

    async def prepare(self):
        await self.db.migrate()

    def start(self):
        self.tasks = [
            asyncio.create_task(self.mqtt.run()),
            asyncio.create_task(self.periodic(self.offline, 10)),
            asyncio.create_task(self.periodic(self.pump.timeouts, 1)),
            asyncio.create_task(self.periodic(self.ping, 20)),
        ]

    async def close(self):
        for task in self.tasks:
            task.cancel()
        await asyncio.gather(*self.tasks, return_exceptions=True)
        await self.hub.close()
        await self.diagnosis.close()
        await self.db.engine.dispose()
