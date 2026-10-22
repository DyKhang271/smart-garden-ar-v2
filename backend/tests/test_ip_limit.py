from types import SimpleNamespace
from unittest.mock import AsyncMock

import httpx

from app.config import Settings
from app.ip_limit import IpLimiter
from app.main import create_app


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
        assert limited.json()["error"]["code"] == "RATE_LIMITED" and limited.json()["error"]["retry_after_s"] >= 1
        assert "/health" in __import__("app.ip_limit", fromlist=["EXEMPT"]).EXEMPT


async def test_pump_off_is_never_ip_limited_after_bucket_is_full(validate):
    """Review PR22-01: a full IP bucket (even from unauthenticated noise) must not block a valid OFF."""
    settings = Settings(database_url="postgresql+asyncpg://unused/unused", mqtt_backend_password="test-only",
                        api_key="test-api-key-12345678", rate_limit_per_min=1, diagnose_ip_per_min=1)
    pump = SimpleNamespace(request=AsyncMock(return_value={"cmd_id": "6f1c2b8e-5d4a-4c1e-9b7a-2e3f4a5b6c7d",
                                                           "status": "sent"}))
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
        assert unauth.status_code == 401, "pump route is still authenticated"
        assert pump.request.await_count == 1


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
