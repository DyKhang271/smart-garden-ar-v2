"""Real PostgreSQL isolated schema; no MQTT, model server or production database."""

import asyncio
import hashlib
import io
import json
import os
import re
import zlib
from collections import defaultdict
from datetime import datetime, timedelta, timezone
from itertools import combinations
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import AsyncMock, Mock
from urllib.parse import urlparse
from uuid import uuid4

import asyncpg
import httpx
import pytest
from PIL import Image, ImageChops, PngImagePlugin
from sqlalchemy import event
from unity.tools.generate_markers import render_seed

from app import alerts, plant_service, pump_service
from app.config import Settings
from app.db import Database, iso, utcnow
from app.main import create_app
from app.markers import EDGE, monochrome_target, print_pdf, target_png
from app.mqtt_service import MqttService, ReceiptQueue
from app.plant_service import create_plant
from app.pump_service import PumpService
from app.schemas import Accepted, Done, PlantCreate

ROOT = Path(__file__).resolve().parents[2]
MIGRATION = (ROOT / "infra/db/init/003_self_service_plants.sql").read_text()
DSN = os.getenv("SELF_SERVICE_TEST_DSN")


@pytest.fixture
async def api(request):
    if not DSN:
        pytest.skip("Set SELF_SERVICE_TEST_DSN to the dedicated task PostgreSQL database")
    parsed = urlparse(DSN)
    assert parsed.hostname in ("127.0.0.1", "localhost", "::1") and parsed.path.startswith(
        "/sg_selfserve_"
    ), "Refuse any non-task database"
    schema = "author_" + uuid4().hex
    connection = await asyncpg.connect(DSN)
    await connection.execute(f'CREATE SCHEMA "{schema}"; SET search_path TO "{schema}"')
    legacy = (ROOT / "infra/db/init/001_schema.sql").read_text()
    legacy = "\n".join(
        line
        for line in legacy.splitlines()
        if "CREATE EXTENSION" not in line and "create_hypertable" not in line
    )
    await connection.execute(legacy)
    await connection.execute((ROOT / "infra/db/init/002_seed.sql").read_text())
    # A PostgreSQL equivalent for the fixed interval bins used by the history API.
    await connection.execute(
        "CREATE FUNCTION time_bucket(interval, timestamptz) RETURNS timestamptz "
        "LANGUAGE sql IMMUTABLE AS $$ SELECT date_bin($1, $2, TIMESTAMPTZ '2000-01-03 00:00:00Z') $$"
    )
    settings = Settings(
        database_url=DSN.replace("postgresql://", "postgresql+asyncpg://"),
        mqtt_backend_password="test-only",
        api_key="selfserve-test-key-8408",
    )
    db = Database(settings.database_url.get_secret_value())

    @event.listens_for(db.engine.sync_engine, "connect")
    def configure_session(connection, _record):
        connection.run_async(lambda driver: driver.execute(f'SET search_path TO "{schema}"'))

    migration_stage = getattr(request, "param", None)
    if migration_stage in ("before_receipt", "before_pump_binding"):
        await connection.execute(MIGRATION)
        if migration_stage == "before_pump_binding":
            await connection.execute((ROOT / "infra/db/init/004_reading_receipt.sql").read_text())
    else:
        await db.migrate()
    rt = SimpleNamespace(
        settings=settings,
        now=utcnow,
        db=db,
        locks=defaultdict(asyncio.Lock),
        mqtt=SimpleNamespace(publish=AsyncMock(), connected=False),
        hub=SimpleNamespace(broadcast=lambda _: None),
    )
    rt.pump = PumpService(rt)
    app = create_app(settings)
    app.state.runtime = rt
    try:
        async with httpx.AsyncClient(
            transport=httpx.ASGITransport(app=app),
            base_url="http://test",
            headers={"X-API-Key": settings.api_key.get_secret_value()},
        ) as client:
            yield client, rt, connection
    finally:
        await db.engine.dispose()
        await connection.execute(f'DROP SCHEMA "{schema}" CASCADE')
        await connection.close()
    rt.mqtt.publish.assert_not_called()


def body(name="Cây ban công", device=None, request=None):
    return dict(name=name, device_id=device, request_id=request or str(uuid4()), map=dict(x=0.3, y=0.4))


async def test_create_edit_delete_persist_no_reuse(api, validate):
    client, rt, conn = api
    payload = body()
    r = await client.post("/api/v1/plants", json=payload)
    assert r.status_code == 201, r.text
    p = validate("plant_summary", r.json())
    assert p["id"] == "plant-03" and p["device_id"] is None
    assert p["latest"] is None and p["device_online"] is False and p["health"]["state"] == "unknown"
    assert (await client.post("/api/v1/plants", json=payload)).json()["id"] == p["id"]
    rename = {k: v for k, v in body("Tên mới dài và có tiếng Việt").items() if k != "request_id"}
    assert (await client.put("/api/v1/plants/plant-03", json=rename)).status_code == 200
    assert (await client.get("/api/v1/plants/plant-03")).json()["name"] == rename["name"]
    assert (await client.delete("/api/v1/plants/plant-03")).status_code == 200
    assert (await client.get("/api/v1/plants/plant-03")).status_code == 404
    assert await conn.fetchval("SELECT archived_at IS NOT NULL FROM plants WHERE id='plant-03'")
    assert (await client.post("/api/v1/plants", json=body())).json()["id"] == "plant-04"
    assert (await client.post("/api/v1/plants", json=payload)).status_code == 409
    assert (
        await client.post("/api/v1/plants/plant-04/pump", json={"action": "on", "duration_s": 1})
    ).status_code == 503


@pytest.mark.parametrize(
    "payload",
    [
        body(" "),
        body("x" * 81),
        body("bad\nname"),
        body(device="../../bad"),
        {**body(), "request_id": "bad"},
        {**body(), "map": {"x": 2, "y": 0.5}},
        {**body(), "species": "fake"},
    ],
)
async def test_validation(api, payload):
    client, _, _ = api
    assert (await client.post("/api/v1/plants", json=payload)).status_code == 422


