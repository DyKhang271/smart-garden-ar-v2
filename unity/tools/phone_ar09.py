"""Phase09 Honor checks. Preserve app data/legacy app; never send pump commands."""
import argparse
import hashlib
import io
import json
from pathlib import Path
import re
import subprocess
import time
from PIL import Image
from datetime import datetime, timezone

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "unity/evidence/phase09/phone"
RAW = OUT / "raw"
ADB = Path("C:/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe")
SERIAL = "AN6B024B07001307"
PKG = "com.smartgarden.ar.v2"
ACTIVITY = PKG + "/com.unity3d.player.UnityPlayerGameActivity"


def adb(*args, required=True):
    result = subprocess.run([str(ADB), "-s", SERIAL, *map(str, args)], capture_output=True)
    if required and result.returncode:
        raise RuntimeError("ADB operation failed; private output suppressed")
    return result.stdout


def shell(*args, required=True):
    return adb("shell", *args, required=required).decode("utf-8", errors="replace").strip()


def old_state():
    return [line.strip() for line in shell("dumpsys", "package", "com.smartgarden.ar").splitlines()
            if any(key in line for key in ["versionCode=", "versionName=", "firstInstallTime=", "lastUpdateTime="])]


def info():
    data = {key: shell("getprop", value) for key, value in {
        "manufacturer": "ro.product.manufacturer", "model": "ro.product.model",
        "android": "ro.build.version.release", "sdk": "ro.build.version.sdk", "abi": "ro.product.cpu.abi"}.items()}
    assert data["manufacturer"].lower() == "honor" and data["model"] == "PTP-AN10"
    data["captured_at_utc"] = datetime.now(timezone.utc).isoformat()
    return data


def install():
    inspection = json.loads((ROOT / "unity/evidence/phase09-apk-inspection.json").read_text(encoding="utf-8"))
    assert inspection["result"] == "passed" and inspection["package"] == PKG
    apk = ROOT / "unity/SmartGardenAR/Builds/SmartGarden-v2-phase09.apk"
    assert hashlib.sha256(apk.read_bytes()).hexdigest() == inspection["sha256"]
    data = info()
    data.update(old_app_before=old_state(), apk_sha256=inspection["sha256"], preserve_data_install=True)
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "install.json").write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")
    result = adb("install", "-r", apk).decode("utf-8", errors="replace")
    assert "Success" in result, "Install did not succeed; response suppressed"
    installed = shell("pm", "path", PKG).splitlines()[0].removeprefix("package:")
    data["installed_sha256"] = hashlib.sha256(adb("exec-out", "cat", installed)).hexdigest()
    assert data["installed_sha256"] == inspection["sha256"]
    data["old_app_after"] = old_state()
    assert data["old_app_after"] == data["old_app_before"]
    data["pump_command_sent"] = False
    (OUT / "install.json").write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")
    shell("am", "start", "-n", ACTIVITY)
    print(json.dumps(data, indent=2))


def capture(name):
    assert re.fullmatch(r"[a-z0-9-]+", name), "Use a plain evidence name"
    RAW.mkdir(parents=True, exist_ok=True)
    path = RAW / (name + ".png")
    assert subprocess.run(["git", "check-ignore", "--quiet", str(path.relative_to(ROOT))], cwd=ROOT).returncode == 0
    data = adb("exec-out", "screencap", "-p")
    with Image.open(io.BytesIO(data)) as screenshot:
        screenshot.verify()  # Reject truncated USB readback instead of saving invalid evidence.
    path.write_bytes(data)
    print(path)


