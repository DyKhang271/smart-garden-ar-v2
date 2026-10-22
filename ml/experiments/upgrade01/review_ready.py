"""Record working-file hashes and prior pure-test evidence; stdlib only."""
import hashlib
import json
import re
import shutil
from pathlib import Path

HERE=Path(__file__).resolve().parent


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    manifest=json.loads((HERE/"source_manifest.json").read_text(encoding="utf-8"))
    log=(HERE/"pure-checks.log").read_text(encoding="utf-8")
    match=re.search(r"Ran (\d+) tests in ([\d.]+)s",log)
    if not match or not log.rstrip().endswith("OK"):
        raise ValueError("Do not mark ready without successful pure checks")
    notebook=HERE/"train_upgrade01_native.ipynb"
    nb=json.loads(notebook.read_text(encoding="utf-8"))
    if nb["metadata"]["source_id"]!=manifest["source_id"]:
        raise ValueError("Source manifest/notebook mismatch")
    for name,expected in manifest["source_files_sha256"].items():
        actual=hashlib.sha256((HERE/name).read_text(encoding="utf-8").encode()).hexdigest()
        if actual!=expected:
            raise ValueError("Runtime source changed after build")
    files=sorted(p for p in HERE.iterdir() if p.is_file() and p.suffix in (".py",".json",".md",".ipynb",".zlib"))
    result=dict(status="WORKING_FILES_READY_FOR_MANAGER_REVIEW_NOT_USER_RUN_APPROVAL",
        source_id=manifest["source_id"],notebook_sha256=sha(notebook),notebook_bytes=notebook.stat().st_size,
        working_files_sha256={p.name:sha(p) for p in files},
        pure_tests=int(match[1]),pure_test_seconds=float(match[2]),
        code_cells=sum(c["cell_type"]=="code" for c in nb["cells"]),
        stdlib_only_local_checks=True,local_torch_import=False,local_gpu_training_or_inference=False,
        colab_runtime_executed=False,accuracy_candidate=None,new_field_images=0,
        git_stage_or_commit_performed=False,baseline_release_sha256=manifest["baseline_model_sha256"],
        limitations=["Pure AST/stub tests do not prove PyTorch/ONNX runtime works on Colab",
            "Source01/contract/release/service unchanged; Phase08 retains shared resources",
            "Manager reviews notebook before requesting user Run all"])
    (HERE/"evidence").mkdir(exist_ok=True)
    (HERE/"evidence/review_ready.json").write_text(json.dumps(result,indent=2),encoding="utf-8")
    shutil.copyfile(HERE/"pure-checks.log",HERE/"evidence/pure-checks.txt")
    print(json.dumps({k:result[k] for k in ("status","source_id","notebook_sha256","pure_tests","code_cells")},indent=2))


if __name__=="__main__":
    main()
