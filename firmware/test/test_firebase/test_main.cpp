#include <unity.h>
#include <ArduinoJson.h>
#include "FirebaseLink.h"
#include "PayloadCodec.h"
#include "PumpController.h"
#include "config.h"
#include <cmath>
#include <cstdio>
#include <cstring>
#include <string>
using namespace garden;
using namespace garden::fb;
void setUp() {}
void tearDown() {}

static const char* ID = "11111111-2222-4333-8444-555555555555";
static const char* ID2 = "22222222-2222-4333-8444-555555555555";
static const uint32_t NOW_S = 1765400000;  // 2025-12-10T21:33:20Z
static const double NOW_MS = double(NOW_S) * 1000.0;

static PolledCommand poll(const std::string& body) { return stripCommand(body.data(), body.size()); }
static std::string cmdJson(const char* id, const char* action, int duration, double requestedAtMs) {
    char buf[256];
    if (duration > 0)
        std::snprintf(buf, sizeof(buf), "{\"action\":\"%s\",\"cmd_id\":\"%s\",\"duration_s\":%d,\"plant_id\":\"plant-01\",\"requested_at\":%.0f}",
                      action, id, duration, requestedAtMs);
    else
        std::snprintf(buf, sizeof(buf), "{\"action\":\"%s\",\"cmd_id\":\"%s\",\"plant_id\":\"plant-01\",\"requested_at\":%.0f}",
                      action, id, requestedAtMs);
    return buf;
}

void device_identity_and_paths() {
    TEST_ASSERT_TRUE(validDeviceId("esp32-01"));
    TEST_ASSERT_TRUE(validDeviceId("esp32-123"));
    for (const char* bad : {"esp32-1", "esp32-", "ESP32-01", "esp32-0a", "esp32-01/x", "", "xesp32-01"})
        TEST_ASSERT_FALSE_MESSAGE(validDeviceId(bad), bad);
    TEST_ASSERT_FALSE(validDeviceId(nullptr));
    TEST_ASSERT_EQUAL_STRING("esp32-01@devices.smartgarden", deviceEmail("esp32-01").c_str());
    TEST_ASSERT_EQUAL_STRING("/devices/esp32-01/latest.json", devicePath("esp32-01", "latest").c_str());
    TEST_ASSERT_EQUAL_STRING("/devices/esp32-01/cmd.json", devicePath("esp32-01", "cmd").c_str());
    TEST_ASSERT_EQUAL_STRING("/devices/esp32-01/acks/11111111-2222-4333-8444-555555555555.json",
                             ackPath("esp32-01", ID).c_str());
    TEST_ASSERT_EQUAL_STRING("/history/esp32-01.json", historyPath("esp32-01").c_str());
}

void channel_paths_use_one_board_identity() {
    TEST_ASSERT_EQUAL(1, config::CHANNEL_COUNT);
    const int soils[] = {34, 32, 33}, relays[] = {26, 25, 27};
    TEST_ASSERT_EQUAL_INT_ARRAY(soils, config::SOIL_PINS, 3);
    TEST_ASSERT_EQUAL_INT_ARRAY(relays, config::RELAY_PINS, 3);
    TEST_ASSERT_EQUAL_STRING("esp32-123", channelDeviceId("esp32-123", 1).c_str());
    const char* ids[] = {"esp32-07", "esp32-07-ch2", "esp32-07-ch3"};
    for (size_t i = 0; i < 3; ++i) {
        const std::string id = channelDeviceId("esp32-07", i + 1);
        TEST_ASSERT_EQUAL_STRING(ids[i], id.c_str());
        const std::string prefix = std::string("/devices/") + ids[i];
        for (const char* leaf : {"cmd", "latest", "status"})
            TEST_ASSERT_TRUE(devicePath(id.c_str(), leaf) == prefix + "/" + leaf + ".json");
        TEST_ASSERT_TRUE(ackPath(id.c_str(), ID) == prefix + "/acks/" + ID + ".json");
        TEST_ASSERT_TRUE(historyPath(id.c_str()) == std::string("/history/") + ids[i] + ".json");
    }
    for (const char* invalid : {"esp32-07-ch1", "esp32-07-ch2", "esp32-07-ch3", "esp32-07-ch4", "esp32-07/"})
        TEST_ASSERT_TRUE(channelDeviceId(invalid, 1).empty());
    TEST_ASSERT_TRUE(channelDeviceId(nullptr, 1).empty());
    TEST_ASSERT_TRUE(channelDeviceId("esp32-07", 0).empty());
    TEST_ASSERT_TRUE(channelDeviceId("esp32-07", 4).empty());
}

