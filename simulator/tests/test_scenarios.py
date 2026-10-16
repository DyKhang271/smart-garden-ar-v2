from datetime import datetime, timezone
import random

import pytest

from simulator.scenarios import NAMES, Scenario
from simulator.sim import configuration
from validate_contracts import validators

SCHEMAS = validators()
DAY = datetime(2026, 10, 16, 5, tzinfo=timezone.utc).timestamp()  # noon VN
NIGHT = DAY + 12 * 3600


@pytest.mark.parametrize('name', NAMES)
def test_every_scenario_payload_valid_and_seq_increasing(name):
    s = Scenario(name, random.Random(42))
    for seq in range(400):
        s.advance(10, pump_seconds=5 if seq % 20 == 0 else 0)
        payload = s.sample(DAY + seq * 10, seq, seq % 20 == 0)
        SCHEMAS['telemetry'].validate(payload)
        assert payload['seq'] == seq and payload['fw'] == 'sim-1.0.0'
    for status in [{'online': False}, {'online': True, 'ip': '127.0.0.1', 'rssi': -45, 'fw': 'sim-1.0.0'}]:
        SCHEMAS['status'].validate(status)


def test_drying_irrigation_and_clamp():
    s = Scenario('drying', random.Random(0))
    s.advance(60)
    assert s.soil == 54
    s.advance(5, 5)
    assert s.soil == pytest.approx(64 - 5 / 60)
    s.advance(100, 100)
    assert s.soil == 85
    s.advance(10000)
    assert s.soil == 0


def test_hot_and_day_night_cycle():
    hot = Scenario('hot', random.Random(0))
    hot.advance(180)
    assert 35.8 <= hot.sample(DAY, 0, False)['temp_c'] <= 36.2
    s = Scenario('normal', random.Random(0))
    assert s.sample(DAY, 0, False)['light_lux'] > 20000
    assert s.sample(NIGHT, 1, False)['light_lux'] == 0
    assert Scenario('night').sample(DAY, 0, False)['light_lux'] == 0


def test_flaky_exercises_all_sensor_nulls():
    s = Scenario('flaky', random.Random(0))
    seen = set()
    for i in range(300):
        seen.update(k for k, v in s.sample(DAY, i, False).items() if v is None)
    assert seen == {'soil_moisture_pct', 'soil_raw', 'temp_c', 'humidity_pct', 'light_lux'}


def test_per_device_scenarios_and_credentials(monkeypatch):
    monkeypatch.setenv('MQTT_DEVICE_CREDENTIALS', 'esp32-01:a,esp32-02:b')
    args, specs = configuration(['--devices', 'esp32-01:hot', 'esp32-02:night', '--host', 'localhost'])
    assert specs == [('esp32-01', 'a', 'hot'), ('esp32-02', 'b', 'night')]
    assert args.interval == 10


@pytest.mark.parametrize('args', [['--devices', 'esp32-03'], ['--devices', 'esp32-01', 'esp32-01'],
                                ['--interval', '0'], ['--interval', 'nan'],
                                ['--devices', 'esp32-01:unknown']])
def test_cli_fails_before_connecting(args, monkeypatch):
    monkeypatch.setenv('MQTT_DEVICE_CREDENTIALS', 'esp32-01:a')
    with pytest.raises(SystemExit):
        configuration(args)
