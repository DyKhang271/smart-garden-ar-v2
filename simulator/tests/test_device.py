import asyncio
from datetime import datetime, timezone
from types import SimpleNamespace

import aiomqtt
import pytest

from simulator.device import Device, FlakyOffline
from validate_contracts import validators, semantic


def test_publish_failure_keeps_ack_and_retry_uses_same_payload():
    d = Device('esp32-02', 'test-only')
    ack = {'cmd_id': '11111111-2222-4333-8444-555555555555', 'status': 'done',
           'ran_s': 2, 'stop_reason': 'mqtt_lost', 'ts': 1000}
    d.pump.pending.append(ack)
    calls = []

    async def fail(*args, **kwargs):
        raise aiomqtt.MqttError('connection lost')

    async def success(*args, **kwargs):
        calls.append((args, kwargs))

    with pytest.raises(aiomqtt.MqttError):
        asyncio.run(d.flush(SimpleNamespace(publish=fail)))
    assert list(d.pump.pending) == [ack]
    asyncio.run(d.flush(SimpleNamespace(publish=success)))
    assert not d.pump.pending
    assert calls[0][0][0] == 'sg/v1/devices/esp32-02/cmd/pump/ack'
    assert calls[0][1] == {'qos': 0, 'retain': False}
    validators()['pump_ack'].validate(ack)


def test_delayed_tick_integrates_only_requested_pump_time(monkeypatch):
    d = Device('esp32-02', 'test-only', scenario='night')
    d.last_step = 100
    d.pump.handle({'cmd_id': '11111111-2222-4333-8444-555555555555',
                   'action': 'on', 'duration_s': 3}, 100, 1000)
    monkeypatch.setattr('simulator.device.time.monotonic', lambda: 110)
    monkeypatch.setattr('simulator.device.time.time', lambda: 1010)
    d.advance()
    assert d.scenario.soil == 61  # 3 seconds * 2%, no watering after deadline
    assert not d.pump.on
    assert d.pump.stopped == 103
    assert d.pump.pending[-1] == {'cmd_id': '11111111-2222-4333-8444-555555555555',
                                  'status': 'done', 'ran_s': 3, 'stop_reason': 'completed', 'ts': 1003}
    done = d.pump.pending[-1]
    downstream = {'cmd_id': done['cmd_id'], 'plant_id': 'plant-02', 'action': 'on',
                  'duration_s': 3, 'source': 'app', 'status': 'done', 'reason': None,
                  'stop_reason': done['stop_reason'], 'ran_s': done['ran_s'],
                  'requested_at': '1970-01-01T00:16:40Z', 'acked_at': '1970-01-01T00:16:40Z',
                  'done_at': datetime.fromtimestamp(done['ts'], timezone.utc).isoformat().replace('+00:00', 'Z')}
    validators()['pump_command_status'].validate(downstream)
    semantic('pump_command_status', downstream)


@pytest.mark.parametrize('start,duration', [(1.1, 3), (1048575.9, 30)])
def test_fractional_device_deadline_ack_and_watering_agree(monkeypatch, start, duration):
    d = Device('esp32-02', 'test-only', scenario='night')
    d.last_step = start
    d.pump.handle({'cmd_id': '11111111-2222-4333-8444-555555555555',
                   'action': 'on', 'duration_s': duration}, start, 1000.25)
    d.pump.pending.clear()
    monkeypatch.setattr('simulator.device.time.monotonic', lambda: start + duration + 10)
    monkeypatch.setattr('simulator.device.time.time', lambda: 1000.25 + duration + 10)
    d.advance()
    assert d.scenario.soil == pytest.approx(min(85, 55 + 2 * duration))
    assert d.pump.stopped == start + duration
    done = d.pump.pending[-1]
    assert done['ran_s'] == duration and done['ts'] == 1000 + duration
    validators()['pump_ack'].validate(done)


def test_flaky_outage_stops_pump_and_retains_done(monkeypatch):
    d = Device('esp32-02', 'test-only', scenario='flaky')
    monkeypatch.setattr(d.scenario.rng, 'uniform', lambda a, b: 0)
    d.pump.handle({'cmd_id': '11111111-2222-4333-8444-555555555555',
                   'action': 'on', 'duration_s': 30}, d.last_step, 1000)
    calls = []

    async def publish(*args, **kwargs):
        calls.append((args, kwargs))

    with pytest.raises(FlakyOffline):
        asyncio.run(d.heartbeat(SimpleNamespace(publish=publish)))
    assert not d.pump.on
    assert d.pump.pending[0]['stop_reason'] == 'wifi_lost'
    assert calls[-1][0] == ('sg/v1/devices/esp32-02/status', '{"online": false}')
    assert calls[-1][1]['retain'] is True


def test_safety_control_stops_pump_while_publisher_is_blocked():
    async def probe():
        d = Device('esp32-02', 'test-only')
        d.pump.handle({'cmd_id': '11111111-2222-4333-8444-555555555555',
                       'action': 'on', 'duration_s': 1}, d.last_step, 1000)
        blocked = asyncio.Event()

        async def publish(*args, **kwargs):
            blocked.set()
            await asyncio.Event().wait()

        control = asyncio.create_task(d.control())
        publisher = asyncio.create_task(d.heartbeat(SimpleNamespace(publish=publish)))
        try:
            await asyncio.wait_for(blocked.wait(), 1)
            await asyncio.sleep(1.2)
            assert not d.pump.on
            assert d.pump.pending[-1]['status'] == 'done'
            assert d.pump.pending[-1]['stop_reason'] == 'completed'
        finally:
            control.cancel()
            publisher.cancel()
            await asyncio.gather(control, publisher, return_exceptions=True)

    asyncio.run(probe())
