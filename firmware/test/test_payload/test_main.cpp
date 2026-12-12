#include <unity.h>
#include <ArduinoJson.h>
#include "PayloadCodec.h"
#include "SoilConverter.h"
#include "config.h"
#include <cmath>
#include <cstring>
#include <cstdio>
using namespace garden;
void setUp() {}
void tearDown() {}
static std::string payload(const char* fields) {
    return std::string("{\"cmd_id\":\"11111111-2222-4333-8444-555555555555\",") + fields + "}";
}
static Command parse(const std::string& s) { return parseCommand(s.data(), s.size()); }
void valid_on_off_and_explicit_length() {
    Command c = parse(payload("\"action\":\"on\",\"duration_s\":3"));
    TEST_ASSERT_EQUAL(int(Validation::Valid), int(c.validation)); TEST_ASSERT_EQUAL(3, c.duration);
    TEST_ASSERT_EQUAL(int(Validation::Valid), int(parse(payload("\"action\":\"off\"")).validation));
    const std::string s = payload("\"action\":\"off\"");
    TEST_ASSERT_EQUAL(int(Validation::Uncorrelatable), int(parseCommand(s.data(), s.size() - 1).validation));
    TEST_ASSERT_EQUAL(int(Validation::Valid), int(parse(s + " \r\n").validation));
    TEST_ASSERT_EQUAL(int(Validation::Uncorrelatable), int(parse(s + "garbage}").validation));
    TEST_ASSERT_EQUAL(int(Validation::Uncorrelatable), int(parse(s + std::string(1, '\0')).validation));
}
void invalid_duration_types_and_bounds() {
    for (const char* value : {"true", "false", "null", "\"3\"", "3.0", "3.5", "0", "31", "-1", "999999999999999999999"}) {
        Command c = parse(payload((std::string("\"action\":\"on\",\"duration_s\":") + value).c_str()));
        TEST_ASSERT_EQUAL_MESSAGE(int(Validation::InvalidDuration), int(c.validation), value);
    }
}
void invalid_shape_and_correlation() {
    for (const char* f : {"\"action\":\"off\",\"duration_s\":1", "\"action\":\"on\"", "\"action\":\"bad\"", "\"action\":1", "\"action\":\"on\",\"duration_s\":3,\"x\":1"})
        TEST_ASSERT_EQUAL(int(Validation::InvalidPayload), int(parse(payload(f)).validation));
    for (const char* s : {"null", "[]", "{}", "{broken", "{\"cmd_id\":1}"})
        TEST_ASSERT_EQUAL(int(Validation::Uncorrelatable), int(parse(s).validation));
}
void telemetry_null_ranges_and_sample_export() {
    Telemetry t{0, 0, float(NAN), float(NAN), 81, -1, float(INFINITY), false};
    JsonDocument d; deserializeJson(d, encodeTelemetry(t));
    TEST_ASSERT_EQUAL(9, d.size());
    TEST_ASSERT_TRUE(d["ts"].isNull()); TEST_ASSERT_TRUE(d["soil_raw"].isNull());
    TEST_ASSERT_TRUE(d["temp_c"].isNull()); TEST_ASSERT_TRUE(d["humidity_pct"].isNull()); TEST_ASSERT_TRUE(d["light_lux"].isNull());
    std::printf("SAMPLE telemetry %s\n", encodeTelemetry(t).c_str());
    t = {1761900000, 1234, 41.2f, 2310, 29.4f, 71, 5300, true};
    std::printf("SAMPLE telemetry %s\n", encodeTelemetry(t).c_str());
    deserializeJson(d, encodeTelemetry(t)); TEST_ASSERT_EQUAL(2310, d["soil_raw"].as<int>());
    TEST_ASSERT_FLOAT_WITHIN(0.001, 41.2, d["soil_moisture_pct"].as<float>());
    TEST_ASSERT_FLOAT_WITHIN(0.001, 29.4, d["temp_c"].as<float>());
    TEST_ASSERT_EQUAL(9, d.size());
}
void uncalibrated_soil_keeps_raw_without_reporting_drought() {
    for (int sample : {0, 3655, 4095}) {
        Telemetry t{};
        t.raw = sample;
        t.soil = soilPercent(t.raw, config::RAW_DRY, config::RAW_WET);
        JsonDocument d; deserializeJson(d, encodeTelemetry(t));
        TEST_ASSERT_TRUE(d["soil_raw"].is<int>());
        TEST_ASSERT_EQUAL(sample, d["soil_raw"].as<int>());
        TEST_ASSERT_TRUE(d["soil_moisture_pct"].isNull() && d.size() == 9);
    }
}
void measured_ldr_is_not_lux() {
    Telemetry t{}; t.light = NAN;
    for (int raw : {0, 558, 4016, 4095}) {
        t.lightRaw = raw; JsonDocument d; deserializeJson(d, encodeTelemetry(t));
        TEST_ASSERT_TRUE(d["light_raw"].is<int>()); TEST_ASSERT_EQUAL(raw, d["light_raw"].as<int>());
        TEST_ASSERT_TRUE(d["light_lux"].isNull());
    }
}
void ack_status_export_and_no_overrun_clamp() {
    Ack a; std::strcpy(a.id, "11111111-2222-4333-8444-555555555555"); a.ts = 1761900000;
    std::printf("SAMPLE pump_ack %s\n", encodeAck(a).c_str());
    a.status = "rejected"; a.reason = "cooldown"; a.retrySeconds = 60;
    std::printf("SAMPLE pump_ack %s\n", encodeAck(a).c_str());
    a.reason = nullptr; a.status = "done"; a.stopReason = "completed"; a.ranSeconds = 3;
    std::printf("SAMPLE pump_ack %s\n", encodeAck(a).c_str());
    std::printf("SAMPLE status %s\n", encodeStatus("192.168.1.50", -61).c_str());
    a.ranSeconds = 35; TEST_ASSERT_TRUE(encodeAck(a).empty());
}
int main() {
    UNITY_BEGIN(); RUN_TEST(valid_on_off_and_explicit_length); RUN_TEST(invalid_duration_types_and_bounds);
    RUN_TEST(invalid_shape_and_correlation); RUN_TEST(telemetry_null_ranges_and_sample_export); RUN_TEST(uncalibrated_soil_keeps_raw_without_reporting_drought); RUN_TEST(measured_ldr_is_not_lux);
    RUN_TEST(ack_status_export_and_no_overrun_clamp); return UNITY_END();
}
