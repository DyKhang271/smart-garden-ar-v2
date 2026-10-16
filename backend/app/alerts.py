from datetime import timedelta

from sqlalchemy import select

from .db import iso
from .models import Alert, PumpCommand, readings
from .schemas import PumpRequest


def rules(samples, online):
    dry = len(samples) >= 3 and all(
        s["soil_moisture_pct"] is not None and s["soil_moisture_pct"] < 30 for s in samples[:3]
    )
    latest = samples[0] if samples else {}
    return {
        "soil_dry": True
        if dry
        else False
        if latest.get("soil_moisture_pct", 0) is not None and latest.get("soil_moisture_pct", 0) > 40
        else None,
        "heat": latest.get("temp_c") is not None and latest["temp_c"] > 35,
        "offline": not online,
    }


async def update(session, plant, now, online):
    samples = (
        (
            await session.execute(
                select(readings)
                .where(readings.c.device_id == plant.device_id)
                .order_by(readings.c.time.desc())
                .limit(3)
            )
        )
        .mappings()
        .all()
    )
    decisions = rules(samples, online)
    events = []
    for kind, trigger in decisions.items():
        current = await session.scalar(
            select(Alert).where(Alert.plant_id == plant.id, Alert.kind == kind, Alert.resolved_at.is_(None))
        )
        if trigger and not current:
            message = {
                "soil_dry": "Đất khô dưới 30% trong 3 bản ghi liên tiếp.",
                "heat": "Nhiệt độ cao hơn 35°C.",
                "offline": "Thiết bị đang ngoại tuyến.",
            }[kind]
            session.add(Alert(plant_id=plant.id, kind=kind, message=message, created_at=now))
            events.append(dict(type="alert", plant_id=plant.id, kind=kind, message=message, time=iso(now)))
        elif trigger is False and current:
            current.resolved_at = now
    return events, decisions["soil_dry"] is True


async def auto_water(runtime, plant_id):
    if not runtime.settings.auto_water_enabled:
        return
    async with runtime.db.sessions() as session:
        recent = await session.scalar(
            select(PumpCommand.id)
            .where(
                PumpCommand.plant_id == plant_id,
                PumpCommand.action == "on",
                PumpCommand.requested_at >= runtime.now() - timedelta(minutes=10),
            )
            .limit(1)
        )
    if not recent:
        from .errors import ApiError

        try:
            await runtime.pump.request(plant_id, PumpRequest(action="on", duration_s=5), "auto")
        except ApiError:
            pass
