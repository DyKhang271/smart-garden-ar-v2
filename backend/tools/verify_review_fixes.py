"""R4: --dummy-only inside API image; R5: default real telemetry-only host smoke.

The R4 probe never reads infra/.env or sends its API key. R5 uses device auth and
an HTTP header for the real v2 ingest path, with no WebSocket or pump commands.
"""

import argparse
import asyncio
import io
import json
import logging
import runpy
import socket
import sys
from datetime import datetime, timezone
from pathlib import Path
from types import SimpleNamespace
from uuid import uuid4

import aiomqtt
import uvicorn
import websockets
from websockets.exceptions import ConnectionClosed

from app.config import Settings
from app.main import create_app
from app.ws_hub import WsHub


async def dummy_probe():
    key = "review04-dummy-only-key-12345"
    encoded = "".join(f"%{byte:02X}" for byte in key.encode())
    settings = Settings(
        database_url="postgresql+asyncpg://unused/unused", mqtt_backend_password="dummy-only", api_key=key
    )
    hub = WsHub()
    runtime = SimpleNamespace(settings=settings, hub=hub, start=lambda: None, close=hub.close)
    app = create_app(settings, runtime)
    logger = logging.getLogger("uvicorn.error")
    output = io.StringIO()
    logger.setLevel(logging.INFO)
    logger.propagate = False
    logger.addHandler(logging.StreamHandler(output))
    sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    sock.bind(("127.0.0.1", 0))
    port = sock.getsockname()[1]
    server = uvicorn.Server(
        uvicorn.Config(app, log_config=None, access_log=False, lifespan="on", ws="websockets")
    )
    task = asyncio.create_task(server.serve(sockets=[sock]))
    cases = [
        (f"api_key={key}", True),
        (f"api%5Fkey={key}", True),
        (f"api%5Fkey={encoded}", True),
        (f"api_key=wrong&api%5Fkey={encoded}", True),
        (f"api_key={key}&api%5Fkey=wrong", False),
        (f"api%ZZkey={key}", False),
        ("", False),
    ]
    try:
        async with asyncio.timeout(10):
            while not server.started:
                if task.done():
                    await task
                await asyncio.sleep(0.01)
        for query, authorized in cases:
            async with websockets.connect(f"ws://127.0.0.1:{port}/ws?" + query, proxy=None) as ws:
                if authorized:
                    hub.broadcast({"type": "ping"})
                    assert json.loads(await asyncio.wait_for(ws.recv(), 2)) == {"type": "ping"}
                else:
                    try:
                        await asyncio.wait_for(ws.recv(), 2)
                        raise AssertionError("bad dummy key accepted")
                    except ConnectionClosed as closed:
                        assert closed.rcvd.code == 4401
    finally:
        server.should_exit = True
        await asyncio.wait_for(task, 10)
        sock.close()
    logs = output.getvalue()
    assert logs.count("WebSocket /ws") == len(cases)
    assert key not in logs and encoded not in logs and "api_key=" not in logs and "api%5Fkey=" not in logs
    return dict(
        mode="real Uvicorn in rebuilt API image, dummy only, no DB/MQTT",
        cases=len(cases),
        auth_and_4401=True,
        query_omitted=True,
        dummy_key_visible=False,
    )


async def telemetry_probe():
    import httpx
    from dotenv import dotenv_values

    root = Path(__file__).resolve().parents[2]
    cfg = dotenv_values(root / "infra/.env")
    oracle = runpy.run_path(str(root / "scripts/validate_contracts.py"))
    checks = oracle["validators"]()
    device_id = "esp32-01"
    credentials = dict(p.split(":", 1) for p in cfg["MQTT_DEVICE_CREDENTIALS"].split(","))
    sample = json.loads((root / "docs/contracts/fixtures/telemetry.normal.json").read_text())
    sample.update(ts=10**309, seq=uuid4().int % 1000000000, fw="review-r5-synthetic")
    wire = json.dumps(sample)
    assert len(wire.encode()) < 4096
    oracle["validate"]("telemetry", sample, checks)
    async with (
        httpx.AsyncClient(
            base_url="http://127.0.0.1:" + cfg.get("API_PUBLISHED_PORT", "8000"),
            headers={"X-API-Key": cfg["API_KEY"]},
            trust_env=False,
            timeout=5,
        ) as api,
        aiomqtt.Client(
            "127.0.0.1",
            int(cfg.get("MQTT_PUBLISHED_PORT", "1883")),
            username=device_id,
            password=credentials[device_id],
            identifier="phase04-review-r5-" + uuid4().hex[:8],
            keepalive=15,
        ) as device,
    ):
        assert (await api.get("/openapi.json")).json()["info"]["version"] == "0.4.0"
        topic = f"sg/v1/devices/{device_id}/"
        try:
            await device.publish(
                topic + "status",
                json.dumps(dict(online=True, ip="127.0.0.1", rssi=-42, fw="review-r5-synthetic")),
                retain=True,
            )
            await device.publish(topic + "telemetry", wire)
            async with asyncio.timeout(15):
                while True:
                    response = await api.get("/api/v1/plants/plant-01")
                    assert response.status_code == 200
                    plant = response.json()
                    oracle["validate"]("plant_summary", plant, checks)
                    if plant["device_online"] and plant["latest"] and plant["latest"]["seq"] == sample["seq"]:
                        break
                    await asyncio.sleep(0.1)
            age = (
                datetime.now(timezone.utc) - datetime.fromisoformat(plant["latest"]["time"])
            ).total_seconds()
            assert 0 <= age < 10 and plant["health"]["value"] is not None
            return dict(
                mode="real v2 MQTT/DB/REST, synthetic esp32-01, no actuator/WebSocket",
                input_ts="10**309",
                wire_bytes=len(wire.encode()),
                seq=sample["seq"],
                fallback_time=plant["latest"]["time"],
                observed_age_s=round(age, 3),
                health=plant["health"],
                schema_and_semantic_valid=True,
            )
        finally:
            await device.publish(topic + "status", '{"online": false}', retain=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dummy-only", action="store_true")
    args = parser.parse_args()
    if sys.platform == "win32":
        asyncio.set_event_loop_policy(asyncio.WindowsSelectorEventLoopPolicy())
    print(json.dumps(asyncio.run(dummy_probe() if args.dummy_only else telemetry_probe()), indent=2))
