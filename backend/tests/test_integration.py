"""Live v2 MQTT/Timescale/API/WS tests. No DB writes or mocked network services.

The drying probe reuses simulator.Scenario with 120 simulated seconds/sample,
sent at 1.1 wall seconds, and explicitly labels this accelerated synthetic input.
"""

import asyncio
import json
import os
import random
import subprocess
import time
from datetime import datetime, timezone
from urllib.parse import urlencode
from uuid import uuid4

import aiomqtt
import httpx
import pytest
import websockets
from conftest import ROOT, oracle
from dotenv import dotenv_values
from simulator.scenarios import Scenario

pytestmark = pytest.mark.integration
COMPOSE = [
    "docker",
    "compose",
    "--env-file",
    str(ROOT / "infra/.env"),
    "-f",
    str(ROOT / "infra/docker-compose.yml"),
]
EVIDENCE = ROOT / os.getenv("INTEGRATION_EVIDENCE_DIR", "backend/evidence")


def config():
    values = dotenv_values(ROOT / "infra/.env")
    return values


async def compose(*args):
    result = await asyncio.to_thread(subprocess.run, COMPOSE + list(args), capture_output=True)
    assert result.returncode == 0, "v2 compose operation failed (no credentials printed)"


def mqtt(cfg, device):
    credentials = dict(pair.split(":", 1) for pair in cfg["MQTT_DEVICE_CREDENTIALS"].split(","))
    return aiomqtt.Client(
        "127.0.0.1",
        int(cfg.get("MQTT_PUBLISHED_PORT", 1883)),
        username=device,
        password=credentials[device],
        identifier="phase04-probe-" + device,
        keepalive=15,
        timeout=5,
    )


async def publish(client, device, suffix, body):
    await client.publish(
        f"sg/v1/devices/{device}/{suffix}", json.dumps(body), qos=0, retain=suffix == "status"
    )


async def online(client, device):
    await publish(client, device, "status", dict(online=True, ip="127.0.0.1", rssi=-42, fw="probe-04"))


async def until(fetch, predicate, timeout=15):
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        value = await fetch()
        if predicate(value):
            return value
        # Respect a simulated pump's cooldown rather than exhausting the shared HTTP quota.
        if isinstance(value, httpx.Response) and value.status_code in (409, 429):
            retry = value.json()["error"].get("retry_after_s")
            if retry:
                await asyncio.sleep(min(retry, max(0, deadline - time.monotonic())))
                continue
        await asyncio.sleep(0.6)
    raise AssertionError("live state did not reach expected predicate before deadline")


async def ws_event(ws, predicate, validate, timeout=15):
    async with asyncio.timeout(timeout):
        while True:
            event = json.loads(await ws.recv())
            validate("ws_event", event)
            if predicate(event):
                return event


async def validate_live_plant(api, value, validate):
    """A live summary can be capped by an older diagnosis absent from last_diagnosis."""
    validate("plant_summary", value, semantic=False)
    response = await api.get(f"/api/v1/plants/{value['id']}/diagnoses?limit=100")
    assert response.status_code == 200
    history = response.json()
    if value["last_diagnosis"]:
        # Only the full record carries the model version needed for its threshold.
        validate("diagnosis", history[0])
        assert value["last_diagnosis"] == {k: history[0][k] for k in value["last_diagnosis"]}
    else:
        assert not history
    if value["latest"] is None:
        assert value["health"]["value"] is None and value["health"]["state"] == "unknown"
        return value
    now = datetime.now(timezone.utc)
    disease = next(
        (
            d
            for d in history
            if not d["uncertain"]
            and d["label"] != "tomato_healthy"
            and 0 <= (now - datetime.fromisoformat(d["created_at"])).total_seconds() <= 86400
        ),
        None,
    )
    # Online is authoritative; latest telemetry and device.last_seen can have different times.
    expected = oracle.health_oracle(
        value["latest"], now.isoformat(), now.isoformat(), disease, not value["device_online"]
    )
    assert value["health"] == expected
    return value


def client(cfg):
    return httpx.AsyncClient(
        base_url="http://127.0.0.1:" + cfg.get("API_PUBLISHED_PORT", "8000"),
        headers={"X-API-Key": cfg["API_KEY"]},
        timeout=10,
        trust_env=False,
    )


def wsurl(cfg):
    return (
        "ws://127.0.0.1:"
        + cfg.get("API_PUBLISHED_PORT", "8000")
        + "/ws?"
        + urlencode({"api_key": cfg["API_KEY"]})
    )


