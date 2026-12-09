"""E4/E5/E6 against the real ESP32 plant-01 with NOTHING wired to GPIO26 (user-approved 22/10/2026).

e4e5: ON 5 s -> accepted/done/ran_s, pump_on telemetry while running, then immediate ON -> cooldown 409.
e6:   ON 20 s, stop the Mosquitto container 5 s after accepted, restart it, expect queued done mqtt_lost.
Never retries ON; e6 sends OFF if the command is still open at the end.
"""
import argparse
import asyncio
import json
import time

from common import api, config, docker, event, fresh, main, write_json, ws


def is_cmd(cmd, status):
    return lambda e: e.get('type') == 'pump' and e.get('cmd_id') == cmd and e.get('status') == status


async def collect(sock, log, started, until):
    """Record every plant-01 frame until the predicate frame arrives; returns that frame."""
    while True:
        value = json.loads(await sock.recv())
        if value.get('plant_id') == 'plant-01':
            log.append(dict(t_s=round((time.perf_counter_ns() - started) / 1e9, 3), event=value))
            if until(value):
                return value, time.perf_counter_ns()


async def preflight(client):
    plant = (await client.get('/api/v1/plants/plant-01')).json()
    assert plant['device_id'] == 'esp32-01' and plant['device_online'], 'Real ESP32 must be online'
    assert plant['latest']['pump_on'] is False


async def e4e5(client, sock, out, duration=5):
    log, started = [], time.perf_counter_ns()
    response = await client.post('/api/v1/plants/plant-01/pump', json={'action': 'on', 'duration_s': duration})
    assert response.status_code == 202, response.status_code
    cmd = response.json()['cmd_id']
    async with asyncio.timeout(15):
        _, accepted = await collect(sock, log, started, is_cmd(cmd, 'accepted'))
    async with asyncio.timeout(duration + 25):
        done, done_at = await collect(sock, log, started, is_cmd(cmd, 'done'))
    status = (await client.get('/api/v1/pump-commands/' + cmd)).json()
    denied = await client.post('/api/v1/plants/plant-01/pump', json={'action': 'on', 'duration_s': 1})
    pump_on_frames = [r for r in log if r['event'].get('type') == 'reading' and r['event']['latest']['pump_on']]
    result = dict(scenario='E4/E5', cmd_id=cmd, accept_latency_ms=(accepted - started) / 1e6,
                  done_after_accept_s=(done_at - accepted) / 1e9, done_stop_reason=done['stop_reason'],
                  ran_s=status['ran_s'], status=status['status'],
                  telemetry_pump_on_frames=len(pump_on_frames),
                  telemetry_note='telemetry interval 10 s vs 5 s run: a pump_on frame is not guaranteed',
                  e5_http=denied.status_code, e5_error=denied.json().get('error'),
                  duration_s=duration,
                  e4_pass=done['stop_reason'] == 'completed' and status['ran_s'] == duration,
                  e5_pass=denied.status_code == 409 and denied.json()['error']['code'] == 'PUMP_COOLDOWN')
    write_json(out / 'e4e5.json', result)
    write_json(out / 'e4e5-events.json', log)
    return result


async def e6(client, sock, out):
    log, started = [], time.perf_counter_ns()
    response = await client.post('/api/v1/plants/plant-01/pump', json={'action': 'on', 'duration_s': 20})
    assert response.status_code == 202, response.status_code
    cmd = response.json()['cmd_id']
    async with asyncio.timeout(15):
        _, accepted = await collect(sock, log, started, is_cmd(cmd, 'accepted'))
    await asyncio.sleep(max(0, 5 - (time.perf_counter_ns() - accepted) / 1e9))
    stop_issued = time.perf_counter_ns()
    await docker('stop', '-t', '1', 'mosquitto')
    stop_returned = time.perf_counter_ns()
    await asyncio.sleep(15)
    await docker('start', 'mosquitto')
    restarted = time.perf_counter_ns()
    try:
        async with asyncio.timeout(150):
            done, done_at = await collect(sock, log, started, is_cmd(cmd, 'done'))
    except TimeoutError:
        done, done_at = None, None
    status = (await client.get('/api/v1/pump-commands/' + cmd)).json()
    if status['status'] in ('sent', 'accepted'):
        await client.post('/api/v1/plants/plant-01/pump', json={'action': 'off'})
    result = dict(scenario='E6 mqtt_lost (broker container stopped)', cmd_id=cmd,
                  stop_issued_after_accept_s=(stop_issued - accepted) / 1e9,
                  broker_stop_took_s=(stop_returned - stop_issued) / 1e9,
                  done_received_after_restart_s=(done_at - restarted) / 1e9 if done_at else None,
                  done_stop_reason=done and done['stop_reason'], ran_s=status.get('ran_s'),
                  status=status['status'],
                  bound='ran_s=floor(run). ran_s==5 with stop at accept+5 s => output off within the same second '
                        'as the broker stop; no relay/LED/scope timing',
                  e6_pass=bool(done) and done['stop_reason'] in ('mqtt_lost', 'wifi_lost') and status.get('ran_s') in (5, 6))
    write_json(out / 'e6.json', result)
    write_json(out / 'e6-events.json', log)
    return result


async def run(args):
    out = fresh(args.output)
    cfg = config()
    async with api(cfg) as client, ws(cfg) as sock:
        await preflight(client)
        result = await (e4e5(client, sock, out, args.duration) if args.scenario == 'e4e5' else e6(client, sock, out))
    print(json.dumps(result), flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--output', required=True)
    p.add_argument('--scenario', choices=['e4e5', 'e6'], required=True)
    p.add_argument('--duration', type=int, default=5, choices=[5, 15], help='e4e5 only; 15 s guarantees a 10 s telemetry frame')
    p.add_argument('--real-esp32-approved', action='store_true', required=True)
    main(run(p.parse_args()))