async def test_known_device_binding_and_release_after_archive(api):
    client, _, conn = api
    assert (await client.post("/api/v1/plants", json=body(device="unknown-99"))).status_code == 422
    assert (await client.post("/api/v1/plants", json=body(device="esp32-01"))).status_code == 409
    await conn.execute("INSERT INTO devices(id) VALUES('known-03')")
    assert (await client.get("/api/v1/devices/available")).json() == [{"id": "known-03"}]
    p = (await client.post("/api/v1/plants", json=body(device="known-03"))).json()
    assert (await client.delete("/api/v1/plants/" + p["id"])).status_code == 200
    assert (await client.post("/api/v1/plants", json=body(device="known-03"))).status_code == 201


async def test_authentication_new_routes(api):
    client, _, _ = api
    for method, path in (
        ("POST", "/plants"),
        ("PUT", "/plants/plant-01"),
        ("DELETE", "/plants/plant-01"),
        ("GET", "/plants/plant-01/marker"),
        ("GET", "/devices/available"),
    ):
        assert (
            await client.request(
                method,
                "/api/v1" + path,
                headers={"X-API-Key": "invalid"},
                json=body() if method in ("POST", "PUT") else None,
            )
        ).status_code == 401


async def test_sequence_99_to_100_migration_repeat_and_concurrent_idempotency(api):
    client, rt, conn = api
    await conn.execute(
        "INSERT INTO plants(id,name,species,marker_id) VALUES('plant-99','Old','tomato','pot-99')"
    )
    await conn.execute(MIGRATION)
    await conn.execute(MIGRATION)
    payload = PlantCreate.model_validate(body())
    results = await asyncio.gather(*(create_plant(rt, payload) for _ in range(8)))
    assert {p["id"] for p in results} == {"plant-100"}
    more = await asyncio.gather(*(create_plant(rt, PlantCreate.model_validate(body())) for _ in range(6)))
    assert len({p["id"] for p in more}) == 6
    await conn.execute(MIGRATION)
    assert (await client.post("/api/v1/plants", json=body())).json()["id"] == "plant-107"


@pytest.mark.parametrize("status", ["sent", "accepted", "timeout"])
async def test_delete_and_rebind_block_uncertain_pump(api, status):
    client, rt, conn = api
    await conn.execute(
        "INSERT INTO pump_commands(id,plant_id,device_id,action,duration_s,status) "
        "VALUES($1,'plant-01','esp32-01','on',5,$2)",
        uuid4(),
        status,
    )
    assert (await client.delete("/api/v1/plants/plant-01")).json()["error"]["code"] == "PUMP_NOT_STOPPED"
    edit = {k: v for k, v in body().items() if k != "request_id"}
    assert (await client.put("/api/v1/plants/plant-01", json=edit)).status_code == 409
    assert (await client.get("/api/v1/plants/plant-01")).status_code == 200
    # Pure DB simulation of a later confirmed STOP; never publishes a command.
    await conn.execute("UPDATE pump_commands SET status='done', done_at=now() WHERE plant_id='plant-01'")
    assert (await client.delete("/api/v1/plants/plant-01")).status_code == 200


async def test_marker_pixels_persist_and_archive_keeps_history(api):
    client, rt, conn = api
    p = (await client.post("/api/v1/plants", json=body())).json()
    response = await client.get(f"/api/v1/plants/{p['id']}/marker")
    assert response.headers["Content-Disposition"] == 'attachment; filename="pot-03.png"'
    original = response.content
    assert original == await conn.fetchval("SELECT marker_png FROM plants WHERE id=$1", p["id"])
    assert original == target_png("pot-03")
    renamed = {k: v for k, v in body("Đổi tên").items() if k != "request_id"}
    await client.put(f"/api/v1/plants/{p['id']}", json=renamed)
    assert (await client.get(f"/api/v1/plants/{p['id']}/marker")).content == original
    for marker in ("pot-01", "pot-02"):
        assert (
            target_png(marker)
            == (ROOT / f"unity/SmartGardenAR/Assets/_Project/Resources/Markers/{marker}.png").read_bytes()
        )
    pdf = await client.get(f"/api/v1/plants/{p['id']}/marker?format=pdf")
    assert pdf.headers["Content-Disposition"] == 'attachment; filename="pot-03.pdf"'
    assert_pdf_pixels(pdf.content, Image.open(io.BytesIO(original)))


async def test_default_marker_reissue_keeps_binding_and_persisted_legacy_bytes(api):
    client, _, conn = api
    for number in (1, 2):
        plant_id = f"plant-{number:02d}"
        marker_id = f"pot-{number:02d}"
        legacy = (ROOT / f"unity/test-fixtures/markers/retired/{marker_id}.png").read_bytes()
        path = f"/api/v1/plants/{plant_id}"
        before = (await client.get(path)).json()
        await conn.execute("UPDATE plants SET marker_png=$2 WHERE id=$1", plant_id, legacy)
        canonical = target_png(marker_id)
        response = await client.get(path + "/marker")
        assert response.status_code == 200 and response.content == canonical
        assert response.headers["Content-Disposition"] == f'attachment; filename="{marker_id}.png"'
        assert response.content != legacy
        pdf = await client.get(path + "/marker?format=pdf")
        assert pdf.status_code == 200
        assert_pdf_pixels(pdf.content, Image.open(io.BytesIO(canonical)))
        assert await conn.fetchval("SELECT marker_png FROM plants WHERE id=$1", plant_id) == legacy
        after = (await client.get(path)).json()
        assert (after["id"], after["marker_id"], after["name"], after["device_id"]) == (
            before["id"], before["marker_id"], before["name"], before["device_id"],
        )
        assert after["marker_id"] == marker_id
        await conn.execute("UPDATE plants SET marker_png=NULL WHERE id=$1", plant_id)
        assert (await client.get(path + "/marker")).content == canonical


