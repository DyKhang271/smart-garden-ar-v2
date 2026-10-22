"""Phase10 host-only probes. Never print authenticated URLs or credentials."""
import asyncio
import csv
import json
import math
from pathlib import Path
import statistics
import subprocess
import sys
import time
from urllib.parse import urlencode

import httpx
import websockets
from dotenv import dotenv_values

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))
COMPOSE = ['docker', 'compose', '--env-file', str(ROOT / 'infra/.env'),
           '-f', str(ROOT / 'infra/docker-compose.yml')]


def config():
    cfg = dotenv_values(ROOT / 'infra/.env')
    assert cfg.get('AUTO_WATER_ENABLED', 'false').lower() == 'false', 'auto-water must be disabled'
    return cfg


def api(cfg):
    return httpx.AsyncClient(base_url='http://127.0.0.1:' + cfg.get('API_PUBLISHED_PORT', '8000'),
                             headers={'X-API-Key': cfg['API_KEY']}, timeout=65, trust_env=False)


def ws(cfg):
    return websockets.connect('ws://127.0.0.1:' + cfg.get('API_PUBLISHED_PORT', '8000')
                              + '/ws?' + urlencode({'api_key': cfg['API_KEY']}), proxy=None)


async def preflight(client):
    response = await client.get('/health')
    response.raise_for_status()
    plant = (await client.get('/api/v1/plants/plant-02')).json()
    assert plant['device_id'] == 'esp32-02' and plant['marker_id'] == 'pot-02'
    return response.json()


async def event(sock, predicate, timeout=55):
    async with asyncio.timeout(timeout):
        while True:
            value = json.loads(await sock.recv())
            if predicate(value):
                return value, time.perf_counter_ns()


def device(cfg, log=None, scenario='normal', interval=10):
    from simulator.device import Device
    credentials = dict(pair.split(':', 1) for pair in cfg['MQTT_DEVICE_CREDENTIALS'].split(','))
    return Device('esp32-02', credentials['esp32-02'], scenario, interval, '127.0.0.1',
                  int(cfg.get('MQTT_PUBLISHED_PORT', '1883')), int(cfg.get('PUMP_MAX_S', '30')),
                  int(cfg.get('PUMP_COOLDOWN_S', '60')), log)


def fresh(path):
    path = Path(path)
    path.mkdir(parents=True, exist_ok=False)
    return path


def write_json(path, value):
    Path(path).write_text(json.dumps(value, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')


def write_csv(path, rows):
    if not rows:
        raise ValueError('No observations; do not emit a successful empty measurement')
    with Path(path).open('x', newline='', encoding='utf-8') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)


def stats(values):
    values = sorted(values)
    if not values or not all(math.isfinite(v) and v >= 0 for v in values):
        raise ValueError('Missing or invalid latency samples')
    return dict(n=len(values), median=statistics.median(values),
                p95=values[math.ceil(.95 * len(values)) - 1], min=values[0], max=values[-1])


async def docker(*args, stdin=None):
    result = await asyncio.to_thread(subprocess.run, COMPOSE + list(args), input=stdin,
                                     capture_output=True, text=True)
    if result.returncode:
        raise RuntimeError('Compose command failed; output suppressed to protect secrets')
    return result.stdout


async def no_other_simulator():
    output = await docker('--profile', 'sim', 'ps', '--status', 'running', '--services')
    assert 'simulator' not in output.splitlines(), 'Stop the existing simulator before owning esp32-02'


def main(coroutine):
    if sys.platform == 'win32':
        asyncio.set_event_loop_policy(asyncio.WindowsSelectorEventLoopPolicy())
    try:
        asyncio.run(coroutine)
    except Exception as exc:
        # websocket/http exception messages may contain API keys in their URL.
        print('FAILED:', type(exc).__name__, '(details suppressed; inspect local code/partial evidence)')
        raise SystemExit(1) from None
