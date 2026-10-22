"""Read completed local artifacts using stdlib; never train, infer or select again."""
import csv
import hashlib
import io
import json
import math
import zipfile
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
RUNTIME = HERE / "outputs/local/runtime/sg-ml-upgrade01-572d6bb9925ed783"
OUT = RUNTIME / "outputs"
BASELINE_SHA = "e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2"
SOURCE_ID = "572d6bb9925ed7835670484b39971625ebee9f265b69b07fdfe9be292741e4ec"


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def canonical(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(",", ":"),
                                      ensure_ascii=False).encode()).hexdigest()


def probabilities(logits, temperature):
    values = [value / temperature for value in logits]
    exps = [math.exp(value - max(values)) for value in values]
    return [value / sum(exps) for value in exps]


def metrics(truth, probs, labels):
    predictions = [labels[max(range(len(p)), key=p.__getitem__)] for p in probs]
    support, predicted = Counter(truth), Counter(predictions)
    tp = Counter(y for y, p in zip(truth, predictions, strict=True) if y == p)
    per_class = {label: dict(support=support[label], correct=tp[label],
        recall=tp[label] / support[label] if support[label] else None,
        f1=2*tp[label] / (support[label]+predicted[label]) if support[label]+predicted[label] else 0.)
        for label in labels}
    return dict(n=len(truth), correct=sum(tp.values()), accuracy=sum(tp.values())/len(truth),
                macro_f1=sum(per_class[label]["f1"] for label in support)/len(support),
                per_class=per_class)


def assert_metrics(actual, expected):
    for name in ("n", "correct", "accuracy", "macro_f1"):
        assert abs(actual[name] - expected[name]) < 1e-12, (name, actual[name], expected[name])
    for label, row in actual["per_class"].items():
        for name, value in row.items():
            other = expected["per_class"][label][name]
            assert value == other if value is None else abs(value-other) < 1e-12


