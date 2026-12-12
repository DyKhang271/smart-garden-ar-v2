#pragma once
#include <cstdint>

namespace config {
constexpr uint32_t PUMP_MAX_S = 30;
constexpr uint32_t PUMP_COOLDOWN_S = 60;
constexpr uint32_t TELEMETRY_INTERVAL_S = 5;  // app shows new readings every ~5 s
constexpr uint32_t WATCHDOG_S = 10;
// Firebase RTDB transport (docs/contracts/firebase-rtdb.md).
constexpr uint32_t CMD_POLL_INTERVAL_MS = 2000;
constexpr uint32_t CMD_POLL_FAIL_LIMIT = 3;      // consecutive failed polls (~6 s) = connection lost
// Backstop while the loop is blocked in DNS/TLS/auth: no successful poll for this long = lost.
constexpr uint32_t CLOUD_STALE_MS = 10000;
constexpr uint32_t HISTORY_INTERVAL_S = 300;
constexpr uint32_t HTTP_TIMEOUT_MS = 3000;       // TCP connect and per-read timeout
constexpr uint32_t TLS_HANDSHAKE_S = 5;
constexpr uint32_t TOKEN_REFRESH_MARGIN_S = 300;
constexpr uint32_t AUTH_RETRY_MIN_MS = 2000;
constexpr uint32_t AUTH_RETRY_MAX_MS = 60000;
// An "on" whose requested_at is older than this (device NTP vs server ms) is not run.
constexpr uint32_t CMD_MAX_AGE_S = 15;
// One blocking cloud call can take DNS (~15 s in lwIP) + connect + handshake + reads, so the
// loop is supervised by the safety task with this bound instead of the 10 s hardware watchdog.
// 20 s keeps a hung loop's reset within 30 s (user requirement). A worst-case slow network call can
// exceed it and cause a reset; that is safe because the pump is already off after CLOUD_STALE_MS.
constexpr uint32_t LOOP_STALL_MS = 20000;
// Auto-stop moved from the backend (ADR-005/ADR-011). Mirrors
// backend/app/kb/tomato_conditions.json auto_stop.stop_if_soil_at_least; keep both in sync.
constexpr float AUTO_STOP_SOIL_PCT = 75.0f;
constexpr uint32_t AUTO_STOP_CHECK_MS = 1000;    // soil re-read period while the pump runs
#ifndef GARDEN_CHANNEL_COUNT
#define GARDEN_CHANNEL_COUNT 1
#endif
static_assert(GARDEN_CHANNEL_COUNT >= 1 && GARDEN_CHANNEL_COUNT <= 3, "Enable 1 to 3 wired channels");
constexpr int CHANNEL_COUNT = GARDEN_CHANNEL_COUNT;
constexpr int RELAY_PINS[] = {26, 25, 27};
constexpr int SOIL_PINS[] = {34, 32, 33};  // ADC1; ADC2 conflicts with WiFi.
constexpr int SDA_PIN = 21;
constexpr int SCL_PIN = 22;
constexpr int DHT_PIN = 4;
// No measured endpoints: publish raw ADC only. Split defines are rejected below.
#ifndef SOIL_RAW_DRY
#define SOIL_RAW_DRY -1
#endif
#ifndef SOIL_RAW_WET
#define SOIL_RAW_WET -1
#endif
constexpr int RAW_DRY = SOIL_RAW_DRY;
constexpr int RAW_WET = SOIL_RAW_WET;
static_assert((RAW_DRY == -1 && RAW_WET == -1) ||
              (RAW_DRY <= 4095 && RAW_WET >= 0 && RAW_DRY > RAW_WET),
              "Set both measured soil endpoints (4095 >= dry > wet >= 0), or neither");
constexpr const char* FW = "1.1.0";
}
#ifndef RELAY_ACTIVE_LOW
#define RELAY_ACTIVE_LOW 0
#endif
#ifndef USE_DHT22
#define USE_DHT22 0
#endif
// DHT sensor model used when USE_DHT22=1; set DHT_MODEL=DHT11 for a DHT11 module.
#ifndef DHT_MODEL
#define DHT_MODEL DHT22
#endif
// HAS_SOIL=0 reports soil fields as null instead of reading a floating ADC pin.
#ifndef HAS_SOIL
#define HAS_SOIL 1
#endif
#ifndef CALIBRATE
#define CALIBRATE 0
#endif
// WATCHDOG_SELFTEST=1: test-only build that hangs loop() after 60 s to prove the watchdog resets
// (safety task stops feeding it after LOOP_STALL_MS, reset follows within WATCHDOG_S).
#ifndef WATCHDOG_SELFTEST
#define WATCHDOG_SELFTEST 0
#endif
