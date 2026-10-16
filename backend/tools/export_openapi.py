"""Export the running v2 OpenAPI for reference without API keys or credentials."""

import argparse
import json
from pathlib import Path
from urllib.request import ProxyHandler, build_opener

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--base-url", default="http://127.0.0.1:8002")
args = parser.parse_args()
opener = build_opener(ProxyHandler({}))
with opener.open(args.base_url.rstrip("/") + "/openapi.json", timeout=10) as response:
    schema = json.load(response)
assert schema["info"]["title"] == "Smart Garden AR API" and schema["info"]["version"] == "0.4.0"
expected = {
    "/api/v1/plants",
    "/api/v1/plants/{plant_id}",
    "/api/v1/plants/{plant_id}/readings",
    "/api/v1/plants/{plant_id}/pump",
    "/api/v1/pump-commands/{cmd_id}",
    "/api/v1/plants/{plant_id}/diagnose",
    "/api/v1/plants/{plant_id}/diagnoses",
    "/api/v1/plants/{plant_id}/alerts",
    "/api/v1/diseases/{label}",
    "/health",
}
assert expected <= set(schema["paths"])
target = Path(__file__).resolve().parents[2] / "docs/contracts/openapi.generated.json"
target.write_text(json.dumps(schema, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(
    f"Exported {len(schema['paths'])} paths, {len(schema['components']['schemas'])} models to {target.name}"
)
