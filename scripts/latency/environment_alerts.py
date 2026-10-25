"""ADR-005 live check on plant-02 (simulator identity esp32-02 only, never the real ESP32).

Publishes crafted telemetry and asserts: chill/heat raise and resolve with hysteresis, auto-stop sends OFF
(source=auto) when soil is moist while pump_on, soil_dry raises after 3 samples and does NOT auto-water while
AUTO_WATER_ENABLED=false, then resolves. Writes events/results JSON; prints no credentials.
"""
import argparse
import asyncio
import json
import time

import paho.mqtt.client as mqtt

from common import api, config, docker, fresh, main, no_other_simulator, write_json, ws

BASE = 'sg/v1/devices/esp32-02'


def publisher(cfg):
    creds = dict(p.split(':', 1) for p in cfg['MQTT_DEVICE_CREDENTIALS'].split(','))
    client = mqtt.Client(mqtt.CallbackAPIVersion.VERSION2, client_id='env-check-esp32-02')
    client.username_pw_set('esp32-02', creds['esp32-02'])
    client.will_set(BASE + '/status', '{"online": false}', retain=True)
    client.connect('127.0.0.1', int(cfg.get('MQTT_PUBLISHED_PORT', '1883')), keepalive=15)
    client.loop_start()
    client.publish(BASE + '/status', json.dumps(dict(online=True, ip='127.0.0.1', rssi=-40, fw='env-check')),
                   qos=1, retain=True).wait_for_publish(5)
    return client


async def run(args):
    out = fresh(args.output)
    cfg = config()
    assert cfg.get('AUTO_WATER_ENABLED', 'false').lower() == 'false'
    await no_other_simulator()
    seq, log, results = int(time.time()), [], {}
    client = publisher(cfg)
    try:
        async with api(cfg) as http, ws(cfg) as sock:
            frames = []  # one reader only: websockets forbids concurrent recv()

            async def reader():
                while True:
                    value = json.loads(await sock.recv())
                    if value.get('plant_id') == 'plant-02':
                        frames.append(value)
            reading_task = asyncio.create_task(reader())

            async def wait_for(predicate, timeout=15, start=0):
                async with asyncio.timeout(timeout):
                    while True:
                        for value in frames[start:]:
                            if predicate(value):
                                return value
                        await asyncio.sleep(.05)

            async def send(temp, soil, pump_on=False, humidity=60):
                nonlocal seq
                seq += 1
                body = dict(ts=None, seq=seq, soil_moisture_pct=soil, soil_raw=None, temp_c=temp, humidity_pct=humidity,
                            light_lux=None, pump_on=pump_on, fw='env-check')
                mark = len(frames)
                client.publish(BASE + '/telemetry', json.dumps(body), qos=0)
                return await wait_for(lambda e: e.get('type') == 'reading' and e['latest']['seq'] == seq, start=mark)

            async def expect_alert(kind, *step):
                mark = len(frames)
                for values in step:
                    await send(*values)
                frame = await wait_for(lambda e: e.get('type') == 'alert' and e['kind'] == kind, start=mark)
                log.append(frame)
                return frame

            async def open_kinds():
                return {a['kind'] for a in (await http.get('/api/v1/plants/plant-02/alerts?open=true')).json()}

            await send(25, 50)
            results['chill'] = (await expect_alert('chill', (4.0, 50)))['message']
            results['heat'] = (await expect_alert('heat', (36.0, 50)))['message']
            assert 'chill' not in await open_kinds(), 'chill must resolve at 36°C (>7)'
            mark = len(frames)
            await send(25.0, 90.0, True)
            pump = await wait_for(lambda e: e.get('type') == 'pump' and e['status'] == 'sent', start=mark)
            log.append(pump)
            command = (await http.get('/api/v1/pump-commands/' + pump['cmd_id'])).json()
            results['auto_stop'] = dict(action=command['action'], source=command['source'], status=command['status'])
            assert command['action'] == 'off' and command['source'] == 'auto'
            assert 'heat' not in await open_kinds(), 'heat must resolve at 25°C (<33)'
            results['soil_dry'] = (await expect_alert('soil_dry', (25.0, 20.0), (25.0, 20.0), (25.0, 20.0)))['message']
            await asyncio.sleep(3)
            raw = await docker('exec', '-T', 'db', 'sh', '-c', 'exec psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -At', stdin=(
                "SELECT count(*) FROM pump_commands WHERE plant_id='plant-02' AND action='on' AND source='auto' "
                "AND requested_at > now() - interval '2 minutes';"))
            results['auto_on_commands_while_disabled'] = int(raw.strip())
            assert results['auto_on_commands_while_disabled'] == 0, 'AUTO_WATER_ENABLED=false must never send ON'
            await send(25.0, 45.0)
            assert 'soil_dry' not in await open_kinds(), 'soil_dry must resolve above 40%'
            results['open_after'] = sorted(await open_kinds())
            reading_task.cancel()
    finally:
        client.publish(BASE + '/status', '{"online": false}', qos=1, retain=True).wait_for_publish(5)
        client.loop_stop()
        client.disconnect()
    write_json(out / 'events.json', log)
    write_json(out / 'results.json', results)
    print(json.dumps(results), flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--output', required=True)
    main(run(p.parse_args()))