async def test_simulator_rest_ws_pump_offline(validate):
    cfg = config()
    await compose("--profile", "sim", "up", "-d", "simulator")
    EVIDENCE.mkdir(exist_ok=True)
    report = {"input": "real v2 simulator esp32-02, telemetry interval10s; no ESP32"}
    async with client(cfg) as api:
        # Guard against accidentally reaching a different project on a busy host port.
        assert (await api.get("/openapi.json")).json()["info"]["version"] == "0.4.0"
    async with client(cfg) as api, websockets.connect(wsurl(cfg), proxy=None) as ws:

        async def get(path):
            response = await api.get(path)
            assert response.status_code == 200
            return response.json()

        validate("health_response", await get("/health"))
        await asyncio.sleep(25)
        plant = validate("plant_summary", await get("/api/v1/plants/plant-02"))
        assert plant["device_online"] and plant["latest"] and plant["health"]["value"] is not None
        all_plants = validate("plant_list", await get("/api/v1/plants"), semantic=False)
        assert len({p["id"] for p in all_plants}) == len(all_plants)
        for value in all_plants:
            await validate_live_plant(api, value, validate)
        for bucket in ("raw", "1m", "5m", "15m", "1h"):
            validate("readings", await get("/api/v1/plants/plant-02/readings?bucket=" + bucket))
        for path in ("/api/v1/plants/missing", "/api/v1/pump-commands/" + str(uuid4())):
            response = await api.get(path)
            assert response.status_code == 404
            validate("error", response.json())
        for query in (
            "bucket=invalid",
            "from=2026-01-01T00:00:00Z&to=2025-01-01T00:00:00Z",
            "from=2026-01-01T00:00:00",
        ):
            response = await api.get("/api/v1/plants/plant-02/readings?" + query)
            assert response.status_code == 422
            validate("error", response.json())

        # Previous test runs may have left a legitimate cooldown: wait, never delete data.
        async def request_on():
            return await api.post("/api/v1/plants/plant-02/pump", json=dict(action="on", duration_s=3))

        response = await until(request_on, lambda r: r.status_code == 202, timeout=120)
        sent = validate("pump_accepted", response.json())
        accepted = await ws_event(
            ws, lambda e: e.get("cmd_id") == sent["cmd_id"] and e.get("status") == "accepted", validate
        )
        busy = await api.post("/api/v1/plants/plant-02/pump", json=dict(action="on", duration_s=1))
        assert busy.status_code == 409 and busy.json()["error"]["code"] == "PUMP_BUSY"
        validate("error", busy.json())
        done = await ws_event(
            ws, lambda e: e.get("cmd_id") == sent["cmd_id"] and e.get("status") == "done", validate
        )
        assert done["stop_reason"] == "completed"
        state = validate("pump_command_status", await get("/api/v1/pump-commands/" + sent["cmd_id"]))
        assert state["ran_s"] == 3
        cooldown = await request_on()
        assert cooldown.status_code == 409 and cooldown.json()["error"]["code"] == "PUMP_COOLDOWN"
        validate("error", cooldown.json())
        off = await api.post("/api/v1/plants/plant-02/pump", json=dict(action="off"))
        assert off.status_code == 202
        off_id = validate("pump_accepted", off.json())["cmd_id"]
        await ws_event(ws, lambda e: e.get("cmd_id") == off_id and e.get("status") == "done", validate)
        validate("pump_command_status", await get("/api/v1/pump-commands/" + off_id))
        report.update(command=state, accepted=accepted, done=done, cooldown=cooldown.json())
        try:
            started = time.monotonic()
            await compose("--profile", "sim", "stop", "simulator")
            offline = await ws_event(
                ws,
                lambda e: e["type"] == "device_status"
                and e.get("plant_id") == "plant-02"
                and not e["online"],
                validate,
                50,
            )
            report.update(offline=offline, offline_elapsed_s=round(time.monotonic() - started, 3))
            plant = validate("plant_summary", await get("/api/v1/plants/plant-02"))
            assert not plant["device_online"] and plant["health"]["state"] == "unknown"
            validate("alerts", await get("/api/v1/plants/plant-02/alerts?open=true"))
            response = await request_on()
            assert response.status_code == 503
            validate("error", response.json())
        finally:
            await compose("--profile", "sim", "start", "simulator")
    (EVIDENCE / "live-simulator.json").write_text(
        json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8"
    )


@pytest.fixture
async def stopped_simulator():
    await compose("--profile", "sim", "stop", "simulator")
    try:
        yield
    finally:
        await compose("--profile", "sim", "start", "simulator")


