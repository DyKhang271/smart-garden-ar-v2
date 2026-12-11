import math
from datetime import datetime
from ipaddress import IPv4Address
from typing import Annotated, Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field, field_validator, model_validator


class Payload(BaseModel):
    model_config = ConfigDict(extra="forbid", strict=True)


class PlantPosition(Payload):
    x: float = Field(default=0.5, ge=0, le=1, allow_inf_nan=False)
    y: float = Field(default=0.5, ge=0, le=1, allow_inf_nan=False)


class PlantEdit(Payload):
    name: str = Field(min_length=1, max_length=80)
    device_id: str | None = Field(default=None, pattern=r"^[a-z0-9-]{3,32}$")
    map: PlantPosition = Field(default_factory=PlantPosition)

    @field_validator("name")
    @classmethod
    def clean_name(cls, value):
        if any(ord(c) < 32 or ord(c) == 127 for c in value):
            raise ValueError("control characters forbidden")
        value = value.strip()
        if not value:
            raise ValueError("name is blank")
        return value


class PlantCreate(PlantEdit):
    request_id: str

    @field_validator("request_id")
    @classmethod
    def request_uuid(cls, value):
        parsed = UUID(value)
        if parsed.version != 4 or str(parsed) != value:
            raise ValueError("UUID v4 required")
        return parsed


class Telemetry(Payload):
    ts: int | None = Field(ge=0)
    seq: int = Field(ge=0, le=2147483647)
    soil_moisture_pct: float | None
    soil_raw: int | None
    temp_c: float | None
    humidity_pct: float | None
    light_lux: float | None
    light_raw: int | None = None

    pump_on: bool
    fw: str = Field(min_length=1)

    @field_validator("light_raw")
    @classmethod
    def valid_adc(cls, value):
        return value if value is None or 0 <= value <= 4095 else None

    @field_validator("soil_moisture_pct", "temp_c", "humidity_pct", "light_lux")
    @classmethod
    def sanitize(cls, value, info):
        limits = {
            "soil_moisture_pct": (0, 100),
            "temp_c": (-20, 80),
            "humidity_pct": (0, 100),
            "light_lux": (0, 200000),
        }
        lo, hi = limits[info.field_name]
        return value if value is None or math.isfinite(value) and lo <= value <= hi else None


class Status(Payload):
    online: bool
    ip: str | None = None
    rssi: int | None = None
    fw: str | None = Field(default=None, min_length=1)

    @model_validator(mode="after")
    def shape(self):
        if self.online:
            if self.ip is None or self.rssi is None or self.fw is None:
                raise ValueError("online requires ip/rssi/fw")
            IPv4Address(self.ip)
        elif self.model_fields_set != {"online"}:
            raise ValueError("offline LWT has only online")
        return self


class PumpBinding(Payload):
    device_id: str = Field(pattern=r"^[a-z0-9-]{3,32}$")
    device_bound_at: str | None = Field(
        pattern=r"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?Z$",
        description="Binding timestamp in UTC, or null for an unchanged seed binding.",
    )

    @field_validator("device_bound_at")
    @classmethod
    def utc_timestamp(cls, value):
        if value is not None:
            datetime.fromisoformat(value)
        return value


class PumpRequest(Payload):
    action: Literal["on", "off"]
    duration_s: int | None = Field(default=None, ge=1, le=30)
    expected_binding: PumpBinding | None = Field(
        default=None,
        description="ON only. Copy both fields from the confirmed plant summary for a binding with a date.",
    )

    @model_validator(mode="after")
    def shape(self):
        if (self.action == "on") != (self.duration_s is not None):
            raise ValueError("on requires duration; off forbids duration")
        if self.action == "off" and "duration_s" in self.model_fields_set:
            raise ValueError("off forbids duration field")
        if "expected_binding" in self.model_fields_set and (
            self.action != "on" or self.expected_binding is None
        ):
            raise ValueError("expected_binding must be an object and is only accepted for on")
        return self


class AckBase(Payload):
    cmd_id: str
    ts: int = Field(ge=0)

    @field_validator("cmd_id")
    @classmethod
    def uuid4(cls, value):
        parsed = UUID(value)
        if parsed.version != 4 or str(parsed) != value.lower():
            raise ValueError("UUID v4 required")
        return str(parsed)


class Accepted(AckBase):
    status: Literal["accepted"]


class Rejected(AckBase):
    status: Literal["rejected"]
    reason: Literal["cooldown", "busy", "invalid_duration", "invalid_payload"]
    retry_after_s: int | None = Field(default=None, ge=0)

    @model_validator(mode="after")
    def cooldown(self):
        if "retry_after_s" in self.model_fields_set and self.retry_after_s is None:
            raise ValueError("retry_after_s cannot be null")
        if self.reason == "cooldown" and self.retry_after_s is None:
            raise ValueError("cooldown requires retry_after_s")
        return self


class Done(AckBase):
    status: Literal["done"]
    ran_s: int = Field(ge=0, le=30)
    stop_reason: Literal["completed", "off_cmd", "mqtt_lost", "wifi_lost", "max_duration"]


PumpAck = Annotated[Accepted | Rejected | Done, Field(discriminator="status")]
