"""One MQTT client per identity. No database or health-index calculations."""
import asyncio
import json
import logging
import time
from pathlib import Path

import aiomqtt

try:
    from .pump import Pump
    from .scenarios import Scenario
except ImportError:  # python sim.py
    from pump import Pump
    from scenarios import Scenario

LOG = logging.getLogger(__name__)


class FlakyOffline(Exception):
    pass


class Device:
    def __init__(self, device_id, password, scenario='normal', interval=10, host='localhost', port=1883,
                 max_s=30, cooldown_s=60, publish_log=None, tls_ca=None):
        self.device_id, self.password = device_id, password
        # Optional MQTT over TLS (Phase 11): CA file from infra/mosquitto/make-certs.sh.
        self.tls = aiomqtt.TLSParameters(ca_certs=tls_ca) if tls_ca else None
        self.host, self.port, self.interval = host, port, interval
        self.base = f'sg/v1/devices/{device_id}'
        self.pump = Pump(max_s, cooldown_s)
        self.scenario = Scenario(scenario)
        self.seq = 0
        self.last_step = time.monotonic()
        self.publish_log = Path(publish_log) if publish_log else None

    def advance(self):
        now = time.monotonic()
        dt = now - self.last_step
        # Integrate only up to the requested deadline, even after scheduler delay.
        watered = 0
        if self.pump.on:
            end = self.pump.deadline
            watered = max(0, min(now, end) - max(self.last_step, self.pump.started))
        self.scenario.advance(dt, watered)
        self.last_step = now
        self.pump.tick(now, time.time())

    async def publish(self, client, suffix, payload, retain=False):
        await client.publish(f'{self.base}/{suffix}', json.dumps(payload), qos=0, retain=retain)

    async def flush(self, client):
        while self.pump.pending:
            await self.publish(client, 'cmd/pump/ack', self.pump.pending[0])
            self.pump.pending.popleft()  # only after successful publish; retry on reconnect

    async def commands(self, client):
        async for msg in client.messages:
            if str(msg.topic) != f'{self.base}/cmd/pump':
                continue
            try:
                payload = json.loads(bytes(msg.payload))
            except (ValueError, UnicodeError):
                LOG.warning('%s ignored malformed JSON without usable cmd_id', self.device_id)
                continue
            self.advance()
            self.pump.handle(payload, time.monotonic(), time.time())

    async def control(self):
        # Network publishes may block; safety deadlines must keep advancing.
        while True:
            self.advance()
            await asyncio.sleep(.1)

    async def heartbeat(self, client):
        next_telemetry = time.monotonic()
        flaky_at = time.monotonic() + self.scenario.rng.uniform(90, 150)
        while True:
            self.advance()
            await self.flush(client)
            now = time.monotonic()
            if now >= next_telemetry:
                payload = self.scenario.sample(time.time(), self.seq, self.pump.on)
                started_ns = time.perf_counter_ns()
                await self.publish(client, 'telemetry', payload)
                if self.publish_log:
                    # Local sidecar only: do not extend the MQTT contract. Start time
                    # includes MQTT enqueue/write; completion is not broker receipt.
                    row = {'device_id': self.device_id, 'seq': self.seq,
                           'publish_start_ns': started_ns,
                           'publish_end_ns': time.perf_counter_ns(),
                           'utc_ms': time.time_ns() // 1_000_000}
                    with self.publish_log.open('a', encoding='utf-8') as stream:
                        stream.write(json.dumps(row) + '\n')
                self.seq += 1
                next_telemetry = now + self.interval
            if self.scenario.name == 'flaky' and now >= flaky_at:
                # Controlled outage: publish offline before graceful disconnect.
                # Actual ungraceful LWT is verified separately with docker kill.
                self.pump.disconnect(now, time.time(), 'wifi_lost')
                await self.publish(client, 'status', {'online': False}, retain=True)
                raise FlakyOffline()
            await asyncio.sleep(.1)

    async def session(self, client):
        await client.subscribe(f'{self.base}/cmd/pump', qos=1)
        await self.publish(client, 'status', {'online': True, 'ip': '127.0.0.1',
                                            'rssi': -45, 'fw': 'sim-1.0.0'}, retain=True)
        tasks = [asyncio.create_task(self.commands(client)), asyncio.create_task(self.control()),
                 asyncio.create_task(self.heartbeat(client))]
        try:
            done, _ = await asyncio.wait(tasks, return_when=asyncio.FIRST_COMPLETED)
            for task in done:
                task.result()
            raise aiomqtt.MqttError('MQTT message stream ended')
        finally:
            for task in tasks:
                task.cancel()
            await asyncio.gather(*tasks, return_exceptions=True)
            self.pump.disconnect(time.monotonic(), time.time())
            try:
                await self.flush(client)
                await self.publish(client, 'status', {'online': False}, retain=True)
            except aiomqtt.MqttError:
                pass  # outbox retained in memory; broker publishes LWT

    async def run(self):
        while True:
            delay = 2
            try:
                async with aiomqtt.Client(self.host, self.port, username=self.device_id,
                                         password=self.password, identifier=f'sim-{self.device_id}',
                                         tls_params=self.tls,
                                         keepalive=15, will=aiomqtt.Will(f'{self.base}/status',
                                         payload='{"online": false}', qos=0, retain=True)) as client:
                    LOG.info('%s connected (%s)', self.device_id, self.scenario.name)
                    await self.session(client)
            except FlakyOffline:
                delay = 30
                LOG.info('%s simulated 30-second outage', self.device_id)
            except aiomqtt.MqttError:
                LOG.warning('%s MQTT unavailable; reconnect in 2 seconds', self.device_id)
            finally:
                self.pump.disconnect(time.monotonic(), time.time())
            await asyncio.sleep(delay)