async def test_accelerated_drying_and_ack_boundaries(validate, stopped_simulator):
    cfg = config()
    report = {
        "input": "synthetic esp32-02 using simulator.Scenario(drying), no ESP32",
        "simulated_step_s": 120,
        "wall_interval_s": 1.1,
        "transitions": [],
    }
    async with client(cfg) as api, mqtt(cfg, "esp32-02") as device, mqtt(cfg, "esp32-01") as other:
        assert (await api.get("/openapi.json")).json()["info"]["version"] == "0.4.0"
        await online(device, "esp32-02")
        scenario = Scenario("drying", random.Random(4))
        seq_base = uuid4().int % 1000000000
        last_state = None
        for seq in range(29):
            body = scenario.sample(time.time(), seq_base + seq, False)
            await publish(device, "esp32-02", "telemetry", body)

            async def get_plant():
                return (await api.get("/api/v1/plants/plant-02")).json()

            plant = await until(
                get_plant,
                lambda p: p.get("device_online") and p.get("latest") and p["latest"]["seq"] == seq_base + seq,
            )
            validate("plant_summary", plant)
            if plant["health"]["state"] != last_state:
                last_state = plant["health"]["state"]
                report["transitions"].append(
                    dict(
                        received_at=datetime.now(timezone.utc).isoformat(),
                        seq=seq,
                        soil=body["soil_moisture_pct"],
                        health=plant["health"],
                    )
                )
            scenario.advance(120)
            await asyncio.sleep(1.1)
        states = [t["health"]["state"] for t in report["transitions"]]
        assert states[:2] == ["healthy", "warning"]
        report["drying_only_states"] = states
        if "critical" not in states:
            # With daytime temp/light=1, drying alone bottoms out at .5 per contract.
            # Explicitly compose the existing hot scenario for a separate critical probe.
            hot = Scenario("hot", random.Random(4))
            hot.advance(200)
            body = hot.sample(time.time(), seq_base + 29, False)
            body["soil_moisture_pct"] = 0.0
            body["soil_raw"] = 3200
            await publish(device, "esp32-02", "telemetry", body)
            plant = await until(get_plant, lambda p: p.get("latest") and p["latest"]["seq"] == seq_base + 29)
            validate("plant_summary", plant)
            assert plant["health"]["state"] == "critical"
            report["separate_dry_hot_critical"] = plant
        alerts = (await api.get("/api/v1/plants/plant-02/alerts")).json()
        validate("alerts", alerts)
        assert len([a for a in alerts if a["kind"] == "soil_dry"]) == 1

        # No actuator consumes this synthetic device's commands: exercise ACK loss/timeouts.
        async def request_on():
            await online(device, "esp32-02")
            return await api.post("/api/v1/plants/plant-02/pump", json=dict(action="on", duration_s=1))

        response = await until(request_on, lambda r: r.status_code == 202, timeout=120)
        cmd_id = validate("pump_accepted", response.json())["cmd_id"]

        async def get_command():
            return (await api.get("/api/v1/pump-commands/" + cmd_id)).json()

        spoof = dict(cmd_id=cmd_id, ts=0, status="done", ran_s=0, stop_reason="completed")
        await publish(other, "esp32-01", "cmd/pump/ack", spoof)
        await asyncio.sleep(0.3)
        assert (await get_command())["status"] == "sent"
        busy = await request_on()
        assert busy.status_code == 409 and busy.json()["error"]["code"] == "PUMP_BUSY"
        validate("error", busy.json())
        off = await api.post("/api/v1/plants/plant-02/pump", json=dict(action="off"))
        assert off.status_code == 202
        off_id = validate("pump_accepted", off.json())["cmd_id"]
        await publish(
            device,
            "esp32-02",
            "cmd/pump/ack",
            dict(cmd_id=off_id, ts=0, status="done", ran_s=0, stop_reason="off_cmd"),
        )
        timeout = await until(get_command, lambda p: p["status"] == "timeout", 8)
        validate("pump_command_status", timeout)
        await publish(device, "esp32-02", "cmd/pump/ack", dict(cmd_id=cmd_id, ts=0, status="accepted"))
        await asyncio.sleep(0.3)
        assert (await get_command())["status"] == "timeout"
        cooldown = await request_on()
        assert cooldown.status_code == 409 and cooldown.json()["error"]["code"] == "PUMP_COOLDOWN"
        validate("error", cooldown.json())
        # Late actual done, overrun vs requested1s, ts0, then duplicate/reordered accepted.
        done = dict(cmd_id=cmd_id, ts=0, status="done", ran_s=4, stop_reason="mqtt_lost")
        await publish(device, "esp32-02", "cmd/pump/ack", done)
        actual = await until(get_command, lambda p: p["status"] == "done")
        validate("pump_command_status", actual)
        for body in (done, dict(cmd_id=cmd_id, ts=0, status="accepted")):
            await publish(device, "esp32-02", "cmd/pump/ack", body)
        await asyncio.sleep(0.3)
        assert await get_command() == actual
        assert (
            abs((datetime.now(timezone.utc) - datetime.fromisoformat(actual["done_at"])).total_seconds()) < 5
        )
        report.update(
            command=actual,
            timeout=timeout,
            cooldown_after_timeout=cooldown.json(),
            spoof_ignored=True,
            late_ack_ignored=True,
            duplicates_idempotent=True,
        )
        await publish(device, "esp32-02", "status", {"online": False})
    EVIDENCE.mkdir(exist_ok=True)
    (EVIDENCE / "live-boundaries-drying.json").write_text(
        json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8"
    )