def test_default_pngs_match_bundled_bytes_and_the_default_marker_renderer():
    resources = ROOT / "unity/SmartGardenAR/Assets/_Project/Resources/Markers"
    images = []
    for marker_id in ("pot-01", "pot-02"):
        png = target_png(marker_id)
        assert (resources / "Issued" / f"{marker_id}.bytes").read_bytes() == png
        assert (resources / f"{marker_id}.png").read_bytes() == png
        with Image.open(io.BytesIO(png)) as image:
            assert image.mode == "RGB" and image.size == (EDGE, EDGE)
            assert abs(image.width / image.info["dpi"][0] * 25.4 - 80) < 0.01
            assert {color for _, color in image.getcolors(maxcolors=2)} == {(0, 0, 0), (255, 255, 255)}
            assert image.tobytes() == render_seed(marker_id).tobytes()
            gray = image.convert("L")
            strips = (
                (0, 0, EDGE, 18),
                (0, EDGE - 18, EDGE, EDGE),
                (0, 0, 18, EDGE),
                (EDGE - 18, 0, EDGE, EDGE),
            )
            assert all(gray.crop(strip).getextrema() == (255, 255) for strip in strips)
            images.append(gray)
    live_fixtures = Path(__file__).parent / "fixtures/markers/issued-v1"
    for marker_id in ("pot-03", "pot-04"):
        with Image.open(live_fixtures / f"{marker_id}.png") as issued:
            assert issued.convert("RGB").tobytes() == monochrome_target(marker_id).tobytes()
            images.append(issued.convert("L"))
    for first, second in combinations(images, 2):
        assert ImageChops.difference(first, second).histogram()[255] / EDGE**2 > 0.25


async def test_legacy_marker_bytes_and_null_fallback_are_preserved(api):
    client, _, conn = api
    legacy = target_png("pot-73", monochrome=False)
    tagged = io.BytesIO()
    info = PngImagePlugin.PngInfo()
    info.add_text("provenance", "previously issued")
    Image.open(io.BytesIO(legacy)).save(tagged, format="PNG", pnginfo=info)
    await conn.execute(
        "INSERT INTO plants(id,name,species,marker_id,marker_png) "
        "VALUES('plant-73','Old','tomato','pot-73',$1)",
        tagged.getvalue(),
    )
    route = "/api/v1/plants/plant-73/marker"
    assert (await client.get(route)).content == tagged.getvalue()
    assert_pdf_pixels((await client.get(route + "?format=pdf")).content, Image.open(io.BytesIO(legacy)))
    await conn.execute("UPDATE plants SET marker_png=NULL WHERE id='plant-73'")
    assert (await client.get(route)).content == legacy
    assert legacy != target_png("pot-73")


def assert_pdf_pixels(pdf, image):
    assert pdf.startswith(b"%PDF-1.4")
    target = re.search(
        rb"4 0 obj\n<< /Type /XObject /Subtype /Image /Width (\d+) /Height (\d+) "
        rb"/ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length (\d+) >>\nstream\n",
        pdf,
    )
    width, height, size = (int(value) for value in target.groups())
    assert (width, height) == image.size
    assert zlib.decompress(pdf[target.end() : target.end() + size]) == image.convert("RGB").tobytes()
    transform = re.search(rb"q ([\d.]+) 0 0 ([\d.]+) 184 350 cm /Target Do Q", pdf)
    side_x, side_y = (float(value) for value in transform.groups())
    assert side_x == pytest.approx(80 / 25.4 * 72) and side_y == pytest.approx(side_x)
    marks = re.findall(rb"([\d.]+) ([\d.]+) m ([\d.]+) ([\d.]+) l S", pdf)
    assert len(marks) == 8
    for mark in marks:
        x1, y1, x2, y2 = (float(value) for value in mark)
        assert (max(x1, x2) < 184 or min(x1, x2) > 184 + side_x) or (
            max(y1, y2) < 350 or min(y1, y2) > 350 + side_y
        )


def test_marker_deterministic_unique_binary_and_80mm():
    images = []
    for number in (3, 4, 17, 37, 99, 100, 101, 1000):
        marker = f"pot-{number:02d}"
        png = target_png(marker)
        assert hashlib.sha256(png).digest() == hashlib.sha256(target_png(marker)).digest()
        image = Image.open(io.BytesIO(png))
        assert image.mode == "RGB" and image.size == (945, 945)
        assert abs(image.width / image.info["dpi"][0] * 25.4 - 80) < 0.01
        gray = image.convert("L")
        assert {color for _, color in image.getcolors(maxcolors=2)} == {(0, 0, 0), (255, 255, 255)}
        for threshold in (64, 128, 192):
            mono = gray.point([0] * threshold + [255] * (256 - threshold))
            assert ImageChops.difference(mono, gray).getbbox() is None
        for x in (0, 472):
            for y in (0, 472):
                quadrant = gray.crop((x, y, x + 472, y + 472))
                black = quadrant.histogram()[0] / 472**2
                assert 0.12 < black < 0.65
        images.append(gray)
        pdf = print_pdf(SimpleNamespace(name="Cà chua", id=f"plant-{number:02d}", marker_id=marker), png)
        assert_pdf_pixels(pdf, image)
    for a, b in combinations(images, 2):
        assert ImageChops.difference(a, b).histogram()[255] / 945**2 > 0.25


async def test_new_binding_does_not_inherit_old_readings(api):
    client, _, conn = api
    await conn.execute(
        "INSERT INTO readings(time,device_id,pump_on,soil_moisture_pct) "
        "VALUES(now()-interval '1 hour','esp32-01',false,51)"
    )
    assert (await client.delete("/api/v1/plants/plant-01")).status_code == 200
    p = (await client.post("/api/v1/plants", json=body(device="esp32-01"))).json()
    assert p["latest"] is None and p["health"]["value"] is None
    history = await client.get(f"/api/v1/plants/{p['id']}/readings?bucket=raw")
    assert history.status_code == 200 and history.json()["points"] == []
    assert await conn.fetchval("SELECT count(*) FROM readings") == 1


