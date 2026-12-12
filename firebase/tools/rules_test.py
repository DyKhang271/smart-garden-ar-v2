"""Security-rule checks for firebase/database.rules.json against the Local Emulator Suite.

    cd firebase && npx firebase-tools emulators:exec --project demo-garden "python tools/rules_test.py"

Uses only the emulators (auth 9099, database 9000); nothing touches a real project.
"""
import json
import os
import sys
import uuid

import requests

NS = os.environ.get("GCLOUD_PROJECT", "demo-garden")
DB = "http://127.0.0.1:9000"
AUTH = "http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/accounts:signUp?key=fake"
ADMIN = {"Authorization": "Bearer owner"}  # Emulator-only admin credential.
failures = []


def user(email):
    r = requests.post(AUTH, json={"email": email, "password": "secret123", "returnSecureToken": True}, timeout=10)
    r.raise_for_status()
    body = r.json()
    return body["idToken"], body["localId"]


def call(method, path, token=None, body=None, headers=None):
    params = {"ns": NS}
    if token:
        params["auth"] = token
    return requests.request(method, f"{DB}/{path}.json", params=params, headers=headers or {},
                            data=None if body is None else json.dumps(body), timeout=10)


def expect(name, response, allowed):
    ok = response.ok if allowed else response.status_code in (401, 403)
    print(("PASS" if ok else "FAIL"), name, response.status_code)
    if not ok:
        failures.append(name)


def main():
    rules = open(os.path.join(os.path.dirname(__file__), "..", "database.rules.json"), encoding="utf-8").read()
    requests.put(f"{DB}/.settings/rules.json", params={"ns": NS}, headers=ADMIN, data=rules, timeout=10).raise_for_status()
    owner, owner_uid = user("chu@vuon.test")
    stranger, _ = user("khach@vuon.test")
    dev1, _ = user("esp32-01@devices.smartgarden")
    seed = json.load(open(os.path.join(os.path.dirname(__file__), "..", "seed.json"), encoding="utf-8"))
    seed["owners"] = {owner_uid: True}
    call("PUT", "", body=seed, headers=ADMIN).raise_for_status()

    telemetry = {"ts": None, "seq": 1, "soil_moisture_pct": 40, "pump_on": False, "fw": "1.0.0", "server_ts": {".sv": "timestamp"}}
    cmd = {"cmd_id": str(uuid.uuid4()), "action": "on", "duration_s": 5, "plant_id": "plant-01", "requested_at": {".sv": "timestamp"}}

    expect("device writes own latest", call("PUT", "devices/esp32-01/latest", dev1, telemetry), True)
    expect("device cannot write another device", call("PUT", "devices/esp32-02/latest", dev1, telemetry), False)
    expect("device writes status", call("PATCH", "devices/esp32-01/status", dev1, {"online": True, "last_seen": {".sv": "timestamp"}}), True)
    expect("device appends history", call("POST", "history/esp32-01", dev1, dict(telemetry, ts={".sv": "timestamp"})), True)
    expect("device cannot write cmd", call("PUT", "devices/esp32-01/cmd", dev1, cmd), False)
    expect("device cannot read plants", call("GET", "plants", dev1), False)
    expect("device cannot read devices tree", call("GET", "devices", dev1), False)
    expect("owner writes cmd", call("PUT", "devices/esp32-01/cmd", owner, cmd), True)
    expect("device reads own cmd", call("GET", "devices/esp32-01/cmd", dev1), True)
    expect("device cannot read other cmd", call("GET", "devices/esp32-02/cmd", dev1), False)
    expect("cmd rejects duration 31", call("PUT", "devices/esp32-01/cmd", owner, dict(cmd, duration_s=31)), False)
    off = {k: v for k, v in dict(cmd, action="off", cmd_id=str(uuid.uuid4())).items() if k != "duration_s"}
    expect("ON needs duration", call("PUT", "devices/esp32-01/cmd", owner, dict(off, action="on")), False)
    expect("ON needs whole seconds", call("PUT", "devices/esp32-01/cmd", owner, dict(cmd, duration_s=2.5)), False)
    expect("ON requires current binding", call("PUT", "devices/esp32-01/cmd", owner, dict(cmd, plant_id="plant-02")), False)
    expect("ON rejects stale request", call("PUT", "devices/esp32-01/cmd", owner, dict(cmd, requested_at=1)), False)
    expect("OFF stays available", call("PUT", "devices/esp32-01/cmd", owner, off), True)
    expect("OFF rejects duration", call("PUT", "devices/esp32-01/cmd", owner, dict(off, duration_s=3)), False)
    expect("cmd rejects non-v4 id", call("PUT", "devices/esp32-01/cmd", owner, dict(cmd, cmd_id="x")), False)
    ack = {"cmd_id": cmd["cmd_id"], "status": "accepted", "ts": 0}
    expect("device writes ack", call("PUT", f"devices/esp32-01/acks/{cmd['cmd_id']}", dev1, ack), True)
    expect("ack id must match key", call("PUT", f"devices/esp32-01/acks/{uuid.uuid4()}", dev1, ack), False)
    expect("owner cannot forge ack", call("PUT", f"devices/esp32-01/acks/{cmd['cmd_id']}", owner, ack), False)
    expect("owner reads devices", call("GET", "devices", owner), True)
    expect("owner queries history by ts", requests.get(f"{DB}/history/esp32-01.json", timeout=10,
           params={"ns": NS, "auth": owner, "orderBy": '"ts"', "startAt": "0"}), True)
    expect("stranger cannot read plants", call("GET", "plants", stranger), False)
    expect("stranger cannot write cmd", call("PUT", "devices/esp32-01/cmd", stranger, cmd), False)
    plant = {"name": "Cà chua 3", "species": "tomato", "marker_id": "pot-03", "map": {"x": 0.5, "y": 0.5}, "archived": False}
    expect("owner creates plant", call("PUT", "plants/plant-03", owner, plant), True)
    expect("marker id is immutable", call("PUT", "plants/plant-03", owner, dict(plant, marker_id="pot-04")), False)
    expect("plants cannot be deleted", call("DELETE", "plants/plant-03", owner), False)
    expect("plant rejects unknown field", call("PUT", "plants/plant-03", owner, dict(plant, extra=1)), False)
    expect("owner archives plant", call("PATCH", "plants/plant-03", owner, {"archived": True}), True)
    expect("stale edit cannot restore archived plant", call("PUT", "plants/plant-03", owner, plant), False)
    expect("next_plant only grows", call("PUT", "meta/next_plant", owner, 2), False)
    expect("next_plant increments", call("PUT", "meta/next_plant", owner, 4), True)
    diag = {"label": "tomato_healthy", "confidence": 0.9, "created_at": "2026-12-11T03:00:00.000Z"}
    expect("owner writes diagnosis", call("POST", "diagnoses/plant-01", owner, diag), True)
    expect("device cannot write diagnosis", call("POST", "diagnoses/plant-01", dev1, diag), False)
    print(f"{'FAILED' if failures else 'OK'}: {len(failures)} failure(s)")
    sys.exit(1 if failures else 0)


if __name__ == "__main__":
    main()
