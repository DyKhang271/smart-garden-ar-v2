"""Phase 12 smoke test for LAN (phương án B) or VPS (phương án A). Reads secrets from infra/.env; prints none.

LAN:  python infra/deploy/smoke_test.py --api http://192.168.137.1:8002 --mqtt-host 192.168.137.1 --mqtt-port 1884
TLS:  python infra/deploy/smoke_test.py --api http://192.168.137.1:8002 --mqtt-host 192.168.137.1 --mqtt-port 8883 \
          --tls-ca infra/mosquitto/certs/ca.crt
VPS:  python infra/deploy/smoke_test.py --api https://api.example.com --mqtt-host api.example.com --mqtt-port 8883 --tls-system
"""
import argparse
import json
from pathlib import Path
import ssl
import sys
import threading
import time
from urllib.parse import urlencode

from dotenv import dotenv_values
import httpx
import paho.mqtt.client as mqtt
from websockets.sync.client import connect

ROOT = Path(__file__).resolve().parents[2]


def check(name, ok, detail=''):
    print(('PASS ' if ok else 'FAIL ') + name + (f' - {detail}' if detail else ''), flush=True)
    return ok


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('--api', required=True)
    p.add_argument('--mqtt-host', required=True)
    p.add_argument('--mqtt-port', type=int, required=True)
    p.add_argument('--tls-ca', help='private CA (make-certs.sh)')
    p.add_argument('--tls-system', action='store_true', help='public CA (Let\'s Encrypt)')
    args = p.parse_args()
    cfg = dotenv_values(ROOT / 'infra/.env')
    results = []

    with httpx.Client(base_url=args.api, timeout=10, trust_env=False) as client:
        health = client.get('/health')
        results.append(check('GET /health', health.status_code == 200 and health.json().get('status') == 'ok',
                             f'{health.status_code} {health.json()}'))
        plants = client.get('/api/v1/plants', headers={'X-API-Key': cfg['API_KEY']})
        online = [x['id'] for x in plants.json()] if plants.status_code == 200 else []
        results.append(check('GET /api/v1/plants (API key)', plants.status_code == 200 and len(online) == 2,
                             'online=' + ','.join(x['id'] for x in plants.json() if x['device_online'])
                             if plants.status_code == 200 else str(plants.status_code)))

    ws_url = args.api.replace('https', 'wss').replace('http', 'ws') + '/ws?' + urlencode({'api_key': cfg['API_KEY']})
    try:
        with connect(ws_url, open_timeout=10, proxy=None) as sock:
            frame = json.loads(sock.recv(timeout=35))
        results.append(check('WebSocket /ws receives a frame', 'type' in frame, frame.get('type')))
    except Exception as exc:  # message may contain the URL with the key: print the type only
        results.append(check('WebSocket /ws receives a frame', False, type(exc).__name__))

    topic, payload = f'sg/v1/smoke/{time.time_ns()}', b'smoke'
    got, ready = threading.Event(), threading.Event()
    client = mqtt.Client(mqtt.CallbackAPIVersion.VERSION2, client_id=f'smoke-{time.time_ns()}')
    client.username_pw_set(cfg['MQTT_BACKEND_USER'], cfg['MQTT_BACKEND_PASSWORD'])
    if args.tls_ca or args.tls_system:
        client.tls_set_context(ssl.create_default_context(cafile=args.tls_ca))
    client.on_connect = lambda c, u, f, rc, pr: (c.subscribe(topic, 1), ready.set()) if not rc.is_failure else None
    client.on_message = lambda c, u, m: got.set() if m.payload == payload else None
    try:
        client.connect(args.mqtt_host, args.mqtt_port, keepalive=10)
        client.loop_start()
        ready.wait(10)
        time.sleep(.5)
        client.publish(topic, payload, qos=1)
        results.append(check(f'MQTT {args.mqtt_port} backend pub/sub' + (' TLS' if args.tls_ca or args.tls_system else ''),
                             got.wait(10)))
    except Exception as exc:
        results.append(check(f'MQTT {args.mqtt_port} backend pub/sub', False, type(exc).__name__))
    finally:
        client.loop_stop(); client.disconnect()

    print('SMOKE: ' + ('PASS' if all(results) else 'FAIL'))
    sys.exit(0 if all(results) else 1)


if __name__ == '__main__':
    main()