void urls_and_auth_bodies() {
    const char* base = "https://demo-default-rtdb.asia-southeast1.firebasedatabase.app";
    TEST_ASSERT_EQUAL_STRING("https://demo-default-rtdb.asia-southeast1.firebasedatabase.app/devices/esp32-01/cmd.json?auth=a.b-c_d",
                             dbUrl(base, devicePath("esp32-01", "cmd"), "a.b-c_d").c_str());
    TEST_ASSERT_EQUAL_STRING("https://x.firebaseio.com/history/esp32-01.json?auth=t&print=silent",
                             dbUrl("https://x.firebaseio.com//", historyPath("esp32-01"), "t", true).c_str());
    TEST_ASSERT_EQUAL_STRING("a%2Bb%2Fc%3D%26", urlEncode("a+b/c=&").c_str());
    TEST_ASSERT_EQUAL_STRING("https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key=AIzaKey",
                             signInUrl("AIzaKey").c_str());
    TEST_ASSERT_EQUAL_STRING("https://securetoken.googleapis.com/v1/token?key=AIzaKey", refreshUrl("AIzaKey").c_str());
    TEST_ASSERT_EQUAL_STRING("grant_type=refresh_token&refresh_token=AMf-v%2Fx", refreshBody("AMf-v/x").c_str());
    JsonDocument d;
    TEST_ASSERT_FALSE(deserializeJson(d, signInBody("esp32-01@devices.smartgarden", "p\"w\\d")));
    TEST_ASSERT_EQUAL_STRING("esp32-01@devices.smartgarden", d["email"]);
    TEST_ASSERT_EQUAL_STRING("p\"w\\d", d["password"]);
    TEST_ASSERT_TRUE(d["returnSecureToken"].as<bool>());
}

void parse_sign_in_and_refresh_responses() {
    const std::string signIn = "{\"kind\":\"identitytoolkit#VerifyPasswordResponse\",\"localId\":\"u1\",\"email\":\"esp32-01@devices.smartgarden\","
                               "\"idToken\":\"eyJ.id.1\",\"registered\":true,\"refreshToken\":\"AMf-r1\",\"expiresIn\":\"3600\"}";
    TokenResponse t = parseSignIn(signIn.data(), signIn.size());
    TEST_ASSERT_TRUE(t.ok);
    TEST_ASSERT_EQUAL_STRING("eyJ.id.1", t.idToken.c_str());
    TEST_ASSERT_EQUAL_STRING("AMf-r1", t.refreshToken.c_str());
    TEST_ASSERT_EQUAL_UINT32(3600, t.expiresInS);
    const std::string refresh = "{\"access_token\":\"eyJ.id.2\",\"expires_in\":\"3600\",\"token_type\":\"Bearer\","
                                "\"refresh_token\":\"AMf-r2\",\"id_token\":\"eyJ.id.2\",\"user_id\":\"u1\",\"project_id\":\"1\"}";
    t = parseRefresh(refresh.data(), refresh.size());
    TEST_ASSERT_TRUE(t.ok);
    TEST_ASSERT_EQUAL_STRING("eyJ.id.2", t.idToken.c_str());
    TEST_ASSERT_EQUAL_STRING("AMf-r2", t.refreshToken.c_str());
    TEST_ASSERT_EQUAL_UINT32(3600, t.expiresInS);
    // Snake-case and camel-case are not interchangeable.
    TEST_ASSERT_FALSE(parseRefresh(signIn.data(), signIn.size()).ok);
    TEST_ASSERT_FALSE(parseSignIn(refresh.data(), refresh.size()).ok);
    for (const char* bad : {"", "null", "[]", "{broken", "{\"error\":{\"code\":400,\"message\":\"INVALID_PASSWORD\"}}",
                            "{\"idToken\":\"x\",\"expiresIn\":\"0\"}", "{\"idToken\":\"x\",\"expiresIn\":\"abc\"}",
                            "{\"idToken\":\"x\",\"expiresIn\":\"-5\"}", "{\"idToken\":\"x\",\"expiresIn\":\"999999\"}",
                            "{\"idToken\":\"\",\"expiresIn\":\"3600\"}", "{\"idToken\":1,\"expiresIn\":\"3600\"}"}) {
        TEST_ASSERT_FALSE_MESSAGE(parseSignIn(bad, std::strlen(bad)).ok, bad);
    }
    const char* numeric = "{\"idToken\":\"x\",\"expiresIn\":3600}";
    TEST_ASSERT_TRUE(parseSignIn(numeric, std::strlen(numeric)).ok);
    TEST_ASSERT_FALSE(parseSignIn(nullptr, 0).ok);
}

