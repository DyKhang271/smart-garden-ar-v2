"""Review R4: real localhost Uvicorn, dummy-only auth, no broker/DB/Docker."""

import asyncio
import io
import json
import logging
import socket
from types import SimpleNamespace

import pytest
import uvicorn
import websockets
from websockets.exceptions import ConnectionClosed

from app.config import Settings
from app.logging_config import RedactApiKey
from app.main import create_app
from app.ws_hub import WsHub

DUMMY_KEY = "review04-dummy-only-key-12345"
ENCODED_VALUE = "".join(f"%{byte:02X}" for byte in DUMMY_KEY.encode())


@pytest.mark.parametrize(
    "query,authorized",
    [
        (f"api_key={DUMMY_KEY}", True),
        (f"api%5Fkey={DUMMY_KEY}", True),
        (f"%61%70%69%5f%6b%65%79={DUMMY_KEY}", True),
        (f"api_key={ENCODED_VALUE}", True),
        (f"api_key=wrong&api%5Fkey={ENCODED_VALUE}", True),
        (f"api_key={DUMMY_KEY}&api%5Fkey=wrong", False),
        (f"api%ZZkey={DUMMY_KEY}", False),
        ("api_key=wrong", False),
        ("", False),
    ],
    ids=[
        "literal",
        "encoded-name",
        "fully-encoded-name",
        "encoded-value",
        "duplicate-valid-last",
        "duplicate-invalid-last",
        "malformed-name",
        "wrong-key",
        "missing-key",
    ],
)
async def test_real_uvicorn_query_not_logged_and_auth_preserved(query, authorized):
    settings = Settings(
        database_url="postgresql+asyncpg://unused/unused",
        mqtt_backend_password="dummy-only",
        api_key=DUMMY_KEY,
    )
    hub = WsHub()
    runtime = SimpleNamespace(settings=settings, hub=hub, start=lambda: None, close=hub.close)
    app = create_app(settings, runtime)
    logger = logging.getLogger("uvicorn.error")
    output = io.StringIO()
    handler = logging.StreamHandler(output)
    old_level = logger.level
    logger.setLevel(logging.INFO)
    logger.addHandler(handler)
    sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    sock.bind(("127.0.0.1", 0))
    port = sock.getsockname()[1]
    config = uvicorn.Config(
        app, host="127.0.0.1", port=port, log_config=None, access_log=False, lifespan="on", ws="websockets"
    )
    server = uvicorn.Server(config)
    task = asyncio.create_task(server.serve(sockets=[sock]))
    try:
        async with asyncio.timeout(10):
            while not server.started:
                if task.done():
                    await task
                    raise AssertionError("dummy Uvicorn server failed to start")
                await asyncio.sleep(0.01)
        suffix = "?" + query if query else ""
        async with websockets.connect(f"ws://127.0.0.1:{port}/ws" + suffix, proxy=None) as ws:
            if authorized:
                hub.broadcast({"type": "ping"})
                assert json.loads(await asyncio.wait_for(ws.recv(), 2)) == {"type": "ping"}
            else:
                with pytest.raises(ConnectionClosed) as closed:
                    await asyncio.wait_for(ws.recv(), 2)
                assert closed.value.rcvd.code == 4401
    finally:
        server.should_exit = True
        await asyncio.wait_for(task, 10)
        sock.close()
        logger.removeHandler(handler)
        logger.setLevel(old_level)
    logs = output.getvalue()
    assert "WebSocket /ws" in logs, "regression must exercise a real handshake log"
    assert DUMMY_KEY not in logs, "dummy credential leaked through Uvicorn handshake log"
    assert ENCODED_VALUE not in logs, "percent-encoded dummy credential leaked"
    if query:
        assert query not in logs, "raw query must be omitted, not selectively decoded"


def test_unformattable_record_discards_input():
    record = logging.LogRecord("uvicorn.error", logging.INFO, "", 1, "bad format %d", (DUMMY_KEY,), None)
    assert RedactApiKey().filter(record)
    assert DUMMY_KEY not in record.getMessage()
