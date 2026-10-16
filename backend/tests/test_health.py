import json
from datetime import datetime, timedelta

import pytest
from conftest import ROOT

from app.health_index import compute, score

VECTORS = json.loads((ROOT / "docs/contracts/health_vectors.json").read_text())


@pytest.mark.parametrize("vector", VECTORS, ids=lambda v: str(v["id"]))
def test_vectors(vector):
    now = datetime.fromisoformat(vector["now"])
    diagnosis = vector["last_diagnosis"]
    if diagnosis:
        diagnosis = {**diagnosis, "created_at": datetime.fromisoformat(diagnosis["created_at"])}
    online = (
        not vector["lwt_offline"]
        and (now - datetime.fromisoformat(vector["last_seen"])).total_seconds() <= 45
    )
    assert compute(vector["input"], vector["local_time"], diagnosis, now, online) == vector["expected"]


@pytest.mark.parametrize(
    "at,expected",
    [
        ("2026-11-01T22:59:59Z", 1),
        ("2026-11-01T23:00:00Z", 0.8),
        ("2026-11-01T10:59:59Z", 0.8),
        ("2026-11-01T11:00:00Z", 1),
    ],
)
def test_day_boundaries(at, expected):
    now = datetime.fromisoformat(at)
    assert compute(dict(soil_moisture_pct=55, temp_c=25, light_lux=0), now, None, now)["value"] == expected


@pytest.mark.parametrize(
    "age,uncertain,label,expected",
    [
        (86400, False, "tomato_early_blight", 0.6),
        (86401, False, "tomato_early_blight", 1),
        (-1, False, "tomato_early_blight", 1),
        (0, True, "tomato_early_blight", 1),
        (0, False, "tomato_healthy", 1),
    ],
)
def test_disease(age, uncertain, label, expected):
    now = datetime.fromisoformat("2026-11-01T02:00:00Z")
    diagnosis = dict(label=label, uncertain=uncertain, created_at=now - timedelta(seconds=age))
    assert (
        compute(dict(soil_moisture_pct=55, temp_c=25, light_lux=20000), now, diagnosis, now)["value"]
        == expected
    )


@pytest.mark.parametrize("online", [True, False])
def test_all_null(online):
    now = datetime.fromisoformat("2026-11-01T02:00:00Z")
    assert compute({}, now, None, now, online) == dict(
        value=None, state="unknown", components=dict(soil=None, temp=None, light=None), disease_capped=False
    )


def test_renormalize():
    now = datetime.fromisoformat("2026-11-01T02:00:00Z")
    assert compute(dict(soil_moisture_pct=None, temp_c=34, light_lux=20000), now, None, now)["value"] == 0.7
    assert score(20, 40, 70, 20) == 0
    assert score(100, 40, 70, 20) == 0
