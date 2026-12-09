from types import SimpleNamespace
from unittest.mock import AsyncMock

import httpx
import pytest

from app.config import Settings
from app.ip_limit import IpLimiter
from app.main import create_app

PUMP_SENT = {
    "cmd_id": "6f1c2b8e-5d4a-4c1e-9b7a-2e3f4a5b6c7d",
    "status": "sent",
    "binding": {"device_id": "esp32-01", "device_bound_at": None},
}


def test_sliding_window_per_ip_and_bucket():
    now = [1000.0]
    limiter = IpLimiter(general_per_min=2, diagnose_per_min=1, clock=lambda: now[0])
    assert limiter.check("1.1.1.1", "all") is None
    assert limiter.check("1.1.1.1", "all") is None
    assert limiter.check("1.1.1.1", "all") == 60
    assert limiter.check("2.2.2.2", "all") is None, "another client is not throttled"
    assert limiter.check("1.1.1.1", "diagnose") is None
    now[0] += 30
    assert limiter.check("1.1.1.1", "all") == 30
    now[0] += 30.001
    assert limiter.check("1.1.1.1", "all") is None, "window slides after 60 s"


async def test_middleware_returns_contract_429_before_auth_and_exempts_health(validate):
    settings = Settings(database_url="postgresql+asyncpg://unused/unused", mqtt_backend_password="test-only",
                        api_key="test-api-key-12345678", rate_limit_per_min=3, diagnose_ip_per_min=1)
    app = create_app(settings)
    app.state.runtime = SimpleNamespace(settings=settings)
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
        codes = [(await client.get("/api/v1/plants")).status_code for _ in range(4)]
        assert codes == [401, 401, 401, 429]
        limited = await client.get("/api/v1/plants")
        validate("error", limited.json())
        assert limited.json()["error"]["code"] == "RATE_LIMITED"
        assert limited.json()["error"]["retry_after_s"] >= 1
        assert "/health" in __import__("app.ip_limit", fromlist=["EXEMPT"]).EXEMPT


async def test_pump_off_is_never_ip_limited_after_bucket_is_full(validate):
    """Review PR22-01: a full IP bucket (even from unauthenticated noise) must not block a valid OFF."""
    settings = Settings(database_url="postgresql+asyncpg://unused/unused", mqtt_backend_password="test-only",
                        api_key="test-api-key-12345678", rate_limit_per_min=1, diagnose_ip_per_min=1)
    pump = SimpleNamespace(request=AsyncMock(return_value=PUMP_SENT))
    app = create_app(settings)
    app.state.runtime = SimpleNamespace(settings=settings, pump=pump)
    key = {"X-API-Key": settings.api_key.get_secret_value()}
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
        assert (await client.get("/api/v1/plants")).status_code == 401  # fills the 1/min bucket
        assert (await client.get("/api/v1/plants")).status_code == 429
        off = await client.post("/api/v1/plants/plant-01/pump", json={"action": "off"}, headers=key)
        assert off.status_code == 202, off.status_code
        assert pump.request.await_count == 1
        unauth = await client.post("/api/v1/plants/plant-01/pump", json={"action": "off"})
        assert unauth.status_code == 429, "unauthenticated requests retain IP protection"
        assert pump.request.await_count == 1


@pytest.mark.parametrize("suffix", ["", "/"])
@pytest.mark.parametrize("body,key,content_type", [
    ('{"action":"on","duration_s":1}', "valid", "application/json"),
    ('{"action":"off"}', None, "application/json"),
    ('{"action":"off"}', "wrong", "application/json"),
    ('{"action":"off","duration_s":null}', "valid", "application/json"),
    ('{"action":"off","extra":1}', "valid", "application/json"),
    ('{"action":"off"', "valid", "application/json"),
    ('{"action":"off"}', "valid", "text/plain"),
    ('{"action":"off"}', "valid", None),
])
async def test_exhausted_ip_bucket_rejects_non_off_pump_requests(suffix, body, key, content_type):
    settings = Settings(database_url="postgresql+asyncpg://unused/unused", mqtt_backend_password="test-only",
                        api_key="test-api-key-12345678", rate_limit_per_min=1)
    app = create_app(settings)
    pump = SimpleNamespace(request=AsyncMock())
    app.state.runtime = SimpleNamespace(settings=settings, pump=pump)
    headers = {"Content-Type": content_type} if content_type else {}
    if key:
        headers["X-API-Key"] = settings.api_key.get_secret_value() if key == "valid" else key
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
        assert (await client.get("/api/v1/plants")).status_code == 401
        response = await client.post("/api/v1/plants/plant-01/pump" + suffix, content=body, headers=headers)
        assert response.status_code == 429
        assert response.json()["error"]["code"] == "RATE_LIMITED"
        pump.request.assert_not_awaited()


