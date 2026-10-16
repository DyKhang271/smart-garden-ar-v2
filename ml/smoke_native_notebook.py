"""Exercise delivered native notebook cells with isolated synthetic fixtures."""
import csv
import json
import os
import tempfile
from pathlib import Path

import numpy as np
import torch
import yaml
from PIL import Image

from build_native_colab import REPO, native_notebook


def main():
    work = Path(tempfile.mkdtemp(prefix="native-smoke-", dir=REPO / "ml/data"))
    os.environ["SG_NATIVE_BASE"] = str(work)
    os.environ["MPLBACKEND"] = "module://matplotlib_inline.backend_inline"
    nb = native_notebook()
    cells = {c["id"]: "".join(c["source"]) for c in nb["cells"] if c["cell_type"] == "code"}
    ns = {"__name__": "__main__"}
    for name in ("setup", "common", "download-definitions", "prepare-definitions", "train-definitions", "evaluate-definitions", "export-definitions"):
        exec(compile(cells[name], f"notebook:{name}", "exec"), ns)
    root = ns["ROOT"]
    (root / "data/splits").mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(123)
    rows = []
    for i in range(260):
        p = root / "data" / f"SYNTHETIC-{i}.png"
        Image.fromarray(rng.integers(0, 256, (64, 80, 3), dtype=np.uint8)).save(p)
        rows.append(dict(path=p.relative_to(root).as_posix(), label=ns["LABELS"][i % 10], sha256=ns["sha256"](p), source="SYNTHETIC"))
    for name, records in dict(pv_train=rows[:20], pv_val=rows[20:40], pv_test=rows[40:240],
                              plantdoc_train=[], plantdoc_test=rows[240:], field=[]).items():
        with (root / "data/splits" / f"{name}.csv").open("w", newline="") as f:
            writer = csv.DictWriter(f, fieldnames=list(rows[0]))
            writer.writeheader()
            writer.writerows(records)
    for name in ("A", "B"):
        p = root / "configs" / f"{name}.yaml"
        cfg = yaml.safe_load(p.read_text())
        cfg.update(fine_epochs=1, batch_size=10, workers=0, cpu_threads=1, allow_cpu=True)
        p.write_text(yaml.safe_dump(cfg))
    # Only smoke overrides: random initial weights; synthetic dataset. The delivered
    # train/eval/export CELL BODIES themselves execute unchanged.
    original = ns["make_model"]
    ns["make_model"] = lambda pretrained=False: original(False)
    ns["download_result"] = lambda path: print("SYNTHETIC ZIP (do not use as release):", path)
    for name in ("train-a", "train-b", "train-a-repeat", "reproducibility"):
        exec(compile(cells[name], f"notebook:{name}", "exec"), ns)
    exec(cells["train-a"], ns)  # completed resume
    for name in ("evaluate", "export", "results"):
        exec(compile(cells[name], f"notebook:{name}", "exec"), ns)
    one = torch.load(root / "artifacts/checkpoints/A/best.pt", map_location="cpu", weights_only=False)
    repeat = torch.load(root / "artifacts/checkpoints/A-repeat/best.pt", map_location="cpu", weights_only=False)
    assert all(torch.equal(one["model"][k], repeat["model"][k]) for k in one["model"])
    result = dict(status="SYNTHETIC_NATIVE_CELL_SMOKE_PASSED_NOT_RELEASE", workspace=str(work),
        native_id=nb["metadata"]["native_id"], cells_executed=[
            "setup", "common", "download-definitions", "prepare-definitions", "train-definitions",
            "evaluate-definitions", "export-definitions", "train-a", "train-b", "train-a-repeat",
            "reproducibility", "train-a (completed resume)", "evaluate", "export", "results"],
        initial_weights="RANDOM_SMOKE_ONLY",
        actual_data_cells_executed=False, parity=json.loads((root / "artifacts/release/parity.json").read_text()),
        same_seed_model_tensors_identical=True, on_colab=False)
    (REPO / "ml/artifacts/native_smoke.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
    print("NATIVE SYNTHETIC SMOKE PASSED (not model release)", work)


if __name__ == "__main__":
    main()
