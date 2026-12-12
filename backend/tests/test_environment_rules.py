"""ADR-005 tomato environment rules: thresholds, hysteresis, sustained windows, day/night, watering policy."""
import json
from pathlib import Path

import pytest

from app.alerts import (
    ACTIONS,
    KINDS,
    MESSAGES,
    RULES,
    decide,
    in_window,
    stop_decision,
    sustained,
    triggered_now,
    water_decision,
)

ROOT = Path(__file__).resolve().parents[2]
RULE = {r["kind"]: r for r in RULES}


def held(kind, latest, hour, stats=None, recent=()):
    rule = RULE[kind]
    return decide(rule, latest, hour, sustained(rule, list(recent), stats, rule.get("minutes", 0) * 60))


def test_kb_kinds_match_contract_schema_and_messages_fit_banner():
    schema = json.loads((ROOT / "docs/contracts/schemas/alerts.json").read_text(encoding="utf-8"))
    assert sorted(schema["items"]["properties"]["kind"]["enum"]) == sorted(KINDS)
    assert all(0 < len(message) <= 90 for message in MESSAGES.values())
    for rule in RULES:  # hysteresis must point away from the trigger
        assert (rule["off"] < rule["on"]) if rule["op"] == "gt" else (rule["off"] > rule["on"]), rule["kind"]


@pytest.mark.parametrize("temp,expected", [(36, True), (35, None), (34, None), (32.9, False)])
def test_heat_immediate_with_hysteresis(temp, expected):
    assert held("heat", dict(temp_c=temp), 13) is expected


@pytest.mark.parametrize("temp,expected", [(4.5, True), (6, None), (7.5, False)])
def test_chill_immediate(temp, expected):
    assert held("chill", dict(temp_c=temp), 3) is expected


def test_cold_needs_thirty_minutes():
    window = 30 * 60
    assert held("cold", dict(temp_c=8), 5, stats=(5, 5, window * 0.5)) is None  # too short
    assert held("cold", dict(temp_c=8), 5, stats=(180, 170, window)) is True
    assert held("cold", dict(temp_c=8), 5, stats=(180, 150, window)) is None  # <90% of samples cold
    assert held("cold", dict(temp_c=12.5), 5) is False


def test_night_heat_only_at_night():
    window = 120 * 60
    assert held("night_heat", dict(temp_c=26), 23, stats=(720, 720, window)) is True
    # The daytime heat rule handles this case.
    assert held("night_heat", dict(temp_c=26), 14, stats=(720, 720, window)) is None
    assert held("night_heat", dict(temp_c=21), 14) is False
    assert in_window("night", 5) and not in_window("night", 6) and in_window("night", 18)


def test_blight_risk_needs_ten_hours_in_temperature_band():
    window = 600 * 60
    humid = dict(humidity_pct=95, temp_c=20)
    assert held("blight_risk", humid, 2, stats=(3600, 3500, window)) is True
    assert held("blight_risk", humid, 2, stats=(1200, 1200, window / 3)) is None  # only ~3 h so far
    # Too warm for the blight risk rule.
    assert held("blight_risk", dict(humidity_pct=95, temp_c=30), 2, stats=(3600, 3600, window)) is None
    assert held("blight_risk", dict(humidity_pct=84, temp_c=20), 2) is False
    assert not triggered_now(RULE["blight_risk"], dict(humidity_pct=95, temp_c=None), 2)


def test_humid_dry_air_soil_wet_low_light():
    assert held("humid", dict(humidity_pct=88), 1, stats=(720, 700, 7200)) is True
    assert held("dry_air", dict(humidity_pct=35), 13, stats=(360, 360, 3600)) is True
    assert held("soil_wet", dict(soil_moisture_pct=90), 9, stats=(180, 180, 1800)) is True
    assert held("soil_wet", dict(soil_moisture_pct=70), 9) is False
    assert held("low_light", dict(light_lux=2000), 11, stats=(1080, 1080, 10800)) is True
    # Low light is expected at night.
    assert held("low_light", dict(light_lux=2000), 20, stats=(1080, 1080, 10800)) is None
    assert held("low_light", dict(light_lux=None), 11) is None  # no BH1750 on the bench kit


def test_missing_sensor_never_resolves_or_raises():
    for kind in KINDS:
        if kind != "offline":
            assert held(kind, {}, 12, stats=(100, 100, 10**6), recent=[{}] * 3) is None


@pytest.mark.parametrize(
    "latest,open_kinds,hour,expected",
    [
        (dict(soil_moisture_pct=25, temp_c=28), set(), 7, (True, "soil_dry")),
        (dict(soil_moisture_pct=None, temp_c=28), set(), 7, (False, "no_soil_reading")),
        (dict(soil_moisture_pct=72, temp_c=28), set(), 7, (False, "soil_moist_enough")),
        (dict(soil_moisture_pct=28, temp_c=22), {"blight_risk"}, 7, (False, "humid_disease_risk")),
        (dict(soil_moisture_pct=20, temp_c=22), {"humid"}, 7, (True, "soil_dry")),
        (dict(soil_moisture_pct=25, temp_c=37), set(), 12, (False, "avoid_midday_heat")),
        (dict(soil_moisture_pct=15, temp_c=37), set(), 12, (True, "soil_dry")),  # critically dry overrides
        (dict(soil_moisture_pct=25, temp_c=37), set(), 17, (True, "soil_dry")),  # late afternoon is fine
    ],
)
def test_water_policy(latest, open_kinds, hour, expected):
    assert water_decision(latest, open_kinds, hour) == expected


def test_stop_policy():
    limit = ACTIONS["auto_stop"]["stop_if_soil_at_least"]
    assert stop_decision(dict(soil_moisture_pct=limit, pump_on=True))
    assert not stop_decision(dict(soil_moisture_pct=limit - 1, pump_on=True))
    assert not stop_decision(dict(soil_moisture_pct=99, pump_on=False))
    assert not stop_decision(dict(soil_moisture_pct=None, pump_on=True))
