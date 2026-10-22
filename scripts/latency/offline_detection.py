"""Measure hard-killed host simulator to WS offline, never an ESP32 safety test."""
import argparse
import asyncio
import json
import os
import signal
import subprocess
import sys
import time

from common import ROOT, api, config, event, fresh, main, no_other_simulator, preflight, stats, write_csv, write_json, ws


async def run(args):
    cfg = config()
    await no_other_simulator()
    out = fresh(args.output)
    env = os.environ.copy()
    for key in ('MQTT_DEVICE_CREDENTIALS', 'PUMP_MAX_S', 'PUMP_COOLDOWN_S'):
        if cfg.get(key):
            env[key] = cfg[key]
    env['MQTT_HOST'] = '127.0.0.1'
    env['MQTT_PORT'] = cfg.get('MQTT_PUBLISHED_PORT', '1883')
    rows = []
    async with api(cfg) as client:
        await preflight(client)
        for i in range(args.n):
            # New socket per iteration prevents previous offline frames being reused.
            async with ws(cfg) as sock:
                proc = subprocess.Popen([sys.executable, '-m', 'simulator.sim', '--devices', 'esp32-02',
                                         '--interval', '2'], cwd=ROOT, env=env,
                                        stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
                try:
                    await event(sock, lambda e: e.get('type') == 'reading' and e.get('plant_id') == 'plant-02')
                    started = time.perf_counter_ns()
                    proc.kill()
                    e, received = await event(sock, lambda e: e.get('type') == 'device_status'
                                              and e.get('plant_id') == 'plant-02' and not e['online'])
                    plant = (await client.get('/api/v1/plants/plant-02')).json()
                    blocked = await client.post('/api/v1/plants/plant-02/pump', json={'action': 'on', 'duration_s': 1})
                    assert not plant['device_online'] and plant['health']['state'] == 'unknown'
                    assert blocked.status_code == 503 and blocked.json()['error']['code'] == 'DEVICE_OFFLINE'
                    rows.append(dict(iteration=i + 1, kill_ns=started, offline_ws_ns=received,
                                     latency_s=(received-started)/1e9, online=plant['device_online'],
                                     pump_http_status=blocked.status_code))
                    print('offline sample', i + 1, flush=True)
                finally:
                    if proc.poll() is None:
                        proc.kill()
                    await asyncio.to_thread(proc.wait, timeout=10)
    write_csv(out / 'offline.csv', rows)
    summary = dict(unit='s', mode='hard process kill/socket close, not network blackhole or AP loss',
                   telemetry_interval_s=2, statistics=stats([r['latency_s'] for r in rows]))
    write_json(out / 'summary.json', summary)
    print(json.dumps(summary), flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--output', required=True)
    p.add_argument('--n', type=int, default=10)
    args = p.parse_args()
    if args.n < 10:
        p.error('n >= 10 required')
    main(run(args))