void session_refresh_schedule() {
    Session s(300);
    TEST_ASSERT_FALSE(s.usable(0));
    TEST_ASSERT_TRUE(s.refreshDue(0));
    TokenResponse t; t.ok = true; t.idToken = "id1"; t.refreshToken = "r1"; t.expiresInS = 3600;
    const uint32_t start = 0xFFFFFF00u;  // spans millis() rollover
    s.accept(t, start);
    TEST_ASSERT_TRUE(s.usable(start));
    TEST_ASSERT_FALSE(s.refreshDue(start + 3299999u));
    TEST_ASSERT_TRUE(s.refreshDue(start + 3300000u));   // 5 min before expiry
    TEST_ASSERT_TRUE(s.usable(start + 3599999u));
    TEST_ASSERT_FALSE(s.usable(start + 3600000u));
    // Refresh response without a new refresh token keeps the old one.
    TokenResponse r; r.ok = true; r.idToken = "id2"; r.expiresInS = 3600;
    s.accept(r, 10);
    TEST_ASSERT_EQUAL_STRING("id2", s.idToken().c_str());
    TEST_ASSERT_EQUAL_STRING("r1", s.refreshToken().c_str());
    s.invalidate();
    TEST_ASSERT_FALSE(s.usable(11));
    TEST_ASSERT_TRUE(s.refreshDue(11));
    TEST_ASSERT_TRUE(s.canRefresh());
    s.forgetRefresh();
    TEST_ASSERT_FALSE(s.canRefresh());
    // Failed responses are ignored.
    TokenResponse failed;
    s.accept(failed, 12);
    TEST_ASSERT_FALSE(s.usable(12));
    // Short-lived token refreshes at half-life.
    t.expiresInS = 400; s.accept(t, 0);
    TEST_ASSERT_FALSE(s.refreshDue(199999));
    TEST_ASSERT_TRUE(s.refreshDue(200000));
}

void backoff_doubles_and_resets() {
    Backoff b(2000, 60000);
    TEST_ASSERT_TRUE(b.ready(0));
    b.fail(1000);
    TEST_ASSERT_FALSE(b.ready(2999)); TEST_ASSERT_TRUE(b.ready(3000));
    b.fail(3000); TEST_ASSERT_EQUAL_UINT32(4000, b.delayMs());
    for (int i = 0; i < 10; ++i) b.fail(3000);
    TEST_ASSERT_EQUAL_UINT32(60000, b.delayMs());
    b.reset();
    TEST_ASSERT_TRUE(b.ready(3001));
    TEST_ASSERT_EQUAL_UINT32(2000, b.delayMs());
}

