"""Loopback fault proxy for Unity07: real v2 GET/WS, no actuator routes, no credential logs."""
import argparse
import asyncio
import json
import os
from pathlib import Path
import subprocess
import time
import xml.etree.ElementTree as ET

from dotenv import dotenv_values
from fastapi import FastAPI, Request, WebSocket
from fastapi.responses import Response
import httpx
import uvicorn
import websockets

ROOT = Path(__file__).resolve().parents[2]
EVIDENCE = ROOT / "unity/evidence"
app = FastAPI()
mode = "ws_off"
clients = set()
samples = {"ws_attempts": [], "plants_get": [], "forwarded_messages": 0, "blocked_mutations": 0}
base = ""


@app.get("/__control/{value}")
async def control(value: str):
    global mode
    if value in {"ws_off", "all_off", "live"}:
        mode = value
        if value != "live":
            for ws in list(clients):
                await ws.close(code=1012)
    return {"mode": mode, **samples}


@app.websocket("/ws")
async def relay(ws: WebSocket):
    samples["ws_attempts"].append(round(time.monotonic(), 3))
    if mode != "live":
        await ws.close()
        return
    await ws.accept()
    clients.add(ws)
    try:
        key = ws.headers.get("x-api-key", ws.query_params.get("api_key", ""))
        async with websockets.connect(base.replace("http", "ws", 1) + "/ws", additional_headers={"X-API-Key": key}, proxy=None) as upstream:
            async def incoming():
                async for message in upstream:
                    samples["forwarded_messages"] += 1
                    await ws.send_text(message)
            async def closed():
                while True:
                    await ws.receive_text()
            a, b = asyncio.create_task(incoming()), asyncio.create_task(closed())
            done, pending = await asyncio.wait([a, b], return_when=asyncio.FIRST_COMPLETED)
            for task in pending:
                task.cancel()
            await asyncio.gather(a, b, return_exceptions=True)
    except Exception:
        pass
    finally:
        clients.discard(ws)


@app.api_route("/{path:path}", methods=["GET", "POST"])
async def forward(path: str, request: Request):
    if request.method != "GET":
        samples["blocked_mutations"] += 1
        return Response(json.dumps({"error": {"code": "PROBE_READ_ONLY", "message": "Probe chỉ đọc."}}), status_code=403, media_type="application/json")
    if path == "api/v1/plants":
        samples["plants_get"].append(round(time.monotonic(), 3))
    if path == "__slow":
        await asyncio.sleep(10)
    if mode == "all_off":
        return Response(json.dumps({"error": {"code": "PROBE_UNAVAILABLE", "message": "Kết nối thử đang gián đoạn."}}), status_code=503, media_type="application/json")
    async with httpx.AsyncClient(timeout=10, trust_env=False) as client:
        result = await client.get(base + "/" + path, params=request.query_params, headers={"X-API-Key": request.headers.get("x-api-key", "")})
    return Response(result.content, result.status_code, media_type="application/json")


async def run(editor: str):
    global base
    cfg = dotenv_values(ROOT / "infra/.env")
    base = "http://127.0.0.1:" + cfg.get("API_PUBLISHED_PORT", "8002")
    EVIDENCE.mkdir(exist_ok=True)
    server = uvicorn.Server(uvicorn.Config(app, host="127.0.0.1", port=18072, access_log=False, log_level="critical"))
    task = asyncio.create_task(server.serve())
    while not server.started:
        await asyncio.sleep(.1)
    env = os.environ.copy()
    env["SG07_API_KEY"] = cfg["API_KEY"]
    result_file = EVIDENCE / "network-playmode.xml"
    previous_result = result_file.stat().st_mtime_ns if result_file.exists() else 0
    cmd = [editor, "-batchmode", "-projectPath", str(ROOT / "unity/SmartGardenAR"), "-runTests", "-testPlatform", "PlayMode", "-testFilter", "SmartGarden.PlayModeTests.NetworkIntegrationTests", "-testResults", str(EVIDENCE / "network-playmode.xml"), "-logFile", str(EVIDENCE / "network-playmode.log")]
    try:
        proc = await asyncio.create_subprocess_exec(*cmd, env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        code = await proc.wait()
        fresh = result_file.exists() and result_file.stat().st_mtime_ns > previous_result
        report = ET.parse(result_file).getroot() if fresh else None
        passed = report is not None and report.get("result") == "Passed" and int(report.get("passed", "0")) > 0
        (EVIDENCE / "network-proxy.json").write_text(json.dumps({"unity_exit_code": code, "test_report_passed": passed, "source": base, "read_only": True, **samples}, indent=2) + "\n")
        print("Unity network verification exit:", code, "; fresh test report passed:", passed, "; no credentials printed.")
        return code if code else (0 if passed else 1)
    finally:
        server.should_exit = True
        await task


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--editor", default="C:/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Unity.exe")
    raise SystemExit(asyncio.run(run(parser.parse_args().editor)))
