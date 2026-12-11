#pragma once
#include <cstddef>
#include <cstdint>
#include <string>
#include "PumpController.h"
namespace garden {
struct Telemetry {
    uint32_t ts = 0, seq = 0;
    float soil, raw, temp, humidity, light;
    bool pumpOn = false;
    int lightRaw = -1;
};
Command parseCommand(const char* bytes, size_t length);
std::string encodeAck(const Ack& ack);
std::string encodeTelemetry(const Telemetry& telemetry);
std::string encodeStatus(const char* ip, int rssi);
}
