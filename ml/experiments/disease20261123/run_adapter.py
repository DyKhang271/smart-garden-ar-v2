"""Train and assess a domain-gated adapter to the released MobileNetV3 classifier."""

import argparse
import hashlib
import io
import sys
import time
from importlib.metadata import version
from pathlib import Path
from types import SimpleNamespace

ROOT = Path(__file__).resolve().parent
PREVIOUS = ROOT.parent / "disease20261031"
sys.path.insert(0, str(PREVIOUS))

from preprocess_parity import EXPECTED_API_HELPERS_SHA256, api_helpers_ast, helpers_digest, oriented_rgb
from protocol import (BASELINE_SHA, LABELS, PREPROCESS, REPO, atomic_bytes, atomic_json,
                      calibrate, check_contract, digest, file_sha, metrics, process_lock,
                      read_json, require_grant, source_identity)

POLICY = {
    "field_masses": [0.25, 0.5, 0.8],
    "regularization_c": [0.01, 0.1, 1.0],
    "maximum_blends": [0.35, 0.6, 1.0],
    "gate_c": 0.1,
    "maximum_iterations": 600,
    "feature_node": "/Flatten_output_0",
    "feature_count": 960,
    "threads": 2,
    "batch_size": 8,
}


def session(model, threads):
    import onnxruntime as ort

    options = ort.SessionOptions()
    options.intra_op_num_threads = threads
    options.inter_op_num_threads = 1
    return ort.InferenceSession(model, options, providers=["CPUExecutionProvider"])


def serving_preprocess():
    import numpy as np
    from PIL import Image

    path = REPO / "model-server/app/inference.py"
    tree = api_helpers_ast(path.read_text(encoding="utf-8"))
    if helpers_digest(tree) != EXPECTED_API_HELPERS_SHA256:
        raise ValueError("Serving preprocessing changed")
    namespace = {"np": np, "Image": Image}
    exec(compile(tree, str(path), "exec"), namespace)
    return namespace["preprocess"]


def batches(rows, data_root, batch_size):
    import numpy as np
    from PIL import Image, ImageOps

    preprocess = serving_preprocess()
    spec = SimpleNamespace(**PREPROCESS)
    for start in range(0, len(rows), batch_size):
        arrays = []
        for row in rows[start:start + batch_size]:
            path = (data_root / row["path"]).resolve()
            if not path.is_relative_to(data_root):
                raise ValueError("Image outside data root")
            payload = path.read_bytes()
            if hashlib.sha256(payload).hexdigest() != row["sha256"]:
                raise ValueError("Changed image: " + row["path"])
            with Image.open(io.BytesIO(payload)) as image:
                arrays.append(preprocess(oriented_rgb(image, ImageOps), spec))
        yield np.concatenate(arrays)


def feature_session(baseline):
    import onnx
    from onnx import TensorProto, helper

    model = onnx.load(baseline)
    features = helper.make_tensor_value_info(POLICY["feature_node"], TensorProto.FLOAT,
                                             ["batch", POLICY["feature_count"]])
    model.graph.output.append(features)
    onnx.checker.check_model(model)
    return session(model.SerializeToString(), POLICY["threads"])


def collect(features, rows, data_root, role):
    import numpy as np

    all_logits, all_features = [], []
    input_name = features.get_inputs()[0].name
    for i, inputs in enumerate(batches(rows, data_root, POLICY["batch_size"]), start=1):
        logits, embedding = features.run(["logits", POLICY["feature_node"]], {input_name: inputs})
        all_logits.append(logits)
        all_features.append(embedding)
        if i % 200 == 0:
            print(role, min(i * POLICY["batch_size"], len(rows)), "/", len(rows), flush=True)
    return np.concatenate(all_logits), np.concatenate(all_features)


def scored(rows, logits):
    return [{"path": row["path"], "label": row["label"], "role": row["role"], "logits": values.tolist()}
            for row, values in zip(rows, logits, strict=True)]


def train_weights(y, field, field_mass):
    import numpy as np

    weights = np.empty(len(y))
    for domain, mass in ((field, field_mass), (~field, 1 - field_mass)):
        support = np.bincount(y[domain], minlength=len(LABELS))
        relative = 1 / np.sqrt(support[y[domain]])
        weights[domain] = relative * (mass * len(y) / relative.sum())
    return weights


def adapted(params, logits, embedding):
    import numpy as np
    from scipy.special import expit

    x = (embedding - np.asarray(params["mean"], dtype=np.float32)) / np.asarray(params["scale"], dtype=np.float32)
    gate = expit(x @ np.asarray(params["gate_weight"], dtype=np.float32) + np.float32(params["gate_bias"]))
    specialist = x @ np.asarray(params["class_weight"], dtype=np.float32).T + np.asarray(params["class_bias"], dtype=np.float32)
    return logits + np.float32(params["blend"]) * gate[:, None] * (specialist - logits)


