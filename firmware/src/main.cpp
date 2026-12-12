#include <Arduino.h>
#include "config.h"
#if !defined(FIRMWARE_COMPILE_VALIDATION) && !__has_include("secrets.h")
#error "Missing firmware/include/secrets.h: copy secrets.example.h and configure real device credentials (never commit)."
#else
#if !defined(FIRMWARE_COMPILE_VALIDATION)
#include "secrets.h"
#elif !defined(FIREBASE_DB_URL)
// Compile/link check only (-DFIRMWARE_COMPILE_VALIDATION): fake values; setup() aborts before radio/pump.
#define WIFI_SSID_1 "compile-only-no-network"
#define WIFI_PASS_1 "compile-only-not-a-secret"
#define WIFI_SSID_2 "compile-only-no-hotspot"
#define WIFI_PASS_2 "compile-only-not-a-secret"
#define FIREBASE_DB_URL "https://compile-only.invalid"
#define FIREBASE_API_KEY "compile-only-not-a-key"
#define DEVICE_ID "esp32-01"
#define DEVICE_EMAIL "esp32-01@devices.smartgarden"
#define DEVICE_PASSWORD "compile-only-not-a-secret"
#endif
#if !defined(FIREBASE_DB_URL) || !defined(FIREBASE_API_KEY) || !defined(DEVICE_EMAIL) || \
    !defined(DEVICE_PASSWORD) || !defined(DEVICE_ID)
#error "secrets.h lacks FIREBASE_DB_URL/FIREBASE_API_KEY/DEVICE_EMAIL/DEVICE_PASSWORD/DEVICE_ID: see secrets.example.h (MQTT_* keys are no longer used)."
#endif
#include <WiFi.h>
#include <WiFiMulti.h>
#include <esp_netif.h>
#include <WiFiClientSecure.h>
#include <HTTPClient.h>
#include <Wire.h>
#include <Adafruit_SHT31.h>
#include <BH1750.h>
#include <DHT.h>
#include <esp_task_wdt.h>
#include <array>
#include <atomic>
#include <ctime>
#include <cstring>
#include <string>
#include "FirebaseLink.h"
#include "GardenWifi.h"
#include "PayloadCodec.h"
#include "SoilConverter.h"
#include "firebase_ca.h"