async def test_archive_wins_queued_on_under_same_device_lock(api):
    client, rt, _ = api
    lock = rt.locks["esp32-01"]
    await lock.acquire()
    archive = asyncio.create_task(client.delete("/api/v1/plants/plant-01"))
    await asyncio.sleep(0.05)
    queued_on = asyncio.create_task(
        client.post("/api/v1/plants/plant-01/pump", json={"action": "on", "duration_s": 1})
    )
    await asyncio.sleep(0.05)
    lock.release()
    assert (await archive).status_code == 200
    assert (await queued_on).status_code in (404, 409)


def telemetry_payload(seq, soil, pump_on=False, ts=None):
    return json.dumps(
        dict(
            ts=ts,
            seq=seq,
            soil_moisture_pct=soil,
            soil_raw=None,
            temp_c=25,
            humidity_pct=60,
            light_lux=10000,
            pump_on=pump_on,
            fw="test",
        )
    ).encode()


async def telemetry(mqtt, device, seq, soil, pump_on=False, ts=None):
    await mqtt.handle(f"sg/v1/devices/{device}/telemetry", telemetry_payload(seq, soil, pump_on, ts))


async def bind(client, plant_id, device):
    payload = body(device=device)
    del payload["request_id"]
    result = await client.put(f"/api/v1/plants/{plant_id}", json=payload)
    assert result.status_code == 200, result.text
    return result.json()


def binding_of(profile):
    return {key: profile[key] for key in ("device_id", "device_bound_at")}


@pytest.mark.parametrize("changed_to", ["known-b", "esp32-01", None])
async def test_manual_on_requires_the_binding_confirmed_before_post(api, validate, changed_to, monkeypatch):
    client, rt, conn = api
    rt.mqtt.connected = True
    rt.hub.broadcast = Mock()
    await conn.execute("UPDATE devices SET online=true,last_seen=now() WHERE id='esp32-01'")
    await conn.execute("INSERT INTO devices(id,online,last_seen) VALUES('known-b',true,now())")
    # Even if the server clock does not advance, a same-device rebind invalidates its old token.
    fixed_time = utcnow()
    monkeypatch.setattr(plant_service, "utcnow", lambda: fixed_time)
    plant_id = "plant-01"
    route = f"/api/v1/plants/{plant_id}/pump"
    if changed_to == "esp32-01":
        await bind(client, plant_id, None)
        original = await bind(client, plant_id, "esp32-01")
        await bind(client, plant_id, None)
    else:
        original = (await client.get(f"/api/v1/plants/{plant_id}")).json()
    rebound = await bind(client, plant_id, changed_to)
    assert rebound["device_bound_at"] != original["device_bound_at"]
    request = {"action": "on", "duration_s": 1, "expected_binding": binding_of(original)}
    stale = await client.post(route, json=request)
    assert stale.status_code == 409 and stale.json()["error"]["code"] == "PLANT_CHANGED"
    rt.hub.broadcast.assert_not_called()
    rt.mqtt.publish.assert_not_awaited()
    assert await conn.fetchval("SELECT count(*) FROM pump_commands") == 0

    if changed_to is not None:
        current = binding_of(rebound)
        accepted = await client.post(route, json={**request, "expected_binding": current})
        assert accepted.status_code == 202, accepted.text
        response = validate("pump_accepted", accepted.json())
        assert response["binding"] == current
        rt.mqtt.publish.assert_awaited_once_with(
            changed_to, {"action": "on", "duration_s": 1, "cmd_id": response["cmd_id"]}
        )
        assert validate("ws_event", rt.hub.broadcast.call_args.args[0])["binding"] == current
        ack_at = utcnow()
        await rt.pump.on_ack(changed_to, Accepted(cmd_id=response["cmd_id"], ts=0, status="accepted"),
                             received_at=ack_at)
        ack = validate("ws_event", rt.hub.broadcast.call_args.args[0])
        assert ack["binding"] == current and ack["acked_at"] == iso(ack_at) and ack["done_at"] is None
        rt.mqtt.publish.reset_mock()


@pytest.mark.parametrize("send_confirmation", [False, True])
async def test_unchanged_seed_accepts_manual_on_with_legacy_or_explicit_null_binding(api, send_confirmation):
    client, rt, conn = api
    rt.mqtt.connected = True
    await conn.execute("UPDATE devices SET online=true,last_seen=now() WHERE id='esp32-01'")
    seed = {"device_id": "esp32-01", "device_bound_at": None}
    payload = {"action": "on", "duration_s": 1}
    if send_confirmation:
        payload["expected_binding"] = seed
    response = await client.post("/api/v1/plants/plant-01/pump", json=payload)
    assert response.status_code == 202 and response.json()["binding"] == seed
    rt.mqtt.publish.assert_awaited_once()
    rt.mqtt.publish.reset_mock()


async def test_missing_manual_on_token_fails_after_rebind_but_stop_bypasses_guards(api):
    client, rt, conn = api
    rt.mqtt.connected = True
    await conn.execute("INSERT INTO devices(id,online,last_seen) VALUES('known-b',true,now())")
    rebound = await bind(client, "plant-01", "known-b")
    route = "/api/v1/plants/plant-01/pump"
    omitted = await client.post(route, json={"action": "on", "duration_s": 1})
    assert omitted.status_code == 409 and omitted.json()["error"]["code"] == "PLANT_CHANGED"
    assert await conn.fetchval("SELECT count(*) FROM pump_commands") == 0
    await conn.executemany(
        "INSERT INTO pump_commands(id,plant_id,device_id,action,duration_s,status,done_at) "
        "VALUES($1,'plant-01','known-b','on',5,$2,$3)",
        [(uuid4(), "accepted", None), (uuid4(), "done", utcnow())],
    )
    off = await client.post(route, json={"action": "off"})
    assert off.status_code == 202 and off.json()["binding"] == binding_of(rebound)
    rt.mqtt.publish.assert_awaited_once_with("known-b", {"action": "off", "cmd_id": off.json()["cmd_id"]})
    rt.mqtt.publish.reset_mock()


