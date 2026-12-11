"""Portable local entry point. Resource grant is checked before any heavy import."""
import argparse
import os
import subprocess
import sys
from pathlib import Path

from data import write_plan
from protocol import ROOT, atomic_json, check_contract, digest, process_lock, read_json, require_grant, source_identity


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser()
    parser.add_argument("action", choices=["source-id", "prepare", "verify-data", "smoke", "train", "evaluate", "export"])
    parser.add_argument("--run-dir", type=Path)
    parser.add_argument("--extra-manifest", type=Path)
    parser.add_argument("--data-root", type=Path)
    parser.add_argument("--grant", type=Path)
    parser.add_argument("--device", choices=["cpu", "cuda"], default="cuda")
    parser.add_argument("--allow-weight-download", action="store_true")
    parser.add_argument("--max-epochs", type=int)
    args = parser.parse_args(); check_contract()
    source_id = source_identity()
    if args.action == "source-id":
        print(source_id); return
    folder = (args.run_dir or ROOT / "outputs" / source_id[:16]).resolve()
    if not folder.is_relative_to((ROOT / "outputs").resolve()) or folder == (ROOT / "outputs").resolve():
        raise ValueError("Run outputs must be isolated below this experiment's outputs directory")
    with process_lock(folder):
        if args.action == "prepare":
            if any((folder / name).exists() for name in ["latest.json", "complete.json", "locked_selection.json", "test-started.json"]):
                raise RuntimeError("Cannot change data plan after a model run has started")
            plan = write_plan(folder / "plan.json", args.extra_manifest)
            atomic_json(folder / "preparation.json", {"source_id": source_id, "plan_sha256": digest(plan), "model_loaded": False})
            print({"status": "METADATA_ONLY", "roles": plan["role_counts"], "blind_quality_ready": plan["blind_quality_ready"]}); return
        if not args.grant:
            raise RuntimeError("Await manager resource grant; source/pure tests are available without models")
        grant = require_grant(args.grant, args.action)
        if not args.data_root or not args.data_root.is_dir():
            raise ValueError("Provide the existing read-only data root; automatic dataset download is disabled")
        # A grant is necessary but does not override a newly active Unity owner.
        if os.name == "nt":
            busy = subprocess.run(["powershell", "-NoProfile", "-Command", "@(Get-Process Unity,UnityShaderCompiler -ErrorAction SilentlyContinue).Count"], capture_output=True, text=True, check=True)
            if int(busy.stdout.strip()) > 0:
                raise RuntimeError("Unity/build process active: no model/image-library imports")
        os.environ.setdefault("CUBLAS_WORKSPACE_CONFIG", ":4096:8")
        os.environ.setdefault("MPLBACKEND", "Agg")
        from runtime import execute
        execute(args, folder, source_id, grant)


if __name__ == "__main__":
    main()