def choose(train, select, pv_val, datasets, quality):
    import numpy as np
    from sklearn.linear_model import LogisticRegression
    from sklearn.preprocessing import StandardScaler
    from threadpoolctl import threadpool_limits

    _, train_feature = train
    y = np.array([LABELS.index(r["label"]) for r in datasets["train"]])
    field = np.array([r["domain"] == "legacy_field" for r in datasets["train"]])
    scaler = StandardScaler().fit(train_feature)
    x = scaler.transform(train_feature).astype(np.float64)
    baseline = {"select": metrics(scored(datasets["select"], select[0])),
                "pv_val": metrics(scored(datasets["pv_val"], pv_val[0]))}
    floor = max(baseline["pv_val"]["macro_f1"], quality["baseline_pv_val_macro_f1"]) - quality["pv_val_macro_f1_drop_guard"]
    trials, best_params, best_key = [], None, None
    with threadpool_limits(limits=POLICY["threads"]):
        gate = LogisticRegression(C=POLICY["gate_c"], class_weight="balanced", max_iter=POLICY["maximum_iterations"]).fit(x, field)
        if max(gate.n_iter_) >= POLICY["maximum_iterations"]:
            raise RuntimeError("Domain gate did not converge")
        for mass in POLICY["field_masses"]:
            weights = train_weights(y, field, mass)
            for regularization in POLICY["regularization_c"]:
                head = LogisticRegression(C=regularization, max_iter=POLICY["maximum_iterations"]).fit(x, y, sample_weight=weights)
                if max(head.n_iter_) >= POLICY["maximum_iterations"] or not np.array_equal(head.classes_, np.arange(len(LABELS))):
                    raise RuntimeError("Specialist did not converge or lost a class")
                for blend in POLICY["maximum_blends"]:
                    recipe = {"field_mass": mass, "regularization_c": regularization, "blend": blend}
                    params = {**recipe, "mean": scaler.mean_.tolist(), "scale": scaler.scale_.tolist(),
                              "gate_weight": gate.coef_[0].tolist(), "gate_bias": float(gate.intercept_[0]),
                              "class_weight": head.coef_.tolist(), "class_bias": head.intercept_.tolist()}
                    field_f1 = metrics(scored(datasets["select"], adapted(params, *select)))["macro_f1"]
                    pv_f1 = metrics(scored(datasets["pv_val"], adapted(params, *pv_val)))["macro_f1"]
                    eligible = pv_f1 >= floor and field_f1 > baseline["select"]["macro_f1"]
                    trials.append({**recipe, "pd_select_macro_f1": field_f1, "pv_val_macro_f1": pv_f1, "eligible": eligible})
                    key = (field_f1, pv_f1, -blend)
                    if eligible and (best_key is None or key > best_key):
                        best_params, best_key = params, key
    return best_params, {"baseline": baseline, "pv_val_macro_f1_floor": floor, "trials": trials}


def export_model(baseline, params, temperature, target):
    import numpy as np
    import onnx
    from onnx import helper, numpy_helper

    model = onnx.load(baseline)
    last = model.graph.node[-1]
    if list(last.output) != ["logits"] or last.op_type != "Gemm":
        raise ValueError("Unexpected released classifier output")
    last.output[0] = "adapt_base_logits"
    for name, array in {
        "mean": params["mean"], "scale": params["scale"], "gate_weight": np.asarray(params["gate_weight"])[:, None],
        "gate_bias": [params["gate_bias"]], "class_weight": np.asarray(params["class_weight"]).T,
        "class_bias": params["class_bias"], "blend": params["blend"], "temperature": temperature,
    }.items():
        model.graph.initializer.append(numpy_helper.from_array(np.asarray(array, dtype=np.float32), "adapt_" + name))
    for kind, inputs, output in [
        ("Sub", [POLICY["feature_node"], "adapt_mean"], "centered"),
        ("Div", ["adapt_centered", "adapt_scale"], "features"),
        ("Gemm", ["adapt_features", "adapt_gate_weight", "adapt_gate_bias"], "domain_logit"),
        ("Sigmoid", ["adapt_domain_logit"], "domain_score"),
        ("Mul", ["adapt_domain_score", "adapt_blend"], "strength"),
        ("Gemm", ["adapt_features", "adapt_class_weight", "adapt_class_bias"], "field_logits"),
        ("Sub", ["adapt_field_logits", "adapt_base_logits"], "residual"),
        ("Mul", ["adapt_residual", "adapt_strength"], "correction"),
        ("Add", ["adapt_base_logits", "adapt_correction"], "uncalibrated"),
        ("Div", ["adapt_uncalibrated", "adapt_temperature"], None),
    ]:
        model.graph.node.append(helper.make_node(kind, inputs, ["adapt_" + output if output else "logits"]))
    onnx.checker.check_model(model)
    atomic_bytes(target, model.SerializeToString())


