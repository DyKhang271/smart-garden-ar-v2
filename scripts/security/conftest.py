"""Phase 11 attack tests against the running local stack (infra/.env). Never targets plant-01/ESP32 pump."""
import asyncio
from pathlib import Path
import sys
import threading
import time

import httpx
import paho.mqtt.client as mqtt
import pytest
from dotenv import dotenv_values

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))


@pytest.fixture(scope='session')
def cfg():
    values = dotenv_values(ROOT / 'infra/.env')
    assert values.get('AUTO_WATER_ENABLED', 'false').lower() == 'false'
    values['creds'] = dict(p.split(':', 1) for p in values['MQTT_DEVICE_CREDENTIALS'].split(','))
    return values


@pytest.fixture(scope='session')
def base_url(cfg):
    return 'http://127.0.0.1:' + cfg.get('API_PUBLISHED_PORT', '8000')


@pytest.fixture
def api(cfg, base_url):
    with httpx.Client(base_url=base_url, headers={'X-API-Key': cfg['API_KEY']}, timeout=20, trust_env=False) as c:
        yield c


def mqtt_connect(cfg, user=None, password=None, port=None, tls_ca=None, insecure_tls=False):
    """Return (client, reason_code) after CONNACK or timeout; caller disconnects."""
    client = mqtt.Client(mqtt.CallbackAPIVersion.VERSION2, client_id=f'sec-{time.time_ns()}')
    if user is not None:
        client.username_pw_set(user, password)
    if tls_ca or insecure_tls:
        import ssl
        ctx = ssl.create_default_context(cafile=tls_ca) if tls_ca else ssl.create_default_context()
        client.tls_set_context(ctx)
    result, done = {}, threading.Event()
    client.on_connect = lambda c, u, f, rc, p: (result.setdefault('rc', rc), done.set())
    try:
        client.connect('127.0.0.1', int(port or cfg.get('MQTT_PUBLISHED_PORT', '1883')), keepalive=10)
    except Exception as exc:
        return client, exc
    client.loop_start()
    done.wait(5)
    return client, result.get('rc', 'timeout')


@pytest.fixture
def backend_watch(cfg):
    """Backend-account subscriber: records every message on a topic so ACL leaks become visible."""
    seen = []
    client, rc = mqtt_connect(cfg, cfg['MQTT_BACKEND_USER'], cfg['MQTT_BACKEND_PASSWORD'])
    assert not rc.is_failure, 'backend account must connect'
    client.on_message = lambda c, u, m: seen.append((m.topic, m.payload))

    def watch(topic):
        client.subscribe(topic, qos=1)
        time.sleep(.5)
        return seen
    yield watch
    client.loop_stop(); client.disconnect()


@pytest.fixture
def owned_simulator(cfg):
    """Run the esp32-02 simulator in-process for pump tests; skip if another simulator owns esp32-02."""
    from simulator.device import Device
    import subprocess
    running = subprocess.run(['docker', 'compose', '--env-file', str(ROOT / 'infra/.env'), '-f',
                              str(ROOT / 'infra/docker-compose.yml'), '--profile', 'sim', 'ps', '--status',
                              'running', '--services'], capture_output=True, text=True).stdout.split()
    if 'simulator' in running:
        pytest.skip('compose simulator owns esp32-02')
    loop = asyncio.new_event_loop()
    device = Device('esp32-02', cfg['creds']['esp32-02'], 'normal', 2, '127.0.0.1',
                    int(cfg.get('MQTT_PUBLISHED_PORT', '1883')), int(cfg.get('PUMP_MAX_S', '30')),
                    int(cfg.get('PUMP_COOLDOWN_S', '60')))
    if sys.platform == 'win32':
        loop = asyncio.SelectorEventLoop()
    task = loop.create_task(device.run())
    thread = threading.Thread(target=loop.run_forever, daemon=True)
    thread.start()
    time.sleep(6)
    yield device
    loop.call_soon_threadsafe(task.cancel)
    time.sleep(1)
    loop.call_soon_threadsafe(loop.stop)
