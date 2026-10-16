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
// EXAMPLE values only: measure the actual probe before using water/soil data.
constexpr int RAW_DRY = 3000;
constexpr int RAW_WET = 1300;
constexpr const char* FW = "1.0.0";
}
#ifndef RELAY_ACTIVE_LOW
#define RELAY_ACTIVE_LOW 0
#endif
#ifndef USE_DHT22
#define USE_DHT22 0
#endif
#ifndef CALIBRATE
#define CALIBRATE 0
#endif
