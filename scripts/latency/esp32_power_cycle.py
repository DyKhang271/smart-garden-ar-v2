"""E1/E3 on the real ESP32: hold EN low over USB (radio off, no TCP FIN) -> WS offline; release -> online."""
import argparse
import asyncio
import time

from common import api, config, event, fresh, main, stats, write_csv, write_json, ws


def hold_reset(port):
    import serial
    s = serial.Serial()
    s.port, s.baudrate = port, 115200
    s.dtr, s.rts = False, True  # CH340 auto-reset: RTS asserted pulls EN low; DTR low keeps IO0 high
    s.open()
    s.rts = True
    return s


async def run(args):
    out = fresh(args.output)
    cfg = config()
    rows = []
    async with api(cfg) as client:
        plant = (await client.get('/api/v1/plants/plant-01')).json()
        assert plant['device_id'] == 'esp32-01' and plant['device_online'], 'ESP32 must be online first'
        for i in range(args.n):
            async with ws(cfg) as sock:
                port = hold_reset(args.port)
                held = time.perf_counter_ns()
                try:
                    _, offline_at = await event(sock, lambda e: e.get('type') == 'device_status'
                                                and e.get('plant_id') == 'plant-01' and not e['online'], 90)
                    plant = (await client.get('/api/v1/plants/plant-01')).json()
                    # Offline gate only: the API must refuse before anything reaches MQTT.
                    blocked = await client.post('/api/v1/plants/plant-01/pump', json={'action': 'on', 'duration_s': 1})
                    assert not plant['device_online'] and plant['health']['state'] == 'unknown'
                    assert blocked.status_code == 503 and blocked.json()['error']['code'] == 'DEVICE_OFFLINE'
                finally:
                    port.rts = False
                    released = time.perf_counter_ns()
                    port.close()
                _, online_at = await event(sock, lambda e: e.get('type') == 'device_status'
                                           and e.get('plant_id') == 'plant-01' and e['online'], 60)
                _, reading_at = await event(sock, lambda e: e.get('type') == 'reading'
                                            and e.get('plant_id') == 'plant-01', 60)
            rows.append(dict(iteration=i + 1, hold_ns=held, offline_ws_ns=offline_at,
                             e3_offline_s=(offline_at - held) / 1e9, release_ns=released,
                             online_ws_ns=online_at, reading_ws_ns=reading_at,
                             e1_online_s=(online_at - released) / 1e9,
                             e1_first_reading_s=(reading_at - released) / 1e9,
                             pump_http_status=blocked.status_code))
            print('esp32 power-cycle sample', i + 1, rows[-1]['e3_offline_s'], rows[-1]['e1_first_reading_s'], flush=True)
    write_csv(out / 'esp32_power_cycle.csv', rows)
    summary = dict(unit='s', device='real ESP32 esp32-01; EN held low via CH340 RTS, equivalent to power loss for the network',
                   e3_offline=stats([r['e3_offline_s'] for r in rows]),
                   e1_online=stats([r['e1_online_s'] for r in rows]),
                   e1_first_reading=stats([r['e1_first_reading_s'] for r in rows]),
                   limits={'e3_s': 45, 'e1_s': 15})
    write_json(out / 'summary.json', summary)
    print(summary, flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--output', required=True)
    p.add_argument('--port', default='COM9')
    p.add_argument('--n', type=int, default=10)
    args = p.parse_args()
    if args.n < 10:
        p.error('n >= 10 required')
    main(run(args))
