"""Read-only v2 runtime/source identity check. Never inspect or print container env."""

import hashlib
import json
import subprocess
from datetime import datetime, timezone
from pathlib import Path
from urllib.request import ProxyHandler, build_opener

from dotenv import dotenv_values

root = Path(__file__).resolve().parents[2]
compose = [
    "docker",
    "compose",
    "--env-file",
    str(root / "infra/.env"),
    "-f",
    str(root / "infra/docker-compose.yml"),
]
container_script = """
import hashlib,json,os,platform
from pathlib import Path
from importlib.metadata import version
print(json.dumps(dict(uid=os.getuid(),python=platform.python_version(),
 versions={p:version(p) for p in ['fastapi','pydantic','SQLAlchemy','asyncpg','aiomqtt','uvicorn']},
 source={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in Path('/srv/app').glob('*.py')})))
"""
run = subprocess.run(
    compose + ["exec", "-T", "api", "python", "-"],
    input=container_script,
    capture_output=True,
    text=True,
    check=True,
)
runtime = json.loads(run.stdout)
source = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in (root / "backend/app").glob("*.py")}
assert source == runtime.pop("source"), "Running API source differs from the workspace"
assert runtime["uid"] == 10001
port = dotenv_values(root / "infra/.env").get("API_PUBLISHED_PORT", "8000")
opener = build_opener(ProxyHandler({}))
with opener.open("http://127.0.0.1:" + port + "/health", timeout=10) as response:
    health = json.load(response)
assert health == dict(status="ok", db="connected", mqtt="connected")
print(
    json.dumps(
        dict(
            observed_at=datetime.now(timezone.utc).isoformat(),
            project="smart-garden-ar-v2",
            port=int(port),
            health=health,
            runtime=runtime,
            source_sha256=source,
        ),
        indent=2,
    )
)
