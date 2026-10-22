"""E12: dedicated drying window on plant-02 (no pump/diagnose), record health states and soil_dry alert."""
import argparse
import asyncio
import json
import time

from common import api, config, device, fresh, main, no_other_simulator, preflight, write_json, ws


async def run(args):
    out = fresh(args.output)
    cfg = config()
    await no_other_simulator()
    timeline, alerts, states = [], [], []
    async with api(cfg) as client:
        await preflight(client)
        cap = (await client.get('/api/v1/plants/plant-02')).json().get('last_diagnosis')
        d = device(cfg, out / 'publish.jsonl', scenario='drying', interval=10)
        d.seq = int(time.time())
        publisher = asyncio.create_task(d.run())
        started = time.monotonic()
        try:
            async with ws(cfg) as sock:
                while time.monotonic() - started < args.seconds:
                    try:
                        value = json.loads(await asyncio.wait_for(sock.recv(), 30))
                    except TimeoutError:
                        continue
                    if value.get('plant_id') != 'plant-02':
                        continue
                    t = round(time.monotonic() - started, 1)
                    if value['type'] == 'reading':
                        h = value['health']
                        row = dict(t_s=t, soil=value['latest']['soil_moisture_pct'], state=h['state'],
                                   value=h['value'], capped=h.get('disease_capped'))
                        timeline.append(row)
                        if not states or states[-1]['state'] != row['state']:
                            states.append(row)
                            print('state', json.dumps(row), flush=True)
                    elif value['type'] == 'alert':
                        alerts.append(dict(t_s=t, kind=value['kind'], message=value['message']))
                        print('alert', json.dumps(alerts[-1]), flush=True)
        finally:
            publisher.cancel()
            await asyncio.gather(publisher, return_exceptions=True)
    result = dict(scenario='E12 drying, plant-02 simulator, no pump/diagnose in window', seconds=args.seconds,
                  last_diagnosis_at_start=cap, state_changes=states, alerts=alerts,
                  soil_first=timeline[0]['soil'] if timeline else None, soil_last=timeline[-1]['soil'] if timeline else None,
                  states_seen=sorted({r['state'] for r in timeline}),
                  soil_dry_alert=any(a['kind'] == 'soil_dry' for a in alerts))
    write_json(out / 'timeline.json', timeline)
    write_json(out / 'summary.json', result)
    print(json.dumps(result)[:1200], flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--output', required=True)
    p.add_argument('--seconds', type=float, default=1920)
    main(run(p.parse_args()))
