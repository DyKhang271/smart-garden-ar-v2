"""Single entrypoint; all release steps are real, fail-fast and logged."""
import json
import os
import subprocess
import sys
import time
import zipfile

from common import ROOT, save_json, sha256
from bundle import source_files, verify_source


def run(*args):
    print("RUN", *args, flush=True)
    logdir = ROOT / "artifacts/logs"
    logdir.mkdir(exist_ok=True, parents=True)
    name = "_".join(str(a).replace("/", "-") for a in args if not str(a).startswith("--"))
    with (logdir / (name + ".log")).open("w", encoding="utf-8") as log:
        process = subprocess.Popen([sys.executable, "-u", *args], cwd=ROOT,
            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8",
            errors="replace", env={**os.environ, "PYTHONUTF8": "1", "MPLBACKEND": "Agg"})
        for line in process.stdout:
            print(line, end="", flush=True)
            log.write(line)
            log.flush()
        code = process.wait()
        if code:
            raise subprocess.CalledProcessError(code, args)


def package(status):
    path = ROOT.parent / "smart-garden-ml-results.zip"
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as z:
        for directory in (ROOT / "artifacts", ROOT / "data/splits"):
            for p in directory.rglob("*"):
                if p.is_file() and p.name != ".gitkeep":
                    z.write(p, p.relative_to(ROOT.parent))
        for name in source_files(ROOT.parent):
            z.write(ROOT.parent / name, name)
        if (ROOT.parent / "source_manifest.json").exists():
            z.write(ROOT.parent / "source_manifest.json", "source_manifest.json")
    print(status, "OUTPUT", path, "SHA256", sha256(path), flush=True)


def main():
    started = time.perf_counter()
    status = "FAILED"
    try:
        portable_manifest = verify_source()
        save_json(ROOT / "artifacts/source_identity.json", dict(portable_manifest_sha256=portable_manifest))
        run("download_data.py")
        run("prepare_data.py")
        run("-m", "pytest", "tests", "-q")
        for name in ("A", "B", "A-repeat"):
            run("train.py", "--config", f"configs/{name[0]}.yaml", "--run", name, "--resume")
        for name in ("A", "B"):
            run("evaluate.py", "--run", name)
        a = json.loads((ROOT / "artifacts/runs/A/training_complete.json").read_text())
        repeat = json.loads((ROOT / "artifacts/runs/A-repeat/training_complete.json").read_text())
        delta = abs(a["best_val_macro_f1"] - repeat["best_val_macro_f1"])
        save_json(ROOT / "artifacts/reproducibility.json", dict(metric="best PV validation macro-F1",
            run1=a, run2=repeat, absolute_delta=delta, within_one_percentage_point=delta <= .01))
        if delta > .01:
            raise RuntimeError("Same-seed rerun exceeded 1 percentage point; investigate, no release")
        run("export_onnx.py", "--runs", "A", "B")
        evaluations = {n: json.loads((ROOT / "artifacts/runs" / n / "evaluation.json").read_text()) for n in ("A", "B")}
        text = "# Kết quả train/eval thật\n\n|Config|PV Acc|PV F1|PlantDoc Acc|PlantDoc F1|Field|PT CPU ms|ORT CPU ms|\n|---|---|---|---|---|---|---|---|\n"
        for n, e in evaluations.items():
            text += f"|{n}|{e['pv_test']['accuracy']:.4f}|{e['pv_test']['macro_f1']:.4f}|{e['plantdoc_test']['accuracy']:.4f}|{e['plantdoc_test']['macro_f1']:.4f}|chưa có|{e['latency_cpu']['pytorch']['median_ms']:.3f}|{e['latency_cpu']['onnxruntime']['median_ms']:.3f}|\n"
        text += f"\nSame-seed A-repeat chênh best-val macro-F1={delta:.8f}.\n"
        text += "\nPlantDoc-test dùng chọn cấu hình/ngưỡng theo prompt, có selection bias; không coi là đánh giá độc lập sau tune. Field chưa có.\n"
        text += "\nDomain shift: xem chênh PV/PlantDoc mỗi dòng; augmentation B không được mặc định tốt hơn A; PlantDoc nhỏ/thiếu nhãn nên F1 không so trực tiếp như cùng phân bố.\n"
        (ROOT / "artifacts/results.md").write_text(text, encoding="utf-8")
        status = "COMPLETED_NEEDS_INDEPENDENT_REVIEW"
    finally:
        save_json(ROOT / "artifacts/pipeline_status.json", dict(status=status, seconds=time.perf_counter()-started))
        package(status)
    if status != "COMPLETED_NEEDS_INDEPENDENT_REVIEW":
        raise RuntimeError(status)


if __name__ == "__main__":
    main()