@pytest.mark.parametrize("changed_to", ["known-b", "esp32-01"])
async def test_manual_on_revalidates_after_transaction_read_under_independent_runtime_locks(
    api, changed_to, monkeypatch
):
    editor, rt, conn = api
    await conn.execute("UPDATE devices SET online=true,last_seen=now() WHERE id='esp32-01'")
    await conn.execute("INSERT INTO devices(id,online,last_seen) VALUES('known-b',true,now())")
    plant_id = "plant-01"
    original = (await editor.get(f"/api/v1/plants/{plant_id}")).json()
    dispatch_rt = SimpleNamespace(
        settings=rt.settings,
        db=rt.db,
        locks=defaultdict(asyncio.Lock),
        mqtt=SimpleNamespace(publish=AsyncMock(), connected=True),
        hub=SimpleNamespace(broadcast=Mock()),
    )
    dispatch_rt.pump = PumpService(dispatch_rt)
    app = create_app(rt.settings)
    app.state.runtime = dispatch_rt
    actual_get_plant = pump_service.get_plant

    async def rebind_after_transaction_read(session, plant_id):
        profile = await actual_get_plant(session, plant_id)
        if intercepted.await_count == 2:
            assert profile.device_id == "esp32-01" and profile.device_bound_at is None
            if changed_to == "esp32-01":
                await bind(editor, plant_id, None)
            await bind(editor, plant_id, changed_to)
        return profile

    intercepted = AsyncMock(side_effect=rebind_after_transaction_read)
    monkeypatch.setattr(pump_service, "get_plant", intercepted)
    payload = {"action": "on", "duration_s": 1, "expected_binding": binding_of(original)}
    async with httpx.AsyncClient(
        transport=httpx.ASGITransport(app=app), base_url="http://test", headers=editor.headers
    ) as dispatcher:
        response = await asyncio.wait_for(dispatcher.post(f"/api/v1/plants/{plant_id}/pump", json=payload), 5)
    assert intercepted.await_count == 2
    assert response.status_code == 409 and response.json()["error"]["code"] == "PLANT_CHANGED"
    assert await conn.fetchval("SELECT count(*) FROM pump_commands") == 0
    dispatch_rt.mqtt.publish.assert_not_awaited()
    dispatch_rt.hub.broadcast.assert_not_called()


async def test_command_status_and_late_ack_keep_dispatch_binding_after_rebind(api, validate):
    client, rt, conn = api
    rt.mqtt.connected = True
    rt.hub.broadcast = Mock()
    await conn.execute("UPDATE devices SET online=true,last_seen=now() WHERE id='esp32-01'")
    await conn.execute("INSERT INTO devices(id,online,last_seen) VALUES('known-b',true,now())")
    route = "/api/v1/plants/plant-01/pump"
    seed = {"device_id": "esp32-01", "device_bound_at": None}
    first = (await client.post(route, json={"action": "off"})).json()
    assert first["binding"] == seed
    blocked = await client.put("/api/v1/plants/plant-01", json={"name": "New", "device_id": "known-b"})
    assert blocked.status_code == 409 and blocked.json()["error"]["code"] == "PUMP_NOT_STOPPED"
    await conn.execute("UPDATE pump_commands SET status='timeout' WHERE id=$1", first["cmd_id"])
    confirmed_stop = (await client.post(route, json={"action": "off"})).json()["cmd_id"]
    await rt.pump.on_ack("esp32-01", Done(cmd_id=confirmed_stop, ts=0, status="done", ran_s=0,
                                          stop_reason="off_cmd"))
    rebound = await bind(client, "plant-01", "known-b")
    assert binding_of(rebound) != seed

    await rt.pump.on_ack("esp32-01", Done(cmd_id=first["cmd_id"], ts=0, status="done", ran_s=0,
                                          stop_reason="off_cmd"))
    event = validate("ws_event", rt.hub.broadcast.call_args.args[0])
    assert event["cmd_id"] == first["cmd_id"] and event["status"] == "done" and event["binding"] == seed
    result = await client.get(f"/api/v1/pump-commands/{first['cmd_id']}")
    status = validate("pump_command_status", result.json())
    assert status["status"] == "done" and status["binding"] == seed
    assert event["done_at"] == status["done_at"]
    additive_fields = {"binding", "acked_at", "done_at"}
    validate("ws_event", {key: value for key, value in event.items() if key not in additive_fields})
    assert rt.mqtt.publish.await_count == 2
    rt.mqtt.publish.reset_mock()


@pytest.mark.parametrize("api", ["before_pump_binding"], indirect=True)
async def test_command_binding_migration_keeps_historical_origin_unknown(api, validate):
    client, rt, conn = api
    old_id = uuid4()
    await conn.execute(
        "INSERT INTO pump_commands(id,plant_id,device_id,action,status) "
        "VALUES($1,'plant-01','esp32-01','off','sent')", old_id
    )
    previous = await conn.fetchrow("SELECT * FROM pump_commands WHERE id=$1", old_id)
    migration_name = "005_pump_command_binding.sql"
    assert (ROOT / "backend/app/migrations" / migration_name).read_bytes() == (
        ROOT / "infra/db/init" / migration_name
    ).read_bytes()
    await rt.db.migrate()
    await rt.db.engine.dispose()
    await rt.db.migrate()
    migrated = dict(await conn.fetchrow("SELECT * FROM pump_commands WHERE id=$1", old_id))
    assert migrated.pop("binding_known") is False and migrated.pop("device_bound_at") is None
    assert migrated == dict(previous)

    rt.hub.broadcast = Mock()
    await rt.pump.on_ack("esp32-01", Done(cmd_id=str(old_id), ts=0, status="done", ran_s=0,
                                          stop_reason="off_cmd"))
    assert validate("ws_event", rt.hub.broadcast.call_args.args[0])["binding"] is None
    historical = (await client.get(f"/api/v1/pump-commands/{old_id}")).json()
    assert validate("pump_command_status", historical)["binding"] is None


