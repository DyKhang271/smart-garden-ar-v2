"""Verify a development APK without installing or modifying any app."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess
import zipfile

ROOT = Path(__file__).resolve().parents[2]
PLAYER = Path("C:/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Data/PlaybackEngines/AndroidPlayer")
APK = ROOT / "unity/SmartGardenAR/Builds/SmartGarden-v2-phase07.apk"
TOOLS = PLAYER / "SDK/build-tools/36.0.0"


def run(*args):
    return subprocess.check_output([str(arg) for arg in args], text=True, encoding="utf-8", errors="replace", stderr=subprocess.STDOUT)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--phase", choices=["07", "08", "09"], default="07")
    parser.add_argument("--apk", type=Path)
    parser.add_argument("--evidence-dir", type=Path)
    parser.add_argument("--build-report", type=Path)
    args = parser.parse_args()
    phase = args.phase
    global APK
    APK = args.apk.resolve() if args.apk else ROOT / f"unity/SmartGardenAR/Builds/SmartGarden-v2-phase{phase}.apk"
    evidence = args.evidence_dir.resolve() if args.evidence_dir else ROOT / "unity/evidence" / ("phase08" if phase == "08" else "")
    build_name = "phase09-build.json" if phase == "09" else "build.json" if phase == "08" else "android-build.json"
    build = json.loads((args.build_report or evidence / build_name).read_text(encoding="utf-8"))
    assert build["result"] == "Succeeded" and build["errors"] == 0, "BuildReport must pass first."
    badging = run(TOOLS / "aapt2.exe", "dump", "badging", APK)
    manifest = run(TOOLS / "aapt2.exe", "dump", "xmltree", APK, "--file", "AndroidManifest.xml")
    signature = run(PLAYER / "OpenJDK/bin/java.exe", "-jar", TOOLS / "lib/apksigner.jar", "verify", "--verbose", APK)
    with zipfile.ZipFile(APK) as archive:
        libraries = sorted(name for name in archive.namelist() if name.startswith("lib/") and name.endswith(".so"))
        abis = sorted({name.split("/")[1] for name in libraries})
        assert "lib/arm64-v8a/libil2cpp.so" in libraries, "Missing IL2CPP binary."
        assert "lib/arm64-v8a/libunity.so" in libraries, "Missing Unity binary."
    package = re.search(r"package: name='([^']+)'", badging).group(1)
    min_sdk = int(re.search(r"(?:minSdkVersion|sdkVersion):'(\d+)'", badging).group(1))
    target_sdk = int(re.search(r"targetSdkVersion:'(\d+)'", badging).group(1))
    debug = bool(re.search(r"android:debuggable[^\n]*=(?:true|.*0xffffffff)", manifest))
    cleartext = bool(re.search(r"android:usesCleartextTraffic[^\n]*=(?:true|.*0xffffffff)", manifest))
    internet = "android.permission.INTERNET" in manifest
    camera = "android.permission.CAMERA" in manifest
    # EasyAR may bundle an optional ARCore binding; an optional binding is not a requirement.
    required_arcore = re.search(r':name[^\n]*="com.google.ar.core"[^\n]*\n\s+A:[^\n]*:value[^\n]*="required"', manifest)
    no_arcore_required = "android.hardware.camera.ar" not in manifest and not required_arcore
    no_legacy_permissions = not any(name in manifest for name in ["android.permission.READ_PHONE_STATE", "android.permission.READ_EXTERNAL_STORAGE", "android.permission.WRITE_EXTERNAL_STORAGE"])
    assert package == "com.smartgarden.ar.v2", "Must preserve the old app with a separate package."
    assert abis == ["arm64-v8a"], "ARM64 only."
    assert min_sdk == 26 and target_sdk == 36
    assert debug and cleartext and internet and no_arcore_required
    if args.apk:
        assert camera, "Camera permission is required for leaf photography."
    assert no_legacy_permissions, "Unexpected phone-state/legacy-storage permissions."
    assert "Verified using v2 scheme (APK Signature Scheme v2): true" in signature
    result = {"result": "passed", "package": package, "bytes": APK.stat().st_size,
              "sha256": hashlib.sha256(APK.read_bytes()).hexdigest(), "abis": abis,
              "scripting_backend": "IL2CPP", "min_sdk": min_sdk, "target_sdk": target_sdk,
              "development_debuggable": debug, "development_cleartext": cleartext,
              "internet_permission": internet, "no_arcore_required": no_arcore_required,
              "camera_permission": camera,
              "no_phone_state_or_legacy_storage_permissions": no_legacy_permissions,
              "signature_verified": True, "signature_v2": True,
              "phone_tested_by_this_tool": False,
              "phone_evidence": None if args.apk else "phase09/phone/" if phase == "09" else "phase08/phone/" if phase == "08" else "phone/artifact-index.json", "libraries": libraries}
    output_name = "phase09-apk-inspection.json" if phase == "09" and not args.apk else "apk-inspection.json"
    (evidence / output_name).write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({key: value for key, value in result.items() if key != "libraries"}, indent=2))


if __name__ == "__main__":
    main()
