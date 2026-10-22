"""Locked, one-shot test evaluation and isolated calibrated ONNX candidate."""
import json
import math
import os
import shutil
import time
from datetime import datetime
from pathlib import Path
from zoneinfo import ZoneInfo

os.environ["MPLBACKEND"] = "Agg"
import matplotlib
matplotlib.use("Agg", force=True)
import matplotlib.pyplot as plt
import numpy as np
import onnx
import onnxruntime as ort
import torch
from PIL import Image
from sklearn.metrics import confusion_matrix
from torch import nn


class TemperatureModel(nn.Module):
    def __init__(self, backbone, temperature):
        super().__init__()
        self.backbone = backbone
        self.temperature = float(temperature)

    def forward(self, x):
        return self.backbone(x)/self.temperature


def calibration_metrics(probabilities, truth):
    p, y = np.asarray(probabilities), np.asarray(truth)
    confidence, predicted = p.max(1), p.argmax(1)
    ece = 0.
    for i in range(10):
        mask = (confidence >= i/10) & ((confidence <= 1) if i == 9 else (confidence < (i+1)/10))
        if mask.any():
            ece += mask.mean()*abs((predicted[mask] == y[mask]).mean()-confidence[mask].mean())
    onehot = np.eye(len(LABELS))[y]
    return dict(nll=float(-np.log(np.maximum(p[np.arange(len(y)), y], 1e-12)).mean()),
                brier=float(((p-onehot)**2).sum(1).mean()), ece10=float(ece))


def plot_evaluation(name, rows, probabilities, truth, threshold):
    folder = OUT/"evaluation"/name
    folder.mkdir(parents=True, exist_ok=True)
    pred = np.asarray(probabilities).argmax(1)
    cm = confusion_matrix(truth, pred, labels=list(range(len(LABELS))))
    short = [label.replace("tomato_", "") for label in LABELS]
    fig, ax = plt.subplots(figsize=(10, 9))
    ax.imshow(cm, cmap="Blues")
    ax.set(xticks=range(10), yticks=range(10), xticklabels=short, yticklabels=short,
           xlabel="Predicted", ylabel="True", title=f"{name}: n={len(truth)}")
    plt.setp(ax.get_xticklabels(), rotation=60, ha="right")
    for i in range(10):
        for j in range(10):
            ax.text(j, i, str(cm[i, j]), ha="center", va="center", fontsize=8)
    fig.tight_layout()
    fig.savefig(folder/"confusion.png", dpi=140)
    plt.close(fig)
    points = coverage_rows(probabilities, truth)
    fig, ax = plt.subplots(figsize=(7, 4))
    valid = [p for p in points if p["accuracy"] is not None]
    ax.plot([p["coverage"] for p in valid], [p["accuracy"] for p in valid], "o-", markersize=3)
    ax.axhline(.85, color="gray", linestyle="--")
    ax.set(xlabel="Coverage", ylabel="Accepted accuracy", xlim=(0, 1.02), ylim=(0, 1.02), title=name)
    fig.tight_layout()
    fig.savefig(folder/"coverage_accuracy.png", dpi=140)
    plt.close(fig)
    errors = []
    for i, (row, y, prediction, p) in enumerate(zip(rows, truth, pred, probabilities, strict=True)):
        if y != prediction:
            errors.append(dict(path=row["path"], sha256=row["sha256"], truth=LABELS[y],
                predicted=LABELS[int(prediction)], confidence=float(max(p)), index=i))
    # Deterministic ordering by source path, not cherry-picked easy failures.
    errors.sort(key=lambda e:e["path"])
    write_json(folder/"errors.json", errors)
    examples = errors[:20]
    if examples:
        fig, axes = plt.subplots(math.ceil(len(examples)/4), 4, figsize=(14, math.ceil(len(examples)/4)*3))
        axes = np.asarray(axes).reshape(-1)
        for ax in axes:
            ax.axis("off")
        for ax, error in zip(axes, examples):
            with Image.open(RESOLVED[error["path"]]) as image:
                ax.imshow(image.convert("RGB"))
            ax.set_title(error["truth"].replace("tomato_", "")+"\n→"+error["predicted"].replace("tomato_", ""), fontsize=8)
        fig.tight_layout()
        fig.savefig(folder/"errors_first20.png", dpi=110)
        plt.close(fig)
    accepted = next(p for p in points if abs(p["threshold"]-threshold) < 1e-9)
    write_json(folder/"coverage.json", points)
    write_json(folder/"confusion.json", cm.tolist())
    return dict(metrics=metrics_for(truth, probabilities), calibration=calibration_metrics(probabilities, truth),
                at_locked_threshold=accepted, threshold_selected_on_this_test=False)


