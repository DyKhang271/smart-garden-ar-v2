from sqlalchemy import select

from .db import iso, utcnow
from .errors import ApiError
from .health_index import compute
from .knowledge import LABELS_VI
from .models import READING_ORDER, Device, Diagnosis, Plant, readings

LATEST_FIELDS = ("seq", "soil_moisture_pct", "temp_c", "humidity_pct", "light_lux", "light_raw", "pump_on")


async def get_plant(session, plant_id):
    plant = await session.get(Plant, plant_id)
    if not plant or plant.archived_at is not None:
        raise ApiError(404, "PLANT_NOT_FOUND", "Không tìm thấy cây.")
    return plant


def is_online(device, now, offline_after):
    return bool(
        device
        and device.online
        and device.last_seen
        and (now - device.last_seen).total_seconds() <= offline_after
    )


async def summary(session, plant, settings, now=None):
    now = now or utcnow()
    device = await session.get(Device, plant.device_id) if plant.device_id else None
    row = (
        (
            await session.execute(
                select(readings)
                .where(
                    readings.c.device_id == plant.device_id,
                    readings.c.received_at >= plant.device_bound_at if plant.device_bound_at else True,
                )
                .order_by(*READING_ORDER)
                .limit(1)
            )
        )
        .mappings()
        .first()
    )
    diagnosis = await session.scalar(
        select(Diagnosis).where(Diagnosis.plant_id == plant.id).order_by(Diagnosis.created_at.desc()).limit(1)
    )
    # The latest diagnosis drives the summary, but ANY confirmed disease in 24h caps health.
    from datetime import timedelta

    disease = await session.scalar(
        select(Diagnosis)
        .where(
            Diagnosis.plant_id == plant.id,
            Diagnosis.uncertain.is_(False),
            Diagnosis.label != "tomato_healthy",
            Diagnosis.created_at >= now - timedelta(hours=24),
            Diagnosis.created_at <= now,
        )
        .order_by(Diagnosis.created_at.desc())
        .limit(1)
    )
    latest = (
        {
            "time": iso(row["time"]),
            "received_at": iso(row["received_at"]),
            **{k: row[k] for k in LATEST_FIELDS},
        }
        if row
        else None
    )
    online = is_online(device, now, settings.device_offline_after_s)
    health = compute(
        latest,
        row["time"] if row else now,
        {"label": disease.label, "uncertain": disease.uncertain, "created_at": disease.created_at}
        if disease
        else None,
        now,
        online,
    )
    return dict(
        id=plant.id,
        name=plant.name,
        species=plant.species,
        device_id=plant.device_id,
        device_bound_at=iso(plant.device_bound_at),
        marker_id=plant.marker_id,
        map={"x": plant.map_x, "y": plant.map_y},
        device_online=online,
        latest=latest,
        health=health,
        last_diagnosis=dict(
            label=diagnosis.label,
            label_vi=LABELS_VI[diagnosis.label],
            confidence=diagnosis.confidence,
            uncertain=diagnosis.uncertain,
            created_at=iso(diagnosis.created_at),
        )
        if diagnosis
        else None,
    )
