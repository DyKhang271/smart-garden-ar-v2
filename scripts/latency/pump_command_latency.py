"""Measure API ON -> WS accepted on the owned simulator (plant-02) or, user-approved, the real ESP32 (plant-01)."""
import argparse
import asyncio
from datetime import datetime, timezone
import json
import time

from common import api, config, event, fresh, main, preflight, stats, write_csv, write_json, ws


async def run(args):
    out = fresh(args.output)
    cfg = config()
    rows = []
    async with api(cfg) as client:
        await preflight(client)
        pid = args.plant
        plant = (await client.get('/api/v1/plants/' + pid)).json()
        assert plant['device_online'] and plant['latest'], 'Target device must be online'
        # The explicit flags acknowledge ownership/approval; never a cooldown override.
        assert plant['device_id'] == {'plant-02': 'esp32-02', 'plant-01': 'esp32-01'}[pid]
        cooldown = int(cfg.get('PUMP_COOLDOWN_S', '60'))
        for i in range(args.n):
            async with ws(cfg) as sock:
                stamp = datetime.now(timezone.utc).isoformat()
                started = time.perf_counter_ns()
                response = await client.post(f'/api/v1/plants/{pid}/pump', json={'action': 'on', 'duration_s': args.duration})
                response.raise_for_status()
                cmd = response.json()['cmd_id']
                accepted, received = await event(sock, lambda e: e.get('cmd_id') == cmd and e.get('status') == 'accepted', 10)
                done, _ = await event(sock, lambda e: e.get('cmd_id') == cmd and e.get('status') == 'done', args.duration+15)
                status = (await client.get('/api/v1/pump-commands/' + cmd)).json()
                assert done['stop_reason'] == 'completed' and status['ran_s'] == args.duration
                denied = await client.post(f'/api/v1/plants/{pid}/pump', json={'action': 'on', 'duration_s': 1})
                assert denied.status_code == 409 and denied.json()['error']['code'] == 'PUMP_COOLDOWN'
                retry = denied.json()['error']['retry_after_s']
                row = dict(iteration=i+1, utc=stamp, cmd_id=cmd, duration_s=args.duration,
                           post_start_ns=started, accepted_ws_ns=received,
                           latency_ms=(received-started)/1e6, ran_s=status['ran_s'],
                           stop_reason=status['stop_reason'], cooldown_retry_s=retry)
                rows.append(row)
                with (out / 'samples.jsonl').open('a', encoding='utf-8') as stream:
                    stream.write(json.dumps(row) + '\n')
                print('pump sample', pid, i+1, flush=True)
                if i+1 < args.n:
                    await asyncio.sleep(max(cooldown, retry)+.25)
    write_csv(out / 'pump.csv', rows)
    summary = dict(unit='ms', source=('host simulator esp32-02' if pid == 'plant-02'
                                      else 'real ESP32 esp32-01 over hotspot; GPIO26 unloaded, no relay/pump wired'),
                   cooldown_s=cooldown, duration_s=args.duration, overrides='none',
                   statistics=stats([r['latency_ms'] for r in rows]))
    write_json(out / 'summary.json', summary)
    print(json.dumps(summary), flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--output', required=True)
    p.add_argument('--n', type=int, default=30)
    p.add_argument('--duration', type=int, default=1, choices=[1, 5])
    p.add_argument('--plant', choices=['plant-02', 'plant-01'], default='plant-02')
    p.add_argument('--owned-simulator', action='store_true')
    p.add_argument('--real-esp32-approved', action='store_true')
    args = p.parse_args()
    if args.plant == 'plant-02' and not args.owned_simulator:
        p.error('--owned-simulator required for plant-02')
    if args.plant == 'plant-01' and not args.real_esp32_approved:
        p.error('--real-esp32-approved required for the real ESP32 (plant-01)')
    if args.n < 30:
        p.error('n >= 30 required')
    main(run(args))