void payload_bodies_follow_rules() {
    Telemetry t{1761900000, 42, 41.2f, 2310, 29.4f, 71, float(NAN), true};
    JsonDocument d;
    TEST_ASSERT_FALSE(deserializeJson(d, latestBody(encodeTelemetry(t))));
    // latest .validate: seq, pump_on, server_ts
    TEST_ASSERT_EQUAL_UINT32(42, d["seq"].as<uint32_t>());
    TEST_ASSERT_TRUE(d["pump_on"].as<bool>());
    TEST_ASSERT_EQUAL_STRING("timestamp", d["server_ts"][".sv"]);
    TEST_ASSERT_EQUAL_UINT32(1761900000, d["ts"].as<uint32_t>());
    TEST_ASSERT_FLOAT_WITHIN(0.001, 41.2, d["soil_moisture_pct"].as<float>());
    TEST_ASSERT_TRUE(d["light_lux"].isNull());
    TEST_ASSERT_EQUAL(10, d.size());
    // history .validate: ts, seq, pump_on; ts is server time.
    TEST_ASSERT_FALSE(deserializeJson(d, historyBody(encodeTelemetry(t))));
    TEST_ASSERT_EQUAL_STRING("timestamp", d["ts"][".sv"]);
    TEST_ASSERT_EQUAL_UINT32(42, d["seq"].as<uint32_t>());
    TEST_ASSERT_EQUAL(9, d.size());
    t.ts = 0;  // before NTP the device ts is null, history still gets server time
    TEST_ASSERT_FALSE(deserializeJson(d, historyBody(encodeTelemetry(t))));
    TEST_ASSERT_EQUAL_STRING("timestamp", d["ts"][".sv"]);
    // status .validate: online, last_seen
    TEST_ASSERT_FALSE(deserializeJson(d, statusBody(encodeStatus("192.168.1.50", -61))));
    TEST_ASSERT_TRUE(d["online"].as<bool>());
    TEST_ASSERT_EQUAL_STRING("timestamp", d["last_seen"][".sv"]);
    TEST_ASSERT_EQUAL(-61, d["rssi"].as<int>());
    TEST_ASSERT_EQUAL(5, d.size());
    std::printf("FIREBASE latest %s\n", latestBody(encodeTelemetry(t)).c_str());
    std::printf("FIREBASE status %s\n", statusBody(encodeStatus("192.168.1.50", -61)).c_str());
    TEST_ASSERT_TRUE(latestBody("not json").empty());
    TEST_ASSERT_TRUE(historyBody("[1]").empty());
    TEST_ASSERT_TRUE(writeSucceeded(200)); TEST_ASSERT_TRUE(writeSucceeded(204));
    for (int code : {-1, 0, 201, 400, 401, 500}) TEST_ASSERT_FALSE(writeSucceeded(code));
    TEST_ASSERT_TRUE(authRejected(400)); TEST_ASSERT_TRUE(authRejected(401)); TEST_ASSERT_TRUE(authRejected(403));
    TEST_ASSERT_FALSE(authRejected(-11)); TEST_ASSERT_FALSE(authRejected(503));
}

void ack_body_matches_ack_rules() {
    Ack a; std::strcpy(a.id, ID); a.ts = NOW_S; a.status = "done"; a.stopReason = "off_cmd"; a.ranSeconds = 4;
    JsonDocument d;
    TEST_ASSERT_FALSE(deserializeJson(d, encodeAck(a)));
    // acks/$cmd .validate: cmd_id, status, ts and cmd_id === $cmd
    TEST_ASSERT_EQUAL_STRING(ID, d["cmd_id"]);
    TEST_ASSERT_EQUAL_STRING("done", d["status"]);
    TEST_ASSERT_TRUE(d["ts"].is<uint32_t>());
    const std::string path = ackPath("esp32-01", a.id);
    TEST_ASSERT_NOT_EQUAL(std::string::npos, path.find(d["cmd_id"].as<const char*>()));
}

