import json
import re
from pathlib import PureWindowsPath

import jsonschema
import numpy as np
import onnxruntime as ort
import pytest
import torch
from PIL import Image

from common import LABELS, PREPROCESS, REPO, inference_transform, make_model
from download_data import safe_plantdoc_path
from evaluate import choose_threshold, compute_metrics, coverage_curve, export_graph
from prepare_data import BKTree, deduplicate, stratify, leaf_identity


@pytest.mark.parametrize("name", [
    "1058_0.jpeg?itok=OQkdtxgv.jpg", 'a:b<c>d|e"f*g?.jpg', "CON.jpg", "leaf.jpg ",
])
def test_R6_names_safe_windows_colab(name):
    original = "train/Tomato Early blight leaf/" + name
    path = safe_plantdoc_path(original)
    assert str(path) == str(safe_plantdoc_path(original))
    assert not re.search(r'[<>:"/\\|?*]', path.name)
    assert not PureWindowsPath(path.name).is_reserved()
    assert path.parts[:2] == ("train", "Tomato Early blight leaf")


def test_R6_query_collision_and_split_membership():
    paths = ["train/Tomato leaf/a.jpg?x=1.jpg", "train/Tomato leaf/a.jpg?x=2.jpg",
             "test/Tomato leaf/a.jpg?x=1.jpg", "train/Tomato leaf/a.jpg"]
    assert len({safe_plantdoc_path(p).as_posix() for p in paths}) == 4
    assert safe_plantdoc_path(paths[2]).parts[0] == "test"
    with pytest.raises(ValueError):
        safe_plantdoc_path("../../evil.jpg")


def test_bktree_exact_hamming_boundary():
    tree = BKTree()
    values = [0, 15, 31, 255, 15]
    for i, h in enumerate(values):
        tree.add(h, i)
    assert set(tree.query(0, 4)) == {0, 1, 4}
    for h in range(40):
        assert set(tree.query(h)) == {i for i, v in enumerate(values) if (v ^ h).bit_count() <= 4}


def row(path, value, source="pv", label="tomato_healthy", leaf_id=""):
    return dict(path=path, phash=f"{value:016x}", source=source, label=label, leaf_id=leaf_id)


def test_dedup_transitive_and_test_priority():
    # 0->15 distance4, 15->255 distance4, 0->255 distance8: all connected.
    rows = [row("a", 0), row("b", 15, "plantdoc_train"), row("c", 255, "plantdoc_test")]
    kept, removed = deduplicate(rows)
    assert [r["path"] for r in kept] == ["c"]
    assert len(removed) == 2


def test_conflicting_labels_quarantine_entire_group():
    kept, removed = deduplicate([row("a", 0), row("b", 1, label="tomato_target_spot")])
    assert not kept
    assert all(r["reason"] == "label_conflict" for r in removed)


def test_same_leaf_views_collapsed_without_hash_similarity():
    kept, _ = deduplicate([row("a", 0, leaf_id="leaf1"), row("b", 2**64-1, leaf_id="leaf1")])
    assert len(kept) == 1


def test_upstream_leaf_filename_normalization():
    mapping = {"rs_hl 0105": ["Tomato___healthy:::26.0", "Peach___healthy:::6.0"]}
    assert leaf_identity("uuid___RS_HL 0105.JPG", "Tomato___healthy", mapping) == "Tomato___healthy:::26.0"
    assert leaf_identity("uuid___RS_HL 0105copy.JPG", "Tomato___healthy", mapping) == "Tomato___healthy:::26.0"
    assert leaf_identity("uuid___unmapped.JPG", "Tomato___healthy", mapping) == ""


