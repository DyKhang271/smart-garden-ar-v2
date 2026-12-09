"""CPU experiment for fruit-box agreement after horizontal reflection."""

from __future__ import annotations

import hashlib
import sys
import time
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT.parent / "fruit20261103"))
from evaluation import iou
from run_baseline import MODEL, MODEL_SHA256, prepare_rgb


PROPOSAL_FLOOR = 0.15
MATCH_IOU = 0.45
BASELINE_THRESHOLD = 0.45
EDGE = 640
POLICIES = [
    {"agreement_score": agreement, "single_view_score": singleton}
    for agreement in (0.30, 0.35, 0.40, 0.45, 0.50, 0.55)
    for singleton in (0.55, 0.65, 0.75, 1.0)
]


def cpu_session():
    import onnxruntime as ort

    if hashlib.sha256(MODEL.read_bytes()).hexdigest() != MODEL_SHA256:
        raise ValueError("expected the pinned release Laboro model")
    ort.disable_telemetry_events()
    options = ort.SessionOptions()
    options.intra_op_num_threads = 2
    options.inter_op_num_threads = 1
    options.execution_mode = ort.ExecutionMode.ORT_SEQUENTIAL
    session = ort.InferenceSession(str(MODEL), sess_options=options, providers=["CPUExecutionProvider"])
    if session.get_providers() != ["CPUExecutionProvider"]:
        raise ValueError("expected CPU-only ONNX Runtime")
    return session


def undo_reflection(detection):
    x0, y0, x1, y1 = detection["box"]
    return {**detection, "box": [1 - x1, y0, 1 - x0, y1]}


def suppress_overlaps(candidates):
    kept = []
    for candidate in sorted(candidates, key=lambda d: -d["score"]):
        if not any(iou(candidate["box"], d["box"]) > MATCH_IOU for d in kept):
            kept.append(candidate)
    if len(kept) > 512:
        raise ValueError("more than 512 fruit proposals")
    return kept


def decode(raw, width, height, *, threshold):
    """Mirror release FruitPhotoDetector.Decode geometry, including clipped NMS."""
    if raw.shape != (1, 10, 8400) or min(width, height) <= 0:
        raise ValueError("invalid fruit output shape or image size")
    scale = min(np.float32(EDGE) / width, np.float32(EDGE) / height)
    content_width, content_height = max(1, round(width * scale)), max(1, round(height * scale))
    left, top = (EDGE - content_width) // 2, (EDGE - content_height) // 2
    cx, cy, box_width, box_height = raw[0, :4]
    scores = raw[0, 4:]
    usable_scores = np.where(scores > 0, scores, 0)
    category = usable_scores.argmax(axis=0)
    score = usable_scores.max(axis=0)
    valid = (score >= np.float32(threshold)) & (score <= 1) & np.isfinite(raw[0, :4]).all(axis=0)
    valid &= (box_width > 0) & (box_height > 0)
    if content_width < EDGE:
        valid &= (cx >= left) & (cx < left + content_width)
    if content_height < EDGE:
        valid &= (cy >= top) & (cy < top + content_height)
    candidates = []
    for index in np.flatnonzero(valid):
        half_width = box_width[index] * np.float32(0.5)
        half_height = box_height[index] * np.float32(0.5)
        coordinates = np.clip([
            (cx[index] - half_width - np.float32(left)) / np.float32(content_width),
            (cy[index] - half_height - np.float32(top)) / np.float32(content_height),
            (cx[index] + half_width - np.float32(left)) / np.float32(content_width),
            (cy[index] + half_height - np.float32(top)) / np.float32(content_height),
        ], 0, 1).tolist()
        if coordinates[2] > coordinates[0] and coordinates[3] > coordinates[1]:
            candidates.append({"box": coordinates, "score": float(score[index]), "class_id": int(category[index])})
    return suppress_overlaps(candidates)


def infer_views(session, image):
    if image.size != (512, 512):
        raise ValueError("expected a canonical 512 x 512 capture")
    original = prepare_rgb(np, image)
    reflected = np.ascontiguousarray(original[..., ::-1])
    started = time.perf_counter()
    first = session.run(["output0"], {"images": original})[0]
    baseline_time = time.perf_counter() - started
    started = time.perf_counter()
    second = session.run(["output0"], {"images": reflected})[0]
    reflection_time = time.perf_counter() - started
    return {
        "baseline": decode(first, 512, 512, threshold=BASELINE_THRESHOLD),
        "original": decode(first, 512, 512, threshold=PROPOSAL_FLOOR),
        "reflected": [undo_reflection(d) for d in decode(second, 512, 512, threshold=PROPOSAL_FLOOR)],
        "forward_seconds": [baseline_time, reflection_time],
    }


def paired_boxes(original, reflected):
    """Match each proposal at most once, independent of maturity class."""
    compatible = []
    for i, first in enumerate(original):
        for j, second in enumerate(reflected):
            overlap = iou(first["box"], second["box"])
            if overlap >= MATCH_IOU:
                compatible.append((-overlap, -(first["score"] + second["score"]), i, j))
    used_original, used_reflected, paired = set(), set(), []
    for _, _, i, j in sorted(compatible):
        if i in used_original or j in used_reflected:
            continue
        used_original.add(i)
        used_reflected.add(j)
        first, second = original[i], reflected[j]
        first_score, second_score = first["score"], second["score"]
        combined_score = first_score + second_score
        paired.append({
            "box": [(a * first_score + b * second_score) / combined_score
                    for a, b in zip(first["box"], second["box"], strict=True)],
            "score": combined_score / 2,
            "class_id": (first if first_score >= second_score else second)["class_id"],
        })
    singletons = [d for i, d in enumerate(original) if i not in used_original]
    singletons.extend(d for j, d in enumerate(reflected) if j not in used_reflected)
    return paired, singletons


def apply_policy(pairing, *, agreement_score, single_view_score):
    paired, singletons = pairing
    candidates = [d for d in paired if d["score"] >= agreement_score]
    candidates.extend(d for d in singletons if d["score"] >= single_view_score)
    return suppress_overlaps(candidates)


def predict(session, image, policy):
    views = infer_views(session, image)
    candidate = apply_policy(paired_boxes(views["original"], views["reflected"]), **policy)
    return views["baseline"], candidate, views["forward_seconds"]
