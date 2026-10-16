from datetime import datetime
from zoneinfo import ZoneInfo

SPECIES_PROFILES = {
    "tomato": (
        ("soil", "soil_moisture_pct", 40, 70, 20, 0.5),
        ("temp", "temp_c", 18, 30, 8, 0.3),
        ("light", "light_lux", 5000, 50000, 4000, 0.2),
    )
}


def score(value, lo, hi, margin):
    return max(0.0, 1 - max(lo - value, value - hi, 0) / margin)


def compute(latest, local_time, recent_diagnosis, now, online=True, species="tomato"):
    """Pure contract formula; caller determines online from receive-time liveness."""
    at = local_time if isinstance(local_time, datetime) else datetime.fromisoformat(local_time)
    day = 6 <= at.astimezone(ZoneInfo("Asia/Ho_Chi_Minh")).hour < 18
    components, terms = {}, []
    for name, field, lo, hi, margin, weight in SPECIES_PROFILES[species]:
        value = latest.get(field) if latest else None
        component = score(value, lo, hi, margin) if value is not None and (name != "light" or day) else None
        components[name] = component
        if component is not None:
            terms.append((component, weight))
    capped = bool(
        recent_diagnosis
        and not recent_diagnosis["uncertain"]
        and not recent_diagnosis["label"].endswith("_healthy")
        and 0 <= (now - recent_diagnosis["created_at"]).total_seconds() <= 86400
    )
    value = round(sum(c * w for c, w in terms) / sum(w for _, w in terms), 3) if online and terms else None
    if value is not None and capped:
        value = min(value, 0.6)
    state = (
        "unknown"
        if value is None
        else "healthy"
        if value >= 0.7
        else "warning"
        if value >= 0.4
        else "critical"
    )
    return dict(value=value, state=state, components=components, disease_capped=capped)
