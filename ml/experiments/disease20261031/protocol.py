"""Metadata, metrics and durable I/O. Importing this module never loads ML libraries."""
import contextlib
import hashlib
import json
import math
import os
import socket
import uuid
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parent
REPO = ROOT.parents[2]
BASELINE_SHA = "e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2"
LABELS = json.loads((REPO / "docs/contracts/labels.json").read_text(encoding="utf-8"))
PREPROCESS = {"resize": 256, "center_crop": 224, "color": "RGB", "mean": [0.485, 0.456, 0.406], "std": [0.229, 0.224, 0.225], "layout": "NCHW"}


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False, allow_nan=False).encode()).hexdigest()


def file_sha(path):
    result = hashlib.sha256()
    with Path(path).open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            result.update(block)
    return result.hexdigest()


def read_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8"))


def atomic_bytes(path, data):
    path = Path(path); path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(path.name + "." + uuid.uuid4().hex + ".tmp")
    try:
        with temporary.open("xb") as stream:
            stream.write(data); stream.flush(); os.fsync(stream.fileno())
        os.replace(temporary, path)
    finally:
        if temporary.exists():
            temporary.unlink()


def atomic_json(path, value):
    atomic_bytes(path, (json.dumps(value, indent=2, ensure_ascii=False, allow_nan=False) + "\n").encode())


def source_identity():
    return digest({p.name: file_sha(p) for p in sorted(ROOT.iterdir()) if p.is_file() and p.suffix in {".py", ".json", ".md", ".txt"} and p.name != "HANDOFF.md"})


def check_contract():
    if read_json(REPO / "ml/artifacts/release/preprocess.json") != PREPROCESS:
        raise ValueError("Serving preprocess changed; independent protocol review required")
    if (REPO / "ml/artifacts/release/model.onnx.sha256").read_text().split()[0] != BASELINE_SHA:
        raise ValueError("Baseline sidecar identity changed")
    if len(LABELS) != 10 or len(set(LABELS)) != 10:
        raise ValueError("Ten-label contract changed")


def require_grant(path, action, now=None):
    grant = read_json(path)
    now = now or datetime.now(timezone.utc)
    expires = datetime.fromisoformat(grant["expires_at_utc"].replace("Z", "+00:00"))
    if (grant.get("resource_owner") != "disease20261031" or grant.get("source_id") != source_identity()
            or grant.get("manager_released_resources") is not True or grant.get("other_gpu_jobs_held") is not True
            or action not in grant.get("allowed_actions", []) or not grant.get("approved_by")
            or expires.tzinfo is None or expires <= now):
        raise RuntimeError("A current manager grant bound to this source/action is required before ML imports or image verification")
    return grant


@contextlib.contextmanager
def process_lock(folder):
    path = Path(folder) / "process.lock"; path.parent.mkdir(parents=True, exist_ok=True)
    token = uuid.uuid4().hex
    with path.open("x", encoding="utf-8") as stream:
        json.dump({"pid": os.getpid(), "host": socket.gethostname(), "token": token}, stream)
        stream.flush(); os.fsync(stream.fileno())
    try:
        yield
    finally:
        if path.exists() and read_json(path).get("token") == token:
            path.unlink()


def verify_pointer(folder, pointer):
    checksum = pointer["sha256"]
    if len(checksum) != 64 or any(c not in "0123456789abcdef" for c in checksum) or pointer["file"] != "checkpoints/" + checksum + ".pt":
        raise ValueError("Invalid checkpoint pointer")
    path = Path(folder) / pointer["file"]
    if path.is_symlink() or not path.is_file() or file_sha(path) != checksum:
        raise ValueError("Checkpoint missing or tampered")
    return path


def commit_checkpoint(folder, save_callback, value, pointer_name="latest.json"):
    """Write immutable bytes before committing pointer; never overwrite its old target."""
    folder = Path(folder); directory = folder / "checkpoints"; directory.mkdir(parents=True, exist_ok=True)
    temporary = directory / (uuid.uuid4().hex + ".tmp")
    try:
        with temporary.open("xb") as stream:
            save_callback(value, stream); stream.flush(); os.fsync(stream.fileno())
        checksum = file_sha(temporary); target = directory / (checksum + ".pt")
        if target.exists():
            if file_sha(target) != checksum:
                raise ValueError("Content-addressed target corrupted")
            temporary.unlink()
        else:
            os.replace(temporary, target)
        pointer = {"file": "checkpoints/" + checksum + ".pt", "sha256": checksum}
        atomic_json(folder / pointer_name, pointer)
        return pointer
    finally:
        if temporary.exists():
            temporary.unlink()


def softmax(logits, temperature=1):
    if temperature <= 0 or not math.isfinite(temperature) or len(logits) != 10 or any(not math.isfinite(x) for x in logits):
        raise ValueError("Invalid ten-class logits/temperature")
    maximum = max(logits)
    values = [math.exp((v - maximum) / temperature) for v in logits]
    return [v / sum(values) for v in values]