void strip_command_for_parse_command() {
    PolledCommand c = poll("null");
    TEST_ASSERT_EQUAL(int(Polled::Empty), int(c.kind));
    c = poll(" null \n");
    TEST_ASSERT_EQUAL(int(Polled::Empty), int(c.kind));
    for (const char* bad : {"", "{broken", "[1]", "\"x\"", "7"})
        TEST_ASSERT_EQUAL_MESSAGE(int(Polled::Malformed), int(poll(bad).kind), bad);
    TEST_ASSERT_EQUAL(int(Polled::Malformed), int(stripCommand(nullptr, 0).kind));

    c = poll(cmdJson(ID, "on", 5, NOW_MS));
    TEST_ASSERT_EQUAL(int(Polled::Command), int(c.kind));
    TEST_ASSERT_EQUAL_STRING(ID, c.cmdId.c_str());
    TEST_ASSERT_TRUE(c.isOn);
    TEST_ASSERT_TRUE(c.hasRequestedAt);
    TEST_ASSERT_TRUE(c.requestedAtMs == NOW_MS);  // exact: integer ms fit a double
    JsonDocument d; deserializeJson(d, c.stripped);
    TEST_ASSERT_EQUAL(3, d.size());
    TEST_ASSERT_TRUE(d["plant_id"].isNull() && d["requested_at"].isNull());
    Command cmd = parseCommand(c.stripped.data(), c.stripped.size());
    TEST_ASSERT_EQUAL(int(Validation::Valid), int(cmd.validation));
    TEST_ASSERT_EQUAL(int(Action::On), int(cmd.action));
    TEST_ASSERT_EQUAL(5, cmd.duration);
    TEST_ASSERT_EQUAL_STRING(ID, cmd.id);

    c = poll(cmdJson(ID, "off", 0, NOW_MS));
    TEST_ASSERT_FALSE(c.isOn);
    cmd = parseCommand(c.stripped.data(), c.stripped.size());
    TEST_ASSERT_EQUAL(int(Validation::Valid), int(cmd.validation));
    TEST_ASSERT_EQUAL(int(Action::Off), int(cmd.action));

    // Wrong types survive stripping so PumpController can reject with the v1 reasons.
    c = poll(std::string("{\"cmd_id\":\"") + ID + "\",\"action\":\"on\",\"duration_s\":\"5\",\"plant_id\":\"plant-01\",\"requested_at\":1}");
    TEST_ASSERT_EQUAL(int(Validation::InvalidDuration), int(parseCommand(c.stripped.data(), c.stripped.size()).validation));
    c = poll(std::string("{\"cmd_id\":\"") + ID + "\",\"action\":\"on\",\"duration_s\":45,\"requested_at\":1}");
    TEST_ASSERT_EQUAL(int(Validation::InvalidDuration), int(parseCommand(c.stripped.data(), c.stripped.size()).validation));
    c = poll(std::string("{\"cmd_id\":\"") + ID + "\",\"action\":\"pulse\",\"requested_at\":1}");
    TEST_ASSERT_EQUAL(int(Validation::InvalidPayload), int(parseCommand(c.stripped.data(), c.stripped.size()).validation));
    c = poll("{\"cmd_id\":5,\"action\":\"on\",\"duration_s\":5}");
    TEST_ASSERT_TRUE(c.cmdId.empty());
    TEST_ASSERT_EQUAL(int(Validation::Uncorrelatable), int(parseCommand(c.stripped.data(), c.stripped.size()).validation));
    c = poll("{\"action\":\"on\",\"requested_at\":\"soon\"}");
    TEST_ASSERT_FALSE(c.hasRequestedAt);
}

void gate_forwards_repeats_and_drops_stale_on() {
    CommandGate g;
    TEST_ASSERT_FALSE(g.admit(poll("null"), NOW_S, 15));
    PolledCommand on = poll(cmdJson(ID, "on", 5, NOW_MS - 2000));
    TEST_ASSERT_TRUE(g.admit(on, NOW_S, 15));
    // Same id on the next polls is forwarded; PumpController's dedup stops a second run.
    TEST_ASSERT_TRUE(g.admit(on, NOW_S + 2, 15));
    TEST_ASSERT_FALSE(g.admit(on, NOW_S + 18, 15));      // now too old: not run late
    TEST_ASSERT_FALSE(g.admit(poll(cmdJson(ID2, "on", 5, NOW_MS + 60000)), NOW_S, 15));  // far future
    TEST_ASSERT_TRUE(g.admit(poll(cmdJson(ID2, "on", 5, NOW_MS + 5000)), NOW_S, 15));    // small skew ok
    TEST_ASSERT_TRUE(g.admit(poll(cmdJson(ID2, "off", 0, NOW_MS - 3600000)), NOW_S, 15)); // OFF never ages out
    TEST_ASSERT_FALSE(g.admit(poll("{broken"), NOW_S, 15));
    // Without NTP an ON after the first poll is admitted; dedup still guards repeats.
    TEST_ASSERT_TRUE(g.admit(poll(cmdJson(ID, "on", 5, 1)), 0, 15));
}

