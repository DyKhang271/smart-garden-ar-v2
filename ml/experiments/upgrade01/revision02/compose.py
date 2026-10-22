"""Compile source for review without executing or importing any ML framework."""
import ast
import hashlib
import json
from pathlib import Path

from selection import PROTOCOL

HERE = Path(__file__).resolve().parent
BASE = HERE.parent


def sha(data):
    return hashlib.sha256(data).hexdigest()


def compose_sources():
    manifest = json.loads((BASE/"source_manifest.json").read_text(encoding="utf-8"))
    if manifest["source_id"] != "572d6bb9925ed7835670484b39971625ebee9f265b69b07fdfe9be292741e4ec":
        raise ValueError("Unexpected parent source")
    texts = {name:(BASE/name).read_text(encoding="utf-8") for name in manifest["source_files_sha256"]}
    if {name:sha(value.encode()) for name,value in texts.items()} != manifest["source_files_sha256"]:
        raise ValueError("Frozen parent source changed")
    parent_model = ast.parse(texts["model.py"])
    overrides = ast.parse((HERE/"runtime.py").read_text(encoding="utf-8"))
    names = {"checkpoint_identity", "train_candidate", "lock_candidate"}
    body = [node for node in parent_model.body if not (isinstance(node,ast.FunctionDef) and node.name in names)]
    # Selection protocol is embedded in the model cell; runtime imports only stdlib.
    body = ast.parse((HERE/"selection.py").read_text(encoding="utf-8")).body + body
    body += [node for node in overrides.body if not (isinstance(node,ast.ImportFrom) and node.module=="selection")]
    texts["model.py"] = ast.unparse(ast.Module(body=body,type_ignores=[]))+"\n"
    evaluation = ast.parse(texts["evaluate_candidate.py"])
    for node in evaluation.body:
        if isinstance(node,ast.FunctionDef) and node.name=="candidate_export_and_test":
            node.name="candidate_export_and_test_base"
    guard = '''
def candidate_export_and_test():
    require_training_coordination(globals().get("TRAINING_COORDINATION"), SOURCE_ID)
    if not (OUT/"locked_selection.json").is_file():
        raise RuntimeError("No pre-existing eligible selection lock; stop before evaluation")
    locked = lock_candidate()
    if not locked["pv_validation_guard_passed"]:
        raise RuntimeError("No eligible candidate can be evaluated/exported")
    result = candidate_export_and_test_base()
    result["benchmark_scope"] = "development/regression only; old tests are not blind field"
    result["selection_protocol"] = PROTOCOL
    atomic_json(OUT/"comparison.json", result)
    atomic_json(OUT/"candidate-release/release.json", result)
    card = OUT/"candidate-release/model_card.md"
    card.write_text(card.read_text(encoding="utf-8") + "\\nRevision02: development/regression benchmark, not blind field; " + PROTOCOL["version"] + "\\n", encoding="utf-8")
    return result
'''
    evaluation.body += ast.parse(guard).body
    texts["evaluate_candidate.py"] = ast.unparse(evaluation)+"\n"
    for name,text in texts.items():
        compile(text,name,"exec")  # compile only; never evaluate any cell locally.
    return texts


def build():
    texts = compose_sources()
    own = {name:sha((HERE/name).read_bytes()) for name in ("selection.py","runtime.py","compose.py","tests_pure.py","README.md")}
    parent_manifest = json.loads((BASE/"source_manifest.json").read_text(encoding="utf-8"))
    policy_bytes = (BASE/"policy.json").read_bytes()
    manifest = dict(experiment="upgrade01/revision02", stage="CODE_ONLY_NOT_TRAIN_APPROVED",
        parent_source_id=parent_manifest["source_id"],
        base_source_files_sha256=parent_manifest["source_files_sha256"],
        own_files_sha256=own, runtime_source_files_sha256={name:sha(value.encode()) for name,value in texts.items()},
        policy_sha256=sha(policy_bytes), selection_protocol=PROTOCOL,
        parent_notebook_sha256=sha((BASE/"train_upgrade01_native.ipynb").read_bytes()),
        metadata_reference="../baseline_metadata.zlib", metadata_zlib_sha256=sha((BASE/"baseline_metadata.zlib").read_bytes()),
        metadata_sha256=parent_manifest["metadata_sha256"],
        baseline_model_sha256=parent_manifest["baseline_model_sha256"],
        writable_scope="ml/experiments/upgrade01/revision02 only",
        local_ml_execution_authorized=False, created_date="2026-10-19")
    manifest["source_id"] = sha(json.dumps(manifest,sort_keys=True).encode())
    (HERE/"policy.json").write_bytes(policy_bytes)
    (HERE/"source_manifest.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
    (HERE/"runtime_sources.json").write_text(json.dumps(texts,indent=2,ensure_ascii=False),encoding="utf-8")
    print(json.dumps(dict(status=manifest["stage"],source_id=manifest["source_id"],
                         runtime_cells=len(texts),ml_imported=False)))
    return manifest


if __name__=="__main__":
    build()
