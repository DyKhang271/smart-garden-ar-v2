"""Summarize a soak run that was stopped from outside (no in-process summary), from its raw files + DB.

Same accounting as soak.py; status records who stopped it. Never rewrites the raw files.
"""
import argparse
import asyncio
import csv
from collections import defaultdict
from datetime import datetime, timezone
import json
from pathlib import Path
import re

from common import docker, main, write_json


def peak_mib(rows):
    peaks = defaultdict(float)
    for row in rows:
        value = row['memory'].split('/')[0].strip()
        number = float(re.match(r'[\d.]+', value).group())
        unit = value[len(re.match(r'[\d.]+', value).group()):]
        peaks[row['name']] = max(peaks[row['name']], number * {'KiB': 1 / 1024, 'MiB': 1, 'GiB': 1024}.get(unit, 1))
    return {k: round(v, 1) for k, v in peaks.items()}


async def run(args):
    out = Path(args.output)
    progress = json.loads((out / 'progress.json').read_text(encoding='utf-8'))
    started_utc = progress['started_utc']
    published = [json.loads(line) for line in (out / 'publish.jsonl').read_text().splitlines()]
    seqs = {r['seq'] for r in published}
    observed = {json.loads(line)['event']['latest']['seq'] for line in (out / 'events.jsonl').read_text(encoding='utf-8').splitlines()
                if json.loads(line)['event']['type'] == 'reading'}
    esp = [json.loads(line)['event'] for line in (out / 'esp32_events.jsonl').read_text(encoding='utf-8').splitlines()]
    last_publish = datetime.fromtimestamp(max(r['utc_ms'] for r in published) / 1000, timezone.utc)
    sql = ("SELECT seq FROM readings WHERE device_id='esp32-02' AND time >= '"
           + started_utc + "'::timestamptz ORDER BY time;")
    raw = await docker('exec', '-T', 'db', 'sh', '-c', 'exec psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -At', stdin=sql)
    stored = {int(x) for x in raw.splitlines() if x.strip().isdigit()} & seqs
    containers = list(csv.DictReader((out / 'containers.csv').open(encoding='utf-8')))
    elapsed = float(containers[-1]['elapsed_s']) if containers else progress['elapsed_s']
    esp_readings = sum(e['type'] == 'reading' for e in esp)
    summary = dict(status=args.status, reason=args.reason, started_utc=started_utc,
                   last_progress_elapsed_s=progress['elapsed_s'], last_stats_elapsed_s=elapsed,
                   last_publish_utc=last_publish.isoformat(), required_s=7200, publisher='host simulator esp32-02/drying; interval 10 s',
                   published=len(seqs), db_unique=len(stored), db_missing_seqs=sorted(seqs - stored),
                   db_loss_fraction=len(seqs - stored) / len(seqs), ws_unique=len(seqs & observed),
                   ws_missing_seqs=sorted(seqs - observed), ws_connections=progress['ws_connections'],
                   ws_errors=progress['ws_errors'], container_peak_mib=peak_mib(containers),
                   esp32=dict(readings=esp_readings,
                              online_events=sum(e['type'] == 'device_status' and e['online'] for e in esp),
                              offline_events=sum(e['type'] == 'device_status' and not e['online'] for e in esp),
                              null_temperature_readings=sum(e['type'] == 'reading' and e['latest']['temp_c'] is None for e in esp)),
                   notes=args.note)
    write_json(out / 'summary.json', summary)
    print(json.dumps(summary)[:1500], flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--output', required=True)
    p.add_argument('--status', default='PARTIAL_STOPPED_BY_USER')
    p.add_argument('--reason', required=True)
    p.add_argument('--note', action='append', default=[])
    main(run(p.parse_args()))
