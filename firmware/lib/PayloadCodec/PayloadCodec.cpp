#include "PayloadCodec.h"
#include <ArduinoJson.h>
#include <cmath>
#include <cstring>
#include "config.h"
namespace garden {
struct BoundedReader {
    const char* bytes;
    size_t length, position = 0;
    int read() { return position < length ? static_cast<unsigned char>(bytes[position++]) : -1; }
    size_t readBytes(char* dest, size_t count) {
        size_t copied = 0;
        while (copied < count && position < length) dest[copied++] = bytes[position++];
        return copied;
    }
};
Command parseCommand(const char* bytes, size_t length) {
    Command c;
    if (!bytes || length > 512) return c;
    JsonDocument d;
    BoundedReader reader{bytes, length, 0};
    if (deserializeJson(d, reader, DeserializationOption::NestingLimit(4)) || !d.is<JsonObject>()) return c;
    while (reader.position < length) {
        const char ch = bytes[reader.position++];
        if (ch != ' ' && ch != '\r' && ch != '\n' && ch != '\t') return c;
    }
    const char* id = d["cmd_id"].as<const char*>();
    // Reject embedded NUL as well as non-v4 IDs.
    if (!validUuid(id) || d["cmd_id"].as<JsonString>().size() != 36) return c;
    std::memcpy(c.id, id, 37);
    c.validation = Validation::InvalidPayload;
    const char* action = d["action"].as<const char*>();
    if (!action) return c;
    const auto obj = d.as<JsonObjectConst>();
    if (std::strcmp(action, "on") == 0 && d["action"].as<JsonString>().size() == 2) {
        c.action = Action::On;
        if (obj.size() != 3 || !obj["duration_s"].is<int>()) {
            // Wrong duration type is invalid_duration (matches simulator).
            bool onlyExpected = true;
            for (JsonPairConst p : obj)
                if (p.key() != "cmd_id" && p.key() != "action" && p.key() != "duration_s") onlyExpected = false;
            if (onlyExpected && obj.size() == 3) c.validation = Validation::InvalidDuration;
            return c;
        }
        c.duration = d["duration_s"].as<int>();
        c.validation = c.duration >= 1 && c.duration <= 30 ? Validation::Valid : Validation::InvalidDuration;
    } else if (std::strcmp(action, "off") == 0 && d["action"].as<JsonString>().size() == 3 && obj.size() == 2) {
        c.action = Action::Off; c.validation = Validation::Valid;
    }
    return c;
}
static std::string json(const JsonDocument& d) {
    std::string result; serializeJson(d, result); return result;
}
std::string encodeAck(const Ack& a) {
    // A real overrun exceeding the contract cannot be made valid by clamping.
    if (!validUuid(a.id) || (a.stopReason && a.ranSeconds > 30)) return {};
    JsonDocument d; d["cmd_id"] = a.id; d["status"] = a.status; d["ts"] = a.ts;
    if (a.reason) {
        d["reason"] = a.reason;
        if (std::strcmp(a.reason, "cooldown") == 0) d["retry_after_s"] = a.retrySeconds;
    }
    if (a.stopReason) { d["ran_s"] = a.ranSeconds; d["stop_reason"] = a.stopReason; }
    return json(d);
}
static void sensor(JsonDocument& d, const char* key, float value, float low, float high) {
    if (std::isfinite(value) && value >= low && value <= high) d[key] = value;
    else d[key] = nullptr;
}
std::string encodeTelemetry(const Telemetry& t) {
    JsonDocument d;
    if (t.ts) d["ts"] = t.ts; else d["ts"] = nullptr;
    d["seq"] = t.seq;
    sensor(d, "soil_moisture_pct", t.soil, 0, 100);
    if (std::isfinite(t.raw) && t.raw >= 0 && t.raw <= 4095) d["soil_raw"] = int(std::lround(t.raw));
    else d["soil_raw"] = nullptr;
    sensor(d, "temp_c", t.temp, -20, 80);
    sensor(d, "humidity_pct", t.humidity, 0, 100);
    if (t.lightRaw >= 0 && t.lightRaw <= 4095) d["light_raw"] = t.lightRaw;
    sensor(d, "light_lux", t.light, 0, 200000);
    d["pump_on"] = t.pumpOn; d["fw"] = config::FW; return json(d);
}
std::string encodeStatus(const char* ip, int rssi) {
    JsonDocument d; d["online"] = true; d["ip"] = ip; d["rssi"] = rssi;
    d["fw"] = config::FW; return json(d);
}
}
