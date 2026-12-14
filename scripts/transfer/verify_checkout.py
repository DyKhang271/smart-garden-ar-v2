"""Read-only portability check: no service startup, Unity launch or ML import."""
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MODEL = "e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2"


def main():
    required = ["AGENTS.md", "TASKS.md", "task-threads.json", "docs/transfer/START-HERE.md",
                "docs/handoffs/PHASE-09-PHYSICAL-CHECKLIST.md", "docs/handoffs/PHASE-10.md",
                "unity/SmartGardenAR/Assets/_Project/Scenes/AR.unity",
                "unity/SmartGardenAR/Packages/packages-lock.json", "ml/artifacts/release/model.onnx"]
    missing = [p for p in required if not (ROOT / p).is_file()]
    model = ROOT / "ml/artifacts/release/model.onnx"
    valid = model.is_file() and hashlib.sha256(model.read_bytes()).hexdigest() == MODEL
    resources = ROOT / "unity/SmartGardenAR/Assets/_Project/Resources"
    fruit = resources / "FruitDetector"
    leaf = resources / "LeafDiagnosis"
    disease = ROOT / "ml/artifacts/disease-mobile-a"
    models = [(disease / "model.onnx", disease / "release.json", "model_sha256"),
              (leaf / "model.onnx", leaf / "release.json", "model_sha256"),
              (fruit / "TomatoTree.onnx", fruit / "tomato-tree-provenance.json", "sha256"),
              (fruit / "LaboroTomato.onnx", fruit / "provenance.json", "sha256")]
    damaged = [str(path.relative_to(ROOT)) for path, metadata, key in models
               if not path.is_file() or not metadata.is_file()
               or hashlib.sha256(path.read_bytes()).hexdigest() != json.loads(metadata.read_bytes())[key]]
    sdk = ROOT / "unity/SmartGardenAR/Packages/com.easyar.sense/package.json"
    print(json.dumps({"required_missing": missing, "missing_or_invalid_models": damaged, "baseline_onnx_hash_ok": valid,
                      "easyar_sdk_restored": sdk.is_file(),
                      "private_config_restored": (ROOT / "infra/.env").is_file(),
                      "private_license_restored": (ROOT.parent / "resources/private/easyar-license-v2.txt").is_file(),
                      "note": "SDK/config/license need the private backup; Git alone intentionally excludes secrets."}))
    if missing or damaged or not valid:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