def logs():
    pid = shell("pidof", PKG)
    assert re.fullmatch(r"\d+", pid), "App is not running; inspect launch status"
    value = adb("logcat", "-d", "-v", "threadtime", "--pid=" + pid).decode("utf-8", errors="replace")
    for name in ["easyar-license.txt", "easyar-license-v2.txt"]:
        path = ROOT.parent / "resources/private" / name
        if path.exists():
            key = path.read_text(encoding="utf-8-sig").strip()
            value = value.replace(key, "[license redacted]")
            if len(key) > 10:
                value = value.replace(key[:5], "[redacted]").replace(key[-5:], "[redacted]")
    lines = [line for line in value.splitlines() if any(term in line for term in [
        "AR_CAMERA_SELECTED", "AR_SESSION", "AR_TARGET_LOAD", "AR_TRACKING", "AR capture failed", "AR diagnosis failed", "EasyAR", "Exception:", "FATAL EXCEPTION", "Permission denied", "Unable to"])]
    # Native diagnostics may include long encoded values. No raw key is retained.
    safe = re.sub(r"[A-Za-z0-9+/=]{60,}", "[encoded data redacted]", "\n".join(lines))
    OUT.mkdir(parents=True, exist_ok=True)
    log_path = OUT / "ar-runtime.log"
    previous = log_path.read_text(encoding="utf-8").splitlines() if log_path.exists() else []
    retained = list(dict.fromkeys(previous + safe.splitlines()))
    log_path.write_text("\n".join(retained) + "\n", encoding="utf-8")
    print(safe[-12000:])


def lifecycle():
    """Start in AR after manual visual verification. Exercise only known Back/AR controls."""
    pid = shell("pidof", PKG)
    assert re.fullmatch(r"\d+", pid)
    observations = []
    def latest_running():
        value = adb("logcat", "-d", "-v", "epoch", "--pid=" + pid).decode("utf-8", errors="replace")
        assert "FATAL EXCEPTION" not in value and "Exception:" not in value
        events = [float(match[1]) for match in re.finditer(r"(?m)^\s*(\d+\.\d+)[^\n]*AR_SESSION: Running", value)]
        return max(events, default=0)
    # Android may evict old log lines. Compare the timestamp of a fresh Running
    # event rather than assuming a cumulative count survives ring-buffer rotation.
    prior = latest_running()
    for cycle in range(1, 11):
        shell("input", "tap", 640, 2165)  # Observed 1280x2800 AR Back button.
        time.sleep(1.2)
        assert shell("pidof", PKG) == pid
        capture(f"cycle-{cycle:02d}-garden")
        shell("input", "tap", 800, 2680)  # Observed Main navigation AR tab.
        deadline = time.monotonic() + 12
        while latest_running() <= prior:
            assert time.monotonic() < deadline, "AR did not return to Running"
            time.sleep(.25)
        prior = latest_running()
        time.sleep(.7)
        assert shell("pidof", PKG) == pid
        capture(f"cycle-{cycle:02d}-ar")
        mem = shell("dumpsys", "meminfo", PKG)
        total = re.search(r"TOTAL PSS:\s+(\d+)\s+TOTAL RSS:\s+(\d+)", mem)
        assert total, "No Android memory totals"
        observations.append({"cycle": cycle, "pid": int(pid), "running_event_epoch": prior,
                             "android_total_pss_kib": int(total[1]), "android_total_rss_kib": int(total[2])})
        result = {"captured_at_utc": datetime.now(timezone.utc).isoformat(),
                  "artifact_sha256": json.loads((OUT / "install.json").read_text())["installed_sha256"],
                  "mode": "Real EasyAR camera; data-source setting recorded separately in config-restoration.json",
                  "completed_cycles": len(observations), "pump_command_sent": False,
                  "limits": "Android PSS/RSS are supplementary process measurements, not Unity heap/texture leak proof. No marker/panel/capture acceptance inferred.",
                  "observations": observations}
        (OUT / "lifecycle.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print("Completed 10 real-device AR/Main cycles with the same app PID; inspect ignored screenshots and lifecycle.json.")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("action", choices=["info", "install", "capture", "logs", "lifecycle"])
    parser.add_argument("name", nargs="?", default="capture")
    args = parser.parse_args()
    if args.action == "info": print(json.dumps(info(), indent=2))
    elif args.action == "install": install()
    elif args.action == "capture": capture(args.name)
    elif args.action == "lifecycle": lifecycle()
    else: logs()


if __name__ == "__main__":
    main()
