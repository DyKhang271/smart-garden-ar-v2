"""Honest held-out metrics, selective prediction curves and CPU timing."""
import argparse
import os
import time

# Colab exports an inline backend unavailable in isolated Python interpreters.
# Set this BEFORE importing matplotlib, which reads MPLBACKEND during import.
os.environ["MPLBACKEND"] = "Agg"
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
import torch
from sklearn.metrics import accuracy_score, confusion_matrix, f1_score
from torch.utils.data import DataLoader

from common import (Images, LABELS, ROOT, inference_transform, load_model,
                    read_split, save_json, sha256)


def compute_metrics(truth, probabilities):
    truth = np.asarray(truth)
    pred = probabilities.argmax(1)
    # Unsupported true classes excluded from macro denominator. Predictions into
    # unsupported classes remain errors, rather than renormalizing probabilities.
    supported = sorted(set(truth.tolist()))
    return dict(n=len(truth), accuracy=float(accuracy_score(truth, pred)),
        macro_f1=float(f1_score(truth, pred, labels=supported, average="macro", zero_division=0)),
        supported_labels=[LABELS[i] for i in supported],
        per_class={LABELS[i]: dict(support=int((truth == i).sum()),
            f1=float(f1_score(truth == i, pred == i, zero_division=0))) for i in range(len(LABELS))},
        confusion=confusion_matrix(truth, pred, labels=list(range(10))).tolist())


def coverage_curve(truth, probabilities):
    pred, confidence = probabilities.argmax(1), probabilities.max(1)
    result = []
    for threshold in np.linspace(0, 1, 101):
        accepted = confidence >= threshold
        n = int(accepted.sum())
        result.append(dict(threshold=float(threshold), n=n, coverage=float(accepted.mean()),
                           accuracy=float((pred[accepted] == truth[accepted]).mean()) if n else None))
    return result


def choose_threshold(curve, minimum_accuracy=.85, minimum_n=10):
    # Test-derived operating point, explicitly exploratory, no unbiased post-tune claim.
    eligible = [p for p in curve if p["n"] >= minimum_n and p["accuracy"] >= minimum_accuracy]
    return (dict(eligible[0], target_met=True, minimum_n=minimum_n) if eligible else
            dict(threshold=.6, target_met=False, minimum_n=minimum_n,
                 reason="No threshold achieved 85% accepted accuracy on >=10 images; contract fallback .6, not validated"))


def benchmark_cpu(model, onnx_path=None):
    torch.set_num_threads(1)
    x = torch.zeros(1, 3, 224, 224)
    def timing(call):
        for _ in range(10):
            call()
        samples = []
        for _ in range(100):
            start = time.perf_counter()
            call()
            samples.append((time.perf_counter()-start)*1000)
        return dict(median_ms=float(np.median(samples)), p95_ms=float(np.percentile(samples, 95)), runs=100)
    with torch.inference_mode():
        result = {"pytorch": timing(lambda: model(x))}
    if onnx_path:
        import onnxruntime as ort
        opts = ort.SessionOptions()
        opts.intra_op_num_threads = 1
        opts.inter_op_num_threads = 1
        session = ort.InferenceSession(str(onnx_path), opts, providers=["CPUExecutionProvider"])
        array = x.numpy()
        result["onnxruntime"] = timing(lambda: session.run(["logits"], {"input": array}))
    return result


def plot_metrics(metrics, curve, directory, split):
    fig, ax = plt.subplots(figsize=(10, 9))
    im = ax.imshow(metrics["confusion"], cmap="Blues")
    names = [s.replace("tomato_", "") for s in LABELS]
    ax.set(xticks=range(10), yticks=range(10), xticklabels=names, yticklabels=names,
           xlabel="Predicted", ylabel="True", title=f"{split}; n={metrics['n']}")
    plt.setp(ax.get_xticklabels(), rotation=60, ha="right")
    for i, row in enumerate(metrics["confusion"]):
        for j, val in enumerate(row):
            ax.text(j, i, str(val), ha="center", va="center", fontsize=8)
    fig.colorbar(im, ax=ax)
    fig.tight_layout()
    fig.savefig(directory / f"{split}_confusion.png", dpi=140)
    plt.close(fig)
    fig, ax = plt.subplots(figsize=(7, 4))
    points = [p for p in curve if p["accuracy"] is not None]
    ax.plot([p["coverage"] for p in points], [p["accuracy"] for p in points], "o-", markersize=3)
    ax.set(xlabel="Coverage", ylabel="Accepted accuracy", xlim=(0, 1.02), ylim=(0, 1.02), title=split)
    ax.axhline(.85, linestyle="--", color="gray")
    fig.tight_layout()
    fig.savefig(directory / f"{split}_coverage_accuracy.png", dpi=140)
    plt.close(fig)


def evaluate(run):
    model, state = load_model(ROOT / "artifacts/checkpoints" / run / "best.pt")
    torch.set_num_threads(4)
    device = "cuda" if torch.cuda.is_available() else "cpu"
    model.to(device)
    out = ROOT / "artifacts/runs" / run
    results = {}
    for split in ("pv_test", "plantdoc_test", "field"):
        rows = read_split(split)
        if not rows:
            continue
        loader = DataLoader(Images(rows, inference_transform()), batch_size=32, num_workers=2)
        probs, truth = [], []
        with torch.inference_mode():
            for x, y in loader:
                probs.append(model(x.to(device)).softmax(1).cpu().numpy())
                truth.extend(y.tolist())
        probabilities, truth = np.concatenate(probs), np.array(truth)
        metrics, curve = compute_metrics(truth, probabilities), coverage_curve(truth, probabilities)
        save_json(out / f"{split}_predictions.json", [dict(path=row["path"], truth=row["label"],
                   probabilities=p.tolist()) for row, p in zip(rows, probabilities, strict=True)])
        save_json(out / f"{split}_coverage.json", curve)
        plot_metrics(metrics, curve, out, split)
        results[split] = metrics
        if split == "plantdoc_test":
            results["threshold"] = choose_threshold(curve)
    model.cpu()
    onnx_path = ROOT / "artifacts/checkpoints" / run / "model.onnx"
    export_graph(model, onnx_path)
    results["latency_cpu"] = benchmark_cpu(model, onnx_path)
    results["checkpoint_sha256"] = sha256(ROOT / "artifacts/checkpoints" / run / "best.pt")
    results["best_epoch"] = state["epoch"] + 1
    save_json(out / "evaluation.json", results)
    print(run, {s: {k: v for k, v in m.items() if k in ("n", "accuracy", "macro_f1")} for s, m in results.items() if isinstance(m, dict)}, flush=True)


def export_graph(model, path):
    torch.onnx.export(model, torch.zeros(1, 3, 224, 224), str(path), opset_version=17,
        input_names=["input"], output_names=["logits"],
        dynamic_axes={"input": {0: "batch"}, "logits": {0: "batch"}}, dynamo=False)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--run", required=True)
    evaluate(ap.parse_args().run)
