"""Write code-only evidence after pure checks; never imports ML or runs models."""
import hashlib
import json
import re
from pathlib import Path

HERE = Path(__file__).resolve().parent


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    manifest = json.loads((HERE/"source_manifest.json").read_text(encoding="utf-8"))
    core = {key:value for key,value in manifest.items() if key!="source_id"}
    assert hashlib.sha256(json.dumps(core,sort_keys=True).encode()).hexdigest()==manifest["source_id"]
    for name,expected in manifest["own_files_sha256"].items():
        assert sha(HERE/name)==expected, name
    texts = json.loads((HERE/"runtime_sources.json").read_text(encoding="utf-8"))
    for name,expected in manifest["runtime_source_files_sha256"].items():
        assert hashlib.sha256(texts[name].encode()).hexdigest()==expected, name
        compile(texts[name],name,"exec")
    assert (HERE/"policy.json").read_bytes()==(HERE.parent/"policy.json").read_bytes()
    for name,expected in manifest["base_source_files_sha256"].items():
        assert hashlib.sha256((HERE.parent/name).read_text(encoding="utf-8").encode()).hexdigest()==expected
    assert sha(HERE.parent/"train_upgrade01_native.ipynb")==manifest["parent_notebook_sha256"]
    log = (HERE/"pure-checks.log").read_text(encoding="utf-8")
    matched = re.search(r"Ran (\d+) tests in ([\d.]+)s",log)
    assert matched and log.strip().endswith("OK")
    report = dict(status="CODE_READY_FOR_MANAGER_REVIEW_NOT_RUNTIME_APPROVED", source_id=manifest["source_id"],
        pure_tests=int(matched[1]), test_seconds=float(matched[2]), ml_imports=False,
        model_smoke_run=False, fulltrain_run=False, new_accuracy=None, runtime_driver_created=False,
        coordination_granted=False, git_stage_commit=False, writable_scope=manifest["writable_scope"],
        parent_sources_notebook_policy_verified_unchanged=True,
        files_sha256={p.name:sha(p) for p in HERE.iterdir() if p.is_file() and p.name!="code-ready.json"})
    (HERE/"code-ready.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps({key:report[key] for key in ("status","source_id","pure_tests","model_smoke_run","fulltrain_run")}))


if __name__=="__main__":
    main()