@pytest.mark.parametrize("suffix", ["", "/"])
@pytest.mark.parametrize("content_type", ["application/json", "application/vnd.garden+json"])
async def test_valid_off_bypasses_full_bucket_with_redirect_and_keeps_body(suffix, content_type):
    settings = Settings(database_url="postgresql+asyncpg://unused/unused", mqtt_backend_password="test-only",
                        api_key="test-api-key-12345678", rate_limit_per_min=1)
    pump = SimpleNamespace(request=AsyncMock(return_value=PUMP_SENT))
    app = create_app(settings)
    app.state.runtime = SimpleNamespace(settings=settings, pump=pump)
    headers = {"X-API-Key": settings.api_key.get_secret_value()}
    if content_type:
        headers["Content-Type"] = content_type
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test",
                                 follow_redirects=True) as client:
        assert (await client.get("/api/v1/plants")).status_code == 401
        response = await client.post("/api/v1/plants/plant-01/pump" + suffix,
                                     content=' {"action": "off"} ', headers=headers)
        assert response.status_code == 202
        pump.request.assert_awaited_once()
        plant, payload = pump.request.await_args.args
        assert plant == "plant-01" and payload.action == "off"


async def test_pump_requests_under_limit_keep_auth_validation_and_on_flow():
    settings = Settings(database_url="postgresql+asyncpg://unused/unused", mqtt_backend_password="test-only",
                        api_key="test-api-key-12345678", rate_limit_per_min=4)
    pump = SimpleNamespace(request=AsyncMock(return_value=PUMP_SENT))
    app = create_app(settings)
    app.state.runtime = SimpleNamespace(settings=settings, pump=pump)
    headers = {"X-API-Key": settings.api_key.get_secret_value()}
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
        assert (await client.post("/api/v1/plants/plant-01/pump", json={"action": "off"})).status_code == 401
        assert (await client.post("/api/v1/plants/plant-01/pump", json={"action": "off", "extra": 1},
                                  headers=headers)).status_code == 422
        for _ in range(2):
            assert (await client.post("/api/v1/plants/plant-01/pump", json={"action": "on", "duration_s": 1},
                                      headers=headers)).status_code == 202
        assert (await client.post("/api/v1/plants/plant-01/pump", json={"action": "on", "duration_s": 1},
                                  headers=headers)).status_code == 429
        assert pump.request.await_count == 2


def test_ip_entries_expire_globally_and_capacity_does_not_reset_live_buckets():
    now = [1000.0]
    limiter = IpLimiter(general_per_min=2, max_entries=2, clock=lambda: now[0])
    assert limiter.check("client-1", "all") is None
    assert limiter.check("client-2", "all") is None
    assert limiter.check("client-3", "all") == 60
    assert len(limiter.hits) == 2
    assert limiter.check("client-1", "all") is None
    assert limiter.check("client-1", "all") == 60
    now[0] += 60
    assert limiter.check("client-3", "all") is None
    assert len(limiter.hits) == 1, "inactive clients disappear without revisiting their IP"


async def test_diagnose_has_its_own_tighter_bucket(validate):
    settings = Settings(database_url="postgresql+asyncpg://unused/unused", mqtt_backend_password="test-only",
                        api_key="test-api-key-12345678", rate_limit_per_min=100, diagnose_ip_per_min=1)
    app = create_app(settings)
    app.state.runtime = SimpleNamespace(settings=settings)
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
        first = await client.post("/api/v1/plants/plant-02/diagnose")
        second = await client.post("/api/v1/plants/plant-02/diagnose")
        assert first.status_code == 401 and second.status_code == 429
        validate("error", second.json())
