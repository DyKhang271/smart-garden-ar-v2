"""Fruit-only, stdlib evaluation. Importing this module never loads a model.

Boxes use normalized top-left xyxy. Predictions must already be decoded/NMSed;
score is only for deterministic matching order, never an implicit threshold.
"""
from __future__ import annotations

import hashlib
import json
import math
import re
from collections import defaultdict
from pathlib import PurePosixPath

SPLITS = {"train", "validation", "test", "development"}
NEGATIVE_KINDS = {"leaf_only", "soil", "background", "plant_no_fruit"}


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(",", ":"), allow_nan=False).encode()).hexdigest()


def box(value):
    if not isinstance(value, (list, tuple)) or len(value) != 4:
        raise ValueError("box must be normalized top-left xyxy")
    if any(isinstance(x, bool) or not isinstance(x, (int, float)) or not math.isfinite(x) for x in value):
        raise ValueError("non-finite/non-numeric box")
    x0, y0, x1, y1 = value
    if not (0 <= x0 < x1 <= 1 and 0 <= y0 < y1 <= 1):
        raise ValueError("box outside image or empty")
    return value


def iou(a, b):
    a, b = box(a), box(b)
    area = max(0, min(a[2], b[2]) - max(a[0], b[0])) * max(0, min(a[3], b[3]) - max(a[1], b[1]))
    return area / ((a[2] - a[0]) * (a[3] - a[1]) + (b[2] - b[0]) * (b[3] - b[1]) - area)


def validate_manifest(rows):
    """Validate reviewed exhaustive labels and leakage groups before inference/tune.

    near_duplicate_group must be supplied by a separate image/contact-sheet audit;
    file SHA does not establish absence of near duplicates. All derived crops keep
    their original capture_group and origin_group, even when pixel hashes change.
    """
    if not isinstance(rows, list) or not rows:
        raise ValueError("empty manifest")
    ids, paths, groups = set(), set(), defaultdict(set)
    for row in rows:
        for key in ("id", "path", "sha256", "source", "source_revision", "license", "annotation_reviewer",
                    "capture_group", "origin_group", "near_duplicate_group", "split", "kind"):
            if not isinstance(row.get(key), str) or not row[key].strip():
                raise ValueError(f"missing {key}")
        if row["id"] in ids or row["path"] in paths:
            raise ValueError("duplicate id/path")
        if not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_.-]{0,127}", row["id"]):
            raise ValueError("unsafe prediction/tensor file id")
        ids.add(row["id"])
        paths.add(row["path"])
        path = PurePosixPath(row["path"])
        if path.is_absolute() or ".." in path.parts or "\\" in row["path"] or ":" in row["path"]:
            raise ValueError("unsafe relative image path")
        if not re.fullmatch(r"[0-9a-f]{64}", row["sha256"]):
            raise ValueError("invalid SHA256")
        if row["split"] not in SPLITS or row.get("annotation_status") != "exhaustive_reviewed":
            raise ValueError("unlocked split or incomplete annotations")
        if row["kind"] not in NEGATIVE_KINDS | {"fruit"} or not isinstance(row.get("boxes"), list):
            raise ValueError("invalid image kind/boxes")
        if (row["kind"] == "fruit") != bool(row["boxes"]):
            raise ValueError("negative cannot contain fruit; positive needs reviewed fruit")
        for item in row["boxes"]:
            box(item)
        for key in ("sha256", "capture_group", "origin_group", "near_duplicate_group"):
            groups[(key, row[key])].add(row["split"])
    if any(len(splits) > 1 for splits in groups.values()):
        raise ValueError("duplicate/capture/origin/near-duplicate group crosses splits")
    return digest(rows)


def wilson(successes, total):
    if not total:
        return None
    z, p = 1.959963984540054, successes / total
    denominator = 1 + z * z / total
    midpoint = (p + z * z / (2 * total)) / denominator
    radius = z * math.sqrt(p * (1 - p) / total + z * z / (4 * total * total)) / denominator
    return [max(0, midpoint - radius), min(1, midpoint + radius)]


def evaluate(rows, predictions, split, iou_threshold=.5):
    manifest_sha256 = validate_manifest(rows)
    if split not in SPLITS or not 0 < iou_threshold <= 1:
        raise ValueError("invalid split/IoU")
    selected = [r for r in rows if r["split"] == split]
    if not selected or set(predictions) != {r["id"] for r in selected}:
        raise ValueError("predictions must cover precisely every selected image, including empty outputs")
    records = []
    for row in selected:
        detections = predictions[row["id"]]
        if not isinstance(detections, list):
            raise ValueError("predictions must be lists")
        for d in detections:
            box(d["box"])
            score = d.get("score")
            if isinstance(score, bool) or not isinstance(score, (int, float)) or not math.isfinite(score) or not 0 <= score <= 1:
                raise ValueError("invalid prediction confidence")
        used, matches = set(), []
        # Conventional score-descending greedy detection matching, class agnostic.
        for index in sorted(range(len(detections)), key=lambda n: (-detections[n]["score"], n)):
            available = [(iou(detections[index]["box"], target), gt) for gt, target in enumerate(row["boxes"]) if gt not in used]
            best_overlap, gt = max(available, default=(-1, -1))
            if best_overlap >= iou_threshold:
                used.add(gt)
                matches.append({"prediction": index, "reference": gt, "iou": best_overlap})
        tp = len(matches)
        records.append({"id": row["id"], "kind": row["kind"], "tp": tp, "fp": len(detections) - tp,
                        "fn": len(row["boxes"]) - tp, "prediction_count": len(detections),
                        "reference_count": len(row["boxes"]), "count_error": len(detections) - len(row["boxes"]), "matches": matches})

    def summary(items):
        tp, fp, fn = (sum(r[k] for r in items) for k in ("tp", "fp", "fn"))
        negative = [r for r in items if r["kind"] in NEGATIVE_KINDS]
        alarm = sum(r["prediction_count"] > 0 for r in negative)
        n = len(items)
        return {"images": n, "tp": tp, "fp": fp, "fn": fn,
                "precision": tp / (tp + fp) if tp + fp else None,
                "recall": tp / (tp + fn) if tp + fn else None,
                "fp_per_image": fp / n if n else None,
                "count_mae": sum(abs(r["count_error"]) for r in items) / n if n else None,
                "count_bias": sum(r["count_error"] for r in items) / n if n else None,
                "negative_images": len(negative), "negative_images_with_false_alarm": alarm,
                "negative_fp_per_image": sum(r["fp"] for r in negative) / len(negative) if negative else None,
                "negative_false_alarm_rate": alarm / len(negative) if negative else None,
                "negative_false_alarm_rate_wilson95": wilson(alarm, len(negative))}

    return {"manifest_sha256": manifest_sha256, "predictions_sha256": digest(predictions), "split": split,
            "iou_threshold": iou_threshold, "threshold_applied_by_evaluator": False,
            "overall": summary(records), "by_kind": {kind: summary([r for r in records if r["kind"] == kind]) for kind in sorted({r["kind"] for r in records})},
            "images": records, "limitations": "Single-source/group-correlated data cannot establish phone-field accuracy; labels must be exhaustive and reviewed."}
