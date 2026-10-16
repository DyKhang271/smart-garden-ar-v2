"""Internal HTTP parity20 + latency100 from the real v2 API container; no host model port."""

import base64
import csv
import importlib.util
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


def main():
    release = ROOT / "ml/artifacts/release"
    samples = json.loads((release / "sample_predictions.json").read_text())
    payload = [
        dict(image=s["image"], data=base64.b64encode((release / s["image"]).read_bytes()).decode())
        for s in samples
    ]
    remote = """
import base64, httpx, json, time, statistics
with httpx.Client(base_url="http://model-server:8001", timeout=10, trust_env=False) as client:
    info = client.get('/model/info'); info.raise_for_status()
    predictions = []
    for sample in samples:
        files = {'file': ('leaf.jpg', base64.b64decode(sample['data']), 'image/jpeg')}
        response = client.post('/predict', files=files)
        response.raise_for_status(); predictions.append(response.json())
    latencies = []
    for index in range(100):
        sample = samples[index % len(samples)]
        start = time.perf_counter()
        files = {'file': ('leaf.jpg', base64.b64decode(sample['data']), 'image/jpeg')}
        response = client.post('/predict', files=files)
        response.raise_for_status()
        latencies.append({'request': index+1, 'image': sample['image'],
                          'http_ms': (time.perf_counter()-start)*1000,
                          'inference_ms': response.json()['inference_ms']})
    print(json.dumps(dict(info=info.json(), predictions=predictions, latencies=latencies)))
"""
    script = "samples = " + repr(payload) + "\n" + remote
    result = subprocess.run(
        COMPOSE + ["exec", "-T", "api", "python", "-"],
        input=script,
        text=True,
        capture_output=True,
        encoding="utf-8",
        check=True,
    )
    values = json.loads(result.stdout)
    spec = importlib.util.spec_from_file_location("oracle", ROOT / "scripts/validate_contracts.py")
    oracle = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(oracle)
    validators = oracle.validators()
    validators["model_info"].validate(values["info"])
    max_error = 0
    for actual, expected in zip(values["predictions"], samples, strict=True):
        validators["predict_response"].validate(actual)
        oracle.semantic("predict_response", actual)
        assert actual["label"] == expected["label"]
        assert actual["model_version"] == expected["model_version"]
        max_error = max(max_error, abs(actual["confidence"] - expected["confidence"]))
    assert max_error <= 1e-3
    evidence = ROOT / "model-server/evidence"
    evidence.mkdir(exist_ok=True)
    with (evidence / "model_server_latency.csv").open("w", newline="", encoding="utf-8") as target:
        writer = csv.DictWriter(target, fieldnames=["request", "image", "http_ms", "inference_ms"])
        writer.writeheader()
        writer.writerows(values["latencies"])
    import statistics

    summary = dict(
        parity_images=len(samples),
        max_top1_probability_error=max_error,
        info=values["info"],
        runs=100,
        warmup_requests=len(samples),
        path="v2 api container -> model-server:8001 HTTP",
        p95_method="nearest-rank: sorted[ceil(.95*n)-1]",
    )
    for key in ("http_ms", "inference_ms"):
        data = sorted(row[key] for row in values["latencies"])
        summary[key] = dict(median=statistics.median(data), p95=data[94])
    (evidence / "http-parity-latency.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
    print(json.dumps(summary))


if __name__ == "__main__":
    main()
