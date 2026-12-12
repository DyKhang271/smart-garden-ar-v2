"""Simulated ESP32 for Firebase mode (ADR-011, docs/contracts/firebase-rtdb.md).

Speaks the same REST protocol as the firmware so the app can be tested without hardware:
latest + status every 5 s, a history sample every 5 min, cmd polled every 2 s, acks per command.
Pump rules mirror firmware/lib/PumpController: 1-30 s, 60 s cooldown, dedup by cmd_id.

    python firebase/tools/sim.py --db https://<project>-default-rtdb.<region>.firebasedatabase.app \
        --api-key <web api key> --email esp32-01@devices.smartgarden --password <device password>

Against the Local Emulator Suite add: --emulator-ns <project id> --auth-emulator http://127.0.0.1:9099
"""
import argparse
import json
import math
import random
import re
import time

import requests

UUID4 = re.compile(r"^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$")
SERVER_TS = {".sv": "timestamp"}


class Auth:
    def __init__(self, api_key, email, password, emulator=None):
        root = (emulator.rstrip("/") + "/") if emulator else "https://"
        self.sign_in = root + "identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key=" + api_key
        self.refresh_url = root + "securetoken.googleapis.com/v1/token?key=" + api_key
        self.email, self.password = email, password
        self.token, self.refresh, self.expires = None, None, 0

    def id_token(self):
        if self.token and time.time() < self.expires:
            return self.token
        if self.refresh:
            r = requests.post(self.refresh_url, data={"grant_type": "refresh_token", "refresh_token": self.refresh}, timeout=10)
            if r.ok:
                body = r.json()
                return self._accept(body["id_token"], body["refresh_token"], body["expires_in"])
        r = requests.post(self.sign_in, json={"email": self.email, "password": self.password, "returnSecureToken": True}, timeout=10)
        r.raise_for_status()
        body = r.json()
        return self._accept(body["idToken"], body["refreshToken"], body["expiresIn"])

    def _accept(self, token, refresh, expires_in):
        self.token, self.refresh = token, refresh
        self.expires = time.time() + max(60, int(expires_in) - 300)
        return token


class Db:
    def __init__(self, url, auth, ns=None):
        self.url, self.auth, self.ns = url.rstrip("/"), auth, ns

    def _call(self, method, path, body=None):
        params = {"auth": self.auth.id_token()}
        if self.ns:
            params["ns"] = self.ns
        r = requests.request(method, f"{self.url}/{path}.json", params=params,
                             data=None if body is None else json.dumps(body), timeout=5)
        r.raise_for_status()
        return r.json()

    def get(self, path):
        return self._call("GET", path)

    def put(self, path, body):
        return self._call("PUT", path, body)

    def patch(self, path, body):
        return self._call("PATCH", path, body)

    def post(self, path, body):
        return self._call("POST", path, body)


