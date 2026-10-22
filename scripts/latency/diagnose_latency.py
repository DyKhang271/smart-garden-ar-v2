"""Measure baseline POST /diagnose from host, including upload/storage/HTTP."""
import argparse
import asyncio
import hashlib
import json
from pathlib import Path
import time

from common import ROOT, api, config, event, fresh, main, preflight, stats, write_csv, write_json, ws


async def run(args):
    out = fresh(args.output)
    cfg = config()
    paths = sorted(Path(args.images).glob('*.jpg'))
    assert len(paths) >= args.n, 'Need n unique JPEG files, not repeated requests counted as unique images'
    rows = []
    async with api(cfg) as client, ws(cfg) as sock:
        await preflight(client)
        for i, path in enumerate(paths[:args.n]):
            data = path.read_bytes()
            assert len(data) <= 5*1024*1024
            started = time.perf_counter_ns()
            response = await client.post('/api/v1/plants/plant-02/diagnose',
                                         files={'image': (path.name, data, 'image/jpeg')})
            elapsed = (time.perf_counter_ns()-started)/1e6
            assert response.status_code == 201
            result = response.json()
            assert result['model_version'] == 'mnv3l-v1-20261016', 'Baseline release must not change'
            assert result['uncertain'] == (result['confidence'] < .6)
            assert (result['advice'] is None) == result['uncertain']
            await event(sock, lambda e: e.get('type') == 'diagnosis' and e['diagnosis']['id'] == result['id'])
            row = dict(iteration=i+1, filename=path.name, sha256=hashlib.sha256(data).hexdigest(),
                       bytes=len(data), diagnosis_id=result['id'], created_at=result['created_at'],
                       model_version=result['model_version'], label=result['label'],
                       confidence=result['confidence'], uncertain=result['uncertain'],
                       client_ms=elapsed, inference_ms=result['inference_ms'],
                       outside_inference_ms=elapsed-result['inference_ms'])
            rows.append(row)
            with (out / 'samples.jsonl').open('a', encoding='utf-8') as stream:
                stream.write(json.dumps(row) + '\n')
            print('diagnose baseline sample', i+1, flush=True)
            # Respect six attempts/minute/plant, including any failed model calls.
            if i+1 < args.n:
                await asyncio.sleep(10.2)
    assert len({r['sha256'] for r in rows}) == args.n, 'Duplicate input content'
    write_csv(out / 'diagnose.csv', rows)
    summary = dict(unit='ms', source='PC loopback -> baseline API -> model; not phone/WiFi/camera',
                   images='50 unique baseline dataset JPEGs, integration latency only, no new accuracy claim',
                   client=stats([r['client_ms'] for r in rows]),
                   inference=stats([r['inference_ms'] for r in rows]),
                   outside_inference=stats([r['outside_inference_ms'] for r in rows]))
    write_json(out / 'summary.json', summary)
    print(json.dumps(summary), flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--output', required=True)
    p.add_argument('--images', required=True, help='Folder with at least n distinct baseline JPEGs')
    p.add_argument('--n', type=int, default=50)
    args = p.parse_args()
    if args.n < 50:
        p.error('n >= 50 required')
    main(run(args))
