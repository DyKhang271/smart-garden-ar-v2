"""Phase 11 automated attack checks (make security-test). Deploy-only checks skip unless SG_DEPLOY_HOST is set."""
import io
import json
import os
from pathlib import Path
import socket
import ssl
import time

import httpx
import pytest
import websockets.sync.client as wsc
from PIL import Image

from conftest import ROOT, mqtt_connect

CERTS = ROOT / 'infra/mosquitto/certs'
PROBE = json.dumps({'probe': 'acl', 'at': time.time_ns()}).encode()  # never a valid pump command


def denied(rc):
    return isinstance(rc, Exception) or rc == 'timeout' or rc.is_failure


def test_mqtt_anonymous_denied(cfg):
    client, rc = mqtt_connect(cfg)
    client.loop_stop(); client.disconnect()
    assert denied(rc)


def test_mqtt_wrong_password_denied(cfg):
    client, rc = mqtt_connect(cfg, 'esp32-01', 'definitely-wrong-password')
    client.loop_stop(); client.disconnect()
    assert denied(rc)


def test_mqtt_cross_device_publish_blocked(cfg, backend_watch):
    seen = backend_watch('sg/v1/devices/esp32-01/telemetry')
    client, rc = mqtt_connect(cfg, 'esp32-02', cfg['creds']['esp32-02'])
    assert not denied(rc)
    client.publish('sg/v1/devices/esp32-01/telemetry', PROBE, qos=1).wait_for_publish(3)
    time.sleep(2)
    client.loop_stop(); client.disconnect()
    assert not any(payload == PROBE for _, payload in seen), 'ACL leak: esp32-02 wrote esp32-01 telemetry'


@pytest.mark.parametrize('target', ['esp32-01', 'esp32-02'])
def test_mqtt_device_cannot_send_pump_cmd(cfg, backend_watch, target):
    seen = backend_watch(f'sg/v1/devices/{target}/cmd/pump')
    client, rc = mqtt_connect(cfg, 'esp32-02', cfg['creds']['esp32-02'])
    assert not denied(rc)
    client.publish(f'sg/v1/devices/{target}/cmd/pump', PROBE, qos=1).wait_for_publish(3)
    time.sleep(2)
    client.loop_stop(); client.disconnect()
    assert not any(payload == PROBE for _, payload in seen), f'ACL leak: device wrote {target}/cmd/pump'


@pytest.mark.parametrize('path', ['/api/v1/plants', '/api/v1/plants/plant-01', '/api/v1/pump-commands/x'])
def test_api_requires_key(base_url, path):
    with httpx.Client(base_url=base_url, trust_env=False) as client:
        for headers in ({}, {'X-API-Key': 'wrong-key-wrong-key'}):
            response = client.get(path, headers=headers)
            assert response.status_code == 401 and response.json()['error']['code'] == 'UNAUTHORIZED'


def test_ws_requires_key(base_url):
    url = base_url.replace('http', 'ws') + '/ws'
    for query in ('', '?api_key=wrong-key-wrong-key'):
        with pytest.raises(Exception):
            with wsc.connect(url + query, open_timeout=5, proxy=None) as sock:
                sock.recv(timeout=5)  # server must close an unauthenticated socket


def test_pump_duration_over_max_rejected(api):
    response = api.post('/api/v1/plants/plant-02/pump', json={'action': 'on', 'duration_s': 31})
    assert response.status_code == 422 and response.json()['error']['code'] == 'VALIDATION'


def test_pump_rate_limited(api, owned_simulator):
    """Spam: 10 ON requests in a burst on the simulator; at most one may be accepted."""
    codes = [api.post('/api/v1/plants/plant-02/pump', json={'action': 'on', 'duration_s': 1}) for _ in range(10)]
    accepted = [r for r in codes if r.status_code == 202]
    refused = [r.json()['error']['code'] for r in codes if r.status_code != 202]
    assert len(accepted) <= 1
    assert set(refused) <= {'PUMP_BUSY', 'PUMP_COOLDOWN', 'RATE_LIMITED'} and len(refused) >= 9


def _post_image(api, data, name='x.jpg', content_type='image/jpeg'):
    return api.post('/api/v1/plants/plant-02/diagnose', files={'image': (name, data, content_type)})


def test_upload_not_image_rejected(api):
    response = _post_image(api, b'MZ\x90\x00 this is an exe renamed to jpg' * 10)
    assert response.status_code in (400, 415), response.status_code
    assert response.json()['error']['code'] in ('INVALID_IMAGE', 'UNSUPPORTED_MEDIA')


def test_upload_oversize_rejected(api):
    response = _post_image(api, b'\xff\xd8\xff' + os.urandom(5 * 1024 * 1024 + 10))
    assert response.status_code == 413 and response.json()['error']['code'] == 'FILE_TOO_LARGE'


def test_upload_decompression_bomb_rejected(api):
    buffer = io.BytesIO()
    Image.new('L', (12000, 12000)).save(buffer, format='PNG', optimize=True)  # ~100 KB file, 144 MP decoded
    assert len(buffer.getvalue()) < 5 * 1024 * 1024
    response = _post_image(api, buffer.getvalue(), 'bomb.png', 'image/png')
    assert response.status_code == 400 and response.json()['error']['code'] == 'INVALID_IMAGE'


@pytest.mark.skipif(not (CERTS / 'ca.crt').exists(), reason='no local MQTT TLS certs')
def test_mqtt_tls_8883_requires_trusted_ca_and_auth(cfg):
    port = cfg.get('MQTT_TLS_PUBLISHED_PORT', '8883')
    ok, rc = mqtt_connect(cfg, 'esp32-02', cfg['creds']['esp32-02'], port=port, tls_ca=str(CERTS / 'ca.crt'))
    ok.loop_stop(); ok.disconnect()
    assert not denied(rc), 'TLS with the project CA must connect'
    untrusted, rc = mqtt_connect(cfg, 'esp32-02', cfg['creds']['esp32-02'], port=port, insecure_tls=True)
    untrusted.loop_stop(); untrusted.disconnect()
    assert denied(rc), 'system trust store must not accept the private CA server cert'
    anon, rc = mqtt_connect(cfg, port=port, tls_ca=str(CERTS / 'ca.crt'))
    anon.loop_stop(); anon.disconnect()
    assert denied(rc), 'TLS listener must still require auth'


def test_db_and_model_server_not_exposed():
    host = os.getenv('SG_DEPLOY_HOST')
    if host:  # Phase 12: run from a machine outside the VPS
        for port in (5432, 8001, 1883, 8000):
            with socket.socket() as s:
                s.settimeout(3)
                assert s.connect_ex((host, port)) != 0, f'port {port} reachable on {host}'
        return
    import subprocess
    compose = ['docker', 'compose', '--env-file', str(ROOT / 'infra/.env'), '-f', str(ROOT / 'infra/docker-compose.yml')]
    # `compose port` prints "invalid IP:0" for expose-only ports on Compose v5; read Publishers instead.
    raw = subprocess.run(compose + ['ps', '--format', 'json', 'db', 'model-server'], capture_output=True, text=True).stdout
    items = [json.loads(line) for line in raw.splitlines() if line.strip()]
    items = [x for item in items for x in (item if isinstance(item, list) else [item])]
    published = {i['Service']: [p for p in i['Publishers'] if p['PublishedPort']] for i in items}
    assert set(published) == {'db', 'model-server'}, 'both services must be running'
    assert all(p['URL'] == '127.0.0.1' for p in published['db']), f"db published beyond loopback: {published['db']}"
    assert published['model-server'] == [], f"model-server published: {published['model-server']}"
