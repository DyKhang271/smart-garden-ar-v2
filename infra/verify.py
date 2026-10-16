"""Live Phase 02 probes. --full restarts/kills ONLY this Compose simulator.

Run from any directory after manage.py up/sim. Never prints credentials.
Each MQTT output is checked against the local contract registry.
"""
import argparse
import json
from pathlib import Path
import subprocess
import sys
import threading
import time
from uuid import uuid4

import paho.mqtt.client as mqtt

from manage import COMPOSE, INFRA

sys.path.insert(0, str(INFRA.parent / 'scripts'))
from validate_contracts import validators

SCHEMAS = validators()
ENV = dict(line.split('=', 1) for line in (INFRA / '.env').read_text().splitlines()
           if line and not line.startswith('#') and '=' in line)
PORT = int(ENV.get('MQTT_PUBLISHED_PORT', '1883'))
CREDS = dict(pair.split(':', 1) for pair in ENV['MQTT_DEVICE_CREDENTIALS'].split(','))
BASE = 'sg/v1/devices/esp32-02'


def compose(*args, input_text=None):
    result = subprocess.run(COMPOSE + list(args), input=input_text, capture_output=True, text=True,
                            encoding='utf-8', timeout=60)
    if result.returncode:
        raise RuntimeError(f'Compose {args[0]} failed: {result.stderr}')
    return result.stdout.strip()


class Observer:
    def __init__(self, user='backend', identifier=None, topic='sg/v1/#', password=None):
        self.messages, self.lock = [], threading.Lock()
        self.ready = threading.Event()
        self.client = mqtt.Client(mqtt.CallbackAPIVersion.VERSION2, client_id=identifier or f'verify-{uuid4()}')
        self.client.username_pw_set(user, password or (ENV['MQTT_BACKEND_PASSWORD'] if user == 'backend' else CREDS[user]))
        self.client.on_connect = lambda c, u, f, r, p: c.subscribe(topic, qos=1)
        self.client.on_subscribe = lambda *args: self.ready.set()
        self.client.on_message = self.receive
        self.client.connect('127.0.0.1', PORT, keepalive=15)
        self.client.loop_start()
        assert self.ready.wait(5), 'Subscriber not ready'

    def receive(self, c, u, msg):
        try:
            payload = json.loads(msg.payload)
            suffix = str(msg.topic).split('/')[-1]
            schema = {'telemetry': 'telemetry', 'status': 'status', 'ack': 'pump_ack', 'pump': 'pump_command'}.get(suffix)
            # Inputs used for negative command tests are intentionally invalid.
            if schema and schema != 'pump_command':
                SCHEMAS[schema].validate(payload)
            entry = (time.monotonic(), str(msg.topic), payload, msg.retain)
        except Exception as exc:
            entry = (time.monotonic(), 'INVALID', str(exc), msg.retain)
        with self.lock:
            self.messages.append(entry)

    def entries(self):
        with self.lock:
            return list(self.messages)

    def wait(self, predicate, timeout=12, after=0):
        until = time.monotonic() + timeout
        while time.monotonic() < until:
            for entry in self.entries():
                if entry[1] == 'INVALID':
                    raise AssertionError(entry)
                if entry[0] >= after and predicate(entry):
                    return entry
            time.sleep(.05)
        raise AssertionError('Expected MQTT event timed out')

    def close(self):
        self.client.disconnect()
        self.client.loop_stop()


def publish_command(payload):
    # Exercise the requested mosquitto_pub CLI. Credentials expand only in container.
    compose('exec', '-T', 'mosquitto', 'sh', '-c',
            'exec mosquitto_pub -h localhost -u "$MQTT_BACKEND_USER" -P "$MQTT_BACKEND_PASSWORD" '
            '-t sg/v1/devices/esp32-02/cmd/pump -q 1 -s', input_text=json.dumps(payload))
    print('mosquitto_pub backend cmd:', json.dumps(payload), flush=True)


def cmd(action='on', duration=2):
    return {'cmd_id': str(uuid4()), 'action': action, **({'duration_s': duration} if action == 'on' else {})}


def ack(observer, payload, status, **fields):
    entry = observer.wait(lambda e: e[1] == BASE + '/cmd/pump/ack' and
                          e[2].get('cmd_id') == payload['cmd_id'] and e[2].get('status') == status)
    for key, value in fields.items():
        assert entry[2].get(key) == value, entry
    print('ack:', json.dumps(entry[2]), flush=True)
    return entry


