"""Evaluate the deployed four-class engine on locally matched locked test images."""

import argparse
import csv
import hashlib
import json
import sys
from collections import Counter
from io import StringIO
from pathlib import Path
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
MODEL = ROOT / "ml/artifacts/disease-mobile-a"
sys.path[:0] = [str(ROOT), str(ROOT / "model-server")]

from app.config import Settings  # noqa: E402, I001
from app.inference import Engine, ImageError  # noqa: E402
from backend.app.errors import ApiError  # noqa: E402
from backend.app.images import decode, require_diagnosis_detail  # noqa: E402

LABELS = {
    "Tomato___Bacterial_spot": "tomato_bacterial_spot",
    "Tomato___Early_blight": "tomato_early_blight",
    "Tomato___Late_blight": "tomato_late_blight",
    "Tomato___healthy": "tomato_healthy",
    "__ood__": "__ood__",
}
OUTSIDE_LABELS = {
    "__ood__",
    "Tomato___Leaf_Mold",
    "Tomato___Septoria_leaf_spot",
    "Tomato___Spider_mites Two-spotted_spider_mite",
    "Tomato___Target_Spot",
    "Tomato___Tomato_mosaic_virus",
    "Tomato___Tomato_Yellow_Leaf_Curl_Virus",
}
HEALTHY = LABELS["Tomato___healthy"]


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def csv_rows(data):
    return list(csv.DictReader(StringIO(data.decode("utf-8-sig"))))


def contract_label(label):
    if label in OUTSIDE_LABELS:
        return "__ood__"
    return LABELS[label]


def local_images(ml, test_sha):
    images = {}
    for manifest in sorted((ml / "data/splits").glob("*.csv")):
        for row in csv_rows(manifest.read_bytes()):
            path = ml / row["path"]
            if path.is_file():
                images[row["sha256"]] = path

    for subdir in ("ab-locked", "expansion-20261123/bangladesh-field-v2"):
        for path in sorted((ml / "data/raw" / subdir).glob("*")):
            if path.is_file():
                images[path.stem] = path
    indexed = set(images.values())
    needed = test_sha - images.keys()
    for subdir in ("plantdoc", "plantvillage"):
        for path in (ml / "data/raw" / subdir).rglob("*"):
            if path.suffix.lower() not in {".jpg", ".jpeg", ".png"} or path in indexed:
                continue
            digest = sha256(path.read_bytes())
            if digest in needed:
                images[digest] = path
                needed.remove(digest)
    return images


def score(engine, path, row):
    data = path.read_bytes()
    if sha256(data) != row["sha256"]:
        raise ValueError(f"Input SHA-256 mismatch for {path.name}")
    media = "image/png" if data.startswith(b"\x89PNG\r\n\x1a\n") else "image/jpeg"
    result = {
        "sha256": row["sha256"],
        "source": row["source"],
        "group": row["group"],
        "truth": contract_label(row["label"]),
        "source_label": row["label"],
        "local_path": path.relative_to(ROOT).as_posix(),
        "input_rejected": "",
        "model_error": "",
        "predicted": "",
        "confidence": "",
    }
    try:
        require_diagnosis_detail(decode(data, media))
    except ApiError as error:
        result["input_rejected"] = error.code
    try:
        prediction = engine.predict(data, media)
    except ImageError as error:
        result["model_error"] = error.code
    else:
        result["predicted"] = prediction["label"]
        result["confidence"] = prediction["confidence"]
    return result


