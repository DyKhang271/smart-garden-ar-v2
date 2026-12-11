"""Create reviewed diagnostic lock once, before any model scores are read."""
import hashlib
import json
from pathlib import Path

from evaluation import validate_manifest
from prepare_regression import ROOT, write


def main():
    original = json.loads((ROOT / "canonical-candidates.json").read_text())
    supplement = json.loads((ROOT / "green-supplement-candidates.json").read_text())
    positive = json.loads((ROOT / "manual-positive-labels-draft.json").read_text())["images"]
    green = json.loads((ROOT / "manual-green-labels-draft.json").read_text())["images"]
    approved = {"agrob-positive-reddish-0", "agrob-positive-reddish-1", "agrob-positive-riped-0", "agrob-positive-riped-1",
                "agrob-positive-green-supplement-0", "agrob-positive-green-supplement-1"}
    # Independent review requested continuous half-open image boundary at512.
    positive["agrob-positive-reddish-0"][1][2] = 512
    positive["agrob-positive-riped-1"][2][3] = 512
    positive["agrob-positive-riped-1"][5][3] = 512
    labels = {**positive, **green}
    rows, rejected = [], []
    for row in original + supplement:
        if row["kind"] == "fruit" and row["id"] not in approved:
            rejected.append({"id": row["id"], "sha256": row["sha256"], "reason": "Excluded before model scores: independent visual review could not resolve exhaustive count/extent of occluded or clipped fruit"})
            continue
        row["boxes"] = [[value / 512 for value in b] for b in labels[row["id"]]] if row["kind"] == "fruit" else []
        row["annotation_reviewer"] = "/root/fruit_quality_1103 + independent /root/fruit_quality_review_1103; direct visual image review before inference"
        row["annotation_status"] = "exhaustive_reviewed"
        row["bbox_policy"] = "Identifiable visible tomato extent; occluded/cut fruit included, no amodal/maturity inference; continuous normalized top-left xyxy"
        if row["id"].startswith("pv-"):
            row["source"] = "https://huggingface.co/datasets/mohanty/PlantVillage"
            row["source_revision"] = "9e97599868962bd0079b8db4b7f1efa9185fa1e7"
        assert hashlib.sha256((ROOT / row["path"]).read_bytes()).hexdigest() == row["sha256"]
        assert hashlib.sha256((ROOT / row["raw_path"]).read_bytes()).hexdigest() == row["raw_sha256"]
        rows.append(row)
    rows.sort(key=lambda r: r["id"])
    lock = validate_manifest(rows)
    write(ROOT / "locked-regression-manifest.json", json.dumps(rows, indent=2, allow_nan=False).encode())
    write(ROOT / "locked-regression-rejected.json", json.dumps(rejected, indent=2).encode())
    record = {"manifest_sha256": lock, "manifest_file_sha256": hashlib.sha256((ROOT / "locked-regression-manifest.json").read_bytes()).hexdigest(),
              "images": len(rows), "positive_images": sum(r["kind"] == "fruit" for r in rows), "reference_fruit": sum(len(r["boxes"]) for r in rows),
              "negative_images": sum(r["kind"] != "fruit" for r in rows), "rejected_ambiguous_positive_crops": len(rejected),
              "all_split": "development", "source_groups": ["agrob-farm-sequences-date-ambiguous", "pv-packaged-capture-unknown"],
              "holdout_available": False, "tuning_or_promotion_authorized_by_this_lock": False,
              "scores_seen_at_lock": False, "limitations": "Diagnostic regression only; two source groups, adjacent video frames, six positive crops/20 visible-fruit references, no field generalization or Unity capture resize parity proof"}
    write(ROOT / "locked-regression.json", json.dumps(record, indent=2).encode())
    request = {"authorized": False, "scope": "fruit_cpu_baseline_only", "owner": "/root/fruit_quality_1103",
               "model_sha256": "0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a", "manifest_sha256": lock,
               "threads": 2, "max_images": len(rows), "max_seconds": 600, "requested_max_ram_bytes": 1_073_741_824,
               "estimated_new_run_disk_bytes": 225_000_000, "score_threshold": .45, "nms_iou": .45,
               "runner_sha256": hashlib.sha256((ROOT / "run_baseline.py").read_bytes()).hexdigest(),
               "expires_utc": None, "manager_must_create_separate_authorized_grant": True,
               "command": "python ml/experiments/fruit20261103/run_baseline.py --manifest ml/experiments/fruit20261103/locked-regression-manifest.json --grant <manager-grant.json> --run ml/experiments/fruit20261103/runs/baseline-cpu-01"}
    write(ROOT / "resource-request.json", json.dumps(request, indent=2).encode())
    print(json.dumps(record))


if __name__ == "__main__":
    main()
