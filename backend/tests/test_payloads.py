import json
from datetime import datetime, timedelta

import pytest
from conftest import ROOT
from pydantic import ValidationError

from app.alerts import rules
from app.mqtt_service import ACK, reading_time
from app.schemas import PumpRequest, Status, Telemetry


@pytest.mark.parametrize("path", sorted((ROOT / "docs/contracts/fixtures").glob("telemetry.*.json")))
def test_telemetry_fixtures(path):
    Telemetry.model_validate_json(path.read_text())


@pytest.mark.parametrize("duration", [0, 31, True, "3", 3.5, None])
def test_invalid_duration(duration):
    with pytest.raises(ValidationError):
        PumpRequest.model_validate(dict(action="on", duration_s=duration))


@pytest.mark.parametrize(
    "body",
    [
        dict(action="off", duration_s=3),
        dict(action="off", duration_s=None),
        dict(action="on"),
        dict(action="on", duration_s=3, extra=4),
    ],
)
def test_invalid_pump_shapes(body):
    with pytest.raises(ValidationError):
        PumpRequest.model_validate(body)


def test_range_null_and_strict_parse():
    data = json.loads((ROOT / "docs/contracts/fixtures/telemetry.normal.json").read_text())
    data.update(temp_c=81, soil_moisture_pct=-1, light_lux=200001)
    result = Telemetry.model_validate(data)
    assert result.temp_c is result.soil_moisture_pct is result.light_lux is None
    for body in ({**data, "seq": True}, {**data, "soil_moisture_pct": "55"}, {**data, "seq": None}):
        with pytest.raises(ValidationError):
            Telemetry.model_validate(body)


@pytest.mark.parametrize(
    "shift,use_received", [(None, True), (-301, True), (301, True), (-300, False), (300, False), (0, False)]
)
def test_timestamp(shift, use_received):
    now = datetime.fromisoformat("2026-10-16T10:00:00Z")
    ts = None if shift is None else int(now.timestamp()) + shift
    assert reading_time(ts, now) == (now if use_received else now + timedelta(seconds=shift))


@pytest.mark.parametrize(
    "body",
    [
        dict(online=True),
        dict(online=False, ip="127.0.0.1"),
        dict(online=True, ip="bad", rssi=-30, fw="1"),
        dict(online=1),
    ],
)
def test_invalid_status(body):
    with pytest.raises(ValidationError):
        Status.model_validate(body)


@pytest.mark.parametrize("path", sorted((ROOT / "docs/contracts/fixtures").glob("pump_ack.*.json")))
def test_ack_fixtures(path):
    ACK.validate_json(path.read_text())


def test_alert_rules():
    dry = dict(soil_moisture_pct=29, temp_c=36)
    assert rules([dry] * 3, True) == dict(soil_dry=True, heat=True, offline=False)
    assert rules([dry] * 2, False)["soil_dry"] is None
    assert rules([dict(soil_moisture_pct=None, temp_c=None)] * 3, True)["soil_dry"] is None
    assert rules([dict(soil_moisture_pct=41, temp_c=35)], True) == dict(
        soil_dry=False, heat=False, offline=False
    )
