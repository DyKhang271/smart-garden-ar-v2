"""Evaluate fixed reflection policies on reviewed development images only."""

import argparse
import hashlib
import json
import statistics
from pathlib import Path

from PIL import Image

from reflection import (
    BASELINE_THRESHOLD,
    MATCH_IOU,
    MODEL_SHA256,
    POLICIES,
    PROPOSAL_FLOOR,
    ROOT,
    apply_policy,
    cpu_session,
    infer_views,
    paired_boxes,
)
from evaluation import NEGATIVE_KINDS, digest, evaluate, validate_manifest

OLD_ROOT = ROOT.parent / "fruit20261103"


def load_json(path):
    return json.loads(path.read_text(encoding="utf-8"))


def save_json(path, data):
    with path.open("x", encoding="utf-8") as output:
        json.dump(data, output, indent=2, allow_nan=False)
        output.write("\n")


def compact(report):
    return {"overall": report["overall"], "by_kind": report["by_kind"]}


def meets_safeguards(baseline, candidate):
    before, after = baseline["overall"], candidate["overall"]
    return (
        after["fp"] <= before["fp"]
        and after["recall"] >= before["recall"] - 0.02
        and candidate["by_kind"]["fruit"]["count_mae"] <= baseline["by_kind"]["fruit"]["count_mae"]
        and all(candidate["by_kind"][kind]["fp"] <= baseline["by_kind"][kind]["fp"]
                for kind in baseline["by_kind"].keys() & NEGATIVE_KINDS)
    )


def rank(record):
    after = record["metrics"]["overall"]
    return (after["negative_images_with_false_alarm"], after["fp"], -after["tp"],
            record["metrics"]["by_kind"]["fruit"]["count_mae"], record["policy"]["single_view_score"],
            -record["policy"]["agreement_score"])


def freeze(calibration, output):
    entries = load_json(calibration / "unreviewed.json")
    exclusions = load_json(ROOT / "review_decisions.json")["excluded"]
    if not set(exclusions) <= {row["id"] for row in entries}:
        raise ValueError("reviewed exclusion missing from prepared images")
    reviewed = [{**row, "annotation_status": "exhaustive_reviewed", "annotation_reviewer": "CPU experiment visual audit"}
                for row in entries if row["id"] not in exclusions]
    old = load_json(OLD_ROOT / "locked-regression-manifest.json")
    rows = old + reviewed
    paths = {row["id"]: folder / row["path"] for group, folder in ((old, OLD_ROOT), (reviewed, ROOT)) for row in group}
    manifest_hash = validate_manifest(rows)
    for row in rows:
        if hashlib.sha256(paths[row["id"]].read_bytes()).hexdigest() != row["sha256"]:
            raise ValueError(f"reviewed image changed: {row['id']}")
    save_json(output / "manifest.json", rows)
    save_json(output / "protocol.json", {
        "manifest_sha256": manifest_hash,
        "model_sha256": MODEL_SHA256,
        "source_sha256": {path.name: hashlib.sha256(path.read_bytes()).hexdigest()
                          for path in sorted(ROOT.glob("*.py"))},
        "baseline_score": BASELINE_THRESHOLD,
        "proposal_score_floor": PROPOSAL_FLOOR,
        "agreement_iou": MATCH_IOU,
        "evaluation_iou": 0.5,
        "policies": POLICIES,
        "exclusions": exclusions,
        "selection": "Among policies meeting local safeguards, minimize negative alarms and total FP, then maximize TP, then minimize positive MAE. Ties prefer lower singleton cutoff then higher agreement cutoff. If none meet safeguards, report the best diagnostic policy by the same order and flag it.",
        "safeguards": "No extra total FP or FP by negative kind; recall loss <= 0.02; positive count MAE cannot increase.",
        "promotion": "Separate source validation, demonstrated false-positive benefit, device parity and latency required.",
    })
    return rows, paths


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--calibration", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=False)
    rows, paths = freeze(args.calibration, args.output)

    session = cpu_session()
    views = {}
    for row in rows:
        with Image.open(paths[row["id"]]) as image:
            views[row["id"]] = infer_views(session, image)
    save_json(args.output / "views.json", views)

    baseline = {image_id: view["baseline"] for image_id, view in views.items()}
    reference_report = evaluate(rows, baseline, "development")
    pairings = {image_id: paired_boxes(view["original"], view["reflected"]) for image_id, view in views.items()}
    results = []
    for policy in POLICIES:
        predictions = {image_id: apply_policy(pairing, **policy) for image_id, pairing in pairings.items()}
        candidate_report = evaluate(rows, predictions, "development")
        results.append({"policy": policy, "safeguards_met": meets_safeguards(reference_report, candidate_report),
                        "metrics": compact(candidate_report)})
    admissible = [record for record in results if record["safeguards_met"]]
    choice = min(admissible or results, key=rank)
    selected = {image_id: apply_policy(pairing, **choice["policy"]) for image_id, pairing in pairings.items()}
    combined_report = evaluate(rows, selected, "development")
    subsets = {}
    for name, source_rows in (
        ("locked_regression", load_json(OLD_ROOT / "locked-regression-manifest.json")),
        ("added_agrob", [row for row in rows if row["id"].startswith(("agrob-a-", "agrob-b-"))]),
        ("plantdoc_negatives", [row for row in rows if row["source"] == "PlantDoc"]),
    ):
        subsets[name] = {label: compact(evaluate(source_rows, {row["id"]: predictions[row["id"]] for row in source_rows}, "development"))
                         for label, predictions in (("baseline", baseline), ("candidate", selected))}
    timings = [tuple(view["forward_seconds"]) for view in views.values()]
    result = {
        "models": {"baseline": reference_report, "candidate": combined_report},
        "subsets": subsets,
        "selected": choice,
        "selected_policy_sha256": digest(choice["policy"]),
        "policies": sorted(results, key=rank),
        "median_forward_ms": {"baseline": 1000 * statistics.median(first for first, _ in timings),
                              "candidate": 1000 * statistics.median(first + second for first, second in timings)},
    }
    save_json(args.output / "result.json", result)
    save_json(args.output / "selected-policy.json", choice["policy"])
    print(json.dumps({"policy": choice["policy"], "calibration_safeguards_passed": choice["safeguards_met"],
                      "baseline": reference_report["overall"], "candidate": combined_report["overall"]}, indent=2))


if __name__ == "__main__":
    main()
