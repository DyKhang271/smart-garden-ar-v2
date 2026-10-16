from datetime import datetime, timezone
import math
from uuid import uuid4

import pytest

from simulator.pump import Pump
from validate_contracts import validators, semantic

SCHEMAS = validators()


def command(action='on', duration=10, cmd_id=None):
    payload = {'cmd_id': cmd_id or str(uuid4()), 'action': action}
    if action == 'on':
        payload['duration_s'] = duration
    return payload


def take(pump):
    acks = list(pump.pending)
    pump.pending.clear()
    for ack in acks:
        SCHEMAS['pump_ack'].validate(ack)
    return acks


def test_accept_complete_and_cooldown_from_stop():
    p = Pump()
    c = command()
    p.handle(c, 100, 1000)
    assert take(p) == [{'cmd_id': c['cmd_id'], 'status': 'accepted', 'ts': 1000}]
    p.tick(109.9, 1009)
    assert p.on and not p.pending
    p.tick(110, 1010)
    assert take(p)[0] == {'cmd_id': c['cmd_id'], 'status': 'done', 'ran_s': 10,
                         'stop_reason': 'completed', 'ts': 1010}
    p.handle(command(), 110.2, 1010)
    assert take(p)[0]['retry_after_s'] == 60
    p.handle(command(), 169.1, 1069)
    assert take(p)[0]['retry_after_s'] == 1
    p.handle(command(), 170, 1070)
    assert take(p)[0]['status'] == 'accepted'


@pytest.mark.parametrize('observed', [110, 135, 163])
def test_late_tick_uses_logical_finish_for_ack_and_cooldown(observed):
    p = Pump()
    c = command(duration=3)
    p.handle(c, 100, 1000)
    take(p)
    p.tick(observed, 1000 + observed - 100)
    done = take(p)[0]
    assert done == {'cmd_id': c['cmd_id'], 'status': 'done', 'ran_s': 3,
                    'stop_reason': 'completed', 'ts': 1003}
    assert p.stopped == 103
    downstream = {'cmd_id': c['cmd_id'], 'plant_id': 'plant-02', 'action': 'on',
                  'duration_s': 3, 'source': 'app', 'status': 'done', 'reason': None,
                  'stop_reason': done['stop_reason'], 'ran_s': done['ran_s'],
                  'requested_at': '1970-01-01T00:16:40Z',
                  'acked_at': '1970-01-01T00:16:40Z',
                  'done_at': datetime.fromtimestamp(done['ts'], timezone.utc).isoformat().replace('+00:00', 'Z')}
    SCHEMAS['pump_command_status'].validate(downstream)
    semantic('pump_command_status', downstream)
    if observed < 163:
        p.handle(command(), 162.2, 1062.2)
        assert take(p)[0]['retry_after_s'] == 1
    p.handle(command(), 163, 1063)
    assert take(p)[0]['status'] == 'accepted'


@pytest.mark.parametrize('event', ['off', 'mqtt_lost', 'wifi_lost'])
def test_event_observed_after_deadline_preserves_completed_run(event):
    p = Pump()
    c = command(duration=3)
    p.handle(c, 100, 1000)
    take(p)
    if event == 'off':
        p.handle(command('off'), 110, 1010)
    else:
        p.disconnect(110, 1010, event)
    done = take(p)
    assert done[0] == {'cmd_id': c['cmd_id'], 'status': 'done', 'ran_s': 3,
                       'stop_reason': 'completed', 'ts': 1003}
    assert p.stopped == 103
    if event == 'off':
        assert done[1]['ran_s'] == 0 and done[1]['ts'] == 1010


@pytest.mark.parametrize('start', [0, .1, .9, 1.1, 9.9, 1048575.9, 16777216.1, 4294967296.1])
@pytest.mark.parametrize('duration', [1, 2, 3, 10, 30])
def test_fractional_scheduled_completion_keeps_exact_integer_duration(start, duration):
    p = Pump()
    p.handle(command(duration=duration), start, 1000.25)
    take(p)
    p.tick(start + duration + 10, 1000.25 + duration + 10)
    done = take(p)[0]
    assert done['ran_s'] == duration
    assert done['ts'] == 1000 + duration
    assert done['stop_reason'] == 'completed'
    assert p.stopped == start + duration
    p.handle(command(), p.stopped + 59.5, 2000)
    assert take(p)[0]['retry_after_s'] == 1
    p.handle(command(), p.stopped + 60, 2001)
    assert take(p)[0]['status'] == 'accepted'


@pytest.mark.parametrize('event', ['off', 'mqtt_lost', 'wifi_lost'])
@pytest.mark.parametrize('elapsed', [.75, 1.75, 2.999, 3.999])
def test_fractional_early_stop_keeps_floor_seconds(event, elapsed):
    p = Pump()
    p.handle(command(duration=30), 1.1, 1000)
    take(p)
    if event == 'off':
        p.handle(command('off'), 1.1 + elapsed, 1000 + elapsed)
    else:
        p.disconnect(1.1 + elapsed, 1000 + elapsed, event)
    done = take(p)[0]
    assert done['ran_s'] == int(elapsed)
    assert done['stop_reason'] == ('off_cmd' if event == 'off' else event)
    assert p.stopped == 1.1 + elapsed


