"""Environmental alerts and automatic watering for the tomato profile (ADR-005).

Thresholds and advice live in kb/tomato_conditions.json;
sources in docs/knowledge/tomato-growing-conditions.md.
Each rule raises at `on`, resolves past `off` (hysteresis) and may require the condition to hold for `minutes`
(≥90% of readings in the window) or for the last `samples` readings. Decisions are pure; the DB layer only
fetches the evidence they need.
"""

import json
from datetime import timedelta
from pathlib import Path
from zoneinfo import ZoneInfo

from sqlalchemy import and_, func, select

from .db import iso
from .errors import ApiError
from .models import READING_ORDER, Alert, PumpCommand, readings
from .schemas import PumpRequest

PROFILE = json.loads((Path(__file__).parent / "kb/tomato_conditions.json").read_text(encoding="utf-8"))
RULES = PROFILE["alerts"]
ACTIONS = PROFILE["actions"]
MESSAGES = {rule["kind"]: rule["message"] for rule in RULES} | {"offline": "Thiết bị đang ngoại tuyến."}
KINDS = tuple(MESSAGES)
LOCAL = ZoneInfo("Asia/Ho_Chi_Minh")
SUSTAIN_FRACTION = 0.9


def in_window(window, hour):
    if window is None:
        return True
    if window == "night":
        return not 6 <= hour < 18
    lo, hi = {"day": (6, 18), "day_core": (9, 15)}[window]
    return lo <= hour < hi


def beyond(op, value, threshold):
    return value > threshold if op == "gt" else value < threshold


def sustained(rule, recent, stats, window_s):
    """Whether the `on` condition held long enough.

    recent: newest-first rows; stats: (total, ok, oldest_age_s).
    """
    if "samples" in rule:
        rows = recent[: rule["samples"]]
        return len(rows) == rule["samples"] and all(
            row.get(rule["metric"]) is not None and beyond(rule["op"], row[rule["metric"]], rule["on"])
            for row in rows
        )
    if not rule.get("minutes"):
        return True
    if stats is None:
        return False
    total, ok, oldest_age_s = stats
    return total >= 3 and ok >= SUSTAIN_FRACTION * total and oldest_age_s >= SUSTAIN_FRACTION * window_s


def triggered_now(rule, latest, hour):
    """Cheap check on the newest reading only, before any window query."""
    value = latest.get(rule["metric"])
    if value is None or not in_window(rule.get("window"), hour) or not beyond(rule["op"], value, rule["on"]):
        return False
    if "temp_range" in rule:
        temp = latest.get("temp_c")
        lo, hi = rule["temp_range"]
        return temp is not None and lo <= temp <= hi
    return True


def decide(rule, latest, hour, held):
    """True = raise, False = resolve, None = keep the current state (between on and off, or no data)."""
    value = latest.get(rule["metric"])
    if value is None:
        return None
    if triggered_now(rule, latest, hour) and held:
        return True
    if beyond("lt" if rule["op"] == "gt" else "gt", value, rule["off"]):
        return False
    return None


def water_decision(latest, open_kinds, hour):
    """Pure auto-water policy (ADR-005). Returns (water?, reason)."""
    policy = ACTIONS["auto_water"]
    soil, temp = latest.get("soil_moisture_pct"), latest.get("temp_c")
    if soil is None:
        return False, "no_soil_reading"
    if soil >= policy["skip_if_soil_at_least"]:
        return False, "soil_moist_enough"
    if set(policy["humid_kinds"]) & set(open_kinds) and soil >= policy["humid_only_if_soil_below"]:
        return False, "humid_disease_risk"
    lo, hi = policy["midday_hours"]
    if (
        lo <= hour < hi
        and temp is not None
        and temp > policy["midday_defer_if_temp_above"]
        and soil >= policy["midday_override_soil_below"]
    ):
        return False, "avoid_midday_heat"
    return True, "soil_dry"


def stop_decision(latest):
    soil = latest.get("soil_moisture_pct")
    return (
        bool(latest.get("pump_on"))
        and soil is not None
        and soil >= ACTIONS["auto_stop"]["stop_if_soil_at_least"]
    )