def cpu_latency(model, session):
    torch.set_num_threads(1)
    x = torch.zeros(1, 3, 224, 224)
    def measure(function):
        for _ in range(10):
            function()
        samples = []
        for _ in range(100):
            start = time.perf_counter()
            function()
            samples.append((time.perf_counter()-start)*1000)
        return dict(runs=100, warmups=10, median_ms=float(np.median(samples)), p95_ms=float(np.percentile(samples, 95)))
    with torch.inference_mode():
        pt = measure(lambda:model(x))
    ort_ms = measure(lambda:session.run(["logits"], {"input":x.numpy()}))
    return dict(pytorch=pt, onnxruntime=ort_ms, threads=1, batch=1, includes_decode_network=False)


def candidate_export_and_test():
    lock = lock_candidate()  # Existing immutable lock is validated, never reselected.
    lock_hash = file_sha(OUT/"locked_selection.json")
    recorded_hash = json.loads((OUT/"locked_selection.sha256.json").read_text(encoding="utf-8"))["sha256"]
    if lock_hash != recorded_hash:
        raise ValueError("Selection lock modified after creation")
    test_stamp = OUT/"test_started.json"
    if test_stamp.exists() and json.loads(test_stamp.read_text(encoding="utf-8"))["locked_sha256"] != lock_hash:
        raise ValueError("Test cannot be rerun with a different selection")
    write_json(test_stamp, dict(locked_sha256=lock_hash, model_selected_before_test=True,
        timestamp=datetime.now(ZoneInfo("Asia/Bangkok")).isoformat()))
    folder = OUT/"candidate-release"
    folder.mkdir(parents=True, exist_ok=True)
    state = torch.load(OUT/"runs"/lock["candidate"]/"best.pt", map_location="cpu", weights_only=True)
    backbone = new_model()
    backbone.load_state_dict(state["model"])
    calibrated = TemperatureModel(backbone, lock["temperature"]).cpu().eval()
    path = folder/"model.onnx"
    torch.onnx.export(calibrated, torch.zeros(1, 3, 224, 224), str(path), opset_version=17,
        input_names=["input"], output_names=["logits"], dynamic_axes={"input":{0:"batch"}, "logits":{0:"batch"}}, dynamo=False)
    graph = onnx.load(path)
    onnx.checker.check_model(graph)
    if graph.opset_import[0].version != 17:
        raise ValueError("Wrong ONNX opset")
    inp, output = graph.graph.input[0], graph.graph.output[0]
    in_dims, out_dims = inp.type.tensor_type.shape.dim, output.type.tensor_type.shape.dim
    if (inp.name != "input" or output.name != "logits" or len(in_dims) != 4 or len(out_dims) != 2
            or not in_dims[0].dim_param or not out_dims[0].dim_param
            or [d.dim_value for d in in_dims[1:]] != [3,224,224] or out_dims[1].dim_value != len(LABELS)):
        raise ValueError("Candidate ONNX input/output/dynamic batch contract mismatch")
    options = ort.SessionOptions()
    options.intra_op_num_threads = options.inter_op_num_threads = 1
    session = ort.InferenceSession(str(path), options, providers=["CPUExecutionProvider"])
    # Exactly 200 distinct, already-frozen real test images; parity AFTER lock.
    parity_rows = PARTITIONS["plantdoc_test"][:100] + PARTITIONS["pv_test"][:200-min(100,len(PARTITIONS["plantdoc_test"]))]
    if len(parity_rows) != 200 or len({r["sha256"] for r in parity_rows}) != 200:
        raise ValueError("Need 200 distinct real images for parity")
    for row in parity_rows:
        if file_sha(RESOLVED[row["path"]]) != row["sha256"]:
            raise ValueError("Raw parity image changed after preparation")
    matches, maximum = 0, 0.
    with torch.inference_mode():
        for x, _ in DataLoader(CandidateImages(parity_rows,inference_transform()), batch_size=10, num_workers=0):
            pt = calibrated(x).softmax(1).numpy()
            on = torch.from_numpy(session.run(["logits"], {"input":x.numpy()})[0]).softmax(1).numpy()
            matches += int((pt.argmax(1) == on.argmax(1)).sum())
            maximum = max(maximum, float(abs(pt-on).max()))
    if matches != 200 or maximum >= 1e-4:
        raise ValueError("Candidate ONNX parity failed")
    parity = dict(n=200, argmax_matches=matches, max_softmax_abs_error=maximum,
                  paths=[r["path"] for r in parity_rows], temperature_embedded_in_graph=lock["temperature"])
    write_json(folder/"parity.json", parity)
    comparison = {}
    for name in ("pv_test", "plantdoc_test"):
        rows = PARTITIONS[name]
        raw_logits, truth = infer_rows(backbone, rows, "cuda")
        calibrated_probabilities = softmax_values(raw_logits, lock["temperature"])
        baseline = BUNDLE["baseline_predictions"][name]
        by_path = {p["path"]:p for p in baseline}
        if set(by_path) != {r["path"] for r in rows}:
            raise ValueError("Baseline comparison must use exactly identical test images")
        for row in rows:
            if by_path[row["path"]]["truth"] != row["label"]:
                raise ValueError("Baseline truth differs")
        baseline_probabilities = [by_path[r["path"]]["probabilities"] for r in rows]
        baseline_metrics = metrics_for(truth, baseline_probabilities)
        candidate_metrics = plot_evaluation(name, rows, calibrated_probabilities, truth, lock["threshold"]["threshold"])
        write_json(OUT/"evaluation"/name/"predictions.json", [dict(path=r["path"], sha256=r["sha256"], truth=LABELS[y],
            logits=[float(v) for v in l], probabilities=p) for r,y,l,p in zip(rows,truth,raw_logits,calibrated_probabilities,strict=True)])
        comparison[name] = dict(baseline=baseline_metrics, candidate=candidate_metrics,
            baseline_source="Archived, reviewed Phase05 A predictions; not fresh baseline inference",
            delta_accuracy=candidate_metrics["metrics"]["accuracy"]-baseline_metrics["accuracy"],
            delta_macro_f1=candidate_metrics["metrics"]["macro_f1"]-baseline_metrics["macro_f1"])
    cal_predictions = json.loads((OUT/"calibration/pd_cal_logits.json").read_text(encoding="utf-8"))
    cal_logits = [r["logits"] for r in cal_predictions]
    cal_truth = [LABELS.index(r["truth"]) for r in cal_predictions]
    write_json(OUT/"calibration/before_after.json", dict(before=calibration_metrics(softmax_values(cal_logits),cal_truth),
        after=calibration_metrics(softmax_values(cal_logits,lock["temperature"]),cal_truth), fitted_on="pd_cal ONLY"))
    samples = []
    for i,row in enumerate([r for label in LABELS for r in [r for r in PARTITIONS["pv_test"] if r["label"] == label][:2]]):
        dst = folder/"samples"/(f"{i:02d}_"+row["label"]+Path(RESOLVED[row["path"]]).suffix.lower())
        dst.parent.mkdir(exist_ok=True)
        shutil.copyfile(RESOLVED[row["path"]],dst)
        with Image.open(dst) as image:
            x = inference_transform()(image.convert("RGB")).unsqueeze(0).numpy()
        p = torch.from_numpy(session.run(["logits"], {"input":x})[0]).softmax(1).numpy()[0]
        top = p.argsort()[-3:][::-1]
        samples.append(dict(image=dst.relative_to(folder).as_posix(), sha256=file_sha(dst),source_path=row["path"],
            truth=row["label"], top_k=[dict(label=LABELS[int(j)],p=float(p[j])) for j in top]))
    if len(samples) != 20:
        raise ValueError("Candidate samples need 20 images")
    import jsonschema
    jsonschema.validate(PREPROCESS,BUNDLE["preprocess_schema"])
    write_json(folder/"labels.json", LABELS)
    write_json(folder/"preprocess.json", PREPROCESS)
    write_json(folder/"sample_predictions.json",samples)
    model_hash = file_sha(path)
    (folder/"model.onnx.sha256").write_text(model_hash+"  model.onnx\n",encoding="utf-8")
    result = dict(status="CANDIDATE_ONLY_NEEDS_INDEPENDENT_REVIEW", source_id=SOURCE_ID,
        selected=lock["candidate"], locked_selection_sha256=lock_hash, model_sha256=model_hash,
        model_version="mnv3l-v2-"+datetime.now(ZoneInfo("Asia/Bangkok")).strftime("%Y%m%d"),
        temperature_in_onnx_logits=lock["temperature"], threshold=lock["threshold"], tests=comparison,
        latency_cpu=cpu_latency(calibrated.cpu().eval(),session), auto_promote=False,
        no_new_independent_field_test=True, previous_test_selection_bias=POLICY["test_selection_bias"],
        validation_pv_guard_passed=lock["pv_validation_guard_passed"], numerical_test_gate=dict(
            pd_accuracy_improved=comparison["plantdoc_test"]["delta_accuracy"] > 0,
            pd_macro_f1_improved=comparison["plantdoc_test"]["delta_macro_f1"] > 0,
            pv_accuracy_drop_within_predeclared_limit=comparison["pv_test"]["delta_accuracy"] >= -POLICY["post_test_maximum_pv_accuracy_drop"]))
    write_json(OUT/"comparison.json",result)
    write_json(folder/"release.json",result)
    summary = "# Upgrade01 — kết quả ứng viên thật, chờ review\n\n"
    summary += "|Tập|Baseline Acc/F1|Candidate Acc/F1|N|\n|---|---|---|---|\n"
    for name,entry in comparison.items():
        before,after = entry["baseline"],entry["candidate"]["metrics"]
        summary += f"|{name}|{before['accuracy']:.4f}/{before['macro_f1']:.4f}|{after['accuracy']:.4f}/{after['macro_f1']:.4f}|{after['n']}|\n"
    summary += "\nChọn model/calibration/ngưỡng chỉ bằng validation trước test. Baseline là predictions05 đã review trên cùng ảnh. Test cũ có selection bias; field riêng chưa có. Đây không phải quyền thay release.\n"
    (OUT/"results.md").write_text(summary,encoding="utf-8")
    card = "# Upgrade01 — candidate only, chưa thay release\n\n"
    card += f"Modelversion {result['model_version']}; SHA256 {model_hash}. Backbone MobileNetV3-Large/ImageNetV1,10labels,input224/opset17/N10.\n\n"
    card += "Chọn checkpoint bằng PD-select, calibration/ngưỡng chỉ bằng PD-cal, khóa trước test; test cũ đã chịu selection bias ở05. Không có ảnh field nhóm tự xác nhận nhãn. Không tự dùng chẩn đoán/phun thuốc hoặc claim85–90%.\n\n"
    card += "Temperature được nhúng vào logitsONNX nên backend softmax giữ tương thích; chưa đổi server/config/threshold hiện hành.\n\n"
    card += json.dumps(result,ensure_ascii=False,indent=2)+"\n"
    (folder/"model_card.md").write_text(card,encoding="utf-8")
    del backbone, calibrated
    torch.cuda.empty_cache()
    print(json.dumps(result,ensure_ascii=False,indent=2))
    return result