using namespace garden;
static WiFiMulti wifi;
#ifdef WIFI_DNS_1
// Apply after DHCP on every reconnect. Leave the IP, gateway and TLS validation unchanged.
static void setStationDns(esp_netif_dns_type_t slot, const char* address) {
    esp_netif_t* station = esp_netif_get_handle_from_ifkey("WIFI_STA_DEF");
    esp_netif_dns_info_t dns{};
    IPAddress ip;
    if (!station || !ip.fromString(address)) {
        Serial.println("[W] invalid station DNS configuration");
        return;
    }
    dns.ip.type = ESP_IPADDR_TYPE_V4;
    dns.ip.u_addr.ip4.addr = static_cast<uint32_t>(ip);
    if (esp_netif_set_dns_info(station, slot, &dns) != ESP_OK)
        Serial.println("[W] unable to set station DNS");
}
#endif
// Separate TLS sessions: the database connection stays alive across token refreshes, and the
// auth session is closed right after each call so two sessions rarely hold heap at once.
static WiFiClientSecure dbTls, authTls;
static HTTPClient dbHttp, authHttp;
static Adafruit_SHT31 sht;
static BH1750 light;
static DHT dht(config::DHT_PIN, DHT_MODEL);
static bool shtReady = false, lightReady = false;
static void writeRelay(bool on, void* pin) {
    digitalWrite(*static_cast<int*>(pin), (on != bool(RELAY_ACTIVE_LOW)) ? HIGH : LOW);
}
struct Channel {
    int relayPin, soilPin;
    // Only pump and pollHealth are shared with the safety task, both protected by pumpMutex.
    PumpController pump{writeRelay, &relayPin};
    fb::PollHealth pollHealth{config::CMD_POLL_FAIL_LIMIT};
    fb::CommandGate commandGate;
    fb::Backoff ackRetry{500, 4000};
    std::string id, cmdPath, latestPath, statusPath, historyPath;
    std::string lastIgnoredCmd, pendingLatest, pendingStatus, pendingHistory;
    uint32_t lastPoll = 0, lastHistoryOk = 0;
    bool historySent = false, faultReported = false, ackBlocked = false;
};
static std::array<Channel, config::CHANNEL_COUNT> channels;
static SemaphoreHandle_t pumpMutex;
static std::atomic<uint32_t> loopBeatMs{0};
static fb::Session session(config::TOKEN_REFRESH_MARGIN_S);
static fb::Backoff authRetry(config::AUTH_RETRY_MIN_MS, config::AUTH_RETRY_MAX_MS);
static uint32_t lastTelemetry = 0, lastSensorRetry = 0, sequence = 0;
static uint32_t lastSoilCheck = 0;
constexpr uint32_t WIFI_ASSOC_WAIT_MS = 10000;
static uint32_t lastWifiTry = 0, wifiBackoff = WIFI_ASSOC_WAIT_MS;
static bool wifiTried = false;
static bool wifiWasUp = false;
static uint32_t utcNow() {
    const time_t t = time(nullptr);
    return t >= 1700000000 ? static_cast<uint32_t>(t) : 0;
}
static void beat() { loopBeatMs.store(millis()); }
static void checkPumps(bool wifiLost, bool tick = false) {
    xSemaphoreTake(pumpMutex, portMAX_DELAY);
    const uint32_t ts = utcNow();
    for (auto& ch : channels) {
        if (wifiLost) ch.pollHealth.disconnect();
        // stop_reason stays "mqtt_lost" (v1 enum) for a lost Firebase link, per contract.
        if (!ch.pollHealth.ready(millis(), config::CLOUD_STALE_MS))
            ch.pump.onConnectionLost(millis(), ts, wifiLost);
        if (tick) ch.pump.tick(millis(), ts);
    }
    xSemaphoreGive(pumpMutex);
}
static void safetyTask(void*) {
    ESP_ERROR_CHECK(esp_task_wdt_add(nullptr));
    for (;;) {
        checkPumps(WiFi.status() != WL_CONNECTED, true);
        // loop() blocks in bounded DNS/TLS/HTTP calls, so it is supervised here instead of being a
        // 10 s watchdog subscriber: a stalled loop stops the feeding and the chip resets.
        const uint32_t beatAt = loopBeatMs.load();
        if (uint32_t(millis() - beatAt) < config::LOOP_STALL_MS) ESP_ERROR_CHECK(esp_task_wdt_reset());
        // Separate high-priority task: socket/I2C work never holds this lock.
        vTaskDelay(1);
    }
}
static void configureHttp(HTTPClient& http, bool reuse) {
    http.setReuse(reuse);
    http.setConnectTimeout(config::HTTP_TIMEOUT_MS);
    http.setTimeout(config::HTTP_TIMEOUT_MS);
}
// One bounded HTTPS request on the kept-alive database connection.
// Returns the HTTP status, or a negative HTTPC_ERROR_* on transport failure.
static int dbRequest(const char* method, const std::string& path, const std::string& body, bool silent,
                     String* response = nullptr) {
    if (!session.usable(millis())) return HTTPC_ERROR_NOT_CONNECTED;
    beat();
    const std::string url = fb::dbUrl(FIREBASE_DB_URL, path, session.idToken(), silent);
    int code = HTTPC_ERROR_CONNECTION_REFUSED;
    if (dbHttp.begin(dbTls, url.c_str())) {
        if (!body.empty()) dbHttp.addHeader("Content-Type", "application/json");
        code = dbHttp.sendRequest(method, reinterpret_cast<uint8_t*>(const_cast<char*>(body.data())), body.size());
        if (code == 200) {
            // Always drain the body so the connection can carry the next request.
            const String payload = dbHttp.getString();
            if (response) *response = payload;
        }
        dbHttp.end();
    }
    beat();
    // Anything but 200/204 may leave unread bytes: start the next request on a fresh session.
    if (code != 200 && code != 204) dbTls.stop();
    if (code == 401) session.invalidate();  // expired/revoked token (or rules): re-authenticate
    return code;
}
static int authRequest(const std::string& url, const char* contentType, const std::string& body, String& response) {
    beat();
    int code = HTTPC_ERROR_CONNECTION_REFUSED;
    if (authHttp.begin(authTls, url.c_str())) {
        authHttp.addHeader("Content-Type", contentType);
        code = authHttp.POST(reinterpret_cast<uint8_t*>(const_cast<char*>(body.data())), body.size());
        if (code > 0) response = authHttp.getString();
        authHttp.end();
    }
    authTls.stop();
    beat();
    return code;
}
static void authenticate() {
    String response;
    fb::TokenResponse token;
    int code;
    const bool refreshing = session.canRefresh();
    if (refreshing) {
        code = authRequest(fb::refreshUrl(FIREBASE_API_KEY), "application/x-www-form-urlencoded",
                           fb::refreshBody(session.refreshToken()), response);
        if (code == 200) token = fb::parseRefresh(response.c_str(), response.length());
        else if (fb::authRejected(code)) session.forgetRefresh();  // next attempt: full sign-in
    } else {
        code = authRequest(fb::signInUrl(FIREBASE_API_KEY), "application/json",
                           fb::signInBody(DEVICE_EMAIL, DEVICE_PASSWORD), response);
        if (code == 200) token = fb::parseSignIn(response.c_str(), response.length());
    }
    if (token.ok) {
        session.accept(token, millis());
        authRetry.reset();
        Serial.printf("[I] firebase %s ok expires_in=%lus free_heap=%u min_free_heap=%u\n",
                      refreshing ? "token refresh" : "sign-in", static_cast<unsigned long>(token.expiresInS),
                      ESP.getFreeHeap(), ESP.getMinFreeHeap());
        return;
    }
    authRetry.fail(millis());
    // Error bodies carry only codes such as INVALID_PASSWORD, never the credentials.
    Serial.printf("[W] firebase %s failed code=%d (%s) retry_ms=%lu %.120s\n",
                  refreshing ? "token refresh" : "sign-in", code,
                  code < 0 ? HTTPClient::errorToString(code).c_str() : "http",
                  static_cast<unsigned long>(authRetry.delayMs()), code == 200 ? "" : response.c_str());
}
static void pollCommand(Channel& ch) {
    String body;
    const int code = dbRequest("GET", ch.cmdPath, "", false, &body);
    const auto polled = code == 200 ? fb::stripCommand(body.c_str(), body.length()) : fb::PolledCommand{};
    if (polled.kind == fb::Polled::Malformed) {
        xSemaphoreTake(pumpMutex, portMAX_DELAY);
        ch.pollHealth.failure();
        const auto failures = ch.pollHealth.failures();
        xSemaphoreGive(pumpMutex);
        checkPumps(WiFi.status() != WL_CONNECTED);
        Serial.printf("[W] cmd poll failed code=%d (%s) failures=%lu device=%s\n", code,
                      code < 0 ? HTTPClient::errorToString(code).c_str() : code == 200 ? "malformed" : "http",
                      static_cast<unsigned long>(failures), ch.id.c_str());
        return;
    }
    xSemaphoreTake(pumpMutex, portMAX_DELAY);
    const bool reconnected = ch.pollHealth.success(millis());
    xSemaphoreGive(pumpMutex);
    if (reconnected) {
        // A single sampling pass publishes all channels at (re)connect.
        if (&ch == &channels.front()) lastTelemetry = millis() - config::TELEMETRY_INTERVAL_S * 1000;
        Serial.printf("[I] firebase ready ntp=%d free_heap=%u device=%s\n", utcNow() != 0, ESP.getFreeHeap(), ch.id.c_str());
    }
    if (!ch.commandGate.admit(polled, utcNow(), config::CMD_MAX_AGE_S, millis())) {
        if (polled.kind == fb::Polled::Command && polled.cmdId != ch.lastIgnoredCmd) {
            ch.lastIgnoredCmd = polled.cmdId;
            Serial.printf("[I] cmd %s not run: older than %lus or waiting since before boot device=%s\n",
                          polled.cmdId.c_str(), static_cast<unsigned long>(config::CMD_MAX_AGE_S), ch.id.c_str());
        }
        return;
    }
    const Command cmd = parseCommand(polled.stripped.data(), polled.stripped.size());
    const bool wifiLost = WiFi.status() != WL_CONNECTED;
    xSemaphoreTake(pumpMutex, portMAX_DELAY);
    // Repeats of the same cmd_id are dropped by PumpController's dedup (no restart, no re-ack).
    if (!wifiLost && ch.pollHealth.ready(millis(), config::CLOUD_STALE_MS))
        ch.pump.handleCommand(cmd, millis(), utcNow());
    else ch.pump.onConnectionLost(millis(), utcNow(), wifiLost);
    xSemaphoreGive(pumpMutex);
}
static bool flushAck(Channel& ch) {
    Ack ack;
    xSemaphoreTake(pumpMutex, portMAX_DELAY);
    const Ack* front = ch.pump.frontAck();
    const bool haveAck = front != nullptr;
    if (haveAck) ack = *front;
    xSemaphoreGive(pumpMutex);
    if (!haveAck) return false;
    const std::string encoded = encodeAck(ack);
    if (encoded.empty()) {
        // Keep the real overrun evidence in RAM. Never clamp ran_s to pass schema.
        Serial.printf("[E] safety overrun: ack outside contract retained; reset/inspection required device=%s\n", ch.id.c_str());
        ch.ackBlocked = true;
        return false;
    }
    const int code = dbRequest("PUT", fb::ackPath(ch.id.c_str(), ack.id), encoded, false);
    if (code == 200) {
        ch.ackRetry.reset();
        xSemaphoreTake(pumpMutex, portMAX_DELAY);
        ch.pump.confirmAck();
        xSemaphoreGive(pumpMutex);
    } else {
        ch.ackRetry.fail(millis());
        Serial.printf("[W] ack %s write failed code=%d device=%s\n", ack.id, code, ch.id.c_str());
    }
    return true;
}
// At most one blocking request per pass. Rotate even on failure. Under sustained
// overload allow one ACK after a full multi-channel poll round, before more GETs.
static void cloudStep(uint32_t now) {
    if (session.refreshDue(now) && authRetry.ready(now)) { authenticate(); return; }
    if (!session.usable(now)) return;  // no token: polls stop, the staleness bound stops the pump
    static size_t nextPoll = 0, nextAck = 0, nextWrite = 0, consecutivePolls = 0;
    auto& target = channels[nextPoll];
    const bool due = uint32_t(now - target.lastPoll) >= config::CMD_POLL_INTERVAL_MS;
    if (!due || (channels.size() > 1 && consecutivePolls >= channels.size())) {
        consecutivePolls = 0;
        for (size_t i = 0; i < channels.size(); ++i) {
            auto& ch = channels[nextAck];
            nextAck = (nextAck + 1) % channels.size();
            if (!ch.ackBlocked && ch.ackRetry.ready(now) && flushAck(ch)) return;
        }
    }
    if (due) {
        target.lastPoll = now;
        nextPoll = (nextPoll + 1) % channels.size();
        ++consecutivePolls;
        pollCommand(target);
        return;
    }
    // Rotate across leaves too: a new sample cannot push a pending status/history out of turn.
    for (size_t i = 0; i < 3 * channels.size(); ++i) {
        const size_t leaf = nextWrite / channels.size();
        auto& ch = channels[nextWrite % channels.size()];
        nextWrite = (nextWrite + 1) % (3 * channels.size());
        if (leaf == 0 && !ch.pendingLatest.empty()) {
            const int code = dbRequest("PUT", ch.latestPath, ch.pendingLatest, true);
            if (!fb::writeSucceeded(code)) Serial.printf("[W] latest write failed code=%d device=%s\n", code, ch.id.c_str());
            ch.pendingLatest.clear(); return;
        }
        if (leaf == 1 && !ch.pendingStatus.empty()) {
            const int code = dbRequest("PATCH", ch.statusPath, ch.pendingStatus, true);
            if (!fb::writeSucceeded(code)) Serial.printf("[W] status write failed code=%d device=%s\n", code, ch.id.c_str());
            ch.pendingStatus.clear(); return;
        }
        if (leaf == 2 && !ch.pendingHistory.empty()) {
            const int code = dbRequest("POST", ch.historyPath, ch.pendingHistory, true);
            if (fb::writeSucceeded(code)) { ch.lastHistoryOk = millis(); ch.historySent = true; }
            else Serial.printf("[W] history write failed code=%d device=%s (retry with next reading)\n", code, ch.id.c_str());
            ch.pendingHistory.clear(); return;
        }
    }
}
static void retrySensors() {
#if !USE_DHT22
    if (!shtReady) {
        shtReady = sht.begin(0x44);
        if (!shtReady) Serial.println("[W] sht31 init fail; retry in60s");
    }
#endif
#ifndef LIGHT_ADC_PIN
    if (!lightReady) {
        lightReady = light.begin(BH1750::CONTINUOUS_HIGH_RES_MODE, 0x23, &Wire);
        if (!lightReady) Serial.println("[W] bh1750 init fail; retry in60s");
    }
#endif
}
static float readSoil(int pin, float& raw) {
#if HAS_SOIL
    std::array<int, 16> samples{};
    for (auto& sample : samples) sample = analogRead(pin);
    raw = trimmedSoil(samples);
    return soilPercent(raw, config::RAW_DRY, config::RAW_WET);
#else
    raw = NAN;  // No probe wired: encoder emits null, never floating-pin noise.
    return NAN;
#endif
}
// Auto-stop (moved from the backend): uncalibrated/no probe gives NaN and never stops.
static bool autoStopCheck(Channel& ch, float soilPct) {
    bool stopped = false;
    xSemaphoreTake(pumpMutex, portMAX_DELAY);
    if (fb::shouldAutoStop(ch.pump.isOn(), soilPct, config::AUTO_STOP_SOIL_PCT)) {
        ch.pump.autoStop(millis(), utcNow());
        stopped = true;
    }
    const bool running = ch.pump.isOn();
    xSemaphoreGive(pumpMutex);
    if (stopped) Serial.printf("[I] auto-stop: soil_pct=%.1f >= %.0f, ack done off_cmd device=%s\n", soilPct,
                               config::AUTO_STOP_SOIL_PCT, ch.id.c_str());
    return running;
}
static void telemetry() {
    Telemetry t;
    t.temp = t.humidity = t.light = NAN;
#if USE_DHT22
    t.temp = dht.readTemperature(); t.humidity = dht.readHumidity();
    if (!std::isfinite(t.temp) || !std::isfinite(t.humidity)) Serial.println("[W] dht read fail");
#else
    if (shtReady) {
        if (!sht.readBoth(&t.temp, &t.humidity)) {
            shtReady = false; Serial.println("[W] sht31 read fail");
        }
    }
#endif
#ifdef LIGHT_ADC_PIN
    // Analog module is not a lux meter; keep telemetry light_lux null.
    t.lightRaw = analogRead(LIGHT_ADC_PIN);
    Serial.printf("[I] light_raw=%d/4095\n", t.lightRaw);
#else
    if (lightReady) {
        t.light = light.readLightLevel();
        if (!std::isfinite(t.light) || t.light < 0) {
            lightReady = false; Serial.println("[W] bh1750 read fail");
        }
    }
#endif
    t.ts = utcNow(); t.seq = sequence++;
    const bool queued = WiFi.status() == WL_CONNECTED && session.usable(millis());
    std::string status;
    if (queued) status = fb::statusBody(encodeStatus(WiFi.localIP().toString().c_str(), WiFi.RSSI()));
    Serial.printf("[I] telemetry seq=%lu temp_c=%.1f humidity_pct=%.1f cloud=%s\n",
                  static_cast<unsigned long>(t.seq), t.temp, t.humidity, queued ? "queued" : "not-connected");
    for (auto& ch : channels) {
        t.soil = readSoil(ch.soilPin, t.raw);
        t.pumpOn = autoStopCheck(ch, t.soil);
        if (queued) {
            const std::string json = encodeTelemetry(t);
            ch.pendingLatest = fb::latestBody(json);
            ch.pendingStatus = status;
            if (!ch.historySent || uint32_t(millis() - ch.lastHistoryOk) >= config::HISTORY_INTERVAL_S * 1000)
                ch.pendingHistory = fb::historyBody(json);
        }
#if CALIBRATE && HAS_SOIL
        if (config::RAW_DRY == -1) Serial.printf("[I] soil raw=%.2f pct=null (uncalibrated) device=%s\n", t.raw, ch.id.c_str());
        else Serial.printf("[I] soil raw=%.2f pct=%.1f dry=%d wet=%d device=%s\n",
                           t.raw, t.soil, config::RAW_DRY, config::RAW_WET, ch.id.c_str());
#endif
    }
}
void setup() {
    // Set output latch before direction; external bias is still needed at reset.
    for (size_t i = 0; i < channels.size(); ++i) {
        auto& ch = channels[i];
        ch.relayPin = config::RELAY_PINS[i];
        ch.soilPin = config::SOIL_PINS[i];
        writeRelay(false, &ch.relayPin);
        pinMode(ch.relayPin, OUTPUT);
    }
    Serial.begin(115200);
#ifdef FIRMWARE_COMPILE_VALIDATION
    // Volatile keeps the production setup path in the compile/link validation.
    volatile bool validationOnly = true;
    if (validationOnly) {
        Serial.println("[E] COMPILE VALIDATION ONLY: no credentials, radio and pump disabled");
        abort();
    }
#endif
    if (!fb::validDeviceId(DEVICE_ID) || fb::deviceEmail(DEVICE_ID) != DEVICE_EMAIL) {
        Serial.println("[E] DEVICE_ID must match esp32-NN and DEVICE_EMAIL must be <DEVICE_ID>@devices.smartgarden (database rules)");
        abort();
    }
    // Setup runs only on physical request at boot, with all outputs off. It restarts
    // before cloud polling so no command can run during provisioning.
    GardenWifi::setupIfRequested(DEVICE_ID);
    pumpMutex = xSemaphoreCreateMutex();
    if (!pumpMutex) { Serial.println("[E] pump mutex allocation failed"); abort(); }
    beat();
    ESP_ERROR_CHECK(esp_task_wdt_init(config::WATCHDOG_S, true));
    if (xTaskCreatePinnedToCore(safetyTask, "pump-safety", 4096, nullptr,
            configMAX_PRIORITIES - 2, nullptr, 1) != pdPASS) {
        Serial.println("[E] safety task creation failed"); abort();
    }
    WiFi.mode(WIFI_STA);
    wifi.addAP(WIFI_SSID_1, WIFI_PASS_1);
#if !defined(WIFI_PRIMARY_ONLY) || !WIFI_PRIMARY_ONLY
    wifi.addAP(WIFI_SSID_2, WIFI_PASS_2);
#endif
    GardenWifi::addSaved(wifi);
    beat();
    // Google Trust Services roots only; handshake and socket waits are bounded (seconds API).
    dbTls.setCACert(FIREBASE_CA_PEM); dbTls.setHandshakeTimeout(config::TLS_HANDSHAKE_S);
    authTls.setCACert(FIREBASE_CA_PEM); authTls.setHandshakeTimeout(config::TLS_HANDSHAKE_S);
    configureHttp(dbHttp, true);
    configureHttp(authHttp, false);
    Wire.begin(config::SDA_PIN, config::SCL_PIN); Wire.setTimeOut(25);
    analogReadResolution(12);
    for (size_t i = 0; i < channels.size(); ++i) {
        auto& ch = channels[i];
        ch.id = fb::channelDeviceId(DEVICE_ID, i + 1);
        ch.cmdPath = fb::devicePath(ch.id.c_str(), "cmd");
        ch.latestPath = fb::devicePath(ch.id.c_str(), "latest");
        ch.statusPath = fb::devicePath(ch.id.c_str(), "status");
        ch.historyPath = fb::historyPath(ch.id.c_str());
        analogSetPinAttenuation(ch.soilPin, ADC_11db);
    }
#ifdef LIGHT_ADC_PIN
    analogSetPinAttenuation(LIGHT_ADC_PIN, ADC_11db);
#endif
#if USE_DHT22
    dht.begin();
#endif
    retrySensors();
    Serial.printf("[I] boot: relay off, safety task active; reset_reason=%d transport=firebase device=%s\n",
                  static_cast<int>(esp_reset_reason()), DEVICE_ID);
}
void loop() {
#if WATCHDOG_SELFTEST
    // Test build only (Phase 11): stop making progress after 60 s; the safety task stops feeding
    // the watchdog after LOOP_STALL_MS, so expect a reset within LOOP_STALL_MS + WATCHDOG_S.
    if (millis() > 60000) { Serial.println("[E] WATCHDOG_SELFTEST: loop hang"); for (;;) {} }
#endif
    beat();
    uint32_t now = millis();
    if (WiFi.status() != WL_CONNECTED) {
        checkPumps(true);
        if (wifiWasUp) { wifiWasUp = false; dbTls.stop(); Serial.println("[W] wifi lost"); }
        // Each WiFiMulti::run() rescans and restarts association, so a retry before ~10 s aborts a
        // connection that is still in progress (E1 took 40 s with 1/2/4 s retries).
        if (!wifiTried || uint32_t(now - lastWifiTry) >= wifiBackoff) {
            wifiTried = true; lastWifiTry = now;
            // WiFiMulti scan/connect can block: output already off and safety task remains runnable.
            wifi.run(100);
            wifiBackoff = std::min(wifiBackoff * 2, uint32_t(30000));
        }
    } else {
        wifiBackoff = WIFI_ASSOC_WAIT_MS;
        if (!wifiWasUp) {
            wifiWasUp = true;
#ifdef WIFI_DNS_1
            setStationDns(ESP_NETIF_DNS_MAIN, WIFI_DNS_1);
#ifdef WIFI_DNS_2
            setStationDns(ESP_NETIF_DNS_BACKUP, WIFI_DNS_2);
#endif
#endif
            configTime(0, 0, "pool.ntp.org", "time.google.com");
            Serial.printf("[I] wifi up ip=%s rssi=%d\n", WiFi.localIP().toString().c_str(), WiFi.RSSI());
        }
        cloudStep(now);
    }
    checkPumps(WiFi.status() != WL_CONNECTED);
    beat();
    now = millis();
    if (uint32_t(now - lastSensorRetry) >= 60000) { lastSensorRetry = now; retrySensors(); }
    if (uint32_t(now - lastSoilCheck) >= config::AUTO_STOP_CHECK_MS) {
        lastSoilCheck = now;
        for (auto& ch : channels) {
            xSemaphoreTake(pumpMutex, portMAX_DELAY);
            const bool running = ch.pump.isOn();
            const bool fault = ch.pump.safetyFault();
            const uint32_t late = ch.pump.lastOverrunMs(), ran = ch.pump.lastRunMs();
            xSemaphoreGive(pumpMutex);
            float raw;
            if (running) autoStopCheck(ch, readSoil(ch.soilPin, raw));
            if (fault && !ch.faultReported) {
                ch.faultReported = true;
                Serial.printf("[E] relay deadline overrun: ran_ms=%lu overrun_ms=%lu device=%s; new ON inhibited until reset\n",
                              static_cast<unsigned long>(ran), static_cast<unsigned long>(late), ch.id.c_str());
            }
        }
    }
    if (uint32_t(now - lastTelemetry) >= config::TELEMETRY_INTERVAL_S * 1000) {
        lastTelemetry = now; telemetry();
    }
    vTaskDelay(1);
}
#endif
