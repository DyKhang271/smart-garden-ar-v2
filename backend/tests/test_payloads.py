import json
from datetime import datetime, timedelta

import pytest
from conftest import ROOT
from pydantic import ValidationError

from app.alerts import RULES, decide, sustained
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


@pytest.mark.parametrize("path", sorted((ROOT / "docs/contracts/fixtures").glob("pump_request.*.json")))
def test_pump_request_fixtures(path):
    PumpRequest.model_validate_json(path.read_text())


@pytest.mark.parametrize(
    "path", sorted((ROOT / "docs/contracts/fixtures/invalid").glob("pump_request.*.json"))
)
def test_invalid_pump_request_fixtures(path):
    with pytest.raises(ValidationError):
        PumpRequest.model_validate_json(path.read_text())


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
    """Phase 04 semantics kept for soil_dry (3 samples <30, resolve >40) and heat (>35) under ADR-005."""
    rule = {r["kind"]: r for r in RULES}
    dry = dict(soil_moisture_pct=29, temp_c=36)
    assert decide(rule["soil_dry"], dry, 10, sustained(rule["soil_dry"], [dry] * 3, None, 0)) is True
    assert decide(rule["soil_dry"], dry, 10, sustained(rule["soil_dry"], [dry] * 2, None, 0)) is None
    assert decide(rule["soil_dry"], dict(soil_moisture_pct=None), 10, False) is None
    assert decide(rule["soil_dry"], dict(soil_moisture_pct=41), 10, False) is False
    assert decide(rule["heat"], dry, 10, True) is True
    assert decide(rule["heat"], dict(temp_c=32), 10, False) is False


@pytest.mark.parametrize(
    "ts", [0, 10**20, 10**308, 10**309, 10**1000], ids=["zero", "1e20", "1e308", "1e309", "1e1000"]
)
def test_extreme_unix_timestamp_falls_back(ts):
    now = datetime.fromisoformat("2026-10-16T10:00:00.500000Z")
    assert reading_time(ts, now) == now


def test_extreme_timestamp_payload_is_valid_and_within_mqtt_limit():
    data = json.loads((ROOT / "docs/contracts/fixtures/telemetry.normal.json").read_text())
    data["ts"] = 10**309
    wire = json.dumps(data).encode()
    assert len(wire) < 4096
    parsed = Telemetry.model_validate_json(wire)
    now = datetime.fromisoformat("2026-10-16T10:00:00Z")
    assert parsed.ts == 10**309
    assert reading_time(parsed.ts, now) == now


@pytest.mark.parametrize("offset,expected_offset", [(-300, None), (300, 300), (-301, None), (301, None)])
def test_timestamp_fractional_receive_boundary(offset, expected_offset):
    # Source ts is integer; 300.5s behind is outside, 299.5s ahead is inside.
    now = datetime.fromisoformat("2026-10-16T10:00:00.500000Z")
    ts = int(now.timestamp()) + offset
    expected = now if expected_offset is None else datetime.fromtimestamp(ts, now.tzinfo)
    assert reading_time(ts, now) == expected
