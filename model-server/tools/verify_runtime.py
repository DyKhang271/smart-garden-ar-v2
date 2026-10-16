"""Verify image source identity, real model SHA and persisted diagnoses without exposing secrets."""

import hashlib
import json
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
COMPOSE = [
    "docker",
    "compose",
    "--env-file",
    str(ROOT / "infra/.env"),
    "-f",
    str(ROOT / "infra/docker-compose.yml"),
]


def remote(service, script):
    result = subprocess.run(
        COMPOSE + ["exec", "-T", service, "python", "-"],
        input=script,
        text=True,
        capture_output=True,
        encoding="utf-8",
        check=True,
    )
    return json.loads(result.stdout)


def main():
    code = """
import os, json, hashlib, importlib.metadata as m, sys
from pathlib import Path
paths = sorted(p for p in Path('/srv/app').rglob('*') if p.suffix in ('.py', '.json'))
files = {p.relative_to('/srv').as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in paths}
print(json.dumps(dict(uid=os.getuid(), python=sys.version, files=files,
versions={n:m.version(n) for n in PACKAGES})))
"""
    report = {}
    for service, directory, packages in (
        ("api", "backend", ["fastapi", "httpx", "python-multipart", "Pillow", "sqlalchemy"]),
        ("model-server", "model-server", ["fastapi", "python-multipart", "Pillow", "numpy", "onnxruntime"]),
    ):
        values = remote(service, "PACKAGES=" + repr(packages) + "\n" + code)
        assert values["uid"] != 0
        expected = {
            p.relative_to(ROOT / directory).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in sorted((ROOT / directory / "app").rglob("*"))
            if p.suffix in (".py", ".json")
        }
        assert values["files"] == expected, f"{service}: stale image"
        report[service] = values
    report["model"] = remote(
        "model-server",
        """
import hashlib, json
from pathlib import Path
p=Path('/models')
release=json.loads((p/'release.json').read_text())
digest=hashlib.sha256((p/'model.onnx').read_bytes()).hexdigest()
assert digest == release['model_sha256']
print(json.dumps(dict(sha256=digest, model_version=release['model_version'], threshold=release['threshold'])))
""",
    )
    live = json.loads((ROOT / "model-server/evidence/live-diagnosis.json").read_text(encoding="utf-8"))
    ids = [r["diagnosis"]["id"] for r in live["requests"]]
    report["persistence"] = remote(
        "api",
        "IDS="
        + repr(ids)
        + "\n"
        + """
import asyncio, json
from pathlib import Path
from uuid import UUID
from PIL import Image
from sqlalchemy import select
from app.config import Settings
from app.db import Database
from app.models import Diagnosis
async def main():
    db=Database(Settings().database_url.get_secret_value())
    try:
        async with db.sessions() as s:
            rows=(await s.scalars(select(Diagnosis).where(Diagnosis.id.in_([UUID(i) for i in IDS])))).all()
            assert len(rows)==len(IDS)
            result=[]
            for row in rows:
                path=Path(row.image_path)
                assert path.name==str(row.id)+'.jpg' and path.is_relative_to('/data/images')
                with Image.open(path) as image:
                    assert image.format=='JPEG' and image.mode=='RGB' and not image.getexif()
                    result.append(dict(id=str(row.id), image_path=str(path), bytes=path.stat().st_size,
                                       size=image.size, uncertain=row.uncertain,
                                       model_version=row.model_version))
        print(json.dumps(result))
    finally:
        await db.engine.dispose()
asyncio.run(main())
""",
    )
    missing = """
import json, os, subprocess, sys, time, urllib.request, urllib.error
env=dict(os.environ, MODEL_DIR='/models-deliberately-missing')
process=subprocess.Popen([sys.executable,'-m','uvicorn','app.main:app','--host','127.0.0.1','--port','8003',
                          '--no-access-log'],env=env,stdout=subprocess.DEVNULL,stderr=subprocess.PIPE,text=True)
try:
    status=None
    for _ in range(100):
        try:
            urllib.request.urlopen('http://127.0.0.1:8003/health',timeout=1)
        except urllib.error.HTTPError as error:
            status=error.code; break
        except OSError:
            time.sleep(.1)
    assert status==503, status
finally:
    process.terminate(); _,log=process.communicate(timeout=5)
assert 'directory=/models-deliberately-missing' in log
print(json.dumps(dict(health_status=status, logs=log.splitlines(),
                     method='real Uvicorn in v2 model container, loopback8003')))
"""
    report["missing_model"] = remote("model-server", missing)
    target = ROOT / "model-server/evidence/runtime-identity.json"
    target.write_text(json.dumps(report, indent=2), encoding="utf-8")
    print("PASS non-root images/source SHA, model SHA/version, DB rows/images and real missing-model HTTP503")


if __name__ == "__main__":
    main()