void gate_ignores_command_waiting_at_boot_without_clock() {
    CommandGate g;
    PolledCommand old = poll(cmdJson(ID, "on", 5, 1000));
    TEST_ASSERT_FALSE(g.admit(old, 0, 15));          // first poll, no NTP: baseline
    TEST_ASSERT_FALSE(g.admit(old, 0, 15));          // still ignored later
    TEST_ASSERT_FALSE(g.admit(old, NOW_S, 15));      // and after NTP sync
    TEST_ASSERT_TRUE(g.admit(poll(cmdJson(ID2, "on", 5, 0)), 0, 15));  // a new id runs

    CommandGate offBoot;
    TEST_ASSERT_FALSE(offBoot.admit(poll(cmdJson(ID, "off", 0, 1000)), 0, 15));

    // With a clock at the first poll, a fresh command is not mistaken for a stale one.
    CommandGate synced;
    TEST_ASSERT_TRUE(synced.admit(poll(cmdJson(ID, "on", 5, NOW_MS - 1000)), NOW_S, 15));
    CommandGate syncedOld;
    TEST_ASSERT_FALSE(syncedOld.admit(poll(cmdJson(ID, "on", 5, NOW_MS - 600000)), NOW_S, 15));

    // Empty first poll: a later command without a clock is not the boot baseline.
    CommandGate empty;
    TEST_ASSERT_FALSE(empty.admit(poll("null"), 0, 15));
    TEST_ASSERT_TRUE(empty.admit(poll(cmdJson(ID, "on", 5, 1000)), 0, 15));
}

void synced_reboot_does_not_replay_recent_on() {
    CommandGate gate;
    const auto old = poll(cmdJson(ID, "on", 5, NOW_MS - 7000));
    TEST_ASSERT_FALSE(gate.admit(old, NOW_S, 15, 4000));
    TEST_ASSERT_FALSE(gate.admit(old, NOW_S + 2, 15, 6000));
    TEST_ASSERT_TRUE(gate.admit(poll(cmdJson(ID2, "off", 0, NOW_MS - 8000)), NOW_S + 2, 15, 6000));
    CommandGate fresh;
    TEST_ASSERT_TRUE(fresh.admit(poll(cmdJson(ID2, "on", 5, NOW_MS - 1000)), NOW_S, 15, 4000));
}

void poll_failures_and_staleness() {
    PollHealth h(config::CMD_POLL_FAIL_LIMIT);
    TEST_ASSERT_FALSE(h.ready(0, 10000));
    h.failure(); h.failure();
    TEST_ASSERT_FALSE(h.lost());
    TEST_ASSERT_TRUE(h.success(0));
    h.failure(); h.failure();
    TEST_ASSERT_FALSE(h.lost());
    TEST_ASSERT_TRUE(h.ready(4000, 10000));
    h.failure();
    TEST_ASSERT_TRUE(h.lost());
    TEST_ASSERT_FALSE(h.ready(6000, 10000));
    for (int i = 0; i < 100; ++i) h.failure();
    TEST_ASSERT_EQUAL_UINT32(3, h.failures());
    TEST_ASSERT_TRUE(h.success(10000));
    TEST_ASSERT_FALSE(h.lost());
    TEST_ASSERT_TRUE(h.ready(19999, 10000));
    TEST_ASSERT_FALSE(h.ready(20000, 10000));
    h.success(0xFFFFF000u);
    TEST_ASSERT_TRUE(h.ready(100, 10000));  // rollover
    h.disconnect();
    TEST_ASSERT_FALSE(h.ready(101, 10000));
    TEST_ASSERT_TRUE(h.success(102));
    TEST_ASSERT_FALSE(h.success(103));
}

void three_failed_polls_stop_pump_as_mqtt_lost() {
    PumpController p;
    PollHealth h(config::CMD_POLL_FAIL_LIMIT);
    PolledCommand c = poll(cmdJson(ID, "on", 30, NOW_MS));
    const std::string& s = c.stripped;
    p.handleCommand(parseCommand(s.data(), s.size()), 0, NOW_S);
    TEST_ASSERT_TRUE(p.isOn()); p.confirmAck();
    uint32_t now = 0;
    for (int i = 0; i < 3; ++i) {
        now += config::CMD_POLL_INTERVAL_MS;
        h.failure();
        if (h.lost()) p.onConnectionLost(now, NOW_S + now / 1000);
    }
    TEST_ASSERT_EQUAL_UINT32(6000, now);
    TEST_ASSERT_FALSE(p.isOn());
    TEST_ASSERT_EQUAL_STRING("mqtt_lost", p.frontAck()->stopReason);
    TEST_ASSERT_EQUAL_UINT32(6, p.frontAck()->ranSeconds);
}