async def test_forward_clock_before_rebind_cannot_supply_summary_history_or_auto_on(api, validate):
    client, rt, conn = api
    mqtt = MqttService(rt)
    rt.settings.auto_water_enabled = True
    rt.mqtt.connected = True
    await conn.execute("INSERT INTO devices(id) VALUES('known-a')")
    plant_id = (await client.post("/api/v1/plants", json=body(device="known-a"))).json()["id"]
    route = f"/api/v1/plants/{plant_id}"
    forward_clock = int(utcnow().timestamp()) + 60
    for seq in range(3):
        await telemetry(mqtt, "known-b", seq, 20, ts=forward_clock + seq)

    rebound = await bind(client, plant_id, "known-b")
    assert rebound["latest"] is None
    assert (await client.get(route)).json()["latest"] is None

    # A current sample with a slow sensor clock is eligible and keeps its original sample time.
    slow_clock = int(utcnow().timestamp()) - 60
    await telemetry(mqtt, "known-b", 3, 80, ts=slow_clock)
    latest = validate("plant_summary", (await client.get(route)).json())["latest"]
    assert latest["soil_moisture_pct"] == 80 and latest["seq"] == 3
    assert latest["time"] == iso(datetime.fromtimestamp(slow_clock, timezone.utc))
    assert datetime.fromisoformat(latest["received_at"]) >= datetime.fromisoformat(rebound["device_bound_at"])

    for bucket in ("raw", "1m"):
        # Include future event-time rows in the request, so only receipt provenance can exclude them.
        response = await client.get(
            route + "/readings", params={"bucket": bucket, "to": iso(utcnow() + timedelta(minutes=3))}
        )
        (point,) = validate("readings", response.json())["points"]
        assert point["soil_moisture_pct"] == 80
    assert (await client.get(route + "/alerts")).json() == []
    assert await conn.fetchval("SELECT count(*) FROM readings WHERE device_id='known-b'") == 4
    assert await conn.fetchval("SELECT count(*) FROM pump_commands") == 0
    rt.mqtt.publish.assert_not_called()

    # Current samples in arrival order are sufficient even if the device clock jumps backward.
    for seq in range(4, 7):
        await telemetry(mqtt, "known-b", seq, 20, ts=slow_clock - seq)
    assert (await client.get(route)).json()["latest"]["seq"] == 6
    assert [a["kind"] for a in (await client.get(route + "/alerts")).json()] == ["soil_dry"]
    command = await conn.fetchrow("SELECT id, device_id, action, source, binding_known, device_bound_at "
                                  "FROM pump_commands")
    assert (command["device_id"], command["action"], command["source"]) == ("known-b", "on", "auto")
    assert command["binding_known"] and iso(command["device_bound_at"]) == rebound["device_bound_at"]
    rt.mqtt.publish.assert_awaited_once_with(
        "known-b", dict(action="on", cmd_id=str(command["id"]), duration_s=5)
    )
    rt.mqtt.publish.reset_mock()


async def test_mqtt_queue_preserves_prebinding_receipt_and_does_not_stop_from_stale_sample(api, validate):
    client, rt, conn = api
    mqtt = MqttService(rt)
    rt.mqtt.connected = True
    events = []
    rt.hub.broadcast = events.append
    await conn.execute("INSERT INTO devices(id) VALUES('known-b')")
    queue = ReceiptQueue()
    queue.put_nowait(SimpleNamespace(payload=telemetry_payload(1, 80, True, int(utcnow().timestamp()) + 60)))

    rebound = await bind(client, "plant-01", "known-b")
    pending = await queue.get()
    assert pending.received_at < datetime.fromisoformat(rebound["device_bound_at"])
    await mqtt.handle("sg/v1/devices/known-b/telemetry", pending.payload, received_at=pending.received_at)
    assert events == []
    assert (await client.get("/api/v1/plants/plant-01")).json()["latest"] is None
    assert await conn.fetchval("SELECT received_at FROM readings WHERE seq=1") == pending.received_at
    assert await conn.fetchval("SELECT count(*) FROM pump_commands") == 0
    rt.mqtt.publish.assert_not_called()

    await mqtt.handle("sg/v1/devices/known-b/status", b'{"online":false}')
    slow_clock = int(utcnow().timestamp()) - 60
    await telemetry(mqtt, "known-b", 2, 80, True, ts=slow_clock)
    status, reading = [e for e in events if e["type"] in ("device_status", "reading")][-2:]
    for update in (status, reading):
        validate("ws_event", update)
        assert update["device_bound_at"] == rebound["device_bound_at"]
    assert status["type"] == "device_status" and status["online"] is True
    assert reading["type"] == "reading" and reading["latest"]["seq"] == 2
    assert datetime.fromisoformat(reading["latest"]["time"]) < datetime.fromisoformat(
        rebound["device_bound_at"]
    )
    command = await conn.fetchrow("SELECT id, device_id, action, source FROM pump_commands")
    assert (command["device_id"], command["action"], command["source"]) == ("known-b", "off", "auto")
    (stopped,) = [e for e in events if e["type"] == "pump"]
    assert validate("ws_event", stopped)["binding"] == binding_of(rebound)
    rt.mqtt.publish.assert_awaited_once_with("known-b", dict(action="off", cmd_id=str(command["id"])))
    rt.mqtt.publish.reset_mock()


async def test_archive_checks_pump_telemetry_and_stop_ack_on_the_same_receipt_clock(api, validate):
    client, rt, conn = api
    rt.settings.auto_stop_enabled = False
    mqtt = MqttService(rt)
    events = []
    rt.hub.broadcast = events.append
    cmd_id = uuid4()
    ack_at = utcnow() - timedelta(seconds=2)
    await conn.execute(
        "INSERT INTO pump_commands(id,plant_id,device_id,action,status,requested_at) "
        "VALUES($1,'plant-01','esp32-01','off','sent',$2)",
        cmd_id,
        ack_at - timedelta(seconds=1),
    )
    # The ACK and telemetry were both queued. Their processing order alone cannot
    # establish whether the server observed the relay running after STOP.
    ack = dict(cmd_id=str(cmd_id), ts=0, status="done", ran_s=0, stop_reason="off_cmd")
    await mqtt.handle("sg/v1/devices/esp32-01/cmd/pump/ack", json.dumps(ack), received_at=ack_at)
    await mqtt.handle(
        "sg/v1/devices/esp32-01/telemetry",
        telemetry_payload(1, 40, True),
        received_at=ack_at + timedelta(seconds=1),
    )
    assert await conn.fetchval("SELECT done_at FROM pump_commands WHERE id=$1", cmd_id) == ack_at
    (done,) = [update for update in events if update["type"] == "pump"]
    assert validate("ws_event", done)["done_at"] == iso(ack_at)
    route = "/api/v1/plants/plant-01"
    response = await client.delete(route)
    assert response.status_code == 409 and response.json()["error"]["code"] == "PUMP_NOT_STOPPED"

    await telemetry(mqtt, "esp32-01", 2, 40)
    assert (await client.delete(route)).status_code == 200