async def window_stats(session, device_id, rule, now, bound=None):
    column = readings.c[rule["metric"]]
    condition = column > rule["on"] if rule["op"] == "gt" else column < rule["on"]
    if "temp_range" in rule:
        condition = and_(condition, readings.c.temp_c.between(*rule["temp_range"]))
    observed_at = readings.c.received_at if bound else func.coalesce(readings.c.received_at, readings.c.time)
    window_start = now - timedelta(minutes=rule["minutes"])
    total, ok, oldest = (
        await session.execute(
            select(func.count(), func.count().filter(condition), func.min(observed_at)).where(
                readings.c.device_id == device_id,
                observed_at >= max(window_start, bound) if bound else observed_at >= window_start,
                observed_at <= now,
                column.is_not(None),
            )
        )
    ).one()
    return (total, ok, (now - oldest).total_seconds() if oldest else 0)


async def update(session, plant, now, online):
    """Evaluate every rule for one plant; returns (new alert events, action context)."""
    bound = plant.device_bound_at
    recent = [
        dict(row)
        for row in (
            await session.execute(
                select(readings)
                .where(
                    readings.c.device_id == plant.device_id,
                    readings.c.received_at >= bound if bound else True,
                )
                .order_by(*READING_ORDER)
                .limit(3)
            )
        ).mappings()
    ]
    latest = recent[0] if recent else {}
    hour = now.astimezone(LOCAL).hour
    decisions = {"offline": not online}
    for rule in RULES:
        held = False
        if online and triggered_now(rule, latest, hour):
            stats = (
                await window_stats(session, plant.device_id, rule, now, bound)
                if rule.get("minutes")
                else None
            )
            held = sustained(rule, recent, stats, rule.get("minutes", 0) * 60)
        decisions[rule["kind"]] = decide(rule, latest, hour, held) if online else None
    events, open_kinds = [], set()
    for kind, trigger in decisions.items():
        current = await session.scalar(
            select(Alert).where(Alert.plant_id == plant.id, Alert.kind == kind, Alert.resolved_at.is_(None))
        )
        if trigger and not current:
            session.add(Alert(plant_id=plant.id, kind=kind, message=MESSAGES[kind], created_at=now))
            events.append(
                dict(type="alert", plant_id=plant.id, kind=kind, message=MESSAGES[kind], time=iso(now))
            )
        elif trigger is False and current:
            current.resolved_at = now
        if trigger or (current and trigger is not False):
            open_kinds.add(kind)
    return events, dict(
        latest=latest,
        open=open_kinds,
        hour=hour,
        dry=decisions.get("soil_dry") is True,
        binding=(plant.device_id, bound),
    )


async def act(runtime, plant_id, context):
    """Automatic actions after a telemetry update: stop watering once moist enough, water when dry."""
    latest = context["latest"]
    binding = context["binding"]
    if runtime.settings.auto_stop_enabled and stop_decision(latest):
        try:
            await runtime.pump.request(plant_id, PumpRequest(action="off"), "auto", expected_binding=binding)
        except ApiError:
            pass
        return
    if context["dry"]:
        await auto_water(runtime, plant_id, latest, context["open"], context["hour"], binding)


async def auto_water(runtime, plant_id, latest, open_kinds, hour, binding):
    if not runtime.settings.auto_water_enabled:
        return
    water, _reason = water_decision(latest, open_kinds, hour)
    if not water:
        return
    async with runtime.db.sessions() as session:
        recent = await session.scalar(
            select(PumpCommand.id)
            .where(
                PumpCommand.plant_id == plant_id,
                PumpCommand.action == "on",
                PumpCommand.requested_at
                >= runtime.now() - timedelta(minutes=ACTIONS["auto_water"]["guard_minutes"]),
            )
            .limit(1)
        )
    if not recent:
        try:
            await runtime.pump.request(
                plant_id,
                PumpRequest(action="on", duration_s=ACTIONS["auto_water"]["duration_s"]),
                "auto",
                expected_binding=binding,
            )
        except ApiError:
            pass
