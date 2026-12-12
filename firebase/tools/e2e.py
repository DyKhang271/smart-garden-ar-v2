"""End-to-end check: Unity's FirebaseGardenApi <-> Firebase Emulator <-> sim.py (as esp32-01).

    cd firebase && npx firebase-tools emulators:exec --project demo-garden "python tools/e2e.py --out <dir>"

Seeds the emulator, starts the simulator, runs the PlayMode test FirebaseEmulatorTests in Unity batch mode.
Set UNITY_EXE if Unity 6000.6.0f1 is not in the default Hub location. Close the Unity Editor first.
"""
import argparse
import json
import os
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

import requests

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
NS = "demo-garden"
DB = "http://127.0.0.1:9000"
AUTH = "http://127.0.0.1:9099"
ADMIN = {"Authorization": "Bearer owner"}  # Emulator-only admin credential.
UNITY = os.environ.get("UNITY_EXE", r"C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe")


def sign_up(email, password):
    r = requests.post(f"{AUTH}/identitytoolkit.googleapis.com/v1/accounts:signUp?key=fake-api-key",
                      json={"email": email, "password": password, "returnSecureToken": True}, timeout=10)
    r.raise_for_status()
    return r.json()["localId"]


def main():
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")  # Windows consoles default to a legacy code page
    ap = argparse.ArgumentParser()
    ap.add_argument("--out")
    ap.add_argument("--manual", action="store_true",
                    help="seed, then run the simulator in this window until Ctrl+C; open the app in the Unity Editor yourself")
    args = ap.parse_args()
    if not args.manual and not args.out:
        ap.error("--out is required unless --manual")

    requests.put(f"{DB}/.settings/rules.json", params={"ns": NS}, headers=ADMIN,
                 data=(REPO / "firebase/database.rules.json").read_text(encoding="utf-8"), timeout=10).raise_for_status()
    owner = sign_up("chu@vuon.test", "secret123")
    sign_up("esp32-01@devices.smartgarden", "device123")
    seed = json.loads((REPO / "firebase/seed.json").read_text(encoding="utf-8"))
    seed["owners"] = {owner: True}
    requests.put(f"{DB}/.json", params={"ns": NS}, headers=ADMIN, data=json.dumps(seed), timeout=10).raise_for_status()
    print("[e2e] emulator seeded")

    if args.manual:
        print("[e2e] Unity: Play -> tab Cài đặt -> tắt Dữ liệu mẫu -> Địa chỉ máy chủ http://127.0.0.1:9000, Khóa truy cập chu@vuon.test:secret123 -> Kiểm tra kết nối -> Lưu thay đổi")
        print("[e2e] simulator esp32-01 running; Ctrl+C to stop")
        try:
            return subprocess.call([sys.executable, "-u", str(HERE / "sim.py"), "--db", DB, "--api-key", "fake-api-key",
                                    "--email", "esp32-01@devices.smartgarden", "--password", "device123",
                                    "--emulator-ns", NS, "--auth-emulator", AUTH])
        except KeyboardInterrupt:
            return 0

    out = Path(args.out).resolve()
    out.mkdir(parents=True, exist_ok=True)

    # One physical identity, three independent streams and pump state machines.
    sims = []
    try:
        for suffix in ("", "-ch2", "-ch3"):
            with (out / f"sim{suffix}.log").open("w", encoding="utf-8") as log:
                sims.append(subprocess.Popen([
                    sys.executable, "-u", str(HERE / "sim.py"), "--db", DB, "--api-key", "fake-api-key",
                    "--device", "esp32-01" + suffix, "--email", "esp32-01@devices.smartgarden", "--password", "device123",
                    "--emulator-ns", NS, "--auth-emulator", AUTH, "--telemetry-s", "2", "--history-s", "4"
                ], stdout=log, stderr=subprocess.STDOUT))
        env = dict(os.environ, SG_FIREBASE_E2E="1")
        results = out / "results.xml"
        code = subprocess.call([UNITY, "-batchmode", "-nographics", "-projectPath", str(REPO / "unity/SmartGardenAR"),
                                "-runTests", "-testPlatform", "PlayMode",
                                "-testFilter", "SmartGarden.PlayModeTests.FirebaseEmulatorTests",
                                "-testResults", str(results), "-logFile", str(out / "unity.log")], env=env)
        print(f"[e2e] unity exit={code}")
        if not results.exists():
            print("[e2e] no results.xml; see unity.log")
            return 1
        failed = 0
        for case in ET.parse(results).iter("test-case"):
            print(f"[e2e] {case.get('result')}: {case.get('fullname')}")
            message = case.find("failure/message")
            if case.get("result") != "Passed":
                failed += 1
                if message is not None:
                    print(message.text)
        return 1 if failed or code else 0
    finally:
        for sim in sims:
            sim.terminate()
            sim.wait(timeout=10)


if __name__ == "__main__":
    sys.exit(main())