@pytest.mark.parametrize("action", ["on", "off"])
@pytest.mark.parametrize("new_device", ["known-b", "known-a"])
async def test_automatic_action_discards_telemetry_from_previous_binding(
    api, monkeypatch, action, new_device
):
    client, rt, conn = api
    mqtt = MqttService(rt)
    rt.settings.auto_water_enabled = True
    rt.mqtt.connected = True
    await conn.execute("INSERT INTO devices(id) VALUES('known-a'),('known-b')")
    plant = (await client.post("/api/v1/plants", json=body(device="known-a"))).json()
    plant_id = plant["id"]
    if action == "on":
        for seq in range(2):
            await telemetry(mqtt, "known-a", seq, 20)

    observed, proceed = asyncio.Event(), asyncio.Event()
    original = alerts.act

    async def delay_action(runtime, observed_plant, context):
        assert observed_plant == plant_id
        assert context["binding"][0] == "known-a"
        assert context["binding"][1].isoformat().replace("+00:00", "Z") == plant["device_bound_at"]
        assert context["dry"] if action == "on" else alerts.stop_decision(context["latest"])
        observed.set()
        await proceed.wait()
        await original(runtime, observed_plant, context)

    monkeypatch.setattr(alerts, "act", delay_action)
    queued = asyncio.create_task(
        telemetry(mqtt, "known-a", 2, 20 if action == "on" else 80, pump_on=action == "off")
    )
    try:
        await asyncio.wait_for(observed.wait(), timeout=5)
        if action == "off":
            # Simulate an already-confirmed STOP, allowing the old sensor to be released.
            await conn.execute(
                "INSERT INTO pump_commands(id,plant_id,device_id,action,status,done_at) "
                "VALUES($1,$2,'known-a','off','done',clock_timestamp())",
                uuid4(),
                plant_id,
            )
        if new_device == "known-a":
            await bind(client, plant_id, None)
        rebound = await bind(client, plant_id, new_device)
        assert rebound["device_bound_at"] != plant["device_bound_at"]
        if new_device == "known-b":
            await conn.execute("UPDATE devices SET online=true, last_seen=now() WHERE id='known-b'")
    finally:
        proceed.set()
        await asyncio.wait_for(queued, timeout=5)
    rt.mqtt.publish.assert_not_called()
    assert await conn.fetchval("SELECT count(*) FROM pump_commands WHERE source='auto'") == 0

    if action == "off":
        # An explicit manual STOP still reaches the current device even while busy.
        await conn.execute(
            "INSERT INTO pump_commands(id,plant_id,device_id,action,status) VALUES($1,$2,$3,'on','accepted')",
            uuid4(),
            plant_id,
            new_device,
        )
        response = await client.post(f"/api/v1/plants/{plant_id}/pump", json={"action": "off"})
        assert response.status_code == 202, response.text
        rt.mqtt.publish.assert_awaited_once_with(
            new_device, dict(action="off", cmd_id=response.json()["cmd_id"])
        )
        rt.mqtt.publish.reset_mock()


async def test_rebind_retires_alerts_but_preserves_history_and_allows_new_alert(api):
    client, rt, conn = api
    mqtt = MqttService(rt)
    await conn.execute("INSERT INTO devices(id) VALUES('known-a'),('known-b')")
    plant_id = (await client.post("/api/v1/plants", json=body(device="known-a"))).json()["id"]
    route = f"/api/v1/plants/{plant_id}/alerts"
    for seq in range(3):
        await telemetry(mqtt, "known-a", seq, 20)
    (old,) = (await client.get(route)).json()
    assert old["kind"] == "soil_dry" and old["resolved_at"] is None
    await bind(client, plant_id, "known-a")  # Profile edits leave the current binding intact.
    assert (await client.get(route)).json() == [old]

    rebound = await bind(client, plant_id, "known-b")
    assert (await client.get(route)).json() == []
    historical = {**old, "resolved_at": rebound["device_bound_at"]}
    assert (await client.get(route + "?open=false")).json() == [historical]
    for seq in range(3):
        await telemetry(mqtt, "known-b", seq, 20)
    (new,) = (await client.get(route)).json()
    assert new["kind"] == old["kind"] and new["id"] != old["id"]
    assert (await client.get(route + "?open=false")).json() == [new, historical]


async def test_repeatable_migration_resolves_preexisting_stale_alerts(api):
    client, _, conn = api
    await conn.execute(
        "UPDATE plants SET device_bound_at=now() WHERE id='plant-01'; "
        "INSERT INTO alerts(plant_id,kind,message,created_at) VALUES "
        "('plant-01','soil_dry','Old reading',now()-interval '1 minute'), "
        "('plant-01','heat','Current reading',now()), "
        "('plant-02','soil_dry','Seed reading',now()-interval '1 minute')"
    )
    await conn.execute(MIGRATION)
    await conn.execute(MIGRATION)
    route = "/api/v1/plants/plant-01/alerts"
    assert [row["message"] for row in (await client.get(route)).json()] == ["Current reading"]
    history = (await client.get(route + "?open=false")).json()
    assert history[1]["message"] == "Old reading" and history[1]["resolved_at"]
    assert (await client.get("/api/v1/plants/plant-02/alerts")).json()[0]["message"] == "Seed reading"