void channels_isolate_boot_dedup_stop_and_acks() {
    CommandGate gates[3];
    PumpController pumps[3];
    const auto on = poll(cmdJson(ID, "on", 30, NOW_MS));
    const Command start = parseCommand(on.stripped.data(), on.stripped.size());
    // Even if two paths carry the same UUID, each has its own first snapshot and FIFO.
    TEST_ASSERT_FALSE(gates[0].admit(on, 0, 15));
    for (int i : {1, 2}) {
        TEST_ASSERT_FALSE(gates[i].admit(poll("null"), 0, 15));
        TEST_ASSERT_TRUE(gates[i].admit(on, NOW_S, 15));
        pumps[i].handleCommand(start, 100, NOW_S);
        pumps[i].handleCommand(start, 110, NOW_S);
        TEST_ASSERT_TRUE(pumps[i].isOn());
        TEST_ASSERT_EQUAL(1, pumps[i].pendingAcks());
    }
    TEST_ASSERT_FALSE(gates[0].admit(on, NOW_S, 15));
    TEST_ASSERT_EQUAL(0, pumps[0].pendingAcks());
    const auto off = poll(cmdJson(ID2, "off", 0, NOW_MS - 60000));
    TEST_ASSERT_TRUE(gates[1].admit(off, NOW_S, 15));
    pumps[1].handleCommand(parseCommand(off.stripped.data(), off.stripped.size()), 1100, NOW_S + 1);
    TEST_ASSERT_FALSE(pumps[1].isOn());
    TEST_ASSERT_EQUAL(3, pumps[1].pendingAcks());
    TEST_ASSERT_EQUAL_STRING("accepted", pumps[1].frontAck()->status);
    pumps[1].confirmAck();
    TEST_ASSERT_EQUAL_STRING(ID, pumps[1].frontAck()->id);
    TEST_ASSERT_EQUAL_STRING("off_cmd", pumps[1].frontAck()->stopReason);
    pumps[1].confirmAck();
    TEST_ASSERT_EQUAL_STRING(ID2, pumps[1].frontAck()->id);
    TEST_ASSERT_TRUE(pumps[2].isOn());
    TEST_ASSERT_EQUAL_STRING("accepted", pumps[2].frontAck()->status);
    pumps[2].tick(30100, NOW_S + 30);
    pumps[2].confirmAck();
    TEST_ASSERT_EQUAL_STRING("completed", pumps[2].frontAck()->stopReason);
}

void sibling_poll_cannot_keep_another_channel_alive() {
    PollHealth healthy, failed, stalled;
    healthy.success(0); failed.success(0); stalled.success(0);
    for (uint32_t i = 1; i <= 3; ++i) {
        failed.failure();
        healthy.success(i * config::CMD_POLL_INTERVAL_MS);
    }
    TEST_ASSERT_FALSE(failed.ready(6000, config::CLOUD_STALE_MS));
    TEST_ASSERT_TRUE(stalled.ready(6000, config::CLOUD_STALE_MS));
    TEST_ASSERT_FALSE(stalled.ready(10000, config::CLOUD_STALE_MS));
    TEST_ASSERT_TRUE(healthy.ready(10000, config::CLOUD_STALE_MS));
}

