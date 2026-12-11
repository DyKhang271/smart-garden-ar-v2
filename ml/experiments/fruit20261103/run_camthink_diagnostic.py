"""Fixed development comparison; never installs or promotes a release model.

Manager /root granted /root/finish_fruit_1104 at most 40 CPU forwards,
two intra-op threads and 600 seconds. No threshold search or holdout claims.
"""
import ctypes
import hashlib
import json
import time
from pathlib import Path

from evaluation import evaluate, validate_manifest
from run_baseline import decode, prepare_rgb

ROOT = Path(__file__).resolve().parent
MODEL = ROOT.parents[2] / "docs/reviews/evidence/fruit-quality-20261103-sources/camthink-yolov8-tomato.onnx"
MODEL_SHA = "2e5bb52ed7e7d7bc06da624f9cd9f5c188e7604a7f89b3c38c9077fa5db333eb"
MANIFEST_SHA = "1b20a24924d0a0603c9390dda6cefb38ecc95cfce726b3956ad30ffe35d4a79f"
RUN = ROOT / "runs/camthink-cpu-01"


def sha(data):
    return hashlib.sha256(data).hexdigest()


def memory():
    # Measure this actual interpreter, not the venv launcher process.
    from ctypes import wintypes
    class Counters(ctypes.Structure):
        _fields_ = [("cb", wintypes.DWORD), ("PageFaultCount", wintypes.DWORD)] + [
            (name, ctypes.c_size_t) for name in (
                "PeakWorkingSetSize", "WorkingSetSize", "QuotaPeakPagedPoolUsage",
                "QuotaPagedPoolUsage", "QuotaPeakNonPagedPoolUsage", "QuotaNonPagedPoolUsage",
                "PagefileUsage", "PeakPagefileUsage")]
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.GetCurrentProcess.restype = wintypes.HANDLE
    psapi = ctypes.WinDLL("psapi", use_last_error=True)
    psapi.GetProcessMemoryInfo.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.DWORD]
    counters = Counters()
    counters.cb = ctypes.sizeof(counters)
    if not psapi.GetProcessMemoryInfo(kernel.GetCurrentProcess(), ctypes.byref(counters), counters.cb):
        raise ctypes.WinError(ctypes.get_last_error())
    return {"working_set_bytes": counters.WorkingSetSize, "peak_working_set_bytes": counters.PeakWorkingSetSize}


def write(name, data):
    with (RUN / name).open("x", encoding="utf-8") as f:
        json.dump(data, f, indent=2, allow_nan=False)


def main():
    rows = json.loads((ROOT / "locked-regression-manifest.json").read_text(encoding="utf-8"))
    assert validate_manifest(rows) == MANIFEST_SHA and len(rows) == 40
    assert {r["split"] for r in rows} == {"development"}
    assert sha(MODEL.read_bytes()) == MODEL_SHA
    for row in rows:
        assert sha((ROOT / row["path"]).read_bytes()) == row["sha256"]
    RUN.mkdir(parents=True, exist_ok=False)
    write("plan.json", {
        "owner": "/root/finish_fruit_1104", "manager": "/root", "max_forwards": 40,
        "threads": 2, "max_seconds": 600, "model_sha256": MODEL_SHA,
        "manifest_sha256": MANIFEST_SHA, "confidence": .45, "class_agnostic_nms_iou": .45,
        "license_audit": "Publisher page MIT; actual ONNX metadata AGPL-3.0. Training data/revision unknown. Internal diagnostic only; no promotion or redistribution permission inferred.",
        "comparison": "Same canonical PNG, identical stored baseline input tensors, fixed threshold. Out of sample relation to candidate training data unknown. All development, no holdout. No maturity GT.",
        "decision_gate": "Reject if FP increases or recall decreases; even a better diagnostic needs licensing/data audit, fresh capture/holdout, Unity compatibility/latency before release. Baseline negative FP is already zero; cannot prove user false-alarm reduction here.",
    })
    write("source-lock.json", {p.name: sha(p.read_bytes()) for p in (Path(__file__), ROOT / "evaluation.py", ROOT / "run_baseline.py")})
    import numpy as np
    import onnxruntime as ort
    from PIL import Image
    started = time.monotonic()
    ort.disable_telemetry_events()
    options = ort.SessionOptions()
    options.intra_op_num_threads = 2
    options.inter_op_num_threads = 1
    options.execution_mode = ort.ExecutionMode.ORT_SEQUENTIAL
    session = ort.InferenceSession(str(MODEL), sess_options=options, providers=["CPUExecutionProvider"])
    assert session.get_providers() == ["CPUExecutionProvider"]
    assert [(i.name, i.type, i.shape) for i in session.get_inputs()] == [("images", "tensor(float)", [1, 3, 640, 640])]
    assert [(i.name, i.type, i.shape) for i in session.get_outputs()] == [("output0", "tensor(float)", [1, 7, 8400])]
    write("model-audit.json", {"sha256": MODEL_SHA, "bytes": MODEL.stat().st_size, "metadata": session.get_modelmeta().custom_metadata_map,
                                "publisher_url": "https://www.camthink.ai/developer-center/models/yolov8-tomato-detection/"})
    predictions, timings, hashes = {}, {}, {}
    for row in rows:
        assert time.monotonic() - started < 600
        with Image.open(ROOT / row["path"]) as image:
            tensor = prepare_rgb(np, image)
            baseline_tensor = np.load(ROOT / "runs/baseline-cpu-01" / (row["id"] + "-input.npy"), allow_pickle=False)
            assert np.array_equal(tensor, baseline_tensor), "Must compare the identical baseline input"
            before = time.monotonic()
            output = session.run(["output0"], {"images": tensor})[0]
            timings[row["id"]] = time.monotonic() - before
            assert output.shape == (1, 7, 8400) and np.isfinite(output).all()
            np.save(RUN / (row["id"] + "-output.npy"), output, allow_pickle=False)
            # Reuse audited baseline NMS/box decoder. Dummy -1 channels cannot
            # win against the three actual scores; class IDs remain 0,1,2.
            padded = np.concatenate((output, np.full((1, 3, 8400), -1, dtype=output.dtype)), axis=1)
            predictions[row["id"]] = decode(np, padded, *image.size)
            hashes[row["id"]] = {"input": sha(tensor.tobytes()), "output": sha(output.tobytes())}
    result = evaluate(rows, predictions, "development")
    write("predictions.json", predictions)
    write("metrics.json", result)
    write("manifest.json", rows)
    write("runtime.json", {"seconds": time.monotonic() - started, "onnxruntime": ort.__version__, "provider": session.get_providers(),
                           "forwards": len(rows), "inference_seconds": timings, "tensors_sha256": hashes, "memory_actual_interpreter": memory()})
    print(json.dumps({"overall": result["overall"], "fruit": result["by_kind"]["fruit"]}))


if __name__ == "__main__":
    main()