def audit():
    state = read(HERE / "outputs/local/state.json")
    assert state["stage"] == "completed_candidate_needs_review"
    assert not (HERE / "outputs/local/process.lock").exists()
    assert read(OUT / "status.json")["status"] == "CANDIDATE_ONLY_NEEDS_INDEPENDENT_REVIEW"
    manifest, policy = read(OUT / "source_manifest.json"), read(OUT / "policy.json")
    notebook_sha = sha(HERE / "train_upgrade01_native.ipynb")
    assert notebook_sha == "ce5273eaf8fb863acb9cb9e3f072066daa4e0743d3b0bd375213a2d5e704b2f7"
    assert manifest["source_id"] == SOURCE_ID
    manifest_without_id = {key: value for key, value in manifest.items() if key != "source_id"}
    assert hashlib.sha256(json.dumps(manifest_without_id, sort_keys=True).encode()).hexdigest() == SOURCE_ID
    sources = read(OUT / "source_cells.json")
    for name, digest in manifest["source_files_sha256"].items():
        assert hashlib.sha256(sources[name].encode()).hexdigest() == digest
        assert sources[name] == (HERE / name).read_text(encoding="utf-8")
    assert sha(HERE / "policy.json") == manifest["policy_sha256"]
    assert policy == read(HERE / "policy.json")
    bundle = read(OUT / "baseline_metadata.json")
    bundle_bytes = json.dumps(bundle, sort_keys=True, separators=(",", ":"), ensure_ascii=False).encode()
    assert hashlib.sha256(bundle_bytes).hexdigest() == manifest["metadata_sha256"]
    local = read(OUT / "local_execution.json")
    assert local["notebook_sha256"] == notebook_sha and local["source_id"] == SOURCE_ID
    assert local["adapter_sha256"] == sha(HERE / "run_local.py")
    assert sha(REPO / "ml/artifacts/release/model.onnx") == BASELINE_SHA
    labels = read(OUT / "candidate-release/labels.json")
    assert labels == read(REPO / "docs/contracts/labels.json") == bundle["labels"]
    assert read(OUT / "candidate-release/preprocess.json") == bundle["preprocess"]

    partitions = {path.stem: read(path) for path in (OUT / "splits").glob("*.json")}
    identities = {name: canonical(rows) for name, rows in partitions.items()}
    assert identities == read(OUT / "splits_identity.json")
    seen = {key: set() for key in ("path", "sha256", "group_id")}
    for rows in partitions.values():
        for row in rows:
            for key, values in seen.items():
                assert row[key] not in values, (key, row[key])
                values.add(row[key])
    for name, content in bundle["base_csv"].items():
        actual_csv = (OUT / "splits/baseline" / (name + ".csv")).read_bytes()
        assert hashlib.sha256(actual_csv).hexdigest() == bundle["base_csv_sha256"][name]
        assert actual_csv == content.encode()
    for name in ("pv_test", "plantdoc_test"):
        baseline_rows = list(csv.DictReader(io.StringIO(bundle["base_csv"][name])))
        key = lambda row: (row["path"], row["sha256"], row["label"])
        assert {key(row) for row in baseline_rows} == {key(row) for row in partitions[name]}

    lock = read(OUT / "locked_selection.json")
    lock_sha = sha(OUT / "locked_selection.json")
    assert lock_sha == read(OUT / "locked_selection.sha256.json")["sha256"]
    stamp = read(OUT / "test_started.json")
    assert stamp["locked_sha256"] == lock_sha
    assert datetime.fromisoformat(lock["locked_at"]) < datetime.fromisoformat(stamp["timestamp"])
    assert lock["source_id"] == SOURCE_ID and lock["splits"] == identities
    assert lock["test_used_for_selection"] is False
    assert sha(OUT / "calibration/pd_cal_logits.json") == lock["calibration_logits_sha256"]
    runs = {}
    for candidate in policy["candidates"]:
        name = candidate["name"]
        folder = OUT / "runs" / name
        done, history = read(folder / "complete.json"), read(folder / "history.json")
        assert done == lock["candidates"][name]
        assert done["identity"] == dict(source_id=SOURCE_ID, policy=policy,
                                         candidate=candidate, splits=identities)
        assert sha(folder / "best.pt") == done["best_sha256"]
        assert [row["epoch"] for row in history] == list(range(1, done["final_epoch"]+1))
        best = max(history, key=lambda row: row["pd_select_macro_f1"])
        assert best["pd_select_macro_f1"] == done["pd_select"]["macro_f1"]
        assert best["pv_val_macro_f1"] == done["pv_val"]["macro_f1"]
        runs[name] = dict(final_epoch=done["final_epoch"], best_epoch=best["epoch"],
            pd_select_f1=done["pd_select"]["macro_f1"], pv_val_f1=done["pv_val"]["macro_f1"],
            seconds=sum(row["seconds"] for row in history))
    floor = policy["baseline_pv_val_macro_f1"] - policy["pv_val_macro_f1_drop_guard"]
    eligible = [name for name, run in runs.items() if run["pv_val_f1"] >= floor]
    winner = max(eligible or list(runs), key=lambda name: (runs[name]["pd_select_f1"], runs[name]["pv_val_f1"]))
    assert lock["candidate"] == winner and lock["pv_validation_guard_passed"] == bool(eligible)
    assert sha(OUT / "runs" / winner / "best.pt") == lock["checkpoint_sha256"]

    comparison = read(OUT / "comparison.json")
    assert comparison == read(OUT / "candidate-release/release.json")
    assert comparison["locked_selection_sha256"] == lock_sha
    assert sha(OUT / "candidate-release/model.onnx") == comparison["model_sha256"]
    evaluated = {}
    for name in ("pv_test", "plantdoc_test"):
        rows = partitions[name]
        predictions = read(OUT / "evaluation" / name / "predictions.json")
        assert len(predictions) == len(rows)
        probs = []
        for row, prediction in zip(rows, predictions, strict=True):
            assert (row["path"], row["sha256"], row["label"]) == (
                prediction["path"], prediction["sha256"], prediction["truth"])
            p = probabilities(prediction["logits"], lock["temperature"])
            assert max(abs(a-b) for a, b in zip(p, prediction["probabilities"], strict=True)) < 1e-12
            probs.append(p)
        truth = [row["label"] for row in rows]
        candidate_metrics = metrics(truth, probs, labels)
        assert_metrics(candidate_metrics, comparison["tests"][name]["candidate"]["metrics"])
        by_path = {row["path"]: row for row in bundle["baseline_predictions"][name]}
        baseline_metrics = metrics(truth, [by_path[row["path"]]["probabilities"] for row in rows], labels)
        assert_metrics(baseline_metrics, comparison["tests"][name]["baseline"])
        accepted = [(p, y) for p, y in zip(probs, truth, strict=True) if max(p) >= lock["threshold"]["threshold"]]
        accepted_correct = sum(labels[max(range(len(p)), key=p.__getitem__)] == y for p, y in accepted)
        threshold_point = comparison["tests"][name]["candidate"]["at_locked_threshold"]
        assert threshold_point["accepted"] == len(accepted)
        assert abs(threshold_point["accuracy"] - accepted_correct/len(accepted)) < 1e-12
        evaluated[name] = dict(baseline=baseline_metrics, candidate=candidate_metrics,
                               accepted=len(accepted), accepted_correct=accepted_correct,
                               coverage=len(accepted)/len(rows))

    cal = read(OUT / "calibration/pd_cal_logits.json")
    assert [(r["path"], r["sha256"], r["truth"]) for r in cal] == [
        (r["path"], r["sha256"], r["label"]) for r in partitions["pd_cal"]]
    scores = []
    for temperature in policy["temperature_grid"]:
        nll = -sum(math.log(max(probabilities(r["logits"], temperature)[labels.index(r["truth"])], 1e-12))
                   for r in cal) / len(cal)
        scores.append((nll, abs(temperature-1), temperature))
    assert min(scores)[2] == lock["temperature"]
    cal_probs = [probabilities(row["logits"], lock["temperature"]) for row in cal]
    minimum = max(policy["threshold_minimum_accepted"], math.ceil(policy["threshold_minimum_coverage"]*len(cal)))
    eligible_thresholds = []
    for i in range(101):
        kept = [(p, r["truth"]) for p, r in zip(cal_probs, cal, strict=True) if max(p) >= i/100]
        good = sum(labels[max(range(len(p)), key=p.__getitem__)] == y for p, y in kept)
        if len(kept) >= minimum and good/len(kept) >= policy["threshold_target_accuracy"]:
            eligible_thresholds.append(i/100)
    assert lock["threshold"]["target_met"] == bool(eligible_thresholds)
    assert lock["threshold"]["threshold"] == (eligible_thresholds[0] if eligible_thresholds else policy["fallback_threshold"])
    parity = read(OUT / "candidate-release/parity.json")
    assert parity["n"] == parity["argmax_matches"] == len(set(parity["paths"])) == 200
    assert parity["max_softmax_abs_error"] < 1e-4
    samples = read(OUT / "candidate-release/sample_predictions.json")
    assert len(samples) == 20
    for sample in samples:
        assert sha(OUT / "candidate-release" / sample["image"]) == sample["sha256"]

    archive_path = Path(state["candidate_zip"])
    with zipfile.ZipFile(archive_path) as archive:
        assert archive.testzip() is None
        names = archive.namelist()
        assert len(names) == len(set(names))
        for name in names:
            assert "latest.pt" not in Path(name).parts and ".." not in Path(name).parts
            assert hashlib.sha256(archive.read(name)).hexdigest() == sha(OUT / name)
    assert not any(name in __import__("sys").modules for name in ("torch", "numpy", "onnxruntime"))
    report = dict(
        status="ARTIFACT_AUDIT_PASS_QUALITY_REJECTED_DO_NOT_PROMOTE",
        audited_utc=datetime.now(timezone.utc).isoformat(), independent_reviewer=False,
        audit_scope="Stdlib recomputation/artifact verification; no new training/inference or model selection",
        source_id=SOURCE_ID, notebook_sha256=notebook_sha,
        zip_sha256=sha(archive_path), zip_bytes=archive_path.stat().st_size, zip_files=len(names),
        model_sha256=comparison["model_sha256"], baseline_sha256_unchanged=BASELINE_SHA,
        runs=runs, selected=winner, validation_guard_floor=floor,
        validation_guard_passed=bool(eligible), threshold=lock["threshold"],
        tests=evaluated, numerical_test_gate=comparison["numerical_test_gate"],
        parity_pipeline_evidence={key: value for key, value in parity.items() if key != "paths"},
        parity_independently_rerun=False, latency_pipeline_evidence=comparison["latency_cpu"],
        decision="Do not integrate: both saved validation-selected checkpoints fail PV guard; selected candidate PV test drops >1 percentage point; calibration target not met",
        old_test_selection_bias=True, no_independent_new_field_test=True,
        retuned_after_test=False, production_modified=False)
    path = HERE / "evidence/local-result-audit.json"
    path.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
    print(json.dumps({key: report[key] for key in ("status", "zip_sha256", "zip_files", "runs", "selected", "decision")}, indent=2))


if __name__ == "__main__":
    audit()
