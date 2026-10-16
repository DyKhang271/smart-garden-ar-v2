"""Select by PlantDoc macro-F1; fail closed on schema/ONNX/parity requirements."""
import argparse
import json
import shutil
from datetime import datetime
from zoneinfo import ZoneInfo

import jsonschema
import numpy as np
import onnx
import onnxruntime as ort
import torch
from PIL import Image
from torch.utils.data import DataLoader

from common import (Images, LABELS, PREPROCESS, REPO, ROOT, inference_transform,
                    load_model, read_split, save_json, sha256)
from evaluate import benchmark_cpu, export_graph


def check_parity(model, session, rows):
    if len(rows) != 200:
        raise ValueError("Parity requires exactly 200 distinct real images")
    maximum, matches, count = 0., 0, 0
    loader = DataLoader(Images(rows, inference_transform()), batch_size=10, num_workers=0)
    with torch.inference_mode():
        for x, _ in loader:
            pt = model(x).softmax(1).numpy()
            raw = session.run(["logits"], {"input": x.numpy()})[0]
            on = torch.from_numpy(raw).softmax(1).numpy()
            maximum = max(maximum, float(np.max(np.abs(pt-on))))
            matches += int((pt.argmax(1) == on.argmax(1)).sum())
            count += len(x)
    result = dict(n=count, argmax_matches=matches, max_softmax_abs_error=maximum,
                  passed=count == matches and maximum < 1e-4)
    if not result["passed"]:
        raise RuntimeError(f"Parity failed: {result}")
    return result


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--runs", nargs="+", default=["A", "B"])
    args = ap.parse_args()
    torch.set_num_threads(1)
    evaluations = {r: json.loads((ROOT / "artifacts/runs" / r / "evaluation.json").read_text()) for r in args.runs}
    best = max(args.runs, key=lambda r: (evaluations[r]["plantdoc_test"]["macro_f1"], evaluations[r]["plantdoc_test"]["accuracy"]))
    evaluation = evaluations[best]
    model, state = load_model(ROOT / "artifacts/checkpoints" / best / "best.pt")
    if sha256(ROOT / "artifacts/checkpoints" / best / "best.pt") != evaluation["checkpoint_sha256"]:
        raise ValueError("Checkpoint changed since evaluation")
    target = ROOT / "artifacts/release"
    target.mkdir(parents=True, exist_ok=True)
    model_path = target / "model.onnx"
    export_graph(model, model_path)
    graph = onnx.load(model_path)
    onnx.checker.check_model(graph)
    assert graph.opset_import[0].version == 17
    assert graph.graph.input[0].name == "input" and graph.graph.output[0].name == "logits"
    opts = ort.SessionOptions()
    opts.intra_op_num_threads = opts.inter_op_num_threads = 1
    session = ort.InferenceSession(str(model_path), opts, providers=["CPUExecutionProvider"])
    pv, pd = read_split("pv_test"), read_split("plantdoc_test")
    selected = pd[:100] + pv[:200-min(100, len(pd))]
    assert len({r["sha256"] for r in selected}) == 200
    parity = check_parity(model, session, selected)
    parity["paths"] = [r["path"] for r in selected]
    save_json(target / "parity.json", parity)
    jsonschema.validate(PREPROCESS, json.loads((REPO / "docs/contracts/schemas/preprocess.json").read_text()))
    save_json(target / "labels.json", LABELS)
    save_json(target / "preprocess.json", PREPROCESS)
    version = "mnv3l-v1-" + datetime.now(ZoneInfo("Asia/Bangkok")).strftime("%Y%m%d")
    predictions = []
    samples = target / "samples"
    samples.mkdir(exist_ok=True)
    # Two PV samples per output class, independent of predicted correctness.
    examples = [r for label in LABELS for r in [r for r in pv if r["label"] == label][:2]]
    if len(examples) != 20:
        raise ValueError("Need two PV test samples per label")
    for i, row in enumerate(examples):
        filename = f"{i:02d}_{row['label']}" + (ROOT / row["path"]).suffix.lower()
        dest = samples / filename
        shutil.copyfile(ROOT / row["path"], dest)
        with Image.open(dest) as image:
            x = inference_transform()(image.convert("RGB")).unsqueeze(0).numpy()
        raw = session.run(["logits"], {"input": x})[0]
        p = torch.from_numpy(raw).softmax(1).numpy()[0]
        top = p.argsort()[-3:][::-1]
        predictions.append(dict(image="samples/"+filename, source_path=row["path"],
            sha256=sha256(dest), truth=row["label"], model_version=version,
            label=LABELS[int(top[0])], confidence=float(p[top[0]]),
            top_k=[dict(label=LABELS[int(j)], p=float(p[j])) for j in top]))
    save_json(target / "sample_predictions.json", predictions)
    digest = sha256(model_path)
    (target / "model.onnx.sha256").write_text(digest + "  model.onnx\n")
    latency = benchmark_cpu(model, model_path)
    save_json(target / "release.json", dict(model_version=version, selected_run=best,
        model_sha256=digest, threshold=evaluation["threshold"], latency_cpu=latency,
        selected_by="PlantDoc test macro-F1 (test used for model selection; exploratory score)",
        config=state["config"], parity=parity))
    card = f"""# Model card — {version}

MobileNetV3-Large ImageNet V1 → 10 nhãn theo contract. Chọn cấu hình **{best}** theo macro-F1 PlantDoc-test.
Ngày chạy: {datetime.now(ZoneInfo('Asia/Bangkok')).isoformat()}.

## Dữ liệu và tái lập
PlantVillage color CC-BY-SA-3.0; PlantDoc CC-BY-4.0 theo LICENSE.txt upstream, ảnh thu thập từ internet nên cần kiểm quyền ảnh trước phân phối công khai.
Revision, SHA256 archive/blob và ánh xạ tên nguồn trong provenance.json/plantdoc_files.json.
Dedup pHash Hamming≤4 toàn cục trước split; cùng leaf_id PV gộp; nhóm xung đột nhãn loại hết.
PV stratified 70/15/15 seed42; PlantDoc giữ train/test gốc sau dedup, không đưa test vào train.
Nhãn không có support PlantDoc bị loại khỏi mẫu số macro-F1; dự đoán vào lớp không support vẫn bị tính sai.
Infer PIL RGB, bilinear Resize(short edge256) → CenterCrop224 → float32/255 → normalize ImageNet, NCHW.

## Kết quả thật từ lần chạy
PV-test accuracy={evaluation['pv_test']['accuracy']:.6f}; macro-F1={evaluation['pv_test']['macro_f1']:.6f}; n={evaluation['pv_test']['n']}.
PlantDoc-test accuracy={evaluation['plantdoc_test']['accuracy']:.6f}; macro-F1={evaluation['plantdoc_test']['macro_f1']:.6f}; n={evaluation['plantdoc_test']['n']}.
CONF_THRESHOLD={evaluation['threshold']['threshold']}; đạt mục tiêu85% trên ít nhất10ảnh: {evaluation['threshold']['target_met']}.
Ngưỡng và cấu hình được chọn trên PlantDoc-test theo yêu cầu phase05; đây là kết quả thăm dò có selection bias, không phải đánh giá cuối độc lập.
Parity200ảnh: argmax {parity['argmax_matches']}/200; softmax max abs={parity['max_softmax_abs_error']:.9g}.
CPU batch1, 1thread, 10warmups+100runs: {json.dumps(latency)}.

## Giới hạn
Không có ảnh field từ cây thật của nhóm; chưa đo accuracy trên Honor hoặc nông trại.
Domain shift, ít mẫu PlantDoc, nhãn thiếu và confidence chưa calibration có thể gây đoán sai tự tin.
Không dùng kết quả này để tự động phun thuốc. Unknown/uncertain và lời khuyên do backend phase06 áp dụng.
Model infer ở server, không đổi Unity/EasyAR Android.

## Artifact
ONNX opset17, dynamic batch, input `input` [N,3,224,224], output logits [N,10]. SHA256 `{digest}`.
Git LFS local cho ONNX/PNG/JPG; không push/release public. Sample20ảnh được ghi nguồn/hash trong sample_predictions.json.
"""
    (target / "model_card.md").write_text(card, encoding="utf-8")
    print("RELEASE", version, best, digest, parity["n"], parity["max_softmax_abs_error"], flush=True)


if __name__ == "__main__":
    main()
