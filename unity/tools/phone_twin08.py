"""Phase08 Honor helpers: preserve installed data, raw images stay ignored, no pump transport."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "unity/evidence/phase08/phone"
RAW = OUT / "raw"
ADB = "C:/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe"
PKG = "com.smartgarden.ar.v2"
ACTIVITY = PKG + "/com.unity3d.player.UnityPlayerGameActivity"
FILES = "/sdcard/Android/data/" + PKG + "/files"


def adb(*args, required=True):
    result = subprocess.run([ADB, "-d", *map(str, args)], capture_output=True)
    if required and result.returncode:
        raise RuntimeError("ADB operation failed; identifiers and arguments suppressed")
    return result.stdout


def shell(*args, required=True):
    return adb("shell", *args, required=required).decode("utf-8", errors="replace").strip()


def old_state():
    return [x.strip() for x in shell("dumpsys", "package", "com.smartgarden.ar").splitlines()
            if any(k in x for k in ["versionCode=", "versionName=", "firstInstallTime=", "lastUpdateTime="])]


def install():
    inspection = json.loads((OUT.parent / "apk-inspection.json").read_text())
    snapshot = json.loads((OUT.parent / "source-snapshot.json").read_text())
    for name, digest in snapshot["source_sha256"].items():
        assert hashlib.sha256((ROOT / name).read_bytes()).hexdigest() == digest, name
    apk = ROOT / "unity/SmartGardenAR/Builds/SmartGarden-v2-phase08.apk"
    assert apk.stat().st_size == inspection["bytes"]
    assert hashlib.sha256(apk.read_bytes()).hexdigest() == inspection["sha256"]
    info = {k: shell("getprop", v) for k, v in {"manufacturer": "ro.product.manufacturer", "model": "ro.product.model", "android": "ro.build.version.release", "sdk": "ro.build.version.sdk", "abi": "ro.product.cpu.abi"}.items()}
    assert info["model"] == "PTP-AN10" and info["manufacturer"].lower() == "honor"
    info.update(resolution=shell("wm", "size"), density=shell("wm", "density"), old_app_before=old_state(), apk_sha256=inspection["sha256"])
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "preflight.json").write_text(json.dumps(info, indent=2) + "\n")
    assert "Success" in adb("install", "-r", apk).decode()
    installed = shell("pm", "path", PKG).splitlines()[0].removeprefix("package:")
    info["installed_sha256"] = hashlib.sha256(adb("exec-out", "cat", installed)).hexdigest()
    assert info["installed_sha256"] == inspection["sha256"]
    info["old_app_after_install"] = old_state()
    assert info["old_app_after_install"] == info["old_app_before"]
    (OUT / "preflight.json").write_text(json.dumps(info, indent=2) + "\n")
    shell("am", "start", "-n", ACTIVITY)
    print(json.dumps(info, indent=2))


def capture(name):
    RAW.mkdir(parents=True, exist_ok=True)
    path = RAW / (name + ".png")
    assert subprocess.run(["git", "check-ignore", "--quiet", str(path.relative_to(ROOT))], cwd=ROOT).returncode == 0
    path.write_bytes(adb("exec-out", "screencap", "-p"))
    manifest = OUT / "local-capture-manifest.json"
    data = json.loads(manifest.read_text()) if manifest.exists() else {}
    data[name] = {"path": str(path.relative_to(ROOT)).replace("\\", "/"), "sha256": hashlib.sha256(path.read_bytes()).hexdigest(), "bytes": path.stat().st_size}
    manifest.write_text(json.dumps(data, indent=2) + "\n")
    print(path)


def profile_start():
    shell("am", "force-stop", PKG)
    shell("mkdir", "-p", FILES)
    shell("rm", "-f", FILES + "/phase08-profile.json")
    shell("touch", FILES + "/phase08-profile.request")
    shell("am", "start", "-n", ACTIVITY)
    print("Started opt-in profile: 10s warmup + 60s capture")


def profile_get(name):
    data = adb("exec-out", "cat", FILES + "/phase08-profile.json")
    parsed = json.loads(data)
    assert parsed["device"] and len(parsed["samples"]) > 100
    (OUT / (name + "-profile.json")).write_bytes(data)
    print("Saved", name, len(parsed["samples"]), "frame samples")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("action", choices=["install", "capture", "profile-start", "profile-get"])
    parser.add_argument("name", nargs="?", default="capture")
    args = parser.parse_args()
    if args.action == "install": install()
    elif args.action == "capture": capture(args.name)
    elif args.action == "profile-start": profile_start()
    else: profile_get(args.name)


if __name__ == "__main__": main()
