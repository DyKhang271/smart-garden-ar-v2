"""Collect a real-wall-clock simulator/API/DB/WS soak; no hardware commands."""
import argparse
import asyncio
import csv
from datetime import datetime, timezone
import json
import time

from common import api, config, device, docker, fresh, main, no_other_simulator, preflight, write_json, ws


async def run(args):
    out = fresh(args.output)
    cfg = config()
    await no_other_simulator()
    async with api(cfg) as client:
        await preflight(client)
    started_utc = datetime.now(timezone.utc).isoformat()
    started = time.monotonic()
    log = out / 'publish.jsonl'
    d = device(cfg, log, scenario='drying', interval=10)
    d.seq = int(time.time())
    task = asyncio.create_task(d.run())
    observed = set()
    connections = 0
    errors = 0
    esp32 = dict(readings=0, online_events=0, offline_events=0)

    async def collect():
        nonlocal connections, errors
        while True:
            try:
                async with ws(cfg) as sock:
                    connections += 1
                    while True:
                        value = json.loads(await sock.recv())
                        if value.get('plant_id') == 'plant-01' and args.esp32:
                            # Real ESP32 seq restarts at boot: count frames/transitions, not seq identity.
                            if value['type'] == 'reading':
                                esp32['readings'] += 1
                            elif value['type'] == 'device_status':
                                esp32['online_events' if value['online'] else 'offline_events'] += 1
                            with (out / 'esp32_events.jsonl').open('a', encoding='utf-8') as stream:
                                stream.write(json.dumps(dict(elapsed_s=round(time.monotonic()-started, 3), event=value),
                                                        ensure_ascii=False) + '\n')
                        if value.get('plant_id') == 'plant-02':
                            row = dict(elapsed_s=round(time.monotonic()-started, 3),
                                       receive_ns=time.perf_counter_ns(), event=value)
                            with (out / 'events.jsonl').open('a', encoding='utf-8') as stream:
                                stream.write(json.dumps(row, ensure_ascii=False) + '\n')
                            if value['type'] == 'reading':
                                observed.add(value['latest']['seq'])
            except asyncio.CancelledError:
                raise
            except Exception:
                errors += 1
                await asyncio.sleep(1)

    collector = asyncio.create_task(collect())
    complete = False
    try:
        with (out / 'containers.csv').open('x', newline='', encoding='utf-8') as stream:
            writer = csv.DictWriter(stream, fieldnames=['elapsed_s', 'name', 'cpu', 'memory', 'memory_pct', 'pids'])
            writer.writeheader()
            while time.monotonic() - started < args.seconds:
                elapsed = round(time.monotonic()-started, 3)
                raw = await docker('ps', '-q')
                # Stats IDs from this Compose project only; no config/env inspection.
                import subprocess
                result = await asyncio.to_thread(subprocess.run,
                    ['docker', 'stats', '--no-stream', '--format', '{{json .}}', *raw.split()],
                    capture_output=True, text=True)
                if result.returncode:
                    raise RuntimeError('stats unavailable')
                for line in result.stdout.splitlines():
                    v = json.loads(line)
                    writer.writerow(dict(elapsed_s=elapsed, name=v['Name'], cpu=v['CPUPerc'],
                                         memory=v['MemUsage'], memory_pct=v['MemPerc'], pids=v['PIDs']))
                stream.flush()
                write_json(out / 'progress.json', dict(status='RUNNING', elapsed_s=elapsed,
                    required_s=args.seconds, received_unique=len(observed), ws_connections=connections,
                    ws_errors=errors, started_utc=started_utc))
                print('soak elapsed_s', elapsed, 'unique readings', len(observed), flush=True)
                await asyncio.sleep(min(60, max(0, args.seconds - (time.monotonic()-started))))
        complete = True
    finally:
        task.cancel()
        collector.cancel()
        await asyncio.gather(task, collector, return_exceptions=True)
        end_utc = datetime.now(timezone.utc).isoformat()
        published = [json.loads(line) for line in log.read_text().splitlines()] if log.exists() else []
        seqs = {r['seq'] for r in published}
        sql = ("SELECT seq FROM readings WHERE device_id='esp32-02' AND time >= '"
               + started_utc + "'::timestamptz AND time <= '" + end_utc + "'::timestamptz ORDER BY time;")
        raw = await docker('exec', '-T', 'db', 'sh', '-c',
                           'exec psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -At', stdin=sql)
        db = [int(x) for x in raw.splitlines() if x.strip().isdigit()]
        matched = [seq for seq in db if seq in seqs]
        elapsed = time.monotonic()-started
        summary = dict(status='COMPLETE' if complete and elapsed >= 7200 else 'PARTIAL',
                       started_utc=started_utc, ended_utc=end_utc, elapsed_s=elapsed,
                       publisher='host simulator esp32-02/drying; wall clock interval10s',
                       published=len(published), expected_schedule_approx=int(elapsed // 10)+1,
                       db_rows=len(matched), db_unique=len(set(matched)),
                       db_missing_seqs=sorted(seqs-set(matched)),
                       ws_unique=len(seqs & observed), ws_missing_seqs=sorted(seqs-observed),
                       db_loss_fraction=(len(seqs-set(matched))/len(seqs)) if seqs else None,
                       ws_connections=connections, ws_errors=errors,
                       esp32=(dict(esp32, expected_readings_approx=int(elapsed // 10),
                                   loss_fraction_approx=max(0, 1 - esp32['readings'] / max(1, int(elapsed // 10))),
                                   reconnects=esp32['offline_events'])
                              if args.esp32 else 'NOT OBSERVED'),
                       changes='See action timeline; pump measurements may change simulated soil after E12 window')
        write_json(out / 'summary.json', summary)
        print(json.dumps(summary), flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--output', required=True)
    p.add_argument('--seconds', type=float, default=7200)
    p.add_argument('--esp32', action='store_true', help='Also observe real ESP32 plant-01 WS frames')
    args = p.parse_args()
    if args.seconds < 7200:
        p.error('A soak requires at least 7200 real seconds')
    main(run(args))