def wilson(correct, total):
    if total == 0:
        return [0.0, 1.0]
    p = correct / total; z = 1.959963984540054; denominator = 1 + z * z / total
    middle = (p + z * z / (2 * total)) / denominator
    delta = z * math.sqrt(p * (1 - p) / total + z * z / (4 * total * total)) / denominator
    return [max(0, middle - delta), min(1, middle + delta)]


def metrics(rows, temperature=1, threshold=.6):
    confusion = [[0] * 10 for _ in LABELS]; accepted = correct = accepted_correct = 0
    nll = brier = 0.; bins = [[] for _ in range(10)]
    for row in rows:
        truth = LABELS.index(row["label"]); probabilities = softmax(row["logits"], temperature)
        predicted = max(range(10), key=probabilities.__getitem__); confidence = probabilities[predicted]
        good = predicted == truth; correct += good; confusion[truth][predicted] += 1
        accepted += confidence >= threshold; accepted_correct += good and confidence >= threshold
        nll -= math.log(max(probabilities[truth], 1e-15))
        brier += sum((v - (i == truth)) ** 2 for i, v in enumerate(probabilities))
        bins[min(9, int(confidence * 10))].append((confidence, good))
    count = len(rows); recall = []; f1 = []
    for i in range(10):
        support = sum(confusion[i]); predicted_count = sum(r[i] for r in confusion)
        recall.append(confusion[i][i] / support if support else None)
        if support:
            f1.append(2 * confusion[i][i] / (support + predicted_count))
    return {"n": count, "accuracy": correct / count if count else None, "macro_f1": sum(f1) / len(f1) if f1 else None,
            "macro_f1_scope": "classes_with_truth_support_only", "supported_class_count": len(f1),
            "support": [sum(r) for r in confusion], "recall": recall, "confusion": confusion,
            "accepted": accepted, "coverage": accepted / count if count else 0,
            "accepted_accuracy": accepted_correct / accepted if accepted else None, "accepted_wilson95": wilson(accepted_correct, accepted),
            "nll": nll / count if count else None, "brier": brier / count if count else None,
            "ece10": sum(abs(sum(c for c, _ in b) / len(b) - sum(g for _, g in b) / len(b)) * len(b) / count for b in bins if b) if count else None}


def calibrate(positive, negative, policy):
    """Only dedicated CAL partitions may be passed here; threshold stays serving .6."""
    if not positive or any(r["role"] not in {"cal", "ood_cal"} for r in positive + negative):
        raise ValueError("Calibration requires disjoint CAL-only rows")
    temperature = min(policy["temperature_grid"], key=lambda t: metrics(positive, t)["nll"])
    result = metrics(positive, temperature, policy["serving_threshold"])
    false_accepts = sum(max(softmax(r["logits"], temperature)) >= policy["serving_threshold"] for r in negative)
    upper = wilson(false_accepts, len(negative))[1]
    eligible = (result["accepted"] >= policy["minimum_calibration_accepted"] and result["coverage"] >= policy["minimum_calibration_coverage"]
                and result["accepted_wilson95"][0] >= policy["accepted_accuracy_wilson_lower_target"] and bool(negative)
                and upper <= policy["ood_false_accept_wilson_upper_target"])
    return {"temperature": temperature, "threshold": policy["serving_threshold"], "positive": result,
            "ood_n": len(negative), "ood_false_accepts": false_accepts, "ood_false_accept_wilson_upper95": upper,
            "quality_gate_passed": eligible, "note": "Missing/insufficient OOD or uncertain confidence bound blocks quality acceptance, not exploratory training."}


def regression_comparison(predictions, baseline, policy):
    """Paired legacy regression audit, never used to select/tune a checkpoint."""
    expected = {r["path"]: r for r in baseline}
    if len(expected) != len(baseline) or len(predictions) != len(baseline) or {r["path"] for r in predictions} != set(expected):
        raise ValueError("Baseline/candidate observations differ")
    baseline_logits = []
    for row in predictions:
        old = expected[row["path"]]
        if row["label"] != old["truth"]:
            raise ValueError("Frozen test labels changed")
        baseline_logits.append({"label": old["truth"], "logits": [math.log(max(p, 1e-30)) for p in old["probabilities"]]})
    old = metrics(baseline_logits); new = metrics(predictions)
    drops = [old["recall"][i] - new["recall"][i] for i in range(10) if old["support"][i] >= 20]
    return {"baseline": old, "candidate": new, "accuracy_drop": old["accuracy"] - new["accuracy"],
            "maximum_supported_class_recall_drop": max(drops, default=0),
            "pv_guard_passed": old["accuracy"] - new["accuracy"] <= policy["post_test_maximum_pv_accuracy_drop"] + 1e-12
                and max(drops, default=0) <= policy["maximum_pv_class_recall_drop"] + 1e-12}