def test_corrupt_blob_cache_recovers(tmp_path, monkeypatch):
    import hashlib
    import download_data
    data = b"valid-source-image"
    expected = hashlib.sha1(f"blob {len(data)}\0".encode()+data).hexdigest()
    target = tmp_path / "cached.jpg"
    target.write_bytes(b"partial-corrupt")
    calls = []
    def fetch(url, path):
        calls.append(url)
        path.write_bytes(data)
    monkeypatch.setattr(download_data, "fetch", fetch)
    assert download_data.verified_blob("public-source", target, expected) == data
    assert calls == ["public-source"]


def test_completed_resume_rejects_changed_splits_and_weights(tmp_path):
    from train import verify_completed_run
    from common import save_json, sha256
    checkpoint = tmp_path / "checkpoints"
    checkpoint.mkdir()
    (checkpoint / "best.pt").write_bytes(b"own-checkpoint")
    identity = dict(config={"seed": 42}, splits={"pv_train": "abc"})
    save_json(tmp_path / "environment.json", dict(identity=identity))
    save_json(tmp_path / "training_complete.json", dict(best_checkpoint_sha256=sha256(checkpoint / "best.pt")))
    verify_completed_run(tmp_path, checkpoint, identity)
    with pytest.raises(ValueError, match="split"):
        verify_completed_run(tmp_path, checkpoint, dict(config={"seed": 42}, splits={"pv_train": "changed"}))
    (checkpoint / "best.pt").write_bytes(b"corrupt")
    with pytest.raises(ValueError, match="checkpoint"):
        verify_completed_run(tmp_path, checkpoint, identity)


def test_stratified_seed_reproducible_and_disjoint():
    rows = [dict(path=f"{c}_{i}", label=c) for c in LABELS for i in range(100)]
    result = stratify(rows)
    assert result == stratify(rows)
    assert [len(result[s]) for s in ("pv_train", "pv_val", "pv_test")] == [700, 150, 150]
    assert len({r["path"] for v in result.values() for r in v}) == 1000
    for split in result.values():
        assert set(r["label"] for r in split) == set(LABELS)


def test_unsupported_class_predictions_still_errors():
    p = np.zeros((2, 10))
    p[0, 0], p[1, 6] = 1, 1
    result = compute_metrics(np.array([0, 0]), p)
    assert result["accuracy"] == .5
    assert result["macro_f1"] == pytest.approx(2/3)


def test_threshold_zero_coverage_and_minimum_support():
    p = np.zeros((12, 10))
    p[:, 0], p[:, 1] = .8, .2
    curve = coverage_curve(np.zeros(12, dtype=int), p)
    assert curve[-1]["accuracy"] is None
    assert choose_threshold(curve)["target_met"]
    assert not choose_threshold(curve, minimum_n=20)["target_met"]


def test_preprocess_contract_and_nonsquare_image():
    jsonschema.validate(PREPROCESS, json.loads((REPO / "docs/contracts/schemas/preprocess.json").read_text()))
    x = inference_transform()(Image.new("RGB", (320, 640), (255, 0, 0)))
    assert x.shape == (3, 224, 224)
    assert x[0, 0, 0].item() == pytest.approx((1-.485)/.229)


def test_dynamic_onnx_real_mobilenet_synthetic_tensor_parity(tmp_path):
    # Export logic check only. Random weights/tensors are NOT release parity evidence.
    torch.set_num_threads(1)
    torch.manual_seed(123)
    model = make_model().eval()
    path = tmp_path / "synthetic.onnx"
    export_graph(model, path)
    options = ort.SessionOptions()
    options.intra_op_num_threads = 1
    session = ort.InferenceSession(str(path), options, providers=["CPUExecutionProvider"])
    for batch in (1, 3):
        x = torch.randn(batch, 3, 224, 224)
        with torch.no_grad():
            pt = model(x).softmax(1).numpy()
        on = torch.from_numpy(session.run(["logits"], {"input": x.numpy()})[0]).softmax(1).numpy()
        assert np.max(np.abs(pt-on)) < 1e-4
        assert (pt.argmax(1) == on.argmax(1)).all()