@pytest.mark.parametrize("api", ["before_receipt"], indirect=True)
async def test_receipt_migration_preserves_rows_seed_history_and_new_alerts_across_restart(api):
    client, rt, conn = api
    await conn.execute("SET TIME ZONE 'Asia/Ho_Chi_Minh'")
    marker = target_png("pot-01")
    bound = datetime(2026, 1, 1, tzinfo=timezone.utc)
    await conn.execute(
        "UPDATE plants SET device_bound_at=$1, marker_png=$2 WHERE id='plant-01'",
        bound,
        marker,
    )
    old_time = utcnow() - timedelta(minutes=1)
    await conn.executemany(
        "INSERT INTO readings(time, device_id, seq, soil_moisture_pct, pump_on) VALUES ($1,$2,$3,$4,false)",
        [(old_time, "esp32-01", 1, 20), (old_time, "esp32-02", 2, 50)],
    )
    await conn.execute(
        "INSERT INTO alerts(plant_id,kind,message,created_at) VALUES "
        "('plant-01','soil_dry','Unverifiable sensor alert',clock_timestamp()), "
        "('plant-01','offline','Device status',clock_timestamp()), "
        "('plant-02','soil_dry','Seed alert',clock_timestamp())"
    )
    legacy = await conn.fetch("SELECT * FROM readings ORDER BY seq")

    receipt_ddl = "004_reading_receipt.sql"
    assert (ROOT / "backend/app/migrations" / receipt_ddl).read_bytes() == (
        ROOT / "infra/db/init" / receipt_ddl
    ).read_bytes()
    await rt.db.migrate()
    assert await conn.fetch("SELECT time,device_id,seq,soil_moisture_pct,soil_raw,temp_c,"
                            "humidity_pct,light_lux,pump_on FROM readings ORDER BY seq") == legacy
    assert await conn.fetchval("SELECT count(*) FROM readings WHERE received_at IS NOT NULL") == 0
    route = "/api/v1/plants/plant-01"
    seed = "/api/v1/plants/plant-02"
    migrated = (await client.get(route)).json()
    assert migrated["device_bound_at"] == iso(bound) and migrated["device_id"] == "esp32-01"
    assert migrated["latest"] is None
    assert (await client.get(route + "/readings?bucket=raw")).json()["points"] == []
    assert (await client.get(route + "/marker")).content == marker
    assert (await client.get(seed)).json()["latest"]["received_at"] is None
    assert len((await client.get(seed + "/readings?bucket=raw")).json()["points"]) == 1
    assert [a["kind"] for a in (await client.get(route + "/alerts")).json()] == ["offline"]
    assert [a["message"] for a in (await client.get(seed + "/alerts")).json()] == ["Seed alert"]

    mqtt = MqttService(rt)
    for seq in range(3, 6):
        await telemetry(mqtt, "esp32-01", seq, 20)
    latest = (await client.get(route)).json()["latest"]
    assert latest["seq"] == 5 and latest["received_at"] is not None
    history = (await client.get(route + "/alerts?open=false")).json()
    new, offline, unverifiable = history
    assert new["kind"] == "soil_dry" and new["resolved_at"] is None
    assert offline["kind"] == "offline" and offline["resolved_at"] is not None
    assert unverifiable["message"] == "Unverifiable sensor alert" and unverifiable["resolved_at"]

    # Dispose pooled connections and rerun startup migration over the persisted data.
    await rt.db.engine.dispose()
    await rt.db.migrate()
    assert (await client.get(route)).json()["latest"] == latest
    assert (await client.get(route + "/alerts?open=false")).json() == history
    assert (await client.get(route + "/marker")).content == marker


async def test_alert_window_uses_receipt_not_sample_clock_or_previous_binding(api):
    _, rt, conn = api
    now = utcnow()
    bound = now - timedelta(minutes=27)
    await conn.execute("UPDATE plants SET device_bound_at=$1 WHERE id='plant-01'", bound)
    await conn.executemany(
        "INSERT INTO readings(time, received_at, device_id, soil_moisture_pct) VALUES ($1,$2,'esp32-01',95)",
        [
            (now - timedelta(minutes=27), bound - timedelta(minutes=3)),
            (now - timedelta(minutes=25), None),
            (now - timedelta(minutes=29), bound + timedelta(minutes=2)),
            (now - timedelta(minutes=20), now - timedelta(minutes=18)),
            (now - timedelta(minutes=5), now - timedelta(minutes=1)),
        ],
    )
    rule = next(rule for rule in alerts.RULES if rule["kind"] == "soil_wet")
    async with rt.db.sessions() as session:
        stats = await alerts.window_stats(session, "esp32-01", rule, now, bound)
    assert stats == (3, 3, 25 * 60)
    assert not alerts.sustained(rule, [], stats, 30 * 60)


async def test_light_adc_reaches_right_plant_history_and_ws_without_lux(api, validate):
    client, rt, _ = api
    service = MqttService(rt)
    events = []
    rt.hub.broadcast = events.append
    sample = json.loads((ROOT / "docs/contracts/fixtures/telemetry.light_adc.json").read_text())
    for i, raw in enumerate((558, 4016, 0, 4095, 5000, None)):
        sample.update(seq=i, light_raw=raw)
        await service.handle("sg/v1/devices/esp32-01/telemetry", json.dumps(sample).encode())
        expected = None if raw == 5000 else raw
        result = (await client.get("/api/v1/plants/plant-01")).json()
        assert result["latest"]["light_raw"] == expected and result["latest"]["light_lux"] is None
        assert result["health"]["components"]["light"] is None
        pushed = next(e for e in reversed(events) if e["type"] == "reading")
        assert pushed["plant_id"] == "plant-01" and pushed["latest"] == result["latest"]
        validate("ws_event", pushed, semantic=False)
    assert (await client.get("/api/v1/plants/plant-02")).json()["latest"] is None
    hist = (await client.get("/api/v1/plants/plant-01/readings?bucket=raw")).json()
    validate("readings", hist, semantic=False)
    assert [p["light_raw"] for p in hist["points"]] == [558, 4016, 0, 4095, None, None]
    assert all(p["light_lux"] is None for p in hist["points"])
