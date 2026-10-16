"""Isolated synthetic training/resume/eval/export smoke, never release evidence."""
import csv
import io
import json
import os
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path

import numpy as np
import torch
import yaml
from PIL import Image

from bundle import source_zip
from common import LABELS, ROOT, save_json, sha256


def main():
    work = Path(tempfile.mkdtemp(prefix="synthetic-smoke-", dir=ROOT / "data"))
    with zipfile.ZipFile(io.BytesIO(source_zip())) as z:
        z.extractall(work)
    ml = work / "ml"
    (ml / "artifacts").mkdir(exist_ok=True)
    (ml / "data/splits").mkdir(parents=True)
    rng = np.random.default_rng(123)
    rows = []
    for i in range(260):
        path = ml / "data" / f"synthetic-{i:03d}.png"
        Image.fromarray(rng.integers(0, 256, (64, 80, 3), dtype=np.uint8)).save(path)
        rows.append(dict(path=path.relative_to(ml).as_posix(), label=LABELS[i % 10],
                         sha256=sha256(path), source="synthetic"))
    splits = dict(pv_train=rows[:20], pv_val=rows[20:40], pv_test=rows[40:240],
                  plantdoc_train=[], plantdoc_test=rows[240:260], field=[])
    for name, records in splits.items():
        with (ml / "data/splits" / f"{name}.csv").open("w", newline="") as f:
            writer = csv.DictWriter(f, fieldnames=list(rows[0]))
            writer.writeheader()
            writer.writerows(records)
    cfg = yaml.safe_load((ml / "configs/A.yaml").read_text())
    cfg.update(fine_epochs=2, workers=0, batch_size=10, cpu_threads=1, allow_cpu=True)
    (ml / "smoke.yaml").write_text(yaml.safe_dump(cfg))
    base_code = "import sys; sys.path.insert(0, '.'); import train,common; train.make_model=lambda pretrained: common.make_model(False)\n"
    logs = []

    def command(args, expected=0):
        p = subprocess.run([sys.executable, "-u", *args], cwd=ml,
            env={**os.environ, "PYTHONUTF8": "1"}, capture_output=True, text=True, encoding="utf-8")
        logs.append(dict(args=args, returncode=p.returncode, output=p.stdout+p.stderr))
        print(p.stdout[-1500:], p.stderr[-500:], flush=True)
        if p.returncode != expected:
            save_json(work / "smoke-failure.json", logs)
            raise RuntimeError(f"Smoke command failed; see {work}")

    def training(name, stop=None):
        code = base_code
        if stop:
            code += f'''original_replace=train.os.replace
count=0
def interrupt_after_checkpoint(src,dst):
 global count
 original_replace(src,dst)
 if str(dst).endswith('latest.pt'):
  count+=1
  if count=={stop}: raise RuntimeError('INJECTED_SMOKE_INTERRUPTION')
train.os.replace=interrupt_after_checkpoint
'''
        code += "train.main()"
        command(["-c", code, "--config", "smoke.yaml", "--run", name, "--resume"], expected=1 if stop else 0)

    training("A")
    comparisons = []
    for name, stop in (("resume-head", 2), ("resume-fine", 4)):
        training(name, stop)
        training(name)
        one = torch.load(ml / "artifacts/checkpoints/A/latest.pt", map_location="cpu", weights_only=False)
        other = torch.load(ml / "artifacts/checkpoints" / name / "latest.pt", map_location="cpu", weights_only=False)
        identical = all(torch.equal(one["model"][k], other["model"][k]) for k in one["model"])
        if not identical:
            raise RuntimeError("Resume tensor state differs from uninterrupted smoke")
        comparisons.append(dict(run=name, interrupted_after_epoch=stop, model_tensors_identical=identical))
    training("A")  # completed-run skip path
    command(["evaluate.py", "--run", "A"])
    command(["export_onnx.py", "--runs", "A"])
    card = ml / "artifacts/release/model_card.md"
    card.write_text("# SYNTHETIC SMOKE ONLY — NOT A TRAINED RELEASE\n\n" + card.read_text(encoding="utf-8"), encoding="utf-8")
    command(["-c", "import run_pipeline; run_pipeline.package('SYNTHETIC_SMOKE_ONLY')"])
    with zipfile.ZipFile(work / "smart-garden-ml-results.zip") as z:
        required = ["ml/configs/A.yaml", "ml/requirements.txt", "docs/contracts/labels.json",
                    "ml/artifacts/release/parity.json", "ml/README.md", "ml/DATASETS.md"]
        assert all(n in z.namelist() for n in required)
        assert not any(".venv" in n or "/data/synthetic-" in n for n in z.namelist())
    result = dict(status="SMOKE_PASSED_NOT_RELEASE", workspace=str(work), synthetic_images=260,
        initial_weights="random; ImageNet download bypassed only inside smoke subprocess",
        comparisons=comparisons, parity=json.loads((ml / "artifacts/release/parity.json").read_text()), logs=logs)
    save_json(ROOT / "artifacts/smoke.json", result)
    print("SYNTHETIC SMOKE PASSED, outputs isolated under", work, flush=True)


if __name__ == "__main__":
    main()