class Pump:
    """Python mirror of PumpController's externally visible behaviour."""

    MAX_S, COOLDOWN_S = 30, 60

    def __init__(self):
        self.on_since, self.duration, self.active, self.stopped_at = None, 0, None, None
        self.seen = []

    def handle(self, cmd, now):
        cid = cmd.get("cmd_id")
        if not isinstance(cid, str) or not UUID4.match(cid) or cid in self.seen:
            return []
        self.seen = (self.seen + [cid])[-8:]
        action = cmd.get("action")
        if action == "off":
            # Firmware: finish the active run (done/off_cmd), then ack the OFF itself as done with ran_s 0.
            return self.stop(now, "off_cmd") + [dict(cmd_id=cid, status="done", ts=int(now), ran_s=0, stop_reason="off_cmd")]
        duration = cmd.get("duration_s")
        if action != "on":
            return [dict(cmd_id=cid, status="rejected", reason="invalid_payload", ts=int(now))]
        if not isinstance(duration, int) or not 1 <= duration <= self.MAX_S:
            return [dict(cmd_id=cid, status="rejected", reason="invalid_duration", ts=int(now))]
        if self.on_since is not None:
            return [dict(cmd_id=cid, status="rejected", reason="busy", ts=int(now))]
        if self.stopped_at is not None and now - self.stopped_at < self.COOLDOWN_S:
            wait = int(-(-(self.COOLDOWN_S - (now - self.stopped_at)) // 1))
            return [dict(cmd_id=cid, status="rejected", reason="cooldown", retry_after_s=wait, ts=int(now))]
        self.on_since, self.duration, self.active = now, duration, cid
        return [dict(cmd_id=cid, status="accepted", ts=int(now))]

    def tick(self, now):
        if self.on_since is not None and now - self.on_since >= self.duration:
            return [self._done(now, "completed")]
        return []

    def stop(self, now, reason):
        return [self._done(now, reason)] if self.on_since is not None else []

    def _done(self, now, reason):
        ack = dict(cmd_id=self.active, status="done", ts=int(now), ran_s=min(self.MAX_S, int(round(now - self.on_since))), stop_reason=reason)
        self.on_since, self.active, self.stopped_at = None, None, now
        return ack


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--db", required=True)
    ap.add_argument("--api-key", required=True)
    ap.add_argument("--email", required=True)
    ap.add_argument("--password", required=True)
    ap.add_argument("--device", default=None, help="defaults to the part of --email before @")
    ap.add_argument("--emulator-ns")
    ap.add_argument("--auth-emulator")
    ap.add_argument("--telemetry-s", type=float, default=5)
    ap.add_argument("--history-s", type=float, default=300)
    ap.add_argument("--duration-s", type=float, default=0, help="stop after this many seconds (0 = run forever)")
    args = ap.parse_args()
    device = args.device or args.email.split("@")[0]
    db = Db(args.db, Auth(args.api_key, args.email, args.password, args.auth_emulator), args.emulator_ns)
    pump, soil, seq = Pump(), 45.0, 0
    last_tel = 0.0
    started = time.time()
    last_hist = started - args.history_s  # first sample right away
    print(f"[sim] {device} online")
    while not args.duration_s or time.time() - started < args.duration_s:
        now = time.time()
        acks = pump.tick(now)
        try:
            cmd = db.get(f"devices/{device}/cmd")
            if isinstance(cmd, dict):
                acks += pump.handle({k: cmd.get(k) for k in ("cmd_id", "action", "duration_s") if k in cmd}, now)
        except requests.RequestException as error:
            print("[sim] poll failed:", error)
        if pump.on_since is not None and soil >= 75:
            acks += pump.stop(now, "off_cmd")  # firmware auto-stop (ADR-005 moved to firmware)
        for ack in acks:
            db.put(f"devices/{device}/acks/{ack['cmd_id']}", ack)
            print("[sim] ack", ack)
        if now - last_tel >= args.telemetry_s:
            last_tel = now
            soil = min(85.0, soil + 2 * args.telemetry_s) if pump.on_since is not None else max(20.0, soil - 0.05)
            # Same provisional marks as firmware (ADR-012): dry 4095, wet 1500.
            soil_raw = int(round(4095 - soil / 100 * (4095 - 1500)))
            # LDR module ADC sweeping dark -> bright every 2 minutes so the app's lux estimate visibly moves.
            light_raw = int(186 + (3040 - 186) * (0.5 + 0.5 * math.cos(2 * math.pi * (now - started) / 120)))
            telemetry = dict(ts=int(now), seq=seq, soil_moisture_pct=round(soil, 1), soil_raw=soil_raw,
                             temp_c=round(27 + random.uniform(-0.5, 0.5), 1), humidity_pct=round(65 + random.uniform(-2, 2), 1),
                             light_lux=None, light_raw=light_raw, pump_on=pump.on_since is not None, fw="sim-1.0.0")
            seq += 1
            db.put(f"devices/{device}/latest", dict(telemetry, server_ts=SERVER_TS))
            db.patch(f"devices/{device}/status", dict(online=True, ip="127.0.0.1", rssi=-55, fw="sim-1.0.0", last_seen=SERVER_TS))
            if now - last_hist >= args.history_s:
                last_hist = now
                db.post(f"history/{device}", dict(telemetry, ts=SERVER_TS))
            print(f"[sim] telemetry seq={telemetry['seq']} soil={telemetry['soil_moisture_pct']}% raw={soil_raw} "
                  f"light_raw={light_raw} pump={telemetry['pump_on']}")
        time.sleep(2)
    print("[sim] stopped")


if __name__ == "__main__":
    main()