def runtime_checks(features, rows, data_root, params, temperature, candidate, quality):
    import numpy as np
    from scipy.special import softmax

    ort = session(str(candidate), 1)
    name = ort.get_inputs()[0].name
    maximum_error, matches = 0., 0
    for inputs in batches(rows, data_root, POLICY["batch_size"]):
        base, values = features.run(["logits", POLICY["feature_node"]], {features.get_inputs()[0].name: inputs})
        expected = softmax(adapted(params, base, values) / temperature, axis=1)
        actual = softmax(ort.run(["logits"], {name: inputs})[0], axis=1)
        maximum_error = max(maximum_error, float(np.max(np.abs(expected - actual))))
        matches += int(np.count_nonzero(expected.argmax(1) == actual.argmax(1)))
    example = next(batches(rows[:1], data_root, 1))
    for _ in range(10):
        ort.run(["logits"], {name: example})
    durations = []
    for _ in range(100):
        start = time.perf_counter()
        ort.run(["logits"], {name: example})
        durations.append((time.perf_counter() - start) * 1000)
    p95 = float(np.percentile(durations, 95))
    return {"parity": {"n": len(rows), "argmax_matches": matches, "maximum_softmax_error": maximum_error,
                       "passed": matches == len(rows) and maximum_error < 1e-4},
            "cpu_latency": {"p95_ms": p95, "median_ms": float(np.median(durations)), "runs": len(durations),
                            "threads": 1, "passed": p95 <= quality["cpu_latency_p95_limit_ms"]}}


def fit(folder, datasets, data_root, baseline, identity, quality):
    if any((folder / name).exists() for name in ("selection.json", "locked_selection.json", "test_started.json")):
        raise RuntimeError("Fit may not replace a recorded selection")
    features = feature_session(baseline)
    train, select, pv_val = (collect(features, datasets[role], data_root, role) for role in ("train", "select", "pv_val"))
    params, trials = choose(train, select, pv_val, datasets, quality)
    atomic_json(folder / "selection.json", {"identity": identity, **trials, "selected": params is not None})
    if params is None:
        print("NO_ELIGIBLE_VALIDATION_CANDIDATE")
        return
    adapter = folder / "adapter.json"
    atomic_json(adapter, params)
    cal = datasets["cal"]
    cal_base, cal_feature = collect(features, cal, data_root, "cal")
    cal_scored = scored(cal, adapted(params, cal_base, cal_feature))
    calibration = calibrate(cal_scored, [], quality)
    atomic_json(folder / "cal_predictions.json", cal_scored)
    atomic_json(folder / "locked_selection.json", {"identity": identity, "adapter_sha256": file_sha(adapter),
                "selection_sha256": file_sha(folder / "selection.json"), "cal_predictions_sha256": file_sha(folder / "cal_predictions.json"),
                "calibration": calibration, "cal_baseline": metrics(scored(cal, cal_base)), "threshold": quality["serving_threshold"]})
    print("VALIDATION_SELECTION_LOCKED")


