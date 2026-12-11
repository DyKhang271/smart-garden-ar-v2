#pragma once
#include <cstdint>

namespace config {
constexpr uint32_t PUMP_MAX_S = 30;
constexpr uint32_t PUMP_COOLDOWN_S = 60;
constexpr uint32_t TELEMETRY_INTERVAL_S = 10;
constexpr uint32_t WATCHDOG_S = 10;
constexpr int RELAY_PIN = 26;
constexpr int SOIL_PIN = 34;  // ADC1; ADC2 conflicts with WiFi.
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
constexpr const char* FW = "1.0.0";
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
// MQTT_USE_TLS=1: WiFiClientSecure + private CA (include/mqtt_ca.h), port MQTT_TLS_PORT (default 8883).
#ifndef MQTT_USE_TLS
#define MQTT_USE_TLS 0
#endif
// WATCHDOG_SELFTEST=1: test-only build that hangs loop() after 60 s to prove the task watchdog resets.
#ifndef WATCHDOG_SELFTEST
#define WATCHDOG_SELFTEST 0
#endif
