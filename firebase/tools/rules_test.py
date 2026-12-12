"""Security-rule checks for firebase/database.rules.json against the Local Emulator Suite.

    cd firebase && npx firebase-tools emulators:exec --project demo-garden "python tools/rules_test.py"

Uses only the emulators (auth 9099, database 9000); nothing touches a real project.
"""
import json
import os
import sys
import uuid
from concurrent.futures import ThreadPoolExecutor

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
    print(("PASS" if ok else "FAIL"), "allow" if allowed else "deny", name, response.status_code)
    if not ok:
        failures.append(name)


def race(owner, *patches):
    with ThreadPoolExecutor(max_workers=2) as pool:
        responses = list(pool.map(lambda patch: call("PATCH", "", owner, patch), patches))
    assert sum(r.ok for r in responses) == 1, [r.status_code for r in responses]
    assert all(r.ok or r.status_code in (401, 403) for r in responses)
    return next(i for i, r in enumerate(responses) if r.ok)


def channels(owner, board, plant, telemetry, cmd, off):
    other, _ = user("esp32-02@devices.smartgarden")
    ch2, ch3 = "esp32-01-ch2", "esp32-01-ch3"
    status = {"online": True, "last_seen": {".sv": "timestamp"}}
    latest = dict(telemetry, soil_raw=0)
    sample = dict(latest, ts={".sv": "timestamp"})
    bad_raw = (-1, 4096, 1.5, "0", False)
    ack = {"cmd_id": str(uuid.uuid4()), "status": "done", "ts": 0}

    def claim(device, number):
        profile = dict(plant, marker_id=f"pot-{number}", device_id=device, revision=1)
        return {f"plants/plant-{number}": profile, f"bindings/{device}": f"plant-{number}"}

    for invalid in ("esp32-01-ch1", "esp32-01-ch4", "esp32-01-ch2-ch3", "esp32-01-ch02"):
        expect(f"no cmd read on {invalid}", call("GET", f"devices/{invalid}/cmd", board), False)
        expect(f"no data on {invalid}", call("PUT", f"devices/{invalid}/latest", board, latest), False)
        expect(f"no binding on {invalid}", call("PATCH", "", owner, claim(invalid, "04")), False)

    expect("legacy latest unchanged", call("PUT", "devices/esp32-01/latest", board, dict(latest, soil_raw=-1)), True)
    expect("legacy history unchanged", call("POST", "history/esp32-01", board, dict(sample, soil_raw=1.5)), True)
    for device in (ch2, ch3):
        path = f"devices/{device}"
        history = f"history/{device}/sample"
        impostor, _ = user(device + "@devices.smartgarden")
        expect("cannot claim absent " + device, call("PATCH", "", owner, claim(device, "04")), False)
        expect("OFF cannot create absent " + device, call("PUT", path + "/cmd", owner, off), False)
        for actor, token in (("suffix account", impostor), ("other board", other), ("board", board)):
            allowed = token == board
            for key, value in (("latest", latest), ("status", status), ("acks/" + ack["cmd_id"], ack)):
                expect(f"{actor} writes {device}/{key}", call("PUT", path + "/" + key, token, value), allowed)
            expect(f"{actor} reads {device}/cmd", call("GET", path + "/cmd", token), allowed)
            expect(f"{actor} appends {history}", call("PUT", history, token, sample), allowed)
        expect("history is append-only", call("PUT", history, board, sample), False)
        expect("owner reads channel history", call("GET", history, owner), True)
        expect("owner deletes channel history", call("DELETE", history, owner), True)
        for raw in (*bad_raw, None, 4095):
            allowed = raw is None or raw == 4095
            expect(f"{device} latest raw {raw!r}", call("PUT", path + "/latest", board,
                   dict(latest, soil_raw=raw)), allowed)
            expect(f"{device} history raw {raw!r}", call("POST", f"history/{device}", board,
                   dict(sample, soil_raw=raw)), allowed)
        expect("board cannot write channel cmd", call("PUT", path + "/cmd", board, off), False)
        expect("board cannot read whole channel", call("GET", path, board), False)

    path = f"devices/{ch2}"
    link = claim(ch2, "04")
    for reason, state, reading in (
        ("offline", dict(status, online=False), latest),
        ("old status", dict(status, last_seen=1), latest),
        ("future status", dict(status, last_seen=4_000_000_000_000), latest),
        ("old reading", status, dict(latest, server_ts=1)),
        ("future reading", status, dict(latest, server_ts=4_000_000_000_000)),
        ("missing soil", status, telemetry),
        ("null soil", status, dict(latest, soil_raw=None)),
        ("running", status, dict(latest, pump_on=True)),
    ):
        expect("report " + reason, call("PATCH", path, board, {"status": state, "latest": reading}), True)
        expect("reject claim when " + reason, call("PATCH", "", owner, link), False)
    expect("owner cannot fake enabled channel", call("PATCH", "", owner, {**link, path + "/latest": latest}), False)
    # Bypass write validation to simulate malformed readings already in RTDB.
    for raw in bad_raw:
        call("PUT", path + "/latest", body=dict(latest, soil_raw=raw), headers=ADMIN).raise_for_status()
        expect(f"reject binding with stored raw {raw!r}", call("PATCH", "", owner, link), False)
    expect("report zero ADC", call("PATCH", path, board, {"status": status, "latest": latest}), True)
    expect("plant alone cannot claim", call("PUT", "plants/plant-04", owner, link["plants/plant-04"]), False)
    expect("slot alone cannot claim", call("PUT", f"bindings/{ch2}", owner, "plant-04"), False)
    expect("cannot bind and start together", call("PATCH", "", owner,
           {**link, path + "/cmd": dict(cmd, plant_id="plant-04")}), False)

    # Simulate an orphan command left by an older installation.
    call("PUT", path + "/cmd", body=cmd, headers=ADMIN).raise_for_status()
    expect("pending command blocks new binding", call("PATCH", "", owner, link), False)
    expect("rejected ON clears pending command", call("PUT", path + "/acks/" + cmd["cmd_id"], board,
           dict(ack, cmd_id=cmd["cmd_id"], status="rejected")), True)
    candidates = ("plant-04", "plant-05")
    winner = race(owner, link, claim(ch2, "05"))
    pid, loser = candidates[winner], candidates[1 - winner]
    assert call("GET", f"bindings/{ch2}", owner).json() == pid
    assert call("GET", f"plants/{pid}/device_id", owner).json() == ch2
    assert call("GET", f"plants/{loser}", owner).json() is None
    print("PASS only one concurrent claim for zero ADC channel, no partial write")
    expect("independent third channel", call("PATCH", "", owner, claim(ch3, "06")), True)
    expect("cannot steal slot", call("PATCH", "", owner, claim(ch2, "07")), False)
    expect("cannot drop slot alone", call("DELETE", f"bindings/{ch2}", owner), False)
    profile = f"plants/{pid}"
    expect("cannot drop device alone", call("PATCH", profile, owner, {"revision": 2, "device_id": None}), False)
    expect("channel offline", call("PUT", path + "/status", board, dict(status, online=False)), True)
    edit = {profile + "/revision": 2, profile + "/name": "Edited", f"bindings/{ch2}": pid}
    expect("offline profile edit keeps slot", call("PATCH", "", owner, edit), True)
    expect("stale profile revision", call("PATCH", "", owner, edit), False)
    on = dict(cmd, plant_id=pid, cmd_id=str(uuid.uuid4()))
    stop = dict(off, plant_id=pid, cmd_id=str(uuid.uuid4()))
    expect("no offline ON", call("PUT", path + "/cmd", owner, on), False)
    expect("channel back online", call("PUT", path + "/status", board, status), True)
    expect("stale reading", call("PUT", path + "/latest", board, dict(latest, server_ts=1)), True)
    expect("no ON without fresh reading", call("PUT", path + "/cmd", owner, on), False)
    for raw in (*bad_raw, None):
        call("PUT", path + "/latest", body=dict(latest, soil_raw=raw), headers=ADMIN).raise_for_status()
        expect(f"reject ON with stored raw {raw!r}", call("PUT", path + "/cmd", owner, on), False)
    expect("fresh reading", call("PUT", path + "/latest", board, latest), True)
    expect("no ON for sibling plant", call("PUT", path + "/cmd", owner, dict(on, plant_id="plant-06")), False)
    release = {profile + "/revision": 3, f"bindings/{ch2}": None}
    archive = {**release, profile + "/archived": True}
    unlink = {**release, profile + "/device_id": None}
    expect("cannot archive and command together", call("PATCH", "", owner, {**archive, path + "/cmd": on}), False)
    expect("ON bound channel", call("PUT", path + "/cmd", owner, on), True)
    expect("pending blocks unlink", call("PATCH", "", owner, unlink), False)
    expect("pending blocks archive", call("PATCH", "", owner, archive), False)
    key = on["cmd_id"]
    for device, result, allowed in ((ch3, "done", False), (ch2, "accepted", False), (ch2, "done", True)):
        expect(f"{device} ack {result}", call("PUT", f"devices/{device}/acks/{key}", board,
               dict(ack, cmd_id=key, status=result)), True)
        expect(f"unlink after {device} {result}", call("PATCH", "", owner, unlink), allowed)
    expect("rebind after completed ON", call("PATCH", "", owner,
           {profile + "/revision": 4, profile + "/device_id": ch2, f"bindings/{ch2}": pid}), True)
    archive[profile + "/revision"] = 5
    expect("pump busy", call("PUT", path + "/latest", board, dict(latest, pump_on=True)), True)
    expect("pump blocks archive", call("PATCH", "", owner, archive), False)
    expect("pump blocks ON", call("PUT", path + "/cmd", owner, dict(on, cmd_id=str(uuid.uuid4()))), False)
    expect("lost heartbeat", call("PUT", path + "/status", board, dict(status, last_seen=1)), True)
    call("PUT", path + "/latest/soil_raw", body=4096, headers=ADMIN).raise_for_status()
    expect("OFF remains available", call("PUT", path + "/cmd", owner, stop), True)
    expect("pump reports idle", call("PUT", path + "/latest", board, latest), True)
    for result in ("rejected", "done"):
        expect("OFF " + result, call("PUT", path + "/acks/" + stop["cmd_id"], board,
               dict(ack, cmd_id=stop["cmd_id"], status=result)), True)
        expect("archive after OFF " + result, call("PATCH", "", owner, archive), result == "done")

    third_cmd = f"devices/{ch3}/cmd"
    start = {third_cmd: dict(cmd, plant_id="plant-06", cmd_id=str(uuid.uuid4()))}
    archive = {"plants/plant-06/revision": 2, "plants/plant-06/archived": True, f"bindings/{ch3}": None}
    winner = race(owner, start, archive)
    assert call("GET", "plants/plant-06/archived", owner).json() is (winner == 1)
    assert call("GET", f"bindings/{ch3}", owner).json() == ("plant-06" if winner == 0 else None)
    assert (call("GET", third_cmd, board).json() is None) == (winner == 1)
    print("PASS concurrent ON and archive cannot both commit")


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
    plant = {"name": "Đ" * 80, "species": "tomato", "marker_id": "pot-03", "device_id": "esp32-03",
             "map": {"x": 0.5, "y": 0.5}, "archived": False}
    linked = {"plants/plant-03": plant, "bindings/esp32-03": "plant-03"}
    expect("owner creates linked plant with 80-character name", call("PATCH", "", owner, linked), True)
    expect("marker id is immutable", call("PUT", "plants/plant-03", owner, dict(plant, marker_id="pot-04")), False)
    expect("plants cannot be deleted", call("DELETE", "plants/plant-03", owner), False)
    expect("plant rejects unknown field", call("PUT", "plants/plant-03", owner, dict(plant, extra=1)), False)
    expect("owner archives plant and releases device", call("PATCH", "", owner,
           {"plants/plant-03/archived": True, "bindings/esp32-03": None}), True)
    expect("stale edit cannot restore archived plant", call("PATCH", "", owner, linked), False)
    expect("next_plant only grows", call("PUT", "meta/next_plant", owner, 2), False)
    expect("next_plant increments", call("PUT", "meta/next_plant", owner, 4), True)
    diag = {"label": "tomato_healthy", "confidence": 0.9, "created_at": "2026-12-11T03:00:00.000Z"}
    expect("owner writes diagnosis", call("POST", "diagnoses/plant-01", owner, diag), True)
    expect("device cannot write diagnosis", call("POST", "diagnoses/plant-01", dev1, diag), False)
    channels(owner, dev1, plant, telemetry, cmd, off)
    print(f"{'FAILED' if failures else 'OK'}: {len(failures)} failure(s)")
    sys.exit(1 if failures else 0)


if __name__ == "__main__":
    main()
