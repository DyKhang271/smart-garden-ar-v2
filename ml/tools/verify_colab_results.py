"""Recheck an actual user-returned Colab ZIP without executing its source/pickles."""
import argparse
import csv
import hashlib
import io
import json
import sys
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import jsonschema
import numpy as np
import onnx
import onnxruntime as ort
import torch
from PIL import Image
from torch.utils.data import DataLoader

from common import (Images, LABELS, PREPROCESS, REPO, ROOT, inference_transform,
                    make_model, save_json, sha256)
from evaluate import benchmark_cpu, choose_threshold, compute_metrics, coverage_curve
from export_onnx import check_parity


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--zip", type=Path, required=True)
    args = ap.parse_args()
    digest = sha256(args.zip)
    directory = ROOT / "data/colab-import" / digest[:16]
    output = ROOT / "artifacts/colab-verification" / digest[:16]
    output.mkdir(parents=True, exist_ok=True)
    torch.set_num_threads(1)
    with zipfile.ZipFile(args.zip) as z:
        assert len(z.namelist()) == len(set(z.namelist()))
        assert z.testzip() is None
        def read_json(name):
            return json.loads(z.read("ml/artifacts/" + name))
        status = read_json("pipeline_status.json")
        assert status["status"] == "COMPLETED_NEEDS_INDEPENDENT_REVIEW"
        shipped = json.loads((ROOT / "notebooks/train_colab_native.ipynb").read_text(encoding="utf-8"))
        identity = read_json("native_identity.json")
        assert identity["native_id"] == shipped["metadata"]["native_id"] == status["native_id"]
        sources = read_json("native_cell_sources.json")
        for name, source in sources.items():
            assert hashlib.sha256(source.encode()).hexdigest() == identity["source_sha256"][name]
        # Compare inert data literals with the exact delivered native notebook.
        import ast
        setup = next(c for c in shipped["cells"] if c["id"] == "setup")
        literals = {}
        for node in ast.parse("".join(setup["source"])).body:
            if isinstance(node, ast.Assign):
                for target in node.targets:
                    if isinstance(target, ast.Name) and target.id in ("ASSETS", "NATIVE_SOURCES"):
                        literals[target.id] = ast.literal_eval(node.value)
        assert sources == literals["NATIVE_SOURCES"]
        for name, text in literals["ASSETS"].items():
            assert z.read(name).decode() == text
        for split in ("pv_train", "pv_val", "pv_test", "plantdoc_train", "plantdoc_test"):
            assert z.read(f"ml/data/splits/{split}.csv") == (ROOT / f"data/splits/{split}.csv").read_bytes()
        release = read_json("release/release.json")
        assert read_json("release/labels.json") == LABELS
        preprocess = read_json("release/preprocess.json")
        assert preprocess == PREPROCESS
        jsonschema.validate(preprocess, json.loads((REPO / "docs/contracts/schemas/preprocess.json").read_text()))
        needed = [n for n in z.namelist() if n.startswith("ml/artifacts/release/") or n.endswith("/best.pt")]
        for name in needed:
            target = directory / name
            assert target.resolve().is_relative_to(directory.resolve())
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(z.read(name))
        model_path = directory / "ml/artifacts/release/model.onnx"
        assert sha256(model_path) == release["model_sha256"]
        assert z.read("ml/artifacts/release/model.onnx.sha256").decode().split()[0] == sha256(model_path)
        graph = onnx.load(model_path)
        onnx.checker.check_model(graph)
        assert graph.opset_import[0].version == 17
        assert graph.graph.input[0].name == "input" and graph.graph.output[0].name == "logits"
        shape = graph.graph.input[0].type.tensor_type.shape.dim
        assert shape[0].dim_param and [d.dim_value for d in shape[1:]] == [3, 224, 224]
        metrics, timings = {}, {}
        states = {}
        for run in ("A", "B", "A-repeat"):
            checkpoint = directory / f"ml/artifacts/checkpoints/{run}/best.pt"
            complete = read_json(f"runs/{run}/training_complete.json")
            assert sha256(checkpoint) == complete["best_checkpoint_sha256"]
            # Safe weights-only loader; never execute imported notebook or arbitrary pickle globals.
            state = torch.load(checkpoint, map_location="cpu", weights_only=True)
            assert state["labels"] == LABELS
            assert state["config"]["head_epochs"] == 3 and state["config"]["fine_epochs"] == 12
            assert state["config"]["seed"] == 42
            states[run] = state
            history = list(csv.DictReader(io.StringIO(z.read(f"ml/artifacts/runs/{run}/history.csv").decode())))
            assert len(history) == complete["final_epoch"]
            assert [r["stage"] for r in history[:4]] == ["head", "head", "head", "fine"]
            timings[run] = dict(epochs=len(history), seconds=sum(float(r["seconds"]) for r in history),
                               gpu=read_json(f"runs/{run}/environment.json")["gpu"])
            if run == "A-repeat":
                continue
            saved = read_json(f"runs/{run}/evaluation.json")
            metrics[run] = {}
            for split in ("pv_test", "plantdoc_test"):
                predictions = read_json(f"runs/{run}/{split}_predictions.json")
                truth = np.array([LABELS.index(p["truth"]) for p in predictions])
                probabilities = np.array([p["probabilities"] for p in predictions])
                assert probabilities.shape == (saved[split]["n"], 10)
                assert np.allclose(probabilities.sum(1), 1, atol=1e-5)
                recomputed = compute_metrics(truth, probabilities)
                assert abs(recomputed["accuracy"]-saved[split]["accuracy"]) < 1e-12
                assert abs(recomputed["macro_f1"]-saved[split]["macro_f1"]) < 1e-12
                assert recomputed["confusion"] == saved[split]["confusion"]
                curve = coverage_curve(truth, probabilities)
                if split == "plantdoc_test":
                    assert choose_threshold(curve) == saved["threshold"]
                metrics[run][split] = {k: recomputed[k] for k in ("n", "accuracy", "macro_f1")}
        assert all(torch.equal(states["A"]["model"][k], states["A-repeat"]["model"][k]) for k in states["A"]["model"])
        best = max(("A", "B"), key=lambda r: (metrics[r]["plantdoc_test"]["macro_f1"], metrics[r]["plantdoc_test"]["accuracy"]))
        assert best == release["selected_run"]
        model = make_model()
        model.load_state_dict(states[best]["model"])
        model.eval()
        options = ort.SessionOptions()
        options.intra_op_num_threads = options.inter_op_num_threads = 1
        session = ort.InferenceSession(str(model_path), options, providers=["CPUExecutionProvider"])
        # Re-run the actual 200 real images, not merely trust parity.json.
        rows = {}
        for split in ("pv_test", "plantdoc_test"):
            for row in csv.DictReader(io.StringIO(z.read(f"ml/data/splits/{split}.csv").decode())):
                rows[row["path"]] = row
        parity_saved = read_json("release/parity.json")
        selected = [rows[p] for p in parity_saved["paths"]]
        assert len({r["sha256"] for r in selected}) == 200
        for row in selected:
            assert sha256(ROOT / row["path"]) == row["sha256"]
        parity = check_parity(model, session, selected)
        print("Local recheck 200 real-image parity:", parity, flush=True)
        samples = read_json("release/sample_predictions.json")
        assert len(samples) == 20
        max_sample_error = 0.
        for item in samples:
            path = directory / "ml/artifacts/release" / item["image"]
            assert sha256(path) == item["sha256"]
            with Image.open(path) as image:
                x = inference_transform()(image.convert("RGB")).unsqueeze(0).numpy()
            probs = torch.from_numpy(session.run(["logits"], {"input": x})[0]).softmax(1).numpy()[0]
            top = probs.argsort()[-3:][::-1]
            assert [LABELS[int(j)] for j in top] == [t["label"] for t in item["top_k"]]
            max_sample_error = max(max_sample_error, *(abs(float(probs[j])-t["p"]) for j,t in zip(top,item["top_k"],strict=True)))
        assert max_sample_error < 1e-4
        # Re-evaluate ONNX accuracy on both complete local test sets.
        onnx_metrics = {}
        for split in ("pv_test", "plantdoc_test"):
            records = list(csv.DictReader(io.StringIO(z.read(f"ml/data/splits/{split}.csv").decode())))
            truth, probs = [], []
            for x,y in DataLoader(Images(records,inference_transform()),batch_size=24,num_workers=0):
                logits = session.run(["logits"], {"input": x.numpy()})[0]
                probs.append(torch.from_numpy(logits).softmax(1).numpy())
                truth.extend(y.tolist())
            m = compute_metrics(np.array(truth),np.concatenate(probs))
            assert abs(m["accuracy"]-metrics[best][split]["accuracy"]) < 1e-12
            onnx_metrics[split] = {k:m[k] for k in ("n","accuracy","macro_f1")}
            print("Local ONNX full-test:",split,onnx_metrics[split],flush=True)
        result = dict(status="VERIFIED_IMPORT_NEEDS_INDEPENDENT_REVIEW", zip_sha256=digest,
            native_identity=identity, zip_file_count=len(z.namelist()), source_assets_and_splits_match=True,
            selected_run=best, model_sha256=sha256(model_path), metrics=metrics, onnx_full_tests=onnx_metrics,
            same_seed_model_tensors_identical=True, training_timings=timings,
            colab_parity={k:v for k,v in parity_saved.items() if k!="paths"}, local_parity=parity,
            sample_count=20, max_sample_probability_error=max_sample_error, threshold=release["threshold"],
            colab_release_latency_cpu=release["latency_cpu"], local_latency_cpu=benchmark_cpu(model,model_path),
            local_torch=torch.__version__, local_onnxruntime=ort.__version__, model_version=release["model_version"])
        save_json(output / "verification.json",result)
        print(json.dumps(result,ensure_ascii=False,indent=2),flush=True)


if __name__ == "__main__":
    main()
