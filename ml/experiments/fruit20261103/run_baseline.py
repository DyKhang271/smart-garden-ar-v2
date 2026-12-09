"""Bounded FRUIT CPU diagnostic, disabled until an explicit manager grant.

No NN imports at module import time. Never imports torch, disease, Unity or GPU
providers. Output is a fresh run directory; source and tensors stay auditable.
"""
import argparse
import hashlib
import json
import math
import time
from datetime import datetime, timezone
from pathlib import Path

from evaluation import evaluate, validate_manifest

ROOT = Path(__file__).resolve().parent
REPO = ROOT.parents[2]
MODEL = REPO / "unity/SmartGardenAR/Assets/_Project/Resources/FruitDetector/LaboroTomato.onnx"
MODEL_SHA256 = "0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a"


def validate_grant(grant, manifest_sha256, count, now=None):
    now = now or datetime.now(timezone.utc)
    if grant.get("authorized") is not True or grant.get("scope") != "fruit_cpu_baseline_only":
        raise ValueError("explicit manager CPU inference grant required")
    if grant.get("owner") != "/root/fruit_quality_1103" or grant.get("model_sha256") != MODEL_SHA256:
        raise ValueError("wrong owner/model grant")
    if grant.get("manifest_sha256") != manifest_sha256:
        raise ValueError("grant must pin reviewed manifest")
    expires = datetime.fromisoformat(grant["expires_utc"].replace("Z", "+00:00"))
    if expires.tzinfo is None or now >= expires:
        raise ValueError("expired/unzoned grant")
    if not 0 < count <= grant.get("max_images", 0) <= 60:
        raise ValueError("image count exceeds grant")
    if grant.get("threads") != 2 or not 0 < grant.get("max_seconds", 0) <= 600:
        raise ValueError("CPU resource cap required")


def prepare_rgb(np, image):
    """Mirror FruitPhotoDetector.Prepare after canonical image has been saved.

    Half-pixel float bilinear, no PIL 8-bit rounding on the final 640 resize.
    RGB top-left storage directly corresponds to flipped GetPixels32 in Unity.
    """
    width, height = image.size
    if not (8 <= width <= 4096 and 8 <= height <= 4096):
        raise ValueError("invalid photograph")
    scale = min(640 / width, 640 / height)
    sw, sh = round(width * scale), round(height * scale)
    left, top = (640 - sw) // 2, (640 - sh) // 2
    source = np.asarray(image.convert("RGB"), dtype=np.float32) / np.float32(255)
    sx = np.clip((np.arange(sw, dtype=np.float32) + .5) * width / sw - .5, 0, width - 1)
    sy = np.clip((np.arange(sh, dtype=np.float32) + .5) * height / sh - .5, 0, height - 1)
    x0, y0 = sx.astype(int), sy.astype(int)
    x1, y1 = np.minimum(x0 + 1, width - 1), np.minimum(y0 + 1, height - 1)
    fx, fy = (sx - x0).astype(np.float32)[None, :, None], (sy - y0).astype(np.float32)[:, None, None]
    # Lerp(a,b,t)=a+(b-a)*t mirrors Unity Color.Lerp's interior values.
    upper = source[y0[:, None], x0[None, :]]
    upper = upper + (source[y0[:, None], x1[None, :]] - upper) * fx
    lower = source[y1[:, None], x0[None, :]]
    lower = lower + (source[y1[:, None], x1[None, :]] - lower) * fx
    resized = upper + (lower - upper) * fy
    target = np.full((640, 640, 3), np.float32(114 / 255), dtype=np.float32)
    target[top:top + sh, left:left + sw] = resized
    return np.ascontiguousarray(target.transpose(2, 0, 1)[None])


