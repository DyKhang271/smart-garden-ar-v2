"""Real v2 HTTP/ORT/DB/MQTT/WS. Sends no pump commands or physical device traffic."""

import io
import json
import time
from datetime import datetime, timezone
from uuid import uuid4

import pytest
import websockets
from conftest import ROOT, oracle
from PIL import Image
from test_integration import client, compose, config, mqtt, online, publish, until, ws_event, wsurl

pytestmark = pytest.mark.integration
EVIDENCE = ROOT / "model-server/evidence"
RELEASE = ROOT / "ml/artifacts/release"


async def test_real_model_diagnosis_and_outage(validate):
    cfg = config()
    # Reference outputs for the default Compose model, independent of the legacy 10-class release.
    certain = dict(
        image="samples/00_tomato_bacterial_spot.jpg", label="tomato_bacterial_spot", confidence=0.964844
    )
    uncertain = dict(
        image="samples/02_tomato_early_blight.jpg", label="tomato_early_blight", confidence=0.485418
    )
    report = dict(input="release sample images + synthetic MQTT esp32-01; no ESP32/relay", requests=[])
    async with (
        client(cfg) as api,
        mqtt(cfg, "esp32-01") as device,
        websockets.connect(wsurl(cfg), proxy=None) as ws,
    ):
        # Ensure we are operating on the intended service before synthetic input.
        assert (await api.get("/openapi.json")).json()["info"]["title"] == "Smart Garden AR API"
        await online(device, "esp32-01")
        sequence = uuid4().int % 1000000000
        await publish(
            device,
            "esp32-01",
            "telemetry",
            dict(
                ts=None,
                seq=sequence,
                soil_moisture_pct=55,
                soil_raw=2300,
                temp_c=25,
                humidity_pct=70,
                light_lux=20000,
                pump_on=False,
                fw="probe-06",
            ),
        )

        async def plant():
            return (await api.get("/api/v1/plants/plant-01")).json()

        initial = await until(
            plant, lambda p: p.get("device_online") and p.get("latest", {}).get("seq") == sequence
        )
        validate("plant_summary", initial, semantic=False)
        try:
            for expected in (certain, uncertain):
                started = time.perf_counter()
                response = await api.post(
                    "/api/v1/plants/plant-01/diagnose",
                    files={
                        "image": (
                            "../../untrusted.jpg",
                            (RELEASE / expected["image"]).read_bytes(),
                            "image/jpeg",
                        )
                    },
                )
                assert response.status_code == 201, response.text
                diagnosis = validate("diagnosis", response.json())
                assert diagnosis["model_version"] == "mnv3s-a4-v1-20261204"
                assert diagnosis["label"] == expected["label"]
                assert abs(diagnosis["confidence"] - expected["confidence"]) <= 1e-3
                assert diagnosis["uncertain"] == (expected["confidence"] < 0.6)
                assert (diagnosis["advice"] is None) == diagnosis["uncertain"]
                event = await ws_event(
                    ws,
                    lambda e: e["type"] == "diagnosis" and e["diagnosis"]["id"] == diagnosis["id"],
                    validate,
                )
                assert event["diagnosis"] == diagnosis
                report["requests"].append(
                    dict(diagnosis=diagnosis, elapsed_ms=(time.perf_counter() - started) * 1000)
                )
            capped = validate("plant_summary", await plant(), semantic=False)
            assert capped["health"]["value"] <= 0.6 and capped["health"]["disease_capped"]
            # Standalone fixture oracle sees only latest diagnosis/time. Supply actual
            # observation time and the earlier confirmed diagnosis for contract §7.3.
            expected_health = oracle.health_oracle(
                capped["latest"],
                datetime.now(timezone.utc).isoformat(),
                capped["latest"]["time"],
                report["requests"][0]["diagnosis"],
                False,
            )
            assert capped["health"] == expected_health
            # Any confirmed disease in 24h caps health even after a newer uncertain result.
            assert capped["last_diagnosis"]["uncertain"] is True
            history_response = await api.get("/api/v1/plants/plant-01/diagnoses?limit=2")
            assert history_response.status_code == 200
            history = history_response.json()
            for value in history:
                validate("diagnosis", value)
            assert [h["id"] for h in history] == [r["diagnosis"]["id"] for r in report["requests"]][::-1]
            report.update(plant_capped=capped, history=history)
            for label in json.loads((ROOT / "docs/contracts/labels.json").read_text()):
                result = await api.get("/api/v1/diseases/" + label)
                assert result.status_code == 200
                validate("disease_kb_entry", result.json())
            for path in ("/api/v1/diseases/unknown", "/api/v1/plants/missing/diagnoses"):
                result = await api.get(path)
                assert result.status_code == 404
                validate("error", result.json())
            for suffix in ("?limit=0", "?limit=101", "?limit=invalid"):
                assert (await api.get("/api/v1/plants/plant-01/diagnoses" + suffix)).status_code == 422
            assert (
                await api.post(
                    "/api/v1/plants/plant-01/diagnose", files={"file": ("a.jpg", b"bad", "image/jpeg")}
                )
            ).status_code == 422

            # Invalid images also count toward the six attempts per plant per minute.
            # Use the other simulated plant for bad inputs so the outage check still reaches the model.
            buf = io.BytesIO()
            Image.new("RGB", (8193, 2)).save(buf, format="PNG")
            for data, media, status in (
                (b"", "image/jpeg", 400),
                (b"corrupt", "image/png", 400),
                (b"x" * (5 * 1024 * 1024 + 1), "image/jpeg", 413),
                (b"not image", "text/plain", 415),
                (buf.getvalue(), "image/png", 400),
            ):
                result = await api.post(
                    "/api/v1/plants/plant-02/diagnose", files={"image": ("a", data, media)}
                )
                assert result.status_code == status
                validate("error", result.json())

            # No dependency on model health for API DB/MQTT routes.
            await compose("stop", "model-server")
            try:
                result = await api.post(
                    "/api/v1/plants/plant-01/diagnose",
                    files={"image": ("a.jpg", (RELEASE / certain["image"]).read_bytes(), "image/jpeg")},
                )
                assert result.status_code == 502 and result.json()["error"]["code"] == "MODEL_UNAVAILABLE"
                validate("error", result.json())
                health = await api.get("/health")
                assert health.status_code == 200
                validate("health_response", health.json())
                assert (await api.get("/api/v1/plants")).status_code == 200
                assert (await api.get("/api/v1/diseases/tomato_healthy")).status_code == 200
                assert (await api.get("/api/v1/plants/plant-01/diagnoses?limit=2")).json() == history
                report["outage"] = dict(diagnose=result.json(), health=health.json(), other_routes_alive=True)
            finally:
                await compose("start", "--wait", "model-server")
            # The two successful records remain in DB as technical evidence, including image_path.
        finally:
            await publish(device, "esp32-01", "status", {"online": False})
    EVIDENCE.mkdir(exist_ok=True)
    (EVIDENCE / "live-diagnosis.json").write_text(
        json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8"
    )