def baseline(observer):
    denied = threading.Event()
    anon = mqtt.Client(mqtt.CallbackAPIVersion.VERSION2)
    anon.on_connect = lambda c, u, f, reason, p: denied.set() if reason.is_failure else None
    anon.connect('127.0.0.1', PORT)
    anon.loop_start()
    try:
        assert denied.wait(5), 'Anonymous connection unexpectedly allowed'
    finally:
        anon.disconnect()
        anon.loop_stop()
    print('PASS anonymous connection refused', flush=True)
    device = Observer('esp32-02', topic='sg/v1/devices/esp32-01/#')
    try:
        marker = {'online': True, 'ip': '127.0.0.1', 'rssi': -47, 'fw': 'acl-probe-' + str(uuid4())}
        started = time.monotonic()
        device.client.publish('sg/v1/devices/esp32-01/status', json.dumps(marker), qos=0).wait_for_publish(3)
        time.sleep(2)
        assert not any(e[2] == marker for e in observer.entries() if e[0] >= started)
        print('PASS cross-device QoS0 write blocked; backend received no marker in 2s', flush=True)
        # Positive control proves this client and observer really can exchange messages.
        device.client.publish(BASE + '/status', json.dumps(marker), qos=0).wait_for_publish(3)
        observer.wait(lambda e: e[1] == BASE + '/status' and e[2] == marker, after=started)
        print('PASS same-device QoS0 write positive control', flush=True)
        cross_cmd = {'cmd_id': str(uuid4()), 'action': 'off'}
        observer.client.publish('sg/v1/devices/esp32-01/cmd/pump', json.dumps(cross_cmd), qos=1).wait_for_publish(3)
        observer.wait(lambda e: e[2] == cross_cmd)
        time.sleep(1)
        assert not any(e[2] == cross_cmd for e in device.entries())
        print('PASS cross-device read blocked', flush=True)
    finally:
        device.close()
    status = observer.wait(lambda e: e[1] == BASE + '/status' and e[3] and e[2]['online'])
    print('PASS online retained:', json.dumps(status[2]), flush=True)
    first = observer.wait(lambda e: e[1] == BASE + '/telemetry', timeout=15)
    second = observer.wait(lambda e: e[1] == BASE + '/telemetry' and e[2]['seq'] > first[2]['seq'],
                           timeout=15, after=first[0])
    delta = second[0] - first[0]
    assert 9 <= delta <= 12, delta
    print(f'PASS telemetry interval={delta:.2f}s seq={first[2]["seq"]}->{second[2]["seq"]}; schema valid', flush=True)
    sql = "SELECT id,name,device_id,marker_id,map_x,map_y FROM plants ORDER BY id; SELECT hypertable_name FROM timescaledb_information.hypertables; SELECT extversion FROM pg_extension WHERE extname='timescaledb';"
    result = compose('exec', '-T', 'db', 'sh', '-c', 'exec psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "$1"', 'sh', sql)
    assert all(value in result for value in ('plant-01', 'plant-02', 'pot-01', 'pot-02', 'readings', '2.17.2'))
    print('PASS database seed/hypertable/version:\n' + result, flush=True)
    permissions = compose('exec', '-T', 'mosquitto', 'stat', '-c', '%U:%G %a %n', '/mosquitto/config/passwd')
    assert 'mosquitto:mosquitto 600' in permissions
    print('PASS password permissions:', permissions, flush=True)


def full(observer):
    # Only affect the simulator belonging to the exact v2 project.
    compose('--profile', 'sim', 'restart', 'simulator')
    time.sleep(2)
    c = cmd()
    c['cmd_id'] = c['cmd_id'].upper()
    publish_command(c)
    ack(observer, c, 'accepted')
    publish_command({**c, 'cmd_id': c['cmd_id'].lower()})
    busy = cmd()
    publish_command(busy)
    ack(observer, busy, 'rejected', reason='busy')
    ack(observer, c, 'done', stop_reason='completed', ran_s=2)
    assert sum(e[2].get('cmd_id') == c['cmd_id'] and e[2].get('status') == 'accepted'
               for e in observer.entries() if isinstance(e[2], dict)) == 1
    print('PASS QoS1 duplicate produced one accepted ack', flush=True)
    cool = cmd()
    publish_command(cool)
    result = ack(observer, cool, 'rejected', reason='cooldown')
    assert 55 <= result[2]['retry_after_s'] <= 60
    invalid = cmd(duration=31)
    publish_command(invalid)
    ack(observer, invalid, 'rejected', reason='invalid_duration')
    idle = cmd('off')
    publish_command(idle)
    ack(observer, idle, 'done', ran_s=0, stop_reason='off_cmd')

    compose('--profile', 'sim', 'restart', 'simulator')
    time.sleep(2)
    running, off = cmd(duration=30), cmd('off')
    publish_command(running)
    ack(observer, running, 'accepted')
    time.sleep(1)
    publish_command(off)
    ack(observer, running, 'done', stop_reason='off_cmd')
    ack(observer, off, 'done', ran_s=0, stop_reason='off_cmd')

    # Force TCP disconnect through duplicate client ID, then release it immediately.
    # Outbox lives in the simulator process and must deliver done after reconnect.
    compose('--profile', 'sim', 'restart', 'simulator')
    time.sleep(2)
    running = cmd(duration=30)
    publish_command(running)
    ack(observer, running, 'accepted')
    started = time.monotonic()
    takeover = Observer('esp32-02', identifier='sim-esp32-02', topic=BASE + '/cmd/pump')
    takeover.close()
    result = ack(observer, running, 'done', stop_reason='mqtt_lost')
    assert result[2]['ran_s'] < 5
    print(f'PASS disconnect stopped pump and delivered queued done after reconnect ({time.monotonic()-started:.2f}s)', flush=True)

    container = compose('--profile', 'sim', 'ps', '-q', 'simulator')
    assert container and '\n' not in container
    # Pause makes a blackhole (no TCP FIN) and tests actual 15s keepalive expiry.
    started = time.monotonic()
    compose('--profile', 'sim', 'pause', 'simulator')
    try:
        observer.wait(lambda e: e[1] == BASE + '/status' and e[2] == {'online': False},
                      timeout=40, after=started)
        print(f'PASS keepalive LWT after paused process: {time.monotonic()-started:.2f}s', flush=True)
    finally:
        compose('--profile', 'sim', 'unpause', 'simulator')
    compose('--profile', 'sim', 'restart', 'simulator')
    time.sleep(2)
    started = time.monotonic()
    subprocess.run(['docker', 'kill', container], check=True, capture_output=True, timeout=10)
    observer.wait(lambda e: e[1] == BASE + '/status' and e[2] == {'online': False}, timeout=35, after=started)
    print(f'PASS docker kill LWT: {time.monotonic()-started:.2f}s (TCP close may trigger before keepalive)', flush=True)
    retained = Observer(topic=BASE + '/status')
    try:
        retained.wait(lambda e: e[3] and e[2] == {'online': False})
        print('PASS offline LWT retained for new subscriber', flush=True)
    finally:
        retained.close()
        compose('--profile', 'sim', 'up', '-d', 'simulator')
    observer.wait(lambda e: e[1] == BASE + '/status' and e[2].get('online') is True, after=started)


