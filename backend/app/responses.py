"""Pydantic response DTOs; JSON Schema files remain the source of truth."""

from typing import Literal

from pydantic import BaseModel, ConfigDict, Field

from .schemas import PumpBinding


class Output(BaseModel):
    model_config = ConfigDict(extra="forbid")


class TopItem(Output):
    model_config = ConfigDict(extra="forbid", strict=True)
    label: str
    p: float = Field(ge=0, le=1, allow_inf_nan=False)


class Prediction(Output):
    model_config = ConfigDict(extra="forbid", strict=True)
    label: str
    confidence: float = Field(ge=0, le=1, allow_inf_nan=False)
    top_k: list[TopItem] = Field(min_length=3, max_length=3)
    model_version: str = Field(pattern=r"^(mnv3l|mnv3s-a4)-v[1-9][0-9]*-[0-9]{8}$")
    inference_ms: float = Field(ge=0, allow_inf_nan=False)


class ModelPrediction(Prediction):
    confidence_threshold: float | None = Field(default=None, gt=0, le=1, allow_inf_nan=False)


class Source(Output):
    title: str
    url: str


class Advice(Output):
    summary: str
    actions: list[str]
    prevention: list[str]
    severity: Literal["none", "low", "medium", "high"]
    sources: list[Source]


class Disease(Advice):
    label_vi: str
    symptoms: list[str]


class DiagnosisResponse(Prediction):
    id: str
    plant_id: str
    created_at: str
    label_vi: str
    uncertain: bool
    advice: Advice | None


class Components(Output):
    soil: float | None
    temp: float | None
    light: float | None


class Health(Output):
    value: float | None
    state: Literal["unknown", "healthy", "warning", "critical"]
    components: Components
    disease_capped: bool


class Latest(Output):
    time: str
    received_at: str | None = None
    seq: int | None
    soil_moisture_pct: float | None
    temp_c: float | None
    humidity_pct: float | None
    light_lux: float | None
    light_raw: int | None = Field(default=None, ge=0, le=4095)
    pump_on: bool


class DiagnosisSummary(Output):
    label: str
    label_vi: str
    confidence: float
    uncertain: bool
    created_at: str


class Position(Output):
    x: float = Field(ge=0, le=1)
    y: float = Field(ge=0, le=1)


class PlantSummary(Output):
    id: str
    name: str
    species: Literal["tomato"]
    device_id: str | None
    device_bound_at: str | None = None
    marker_id: str
    map: Position
    device_online: bool
    latest: Latest | None
    health: Health
    last_diagnosis: DiagnosisSummary | None


class Point(Output):
    time: str
    soil_moisture_pct: float | None
    temp_c: float | None
    humidity_pct: float | None
    light_lux: float | None
    light_raw: int | None = Field(default=None, ge=0, le=4095)


class ReadingSeries(Output):
    plant_id: str
    bucket: Literal["raw", "1m", "5m", "15m", "1h"]
    points: list[Point] = Field(max_length=2000)


class PumpAccepted(Output):
    cmd_id: str
    status: Literal["sent"]
    binding: PumpBinding


class CommandStatus(Output):
    cmd_id: str
    plant_id: str
    binding: PumpBinding | None = None
    action: Literal["on", "off"]
    duration_s: int | None
    source: Literal["app", "auto"]
    status: Literal["sent", "accepted", "done", "rejected", "timeout"]
    reason: str | None
    stop_reason: str | None
    ran_s: int | None
    requested_at: str
    acked_at: str | None
    done_at: str | None


class AlertResponse(Output):
    id: int
    plant_id: str
    kind: Literal[
        "heat", "night_heat", "cold", "chill", "humid", "blight_risk", "dry_air",
        "soil_dry", "soil_wet", "low_light", "offline",
    ]
    message: str
    created_at: str
    resolved_at: str | None


class HealthResponse(Output):
    status: Literal["ok", "degraded"]
    db: Literal["connected", "disconnected"]
    mqtt: Literal["connected", "disconnected"]


class ErrorDetail(Output):
    code: str
    message: str
    retry_after_s: int | None = None


class ErrorResponse(Output):
    error: ErrorDetail
