"""Task07 Honor verification helpers. Never clear/uninstall apps or send pump commands."""
import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]
EVIDENCE = ROOT / "unity/evidence/phone"
ADB = "C:/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe"
PACKAGE = "com.smartgarden.ar.v2"


def adb(*args, binary=False, required=True):
    result = subprocess.run([ADB, "-d", *map(str, args)], capture_output=True)
    if required and result.returncode:
        raise RuntimeError("ADB operation failed; device identifiers/arguments suppressed.")
    return result.stdout if binary else result.stdout.decode("utf-8", errors="replace").strip()


def shell(*args, required=True):
    return adb("shell", *args, required=required)


def screenshot(name):
    EVIDENCE.mkdir(exist_ok=True)
    path = EVIDENCE / (name + ".png")
    path.write_bytes(adb("exec-out", "screencap", "-p", binary=True))
    print("Captured", path.name)
    return path


def old_app_state():
    output = shell("dumpsys", "package", "com.smartgarden.ar")
    return [line.strip() for line in output.splitlines() if any(key in line for key in ["versionCode=", "versionName=", "firstInstallTime=", "lastUpdateTime="])]


def install():
    EVIDENCE.mkdir(exist_ok=True)
    info = {key: shell("getprop", value) for key, value in {
        "manufacturer": "ro.product.manufacturer", "model": "ro.product.model",
        "android": "ro.build.version.release", "sdk": "ro.build.version.sdk", "abi": "ro.product.cpu.abi"}.items()}
    assert info["manufacturer"].lower() == "honor" and info["model"] == "PTP-AN10", "Expected Honor Magic7Pro."
    info["old_app_present"] = bool(shell("pm", "path", "com.smartgarden.ar", required=False))
    info["v2_preexisting"] = bool(shell("pm", "path", PACKAGE, required=False))
    info["resolution"] = shell("wm", "size"); info["density"] = shell("wm", "density")
    (EVIDENCE / "preflight.json").write_text(json.dumps(info, indent=2) + "\n")
    (EVIDENCE / "old-app-before.json").write_text(json.dumps(old_app_state(), indent=2) + "\n")
    print(json.dumps(info, indent=2))
    result = adb("install", "-r", ROOT / "unity/SmartGardenAR/Builds/SmartGarden-v2-phase07.apk")
    assert "Success" in result, "Install did not succeed."
    print("Installed v2 successfully; no uninstall/clear operations.")
    print(shell("am", "start", "-n", PACKAGE + "/com.unity3d.player.UnityPlayerGameActivity"))


if __name__ == "__main__":
    install()