def multi(observer):
    name = 'smart-garden-ar-v2-multi-probe-' + uuid4().hex[:8]
    compose('--profile', 'sim', 'stop', 'simulator')
    container = None
    try:
        started = time.monotonic()
        container = compose('--profile', 'sim', 'run', '--rm', '-d', '--no-deps', '--name', name,
                            'simulator', '--devices', 'esp32-01:hot', 'esp32-02:night', '--interval', '10')
        first = observer.wait(lambda e: e[1] == BASE + '/telemetry', timeout=15, after=started)
        hot = observer.wait(lambda e: e[1] == 'sg/v1/devices/esp32-01/telemetry', timeout=15, after=started)
        assert first[2]['light_lux'] == 0
        assert 54 <= first[2]['soil_moisture_pct'] <= 56
        print('PASS two MQTT identities online; hot/night per-device scenarios', flush=True)
        running = cmd(duration=25)
        publish_command(running)
        ack(observer, running, 'accepted')
        watered = observer.wait(lambda e: e[1] == BASE + '/telemetry' and e[2]['pump_on'] is True,
                                 timeout=15, after=first[0])
        delta = watered[0] - first[0]
        gain = watered[2]['soil_moisture_pct'] - first[2]['soil_moisture_pct']
        assert 15 < gain < 23, gain
        assert watered[2]['light_lux'] == 0
        warmer = observer.wait(lambda e: e[1] == hot[1] and e[2]['seq'] > hot[2]['seq'], timeout=15, after=hot[0])
        assert warmer[2]['temp_c'] > hot[2]['temp_c'] + .4
        capped = observer.wait(lambda e: e[1] == BASE + '/telemetry' and
                               e[2]['soil_moisture_pct'] >= 84.8, timeout=15, after=watered[0])
        assert capped[2]['soil_moisture_pct'] <= 85
        ack(observer, running, 'done', stop_reason='completed', ran_s=25)
        print(f'PASS irrigation: +{gain:.2f}% in {delta:.2f}s, pump_on=true; capped at {capped[2]["soil_moisture_pct"]}%', flush=True)
        print(f'PASS independent hot client temp {hot[2]["temp_c"]}->{warmer[2]["temp_c"]}C while night client stayed dark', flush=True)
    finally:
        if container:
            subprocess.run(['docker', 'stop', '-t', '3', container], check=True, capture_output=True, timeout=15)
        compose('--profile', 'sim', 'up', '-d', 'simulator')


def main():
    sys.stdout.reconfigure(encoding='utf-8')
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--full', action='store_true')
    parser.add_argument('--multi', action='store_true', help='temporarily replace v2 simulator with two clients')
    args = parser.parse_args()
    print('Compose project=smart-garden-ar-v2; MQTT localhost:' + str(PORT), flush=True)
    observer = Observer()
    try:
        baseline(observer)
        if args.full:
            full(observer)
        if args.multi:
            multi(observer)
        assert not any(e[1] == 'INVALID' for e in observer.entries())
        print('RESULT PASS: live probes; no schema-invalid device payloads observed', flush=True)
    finally:
        observer.close()


if __name__ == '__main__':
    main()