def decode(np, raw, width, height, threshold=.45):
    if raw.shape != (1, 10, 8400):
        raise ValueError("unexpected fruit output")
    out = raw[0]
    candidates = []
    for index in range(8400):
        scores = out[4:, index]
        # C# max comparison ignores NaN/negative class channels.
        valid_scores = np.where(np.isnan(scores), -1, scores)
        category = int(valid_scores.argmax())
        score = float(valid_scores[category])
        cx, cy, w, h = (float(x) for x in out[:4, index])
        if not threshold <= score <= 1 or not all(math.isfinite(x) for x in (cx, cy, w, h)) or w <= 0 or h <= 0:
            continue
        candidates.append({"score": score, "class_id": category, "pixel_box": [cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2]})
    kept = []
    # NMS in un-clipped model coordinates, as in production. evaluation.iou
    # validates normalized boxes; use the same area formula without image bounds.
    def raw_iou(a, b):
        overlap = max(0, min(a[2], b[2]) - max(a[0], b[0])) * max(0, min(a[3], b[3]) - max(a[1], b[1]))
        return overlap / max(.0001, (a[2] - a[0]) * (a[3] - a[1]) + (b[2] - b[0]) * (b[3] - b[1]) - overlap)
    for d in sorted(candidates, key=lambda d: -d["score"]):
        if not any(raw_iou(d["pixel_box"], old["pixel_box"]) > .45 for old in kept):
            kept.append(d)
    scale = min(640 / width, 640 / height)
    left, top = (640 - round(width * scale)) // 2, (640 - round(height * scale)) // 2
    result = []
    for d in kept:
        a = d["pixel_box"]
        b = [max(0, min(1, (a[n] - (left if n % 2 == 0 else top)) / scale / (width if n % 2 == 0 else height))) for n in range(4)]
        if b[2] > b[0] and b[3] > b[1]:
            result.append({"box": b, "score": d["score"], "class_id": d["class_id"]})
    if len(result) > 512:
        raise ValueError("more than 512 fruit proposals")
    return result


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--manifest", type=Path, required=True)
    parser.add_argument("--grant", type=Path, required=True)
    parser.add_argument("--run", type=Path, required=True)
    args = parser.parse_args()
    rows = json.loads(args.manifest.read_text(encoding="utf-8"))
    manifest_sha = validate_manifest(rows)
    if {r["split"] for r in rows} != {"development"}:
        raise ValueError("this runner only handles development diagnostic; no holdout access")
    grant = json.loads(args.grant.read_text(encoding="utf-8"))
    validate_grant(grant, manifest_sha, len(rows))
    for row in rows:
        if hashlib.sha256((ROOT / row["path"]).read_bytes()).hexdigest() != row["sha256"]:
            raise ValueError("image bytes changed after label lock")
    if hashlib.sha256(MODEL.read_bytes()).hexdigest() != MODEL_SHA256:
        raise ValueError("pinned fruit model changed")
    args.run = args.run.resolve()
    if ROOT.resolve() not in args.run.parents:
        raise ValueError("run output must stay inside experiment")
    args.run.mkdir(parents=True, exist_ok=False)
    for name, data in (("manifest.json", rows), ("grant.json", grant), ("source-lock.json", {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in ROOT.glob("*.py")})):
        with (args.run / name).open("x", encoding="utf-8") as f:
            json.dump(data, f, indent=2, allow_nan=False)
    # The first inference-related import occurs only after reviewed grant checks.
    import numpy as np
    import onnxruntime as ort
    from PIL import Image

    started = time.monotonic()
    ort.disable_telemetry_events()
    options = ort.SessionOptions()
    options.intra_op_num_threads = 2
    options.inter_op_num_threads = 1
    options.execution_mode = ort.ExecutionMode.ORT_SEQUENTIAL
    session = ort.InferenceSession(str(MODEL), sess_options=options, providers=["CPUExecutionProvider"])
    if session.get_providers() != ["CPUExecutionProvider"]:
        raise ValueError("unexpected non-CPU provider")
    predictions, times, hashes = {}, {}, {}
    for row in rows:
        if time.monotonic() - started > grant["max_seconds"]:
            raise TimeoutError("manager CPU budget exhausted")
        with Image.open(ROOT / row["path"]) as image:
            image = image.convert("RGB")
            tensor = prepare_rgb(np, image)
            np.save(args.run / (row["id"] + "-input.npy"), tensor, allow_pickle=False)
            before = time.monotonic()
            output = session.run(["output0"], {"images": tensor})[0]
            times[row["id"]] = time.monotonic() - before
            np.save(args.run / (row["id"] + "-output.npy"), output, allow_pickle=False)
            predictions[row["id"]] = decode(np, output, *image.size)
            hashes[row["id"]] = {"input": hashlib.sha256(tensor.tobytes()).hexdigest(), "output": hashlib.sha256(output.tobytes()).hexdigest()}
    result = evaluate(rows, predictions, "development")
    for name, data in (("predictions.json", predictions), ("metrics.json", result), ("runtime.json", {"provider": session.get_providers(), "onnxruntime": ort.__version__, "model_sha256": MODEL_SHA256, "seconds": time.monotonic() - started, "inference_seconds": times, "tensor_sha256": hashes, "threshold": .45, "nms_iou": .45, "pipeline": "canonical images exactly as manifest; Unity Graphics.Blit parity not established by CPU-only run"})):
        with (args.run / name).open("x", encoding="utf-8") as f:
            json.dump(data, f, indent=2, allow_nan=False)
    print(json.dumps(result["overall"]))


if __name__ == "__main__":
    main()
