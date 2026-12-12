"""Real MQTT/API/WS protocol checks with a synthetic, non-actuating esp32-01."""

import asyncio
import json
import time
from datetime import datetime, timezone

import pytest
import websockets
from test_integration import (
    EVIDENCE,
    client,
    config,
    mqtt,
    online,
    publish,
    until,
    validate_live_plant,
    ws_event,
    wsurl,
)

pytestmark = pytest.mark.integration


async def test_null_sensors_off_correlations_and_offline_watcher(validate):
    cfg = config()
    report = {"input": "synthetic esp32-01 (no actuator), real MQTT/DB/API/WS"}
    async with (
        client(cfg) as api,
        mqtt(cfg, "esp32-01") as device,
        websockets.connect(wsurl(cfg), proxy=None) as ws,
    ):
        assert (await api.get("/openapi.json")).json()["info"]["version"] == "0.4.0"
        await online(device, "esp32-01")
        sample = dict(
            ts=None,
            seq=104000,
            soil_moisture_pct=None,
            soil_raw=None,
            temp_c=None,
            humidity_pct=None,
            light_lux=None,
            pump_on=False,
            fw="probe04",
        )
        await publish(device, "esp32-01", "telemetry", sample)
        event = await ws_event(
            ws,
            lambda e: e["type"] == "reading" and e["plant_id"] == "plant-01" and e["latest"]["seq"] == 104000,
            validate,
        )
        assert event["device_online"] and event["health"]["state"] == "unknown"
        report["online_all_null"] = event
        sample.update(seq=104001, temp_c=100, soil_moisture_pct=-1, humidity_pct=101, light_lux=200001)
        await publish(device, "esp32-01", "telemetry", sample)
        event = await ws_event(
            ws,
            lambda e: e["type"] == "reading" and e["plant_id"] == "plant-01" and e["latest"]["seq"] == 104001,
            validate,
        )
        assert all(
            event["latest"][key] is None
            for key in ("soil_moisture_pct", "temp_c", "humidity_pct", "light_lux")
        )
        report["out_of_range_normalized"] = True
        await publish(device, "esp32-01", "telemetry", {"invalid": "shape"})

        async def get_plant():
            return (await api.get("/api/v1/plants/plant-01")).json()

        await asyncio.sleep(0.3)
        assert (await get_plant())["latest"]["seq"] == 104001

        # Migration 004 orders latest by receipt while preserving the time of measurement.
        previous = (await get_plant())["latest"]
        sample.update(seq=104002, ts=int(time.time()) - 60)
        await publish(device, "esp32-01", "telemetry", sample)
        received = await until(get_plant, lambda p: p["latest"]["seq"] == 104002)
        latest = received["latest"]
        assert datetime.fromisoformat(latest["received_at"]) > datetime.fromisoformat(previous["received_at"])
        assert datetime.fromisoformat(latest["time"]).timestamp() == sample["ts"]
        report["latest_uses_receipt_order"] = True

        async def on():
            await online(device, "esp32-01")
            return await api.post("/api/v1/plants/plant-01/pump", json=dict(action="on", duration_s=10))

        response = await until(on, lambda r: r.status_code == 202, 120)
        on_id = validate("pump_accepted", response.json())["cmd_id"]
        await publish(device, "esp32-01", "cmd/pump/ack", dict(cmd_id=on_id, ts=0, status="accepted"))
        await ws_event(ws, lambda e: e.get("cmd_id") == on_id and e.get("status") == "accepted", validate)
        response = await api.post("/api/v1/plants/plant-01/pump", json={"action": "off"})
        assert response.status_code == 202
        off_id = validate("pump_accepted", response.json())["cmd_id"]
        for cmd_id, ran in ((on_id, 1), (off_id, 0)):
            await publish(
                device,
                "esp32-01",
                "cmd/pump/ack",
                dict(cmd_id=cmd_id, ts=0, status="done", ran_s=ran, stop_reason="off_cmd"),
            )
        for cmd_id in (on_id, off_id):

            async def get_command():
                return (await api.get("/api/v1/pump-commands/" + cmd_id)).json()

            command = await until(get_command, lambda c: c["status"] == "done")
            validate("pump_command_status", command)
            report["on_stopped" if cmd_id == on_id else "off_command"] = command
        # Leave MQTT connected but stop telemetry/status. OfflineWatcher, not LWT,
        # must declare stale liveness and emit a WS event within its next 10s tick.
        started = time.monotonic()
        offline = await ws_event(
            ws,
            lambda e: e["type"] == "device_status" and e["plant_id"] == "plant-01" and not e["online"],
            validate,
            56,
        )
        report["offline_watcher"] = dict(
            event=offline,
            elapsed_s=round(time.monotonic() - started, 3),
            observed_at=datetime.now(timezone.utc).isoformat(),
        )
        plant = await validate_live_plant(api, await get_plant(), validate)
        assert not plant["device_online"] and plant["health"]["state"] == "unknown"
        await publish(device, "esp32-01", "status", {"online": False})
    EVIDENCE.mkdir(exist_ok=True)
    (EVIDENCE / "live-protocol.json").write_text(
        json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8"
    )