def evaluate(folder, datasets, data_root, baseline, identity, quality):
    lock_path = folder / "locked_selection.json"
    lock = read_json(lock_path)
    if lock["identity"] != identity or any(file_sha(folder / filename) != lock[key] for filename, key in (
        ("adapter.json", "adapter_sha256"), ("selection.json", "selection_sha256"), ("cal_predictions.json", "cal_predictions_sha256"),
    )):
        raise ValueError("Run identity or frozen input changed")
    test_path = folder / "test_started.json"
    stamp = {"locked_selection_sha256": file_sha(lock_path)}
    if test_path.exists() and read_json(test_path) != stamp:
        raise ValueError("Selection changed after test began")
    if (folder / "evaluation.json").exists():
        raise RuntimeError("Evaluation is already recorded")
    atomic_json(test_path, stamp)
    features = feature_session(baseline)
    params = read_json(folder / "adapter.json")
    temperature = lock["calibration"]["temperature"]
    result = {"identity": identity, "lock": stamp, "threshold": lock["threshold"], "temperature": temperature,
              "blind_field": {"n": 0, "quality_gate_passed": False}, "ood": {"n": 0, "quality_gate_passed": False}}
    for role in ("pv_test", "legacy_test"):
        rows = datasets[role]
        base, embedding = collect(features, rows, data_root, role)
        base_rows, candidate_rows = scored(rows, base), scored(rows, adapted(params, base, embedding))
        atomic_json(folder / (role + "_predictions.json"), {"baseline": base_rows, "candidate_before_temperature": candidate_rows})
        result[role] = {"baseline": metrics(base_rows), "candidate": metrics(candidate_rows, temperature)}
    pv_baseline, pv_candidate = (result["pv_test"][key] for key in ("baseline", "candidate"))
    accuracy_drop = pv_baseline["accuracy"] - pv_candidate["accuracy"]
    recall_drops = {name: pv_baseline["recall"][index] - pv_candidate["recall"][index]
                    for index, name in enumerate(LABELS) if pv_baseline["support"][index] >= 20}
    pv_passed = (accuracy_drop <= quality["post_test_maximum_pv_accuracy_drop"] + 1e-12 and
                 max(recall_drops.values()) <= quality["maximum_pv_class_recall_drop"] + 1e-12)
    result["pv_regression"] = {"passed": pv_passed, "accuracy_drop": accuracy_drop, "class_recall_drops": recall_drops}
    result["status"] = "QUALITY_REJECTED"
    if pv_passed:
        candidate = folder / "candidate.onnx"
        export_model(baseline, params, temperature, candidate)
        parity_rows = datasets["legacy_test"] + datasets["pv_test"][:131] + datasets["pv_test"][-1:]
        checks = runtime_checks(features, parity_rows, data_root, params, temperature, candidate, quality)
        result["candidate"] = {"sha256": file_sha(candidate), **checks}
        if all(check["passed"] for check in checks.values()):
            result["status"] = "DEVELOPMENT_CANDIDATE_NOT_FIELD_VALIDATED"
    atomic_json(folder / "evaluation.json", result)
    print(result["status"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=["fit", "evaluate"])
    parser.add_argument("--run-dir", type=Path, required=True)
    parser.add_argument("--verified-plan-dir", type=Path, required=True)
    parser.add_argument("--data-root", type=Path, required=True)
    parser.add_argument("--grant", type=Path, required=True)
    args = parser.parse_args()
    require_grant(args.grant, {"fit": "train", "evaluate": "evaluate"}[args.action])
    if args.action == "evaluate":
        require_grant(args.grant, "export")
    check_contract()
    baseline = REPO / "ml/artifacts/release/model.onnx"
    if file_sha(baseline) != BASELINE_SHA or read_json(baseline.with_name("labels.json")) != LABELS:
        raise ValueError("Baseline artifact or labels changed")
    plan = read_json(args.verified_plan_dir / "plan.json")
    verified = read_json(args.verified_plan_dir / "verified-data.json")
    preparation = read_json(args.verified_plan_dir / "preparation.json")
    if (preparation["plan_sha256"] != digest(plan) or verified["source_id"] != preparation["source_id"]
            or verified["source_id"] != source_identity() or verified["count"] != len(plan["rows"])
            or verified["split_sha256"] != plan["split_sha256"]):
        raise ValueError("Requires the independently prepared and image-verified partition plan")
    roles = ("train", "select", "pv_val", "cal", "pv_test", "legacy_test")
    datasets = {role: [r for r in plan["rows"] if r["role"] == role] for role in roles}
    if set(plan["role_counts"]) != set(roles) or {role: len(rows) for role, rows in datasets.items()} != plan["role_counts"]:
        raise ValueError("Unexpected development partitions")
    identity = {"source_sha256": file_sha(__file__), "prior_protocol_source_id": source_identity(),
                "split_sha256": plan["split_sha256"], "plan_sha256": preparation["plan_sha256"], "baseline_sha256": BASELINE_SHA,
                "policy": POLICY, "labels": LABELS, "preprocess": PREPROCESS,
                "dependencies": {package: version(package) for package in ("numpy", "scikit-learn", "scipy", "onnx", "onnxruntime", "Pillow")}}
    run = args.run_dir.resolve()
    outputs = ROOT / "outputs"
    if run == outputs or not run.is_relative_to(outputs):
        raise ValueError("Outputs must be isolated below this experiment's outputs directory")
    quality = read_json(PREVIOUS / "policy.json")
    with process_lock(run):
        action = fit if args.action == "fit" else evaluate
        action(run, datasets, args.data_root.resolve(), baseline, identity, quality)


if __name__ == "__main__":
    main()