@pytest.mark.parametrize('start', [1.1, 1048575.9])
@pytest.mark.parametrize('event', ['off', 'mqtt_lost', 'wifi_lost'])
def test_stop_one_clock_step_before_deadline_is_still_early(start, event):
    p = Pump()
    p.handle(command(duration=3), start, 1000)
    take(p)
    now = math.nextafter(p.deadline, -math.inf)
    if event == 'off':
        p.handle(command('off'), now, 1002.99)
    else:
        p.disconnect(now, 1002.99, event)
    done = take(p)[0]
    assert done['ran_s'] == 2  # do not round a real early stop up to 3
    assert done['stop_reason'] == ('off_cmd' if event == 'off' else event)
    assert p.stopped == now


@pytest.mark.parametrize('duration', [0, 31, -1, True, 1.5, '10', None])
def test_invalid_duration(duration):
    p = Pump()
    p.handle(command(duration=duration), 0, 1000)
    assert take(p)[0]['reason'] == 'invalid_duration'
    assert not p.on


def test_busy_and_off_both_correlations_then_cooldown():
    p = Pump()
    c, off = command(), command('off')
    p.handle(c, 0, 1000)
    take(p)
    p.handle(command(), 2, 1002)
    assert take(p)[0]['reason'] == 'busy'
    p.handle(off, 3, 1003)
    acks = take(p)
    assert [(a['cmd_id'], a['ran_s'], a['stop_reason']) for a in acks] == [
        (c['cmd_id'], 3, 'off_cmd'), (off['cmd_id'], 0, 'off_cmd')]
    assert not p.on
    p.handle(command(), 4, 1004)
    assert take(p)[0]['retry_after_s'] == 59


def test_idle_off_does_not_start_cooldown():
    p = Pump()
    p.handle(command('off'), 0, 1000)
    assert take(p)[0]['ran_s'] == 0
    p.handle(command(), 0, 1000)
    assert take(p)[0]['status'] == 'accepted'


def test_duplicate_and_exact_eight_id_window():
    p = Pump()
    c = command('off')
    p.handle(c, 0, 1000)
    take(p)
    for i in range(7):
        p.handle(command('off'), i, 1000 + i)
    take(p)
    p.handle(c, 8, 1008)
    assert not p.pending  # duplicate does not refresh the FIFO window
    p.handle(command('off'), 9, 1009)
    take(p)
    p.handle(c, 10, 1010)
    assert len(take(p)) == 1


def test_duplicate_on_never_restarts_timer_or_emits_second_ack():
    p = Pump()
    c = command(duration=2)
    p.handle(c, 10, 1010)
    take(p)
    p.handle(c, 11, 1011)
    assert not p.pending and p.started == 10
    p.tick(12, 1012)
    take(p)
    p.handle(c, 100, 1100)
    assert not p.on and not p.pending


def test_uppercase_uuid_is_valid_and_dedup_is_case_insensitive():
    p = Pump()
    c = command(cmd_id='ABCDEFAB-1234-4ABC-8DEF-123456ABCDEF')
    SCHEMAS['pump_command'].validate(c)
    p.handle(c, 0, 1000)
    assert take(p)[0]['status'] == 'accepted'
    p.handle({**c, 'cmd_id': c['cmd_id'].lower()}, 1, 1001)
    assert not p.pending and p.started == 0


@pytest.mark.parametrize('reason', ['mqtt_lost', 'wifi_lost'])
def test_disconnect_queues_done_until_reconnected(reason):
    p = Pump()
    c = command()
    p.handle(c, 0, 1000)
    take(p)
    p.disconnect(4.8, 1004, reason)
    assert not p.on and p.stopped == 4.8
    expected = {'cmd_id': c['cmd_id'], 'status': 'done', 'ran_s': 4,
                'stop_reason': reason, 'ts': 1004}
    assert p.pending[0] == expected  # failed I/O must not drain this queue
    p.disconnect(5, 1005, reason)
    assert take(p) == [expected]


@pytest.mark.parametrize('duration,elapsed,reason', [(30, 30, 'completed'), (30, 35, 'completed')])
def test_hard_limit(duration, elapsed, reason):
    p = Pump()
    p.handle(command(duration=duration), 0, 1000)
    take(p)
    p.tick(elapsed, 1000 + elapsed)
    ack = take(p)[0]
    assert not p.on and ack['ran_s'] == 30 and ack['stop_reason'] == reason


@pytest.mark.parametrize('payload', [None, [], {}, {'cmd_id': 'bad'}, {'cmd_id': 5}])
def test_uncorrelatable_payload_ignored(payload):
    p = Pump()
    p.handle(payload, 0, 1000)
    assert not p.on and not p.pending


@pytest.mark.parametrize('fields', [{'action': 'bogus'}, {'action': 'on'},
                                     {'action': 'off', 'duration_s': 3},
                                     {'action': 'on', 'duration_s': 1, 'extra': 1}])
def test_invalid_payload_with_valid_id_rejected(fields):
    p = Pump()
    p.handle({'cmd_id': str(uuid4()), **fields}, 0, 1000)
    assert take(p)[0]['reason'] == 'invalid_payload'


def test_restart_starts_off_and_contract_constants_cannot_drift():
    assert not Pump().on
    with pytest.raises(ValueError):
        Pump(max_s=31)
    with pytest.raises(ValueError):
        Pump(cooldown_s=1)
