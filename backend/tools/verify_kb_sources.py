"""Fetch official KB URLs; record status and final URL, never copy full articles."""

import asyncio
import json
from datetime import datetime, timezone
from pathlib import Path

import httpx

ROOT = Path(__file__).resolve().parents[2]


async def main():
    kb = json.loads((ROOT / "backend/app/kb/diseases.vi.json").read_text(encoding="utf-8"))
    urls = sorted({s["url"] for item in kb.values() for s in item["sources"]})
    async with httpx.AsyncClient(follow_redirects=True, timeout=30, trust_env=False) as client:
        results = []
        for url in urls:
            response = await client.get(url)
            response.raise_for_status()
            assert "text/html" in response.headers["content-type"]
            results.append(
                dict(
                    url=url,
                    final_url=str(response.url),
                    status=response.status_code,
                    bytes=len(response.content),
                    checked_at=datetime.now(timezone.utc).isoformat(),
                )
            )
    output = ROOT / "model-server/evidence/kb-sources.json"
    output.parent.mkdir(exist_ok=True)
    output.write_text(json.dumps(results, indent=2), encoding="utf-8")
    print(f"PASS {len(results)} official KB sources reachable over HTTP GET")


if __name__ == "__main__":
    asyncio.run(main())
