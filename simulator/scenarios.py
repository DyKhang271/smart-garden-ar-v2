"""Stateful sensor scenarios, with a clock and RNG injectable for tests."""
from datetime import datetime
import math
import random
from zoneinfo import ZoneInfo

NAMES = ('normal', 'drying', 'hot', 'night', 'flaky')


class Scenario:
    def __init__(self, name, rng=None):
        if name not in NAMES:
            raise ValueError(f'Unknown scenario: {name}')
        self.name = name
        self.rng = rng or random.Random()
        self.soil = 55.0
        self.elapsed = 0.0

    def advance(self, dt, pump_seconds=0):
        self.elapsed += dt
        if self.name == 'drying':
            self.soil -= dt / 60
        self.soil = min(85, max(0, self.soil + 2 * pump_seconds))

    def sample(self, ts, seq, pump_on):
        local = datetime.fromtimestamp(ts, ZoneInfo('Asia/Ho_Chi_Minh'))
        day = 6 <= local.hour < 18 and self.name != 'night'
        noise = self.rng.uniform
        soil = round(min(85, max(0, self.soil + noise(-.15, .15))), 2)
        temp = 25 + noise(-.4, .4)
        if self.name == 'hot':
            temp = min(36, 25 + self.elapsed / 10) + noise(-.2, .2)
        light = max(0, 22000 * math.sin(math.pi * (local.hour + local.minute / 60 - 6) / 12)) if day else 0
        payload = {'ts': int(ts), 'seq': seq, 'soil_moisture_pct': soil,
                   'soil_raw': round(3200 - soil * 20), 'temp_c': round(temp, 2),
                   'humidity_pct': round(70 + noise(-1, 1), 2),
                   'light_lux': round(max(0, light + noise(-100, 100))) if day else 0,
                   'pump_on': pump_on, 'fw': 'sim-1.0.0'}
        if self.name == 'flaky' and self.rng.random() < .25:
            field = self.rng.choice(('soil_moisture_pct', 'temp_c', 'humidity_pct', 'light_lux'))
            payload[field] = None
            if field == 'soil_moisture_pct':
                payload['soil_raw'] = None
        return payload
