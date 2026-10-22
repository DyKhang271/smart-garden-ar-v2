"""E7 (restart api container) and E11 (stop model-server) on the local stack; no pump commands."""
import argparse
import asyncio
import json
from pathlib import Path
import time

from common import (api, config, device, docker, event, fresh, main, no_other_simulator, preflight,
                    write_json, ws)


async def wait_health(client, timeout=120):
    started = time.perf_counter_ns()
    async with asyncio.timeout(timeout):
        while True:
            try:
                if (await client.get('/health')).status_code == 200:
                    return (time.perf_counter_ns() - started) / 1e9
            except Exception:
                pass
            await asyncio.sleep(.25)


async def db_seqs(device_id, since_utc):
    sql = (f"SELECT seq FROM readings WHERE device_id='{device_id}' "
           f"AND time >= '{since_utc}'::timestamptz ORDER BY time;")
    raw = await docker('exec', '-T', 'db', 'sh', '-c',
                       'exec psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -At', stdin=sql)
    return [int(x) for x in raw.splitlines() if x.strip().isdigit()]


async def e7(cfg, out):
    await no_other_simulator()
    log = out / 'publish.jsonl'
    frames, reconnects = [], []
    async with api(cfg) as client:
        await preflight(client)
        since = (await client.get('/health')).headers.get('date')
        d = device(cfg, log, interval=2)
        d.seq = int(time.time())
        publisher = asyncio.create_task(d.run())
        started = time.perf_counter_ns()

        async def watch():
            while True:
                try:
                    async with ws(cfg) as sock:
                        reconnects.append(round((time.perf_counter_ns() - started) / 1e9, 3))
                        while True:
                            value = json.loads(await sock.recv())
                            if value.get('type') == 'reading':
                                frames.append(dict(t_s=round((time.perf_counter_ns() - started) / 1e9, 3),
                                                   plant_id=value['plant_id'], seq=value['latest']['seq']))
                except asyncio.CancelledError:
                    raise
                except Exception:
                    await asyncio.sleep(.5)

        watcher = asyncio.create_task(watch())
        try:
            await asyncio.sleep(30)
            restart_at = round((time.perf_counter_ns() - started) / 1e9, 3)
            await docker('restart', 'api')
            api_ready_s = await wait_health(client)
            await asyncio.sleep(40)
        finally:
            publisher.cancel(); watcher.cancel()
            await asyncio.gather(publisher, watcher, return_exceptions=True)
    from email.utils import parsedate_to_datetime
    since_iso = parsedate_to_datetime(since).isoformat()
    published = [json.loads(line) for line in log.read_text().splitlines()]
    seqs = {p['seq'] for p in published}
    stored = set(await db_seqs('esp32-02', since_iso)) & seqs
    ws_seqs = {f['seq'] for f in frames if f['plant_id'] == 'plant-02'}
    result = dict(scenario='E7 docker compose restart api', publisher='host simulator esp32-02 interval 2 s',
                  restart_at_s=restart_at, api_health_after_restart_s=api_ready_s,
                  ws_connections=len(reconnects), ws_connected_at_s=reconnects,
                  published=len(seqs), db_stored=len(stored), db_missing_seqs=sorted(seqs - stored),
                  ws_missing_seqs=sorted(seqs - ws_seqs),
                  esp32_frames_after_restart=len([f for f in frames if f['plant_id'] == 'plant-01' and f['t_s'] > restart_at]),
                  note='QoS0 telemetry has no broker persistence for the backend while it is down; loss is reported, not hidden')
    write_json(out / 'e7.json', result)
    write_json(out / 'e7-ws-frames.json', frames)
    return result


async def e11(cfg, out, image):
    data = Path(image).read_bytes()
    files = {'image': (Path(image).name, data, 'image/jpeg')}
    async with api(cfg) as client:
        await preflight(client)
        await docker('stop', 'model-server')
        try:
            await asyncio.sleep(2)
            health = await client.get('/health')
            started = time.perf_counter_ns()
            down = await client.post('/api/v1/plants/plant-02/diagnose', files=files)
            down_ms = (time.perf_counter_ns() - started) / 1e6
            plants = await client.get('/api/v1/plants')
            readings_ok = (await client.get('/api/v1/plants/plant-01')).status_code
        finally:
            # /health covers DB+MQTT only; wait for the model container's own healthcheck.
            await docker('up', '-d', '--wait', 'model-server')
        await asyncio.sleep(10.5)  # stay under 6 diagnose attempts/minute/plant
        async with ws(cfg) as sock:
            up = await client.post('/api/v1/plants/plant-02/diagnose', files=files)
            if up.status_code == 201:
                await event(sock, lambda e: e.get('type') == 'diagnosis' and e['diagnosis']['id'] == up.json()['id'])
    result = dict(scenario='E11 model-server stopped', health_while_down=health.status_code,
                  health_body=health.json(), diagnose_http=down.status_code, diagnose_error=down.json().get('error'),
                  diagnose_error_ms=down_ms, plants_http=plants.status_code, plant01_http=readings_ok,
                  diagnose_after_restart_http=up.status_code,
                  e11_pass=down.status_code == 502 and down.json()['error']['code'] == 'MODEL_UNAVAILABLE'
                           and plants.status_code == 200 and readings_ok == 200 and up.status_code == 201)
    write_json(out / 'e11.json', result)
    return result


async def run(args):
    out = fresh(args.output)
    cfg = config()
    result = await (e7(cfg, out) if args.scenario == 'e7' else e11(cfg, out, args.image))
    print(json.dumps(result), flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--output', required=True)
    p.add_argument('--scenario', choices=['e7', 'e11'], required=True)
    p.add_argument('--image', help='e11: one baseline JPEG')
    args = p.parse_args()
    if args.scenario == 'e11' and not args.image:
        p.error('--image required for e11')
    main(run(args))