void auto_stop_at_threshold() {
    TEST_ASSERT_EQUAL_FLOAT(75.0f, config::AUTO_STOP_SOIL_PCT);
    TEST_ASSERT_FALSE(shouldAutoStop(true, 74.9f, config::AUTO_STOP_SOIL_PCT));
    TEST_ASSERT_TRUE(shouldAutoStop(true, 75.0f, config::AUTO_STOP_SOIL_PCT));
    TEST_ASSERT_TRUE(shouldAutoStop(true, 100.0f, config::AUTO_STOP_SOIL_PCT));
    TEST_ASSERT_FALSE(shouldAutoStop(false, 90.0f, config::AUTO_STOP_SOIL_PCT));
    TEST_ASSERT_FALSE(shouldAutoStop(true, float(NAN), config::AUTO_STOP_SOIL_PCT));  // uncalibrated / no probe

    PumpController p;
    p.handleCommand(parseCommand(poll(cmdJson(ID, "on", 20, NOW_MS)).stripped.c_str(),
                                 poll(cmdJson(ID, "on", 20, NOW_MS)).stripped.size()), 1000, NOW_S);
    TEST_ASSERT_TRUE(p.isOn()); p.confirmAck();
    p.autoStop(5500, NOW_S + 4);
    TEST_ASSERT_FALSE(p.isOn());
    const Ack* a = p.frontAck();
    TEST_ASSERT_NOT_NULL(a);
    TEST_ASSERT_EQUAL_STRING(ID, a->id);
    TEST_ASSERT_EQUAL_STRING("done", a->status);
    TEST_ASSERT_EQUAL_STRING("off_cmd", a->stopReason);
    TEST_ASSERT_EQUAL_UINT32(4, a->ranSeconds);
    p.confirmAck();
    p.autoStop(6000, NOW_S + 5);  // already off: no second ack
    TEST_ASSERT_EQUAL(0, p.pendingAcks());
    // Cooldown applies exactly as after an OFF.
    p.handleCommand(parseCommand(poll(cmdJson(ID2, "on", 5, NOW_MS)).stripped.c_str(),
                                 poll(cmdJson(ID2, "on", 5, NOW_MS)).stripped.size()), 7000, NOW_S + 6);
    TEST_ASSERT_FALSE(p.isOn());
    TEST_ASSERT_EQUAL_STRING("cooldown", p.frontAck()->reason);
}

void repeated_polls_do_not_restart_or_reack() {
    PumpController p; CommandGate g;
    const PolledCommand c = poll(cmdJson(ID, "on", 3, NOW_MS));
    for (uint32_t t = 0; t <= 4000; t += 500) {  // safety tick every 500 ms, poll every 2 s
        if (t % config::CMD_POLL_INTERVAL_MS == 0 && g.admit(c, NOW_S + t / 1000, config::CMD_MAX_AGE_S))
            p.handleCommand(parseCommand(c.stripped.data(), c.stripped.size()), t, NOW_S + t / 1000);
        else p.tick(t, NOW_S + t / 1000);
    }
    TEST_ASSERT_FALSE(p.isOn());
    TEST_ASSERT_EQUAL(2, p.pendingAcks());  // accepted + done, nothing for the repeats
    TEST_ASSERT_EQUAL_STRING("accepted", p.frontAck()->status); p.confirmAck();
    TEST_ASSERT_EQUAL_STRING("completed", p.frontAck()->stopReason);
}

int main() {
    UNITY_BEGIN();
    RUN_TEST(device_identity_and_paths);
    RUN_TEST(channel_paths_use_one_board_identity);
    RUN_TEST(urls_and_auth_bodies);
    RUN_TEST(parse_sign_in_and_refresh_responses);
    RUN_TEST(session_refresh_schedule);
    RUN_TEST(backoff_doubles_and_resets);
    RUN_TEST(payload_bodies_follow_rules);
    RUN_TEST(ack_body_matches_ack_rules);
    RUN_TEST(strip_command_for_parse_command);
    RUN_TEST(gate_forwards_repeats_and_drops_stale_on);
    RUN_TEST(gate_ignores_command_waiting_at_boot_without_clock);
    RUN_TEST(synced_reboot_does_not_replay_recent_on);
    RUN_TEST(poll_failures_and_staleness);
    RUN_TEST(three_failed_polls_stop_pump_as_mqtt_lost);
    RUN_TEST(channels_isolate_boot_dedup_stop_and_acks);
    RUN_TEST(sibling_poll_cannot_keep_another_channel_alive);
    RUN_TEST(auto_stop_at_threshold);
    RUN_TEST(repeated_polls_do_not_restart_or_reack);
    return UNITY_END();
}
