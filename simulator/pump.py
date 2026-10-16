"""Pure reference for firmware/lib/PumpController; monotonic seconds + UTC ts.

No I/O: pending acknowledgements stay queued until the adapter confirms publish.
Dedup/outbox survive reconnect, but not process termination (same as RAM firmware).
"""
from collections import deque
import math
import re

UUID4 = re.compile(r'^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$', re.IGNORECASE)


class Pump:
    def __init__(self, max_s=30, cooldown_s=60):
        # These constants are the v1 safety contract, not runtime overrides.
        if max_s != 30 or cooldown_s != 60:
            raise ValueError('Contract v1 requires PUMP_MAX_S=30, PUMP_COOLDOWN_S=60')
        self.max_s, self.cooldown_s = max_s, cooldown_s
        self.active = None
        self.started = None
        self.stopped = None
        self.recent = deque(maxlen=8)
        self.pending = deque()

    @property
    def on(self):
        return self.active is not None

    def _ack(self, cmd_id, status, ts, **fields):
        self.pending.append({'cmd_id': cmd_id, 'status': status, **fields, 'ts': int(ts)})

    @property
    def deadline(self):
        return self.started + min(self.active['duration_s'], self.max_s) if self.on else None

    def _finish(self, now, ts, reason, ran_s=None):
        if self.on:
            ran = max(0, int(now - self.started)) if ran_s is None else ran_s
            self._ack(self.active['cmd_id'], 'done', ts, ran_s=ran, stop_reason=reason)
            self.active, self.started, self.stopped = None, None, now

    def stop(self, now, ts, reason):
        self.tick(now, ts)
        self._finish(now, ts, reason)

    def tick(self, now, ts):
        if self.on and now >= self.deadline:
            # Virtual actuator finishes at its scheduled deadline even if polling
            # observes it later. Device watering uses this SAME logical interval.
            # Firmware must physically enforce the deadline; never clamp a real
            # overrun to pretend a relay switched off earlier than it actually did.
            end = self.deadline
            reason = 'max_duration' if self.active['duration_s'] > self.max_s else 'completed'
            # Scheduled duration is already an exact integer. Subtracting float
            # clock endpoints can yield 2.999999...; early stops still floor.
            self._finish(end, ts - (now - end), reason,
                         ran_s=min(self.active['duration_s'], self.max_s))

    def disconnect(self, now, ts, reason='mqtt_lost'):
        if reason not in ('mqtt_lost', 'wifi_lost'):
            raise ValueError('invalid disconnect reason')
        self.stop(now, ts, reason)

    def handle(self, payload, now, ts):
        self.tick(now, ts)
        # A corrupt/missing correlation ID cannot produce a schema-valid ack.
        if not isinstance(payload, dict) or not isinstance(payload.get('cmd_id'), str):
            return
        cmd_id = payload['cmd_id']
        if not UUID4.fullmatch(cmd_id) or cmd_id.lower() in self.recent:
            return
        self.recent.append(cmd_id.lower())
        action = payload.get('action')
        expected = {'cmd_id', 'action', 'duration_s'} if action == 'on' else {'cmd_id', 'action'}
        if action not in ('on', 'off') or set(payload) != expected:
            self._ack(cmd_id, 'rejected', ts, reason='invalid_payload')
        elif action == 'off':
            self.stop(now, ts, 'off_cmd')
            self._ack(cmd_id, 'done', ts, ran_s=0, stop_reason='off_cmd')
        elif type(payload['duration_s']) is not int or not 1 <= payload['duration_s'] <= self.max_s:
            self._ack(cmd_id, 'rejected', ts, reason='invalid_duration')
        elif self.on:
            self._ack(cmd_id, 'rejected', ts, reason='busy')
        elif self.stopped is not None and now < self.stopped + self.cooldown_s:
            retry = math.ceil(self.stopped + self.cooldown_s - now)
            self._ack(cmd_id, 'rejected', ts, reason='cooldown', retry_after_s=retry)
        else:
            self.active = payload.copy()
            self.started = now
            self._ack(cmd_id, 'accepted', ts)
