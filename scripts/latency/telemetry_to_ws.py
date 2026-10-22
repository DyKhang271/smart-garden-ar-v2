"""Join same-host simulator publish JSONL to WS readings by device/seq."""
import argparse
import asyncio
import json
import time
from pathlib import Path

from common import api, config, device, event, fresh, main, no_other_simulator, preflight, stats, write_csv, write_json, ws


def join(published, received):
    lookup = {(p['device_id'], p['seq']): p for p in published}
    if len(lookup) != len(published):
        raise ValueError('Duplicate publish identity/seq')
    rows = []
    for seq, received_ns in received.items():
        p = lookup[('esp32-02', seq)]
        rows.append(dict(device_id='esp32-02', seq=seq, publish_start_ns=p['publish_start_ns'],
                         publish_end_ns=p['publish_end_ns'], ws_receive_ns=received_ns,
                         latency_ms=(received_ns - p['publish_start_ns']) / 1e6))
    stats([r['latency_ms'] for r in rows])
    return rows


async def run(args):
    out = fresh(args.output)
    cfg = config()
    await no_other_simulator()
    log = Path(args.publish_log) if args.publish_log else out / 'publish.jsonl'
    received = {}
    async with api(cfg) as client, ws(cfg) as sock:
        await preflight(client)
        d = device(cfg, log, interval=args.interval)
        d.seq = int(time.time())
        start_seq = d.seq
        task = None if args.publish_log else asyncio.create_task(d.run())
        if args.publish_log:
            assert log.exists(), 'External publisher log must exist'
            start_seq = 0
        try:
            async with asyncio.timeout(max(60, args.n * args.interval * 2)):
                while len(received) < args.n:
                    e, at = await event(sock, lambda e: e.get('type') == 'reading' and e.get('plant_id') == 'plant-02')
                    seq = e['latest']['seq']
                    if seq >= start_seq:
                        received.setdefault(seq, at)
        finally:
            if task:
                task.cancel()
                await asyncio.gather(task, return_exceptions=True)
    rows = join([json.loads(line) for line in log.read_text().splitlines()], received)
    write_csv(out / 'telemetry.csv', rows)
    summary = dict(unit='ms', clock='same host perf_counter_ns; start before MQTT publish',
                   interval_s=args.interval, publisher='simulator esp32-02',
                   statistics=stats([r['latency_ms'] for r in rows]))
    write_json(out / 'summary.json', summary)
    print(json.dumps(summary), flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--output', required=True)
    p.add_argument('--n', type=int, default=100)
    p.add_argument('--interval', type=float, default=10)
    p.add_argument('--publish-log', help='Observe an already owned same-host publisher instead of starting another')
    args = p.parse_args()
    if args.n < 100 or args.interval <= 0:
        p.error('n >= 100 and interval > 0 required')
    main(run(args))