def counts(rows, threshold):
    totals = Counter({
        "n": len(rows),
        "input_rejected": 0,
        "model_error": 0,
        "known_rejected_by_threshold": 0,
        "known_correct_rejected_by_threshold": 0,
        "known_wrong_rejected_by_threshold": 0,
        "known_correct_accepted": 0,
        "known_wrong_accepted": 0,
        "healthy_as_disease_accepted": 0,
        "wrong_disease_accepted": 0,
        "diseased_as_healthy_accepted": 0,
        "outside_rejected_by_threshold": 0,
        "outside_as_healthy_accepted": 0,
        "outside_as_disease_accepted": 0,
    })
    for row in rows:
        truth, predicted, confidence = row["truth"], row["predicted"], row["confidence"]
        if row["input_rejected"]:
            totals["input_rejected"] += 1
        elif row["model_error"]:
            totals["model_error"] += 1
        elif truth == "__ood__":
            if confidence < threshold:
                totals["outside_rejected_by_threshold"] += 1
            elif predicted == HEALTHY:
                totals["outside_as_healthy_accepted"] += 1
            else:
                totals["outside_as_disease_accepted"] += 1
        elif confidence < threshold:
            totals["known_rejected_by_threshold"] += 1
            if truth == predicted:
                totals["known_correct_rejected_by_threshold"] += 1
            else:
                totals["known_wrong_rejected_by_threshold"] += 1
        elif truth == predicted:
            totals["known_correct_accepted"] += 1
        else:
            totals["known_wrong_accepted"] += 1
            if truth == HEALTHY:
                totals["healthy_as_disease_accepted"] += 1
            elif predicted == HEALTHY:
                totals["diseased_as_healthy_accepted"] += 1
            else:
                totals["wrong_disease_accepted"] += 1
    return dict(totals)


def sweep(rows, thresholds):
    cohorts = {"all": rows}
    for source in sorted({row["source"] for row in rows}):
        cohorts[source] = [row for row in rows if row["source"] == source]
    return {
        source: [
            {
                "threshold": threshold,
                "known": counts([r for r in subset if r["truth"] != "__ood__"], threshold),
                "outside": counts([r for r in subset if r["truth"] == "__ood__"], threshold),
                "by_label": {
                    label: counts([r for r in subset if r["truth"] == label], threshold)
                    for label in LABELS.values()
                },
            }
            for threshold in thresholds
        ]
        for source, subset in cohorts.items()
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bundle", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()

    release = json.loads((MODEL / "release.json").read_text(encoding="utf-8"))
    bundle_sha = sha256(args.bundle.read_bytes())
    if bundle_sha != release["source_bundle_sha256"]:
        raise ValueError("Bundle does not match the deployed model release")
    with ZipFile(args.bundle) as bundle:
        test_csv = bundle.read("locked_test.csv")
        test = csv_rows(test_csv)
        train = csv_rows(bundle.read("A_train.csv"))
        validation = csv_rows(bundle.read("shared_validation.csv"))
        bundled_model_sha = sha256(bundle.read(release["source_model"]))
    if bundled_model_sha != release["model_sha256"]:
        raise ValueError("Bundle model does not match the deployed model SHA-256")
    excluded = {row["sha256"] for row in train + validation}
    test_sha = {row["sha256"] for row in test}
    if test_sha & excluded or len(test_sha) != len(test) or {r["split"] for r in test} != {"test"}:
        raise ValueError("Locked test membership is inconsistent")

    thresholds = sorted({
        0.60, 0.65, 0.70, 0.75, 0.80, 0.85, 0.90, 0.95,
        release["confidence_threshold"], release["calibrated_threshold"],
    })
    paths = local_images(ROOT / "ml", test_sha)
    engine = Engine(Settings(model_dir=MODEL, ort_threads=1))
    rows = [score(engine, paths[row["sha256"]], row) for row in test if row["sha256"] in paths]
    if not rows:
        raise ValueError("No SHA-256 matches to locked test were available locally")

    coverage = {}
    for source in sorted({row["source"] for row in test}):
        coverage[source] = {
            "locked": dict(Counter(r["label"] for r in test if r["source"] == source)),
            "matched": dict(Counter(r["source_label"] for r in rows if r["source"] == source)),
        }
    summary = {
        "release": release,
        "locked_test_sha256": sha256(test_csv),
        "locked_test_size": len(test),
        "a_train_size": len(train),
        "shared_validation_size": len(validation),
        "matched_test_size": len(rows),
        "ort_providers": engine.session.get_providers(),
        "ort_threads": 1,
        "coverage": coverage,
        "sweep": sweep(rows, thresholds),
    }

    args.output.mkdir(parents=True, exist_ok=True)
    (args.output / "threshold-sweep.json").write_text(
        json.dumps(summary, ensure_ascii=False, indent=2) + "\n", encoding="utf-8",
    )
    with (args.output / "locked-test-predictions.csv").open("w", newline="", encoding="utf-8") as file:
        writer = csv.DictWriter(file, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)
    print(f"Matched {len(rows)}/{len(test)} locked test images. Wrote {args.output}")


if __name__ == "__main__":
    main()
