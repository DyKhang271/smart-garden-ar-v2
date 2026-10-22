# E1/E3 on real ESP32 — BEFORE WiFi retry fix (firmware build of 22/10 morning)

Method: `scripts/latency/esp32_power_cycle.py --n 10` (EN held low via CH340 RTS = power loss for the network).

| sample | E3 offline after hold (s) | E1 first reading after release (s) |
|---|---|---|
| 1 | 14.96 | 40.41 |
| 2 | 22.59 | 42.97 |
| 3 | 22.87 | 26.04 |
| 4 | — | no online event within 60 s → run aborted (TimeoutError) |

E3 (limit 45 s): PASS on all 3 samples. E1 (limit 15 s): **FAIL**.
Root cause: `loop()` retried `WiFiMulti::run(100)` after 1/2/4 s; every run() rescans (~2 s) and restarts association,
aborting the connection in progress; first telemetry also waited a full 10 s interval after boot.
Fix: first attempt immediately, then wait `WIFI_ASSOC_WAIT_MS=10000` before retrying (doubling to 30 s);
publish telemetry immediately after MQTT connects. Re-measured after flashing (22/10 ~17:50, n=10): E1 first reading median 8.0 s / max 9.2 s, E3 median 22.7 s — see `20261022-e1e3-esp32/`.
