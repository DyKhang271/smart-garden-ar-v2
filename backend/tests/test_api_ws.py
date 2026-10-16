import asyncio
import logging
from types import SimpleNamespace
from unittest.mock import AsyncMock

import httpx
import pytest
from fastapi.testclient import TestClient

from app.config import Settings
from app.logging_config import RedactApiKey
from app.main import create_app
from app.ws_hub import WsHub


@pytest.fixture
def settings():
    return Settings(
        database_url="postgresql+asyncpg://unused/unused",
        mqtt_backend_password="test-only",
        api_key="test-api-key-12345678",
    )


@pytest.mark.parametrize(
    "path",
    [
        "/api/v1/plants",
        "/api/v1/plants/plant-02/diagnoses",
        "/api/v1/diseases/tomato_healthy",
        "/api/v1/pump-commands/bad",
    ],
)
async def test_unauthorized(settings, path, validate):
    app = create_app(settings)
    app.state.runtime = SimpleNamespace(settings=settings)
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
        for headers in ({}, {"X-API-Key": "bad"}):
            result = await client.get(path, headers=headers)
            assert result.status_code == 401
            validate("error", result.json())


@pytest.mark.parametrize(
    "method,path",
    [
        ("POST", "/api/v1/plants/plant-02/diagnose"),
        ("GET", "/api/v1/plants/plant-02/diagnoses"),
        ("GET", "/api/v1/diseases/tomato_healthy"),
    ],
)
async def test_stubs(settings, method, path, validate):
    app = create_app(settings)
    app.state.runtime = SimpleNamespace(settings=settings)
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
        result = await client.request(
            method, path, headers={"X-API-Key": settings.api_key.get_secret_value()}
        )
        assert result.status_code == 501
        validate("error", result.json())


async def test_request_validation(settings, validate):
    app = create_app(settings)
    app.state.runtime = SimpleNamespace(settings=settings)
    async with httpx.AsyncClient(
        transport=httpx.ASGITransport(app=app),
        base_url="http://test",
        headers={"X-API-Key": settings.api_key.get_secret_value()},
    ) as client:
        response = await client.post("/api/v1/plants/plant-02/pump", json=dict(action="on", duration_s=True))
        assert response.status_code == 422
        validate("error", response.json())
        response = await client.get("/api/v1/plants/plant-02/readings?bucket=bad")
        assert response.status_code == 422
        validate("error", response.json())


def test_ws_invalid_and_contract_delivery(settings, validate):
    runtime = SimpleNamespace(settings=settings, hub=WsHub(), start=lambda: None, close=AsyncMock())
    with TestClient(create_app(settings, runtime)) as client:
        with client.websocket_connect("/ws?api_key=bad") as ws:
            assert ws.receive() == {"type": "websocket.close", "code": 4401, "reason": ""}
        with client.websocket_connect("/ws?api_key=test-api-key-12345678") as ws:
            client.portal.call(runtime.hub.broadcast, {"type": "ping"})
            validate("ws_event", ws.receive_json())


async def test_slow_queue_isolated():
    hub = WsHub(capacity=1)
    slow, fast = asyncio.Queue(1), asyncio.Queue(1)
    slow_task = asyncio.create_task(asyncio.sleep(100))
    fast_task = asyncio.create_task(asyncio.sleep(100))
    hub.clients = {slow: slow_task, fast: fast_task}
    hub.broadcast({"type": "ping"})
    fast.get_nowait()
    hub.broadcast({"type": "ping"})
    await asyncio.sleep(0)
    assert slow_task.cancelled()
    assert not fast_task.cancelled()
    assert fast.get_nowait() == {"type": "ping"}
    await hub.close()


def test_uvicorn_ws_query_key_redaction():
    record = logging.LogRecord(
        "uvicorn.error",
        logging.INFO,
        "",
        1,
        "WebSocket %s [accepted]",
        ("/ws?api_key=unit-test-sensitive&other=1",),
        None,
    )
    assert RedactApiKey().filter(record)
    assert "unit-test-sensitive" not in record.getMessage()
    assert "[REDACTED]" in record.getMessage()
