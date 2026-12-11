"""Mappings of infra/db/init/001_schema.sql. DDL belongs to infra, never create_all."""

import uuid
from datetime import datetime

from sqlalchemy import (
    BigInteger,
    Boolean,
    Column,
    DateTime,
    Float,
    ForeignKey,
    Integer,
    LargeBinary,
    Table,
    Text,
    false,
)
from sqlalchemy.dialects.postgresql import JSONB, UUID
from sqlalchemy.orm import DeclarativeBase, Mapped, mapped_column


class Base(DeclarativeBase):
    pass


class Device(Base):
    __tablename__ = "devices"
    id: Mapped[str] = mapped_column(Text, primary_key=True)
    fw: Mapped[str | None] = mapped_column(Text)
    online: Mapped[bool] = mapped_column(Boolean, default=False)
    last_seen: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
    ip: Mapped[str | None] = mapped_column(Text)
    rssi: Mapped[int | None] = mapped_column(Integer)


class Plant(Base):
    __tablename__ = "plants"
    id: Mapped[str] = mapped_column(Text, primary_key=True)
    name: Mapped[str] = mapped_column(Text)
    species: Mapped[str] = mapped_column(Text)
    device_id: Mapped[str | None] = mapped_column(ForeignKey("devices.id"))
    marker_id: Mapped[str | None] = mapped_column(Text, unique=True)
    map_x: Mapped[float] = mapped_column(Float)
    map_y: Mapped[float] = mapped_column(Float)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))
    device_bound_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
    marker_png: Mapped[bytes | None] = mapped_column(LargeBinary)
    archived_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
    create_request_id: Mapped[uuid.UUID | None] = mapped_column(UUID(as_uuid=True), unique=True)


# The hypertable intentionally has no PK; Core preserves its actual schema.
readings = Table(
    "readings",
    Base.metadata,
    Column("time", DateTime(timezone=True), nullable=False),
    Column("received_at", DateTime(timezone=True)),
    Column("device_id", Text, nullable=False),
    Column("seq", Integer),
    Column("soil_moisture_pct", Float),
    Column("soil_raw", Integer),
    Column("temp_c", Float),
    Column("humidity_pct", Float),
    Column("light_lux", Float),
    Column("light_raw", Integer),
    Column("pump_on", Boolean),
)

# Receipt order takes priority once a trusted timestamp exists. Legacy rows
# retain their sample-time ordering when no receipt was recorded.
READING_ORDER = (readings.c.received_at.desc().nulls_last(), readings.c.time.desc())


class PumpCommand(Base):
    __tablename__ = "pump_commands"
    id: Mapped[uuid.UUID] = mapped_column(UUID(as_uuid=True), primary_key=True)
    plant_id: Mapped[str] = mapped_column(ForeignKey("plants.id"))
    device_id: Mapped[str] = mapped_column(Text)
    binding_known: Mapped[bool] = mapped_column(Boolean, server_default=false())
    device_bound_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
    action: Mapped[str] = mapped_column(Text)
    duration_s: Mapped[int | None] = mapped_column(Integer)
    source: Mapped[str] = mapped_column(Text)
    status: Mapped[str] = mapped_column(Text)
    reason: Mapped[str | None] = mapped_column(Text)
    stop_reason: Mapped[str | None] = mapped_column(Text)
    ran_s: Mapped[int | None] = mapped_column(Integer)
    requested_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))
    acked_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
    done_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))


class Diagnosis(Base):
    __tablename__ = "diagnoses"
    id: Mapped[uuid.UUID] = mapped_column(UUID(as_uuid=True), primary_key=True)
    plant_id: Mapped[str] = mapped_column(ForeignKey("plants.id"))
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))
    label: Mapped[str] = mapped_column(Text)
    confidence: Mapped[float] = mapped_column(Float)
    uncertain: Mapped[bool] = mapped_column(Boolean)
    top_k: Mapped[list] = mapped_column(JSONB)
    model_version: Mapped[str] = mapped_column(Text)
    inference_ms: Mapped[float | None] = mapped_column(Float)
    image_path: Mapped[str | None] = mapped_column(Text)


class Alert(Base):
    __tablename__ = "alerts"
    id: Mapped[int] = mapped_column(BigInteger, primary_key=True)
    plant_id: Mapped[str] = mapped_column(ForeignKey("plants.id"))
    kind: Mapped[str] = mapped_column(Text)
    message: Mapped[str] = mapped_column(Text)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))
    resolved_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
