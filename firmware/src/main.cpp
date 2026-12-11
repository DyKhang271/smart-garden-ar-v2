#include <Arduino.h>
#include "config.h"
#if !defined(FIRMWARE_COMPILE_VALIDATION) && !__has_include("secrets.h")
#error "Missing firmware/include/secrets.h: copy secrets.example.h and configure real device credentials (never commit)."
#else
#if !defined(FIRMWARE_COMPILE_VALIDATION)
#include "secrets.h"
#endif
#include <WiFi.h>
#include <WiFiMulti.h>
#include <PubSubClient.h>
#include <Wire.h>
#include <Adafruit_SHT31.h>
#include <BH1750.h>
#include <DHT.h>
#include <esp_task_wdt.h>
#include <atomic>
#include <ctime>
#include <cstring>
#include "PayloadCodec.h"
#include "SoilConverter.h"

#if MQTT_USE_TLS
#include <WiFiClientSecure.h>
#if __has_include("mqtt_ca.h")
#include "mqtt_ca.h"
#elif defined(FIRMWARE_COMPILE_VALIDATION)
static const char MQTT_CA_PEM[] = "";
#else
#error "MQTT_USE_TLS=1 needs firmware/include/mqtt_ca.h: run infra/mosquitto/make-certs.sh first."
#endif
#ifndef MQTT_TLS_PORT
#define MQTT_TLS_PORT 8883
#endif
#endif

using namespace garden;
static WiFiMulti wifi;
#if MQTT_USE_TLS
// TLS handshake (RSA2048) needs more than the plain 1 s TCP bound; the safety task is unaffected.
// Do NOT override connect(): WiFiClientSecure::connect(host, port, timeout) sets _timeout and then
// calls the virtual connect(host, port), so an override that forwards to it recurses until the
// stack overflows (panic on first MQTT connect, 22/10). Set the protected TCP timeout once instead.
class BoundedWiFiClient : public WiFiClientSecure {
 public:
    BoundedWiFiClient() { _timeout = 3000; }
};
#else
class BoundedWiFiClient : public WiFiClient {
 public:
    int connect(const char* host, uint16_t port) override { return WiFiClient::connect(host, port, 1000); }
    int connect(IPAddress ip, uint16_t port) override { return WiFiClient::connect(ip, port, 1000); }
};
#endif
static BoundedWiFiClient socketClient;
static PubSubClient mqtt(socketClient);
static Adafruit_SHT31 sht;
static BH1750 light;
static DHT dht(config::DHT_PIN, DHT_MODEL);
static bool shtReady = false, lightReady = false;
static SemaphoreHandle_t pumpMutex;
static std::atomic<bool> mqttReady{false};
static std::atomic<bool> faultReported{false};
static std::string baseTopic, commandTopic;
static uint32_t lastTelemetry = 0, lastSensorRetry = 0, sequence = 0;
constexpr uint32_t WIFI_ASSOC_WAIT_MS = 10000;
static uint32_t lastWifiTry = 0, wifiBackoff = WIFI_ASSOC_WAIT_MS;
static bool wifiTried = false;
static uint32_t wifiUpAt = 0;
static bool wifiWasUp = false;
static uint32_t lastMqttTry = 0, mqttBackoff = 1000;
static uint32_t utcNow() {
    const time_t t = time(nullptr);
    return t >= 1700000000 ? static_cast<uint32_t>(t) : 0;
}
static void writeRelay(bool on, void*) {
    digitalWrite(config::RELAY_PIN, (on != bool(RELAY_ACTIVE_LOW)) ? HIGH : LOW);
}
static PumpController pump(writeRelay);
static void stopIfLost() {
    const bool wifiLost = WiFi.status() != WL_CONNECTED;
    if (wifiLost || !mqttReady.load()) {
        xSemaphoreTake(pumpMutex, portMAX_DELAY);
        pump.onConnectionLost(millis(), utcNow(), wifiLost);
        xSemaphoreGive(pumpMutex);
    }
}
static void safetyTask(void*) {
    ESP_ERROR_CHECK(esp_task_wdt_add(nullptr));
    bool reported = false;
    for (;;) {
        stopIfLost();
        xSemaphoreTake(pumpMutex, portMAX_DELAY);
        pump.tick(millis(), utcNow());
        if (pump.safetyFault() && !reported) { faultReported.store(true); reported = true; }
        xSemaphoreGive(pumpMutex);
        ESP_ERROR_CHECK(esp_task_wdt_reset());
        // Separate high-priority task: MQTT socket/I2C work never holds this lock.
        vTaskDelay(1);
    }
}
static void callback(char* topic, byte* payload, unsigned int length) {
    if (commandTopic != topic) return;
    const Command cmd = parseCommand(reinterpret_cast<const char*>(payload), length);
    xSemaphoreTake(pumpMutex, portMAX_DELAY);
    if (mqttReady.load() && WiFi.status() == WL_CONNECTED)
        pump.handleCommand(cmd, millis(), utcNow());
    else pump.onConnectionLost(millis(), utcNow(), WiFi.status() != WL_CONNECTED);
    xSemaphoreGive(pumpMutex);
}
static bool publish(const char* suffix, const std::string& value, bool retained = false) {
    return !value.empty() && mqtt.publish((baseTopic + suffix).c_str(), value.c_str(), retained);
}
static void flushAck() {
    Ack ack;
    xSemaphoreTake(pumpMutex, portMAX_DELAY);
    const Ack* front = pump.frontAck();
    const bool haveAck = front != nullptr;
    if (haveAck) ack = *front;
    xSemaphoreGive(pumpMutex);
    if (!haveAck) return;
    const std::string encoded = encodeAck(ack);
    if (encoded.empty()) {
        // Keep the real overrun evidence in RAM. Never clamp ran_s to pass schema.
        static bool logged = false;
        if (!logged) Serial.println("[E] safety overrun: ack outside contract retained; reset/inspection required");
        logged = true; return;
    }
    if (publish("/cmd/pump/ack", encoded)) {
        xSemaphoreTake(pumpMutex, portMAX_DELAY);
        pump.confirmAck();
        xSemaphoreGive(pumpMutex);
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
static void telemetry() {
    Telemetry t;
#if HAS_SOIL
    std::array<int, 16> samples{};
    for (auto& sample : samples) sample = analogRead(config::SOIL_PIN);
    t.raw = trimmedSoil(samples); t.soil = soilPercent(t.raw, config::RAW_DRY, config::RAW_WET);
#else
    t.raw = t.soil = NAN;  // No probe wired: encoder emits null, never floating-pin noise.
#endif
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
    xSemaphoreTake(pumpMutex, portMAX_DELAY);
    t.pumpOn = pump.isOn();
    xSemaphoreGive(pumpMutex);
    t.ts = utcNow(); t.seq = sequence++;
    const bool sent = mqttReady.load() && publish("/telemetry", encodeTelemetry(t));
    Serial.printf("[I] telemetry seq=%lu temp_c=%.1f humidity_pct=%.1f mqtt=%s\n",
                  static_cast<unsigned long>(t.seq), t.temp, t.humidity, sent ? "sent" : "not-connected");
#if CALIBRATE && HAS_SOIL
    if (config::RAW_DRY == -1) Serial.printf("[I] soil raw=%.2f pct=null (uncalibrated)\n", t.raw);
    else Serial.printf("[I] soil raw=%.2f pct=%.1f dry=%d wet=%d\n", t.raw, t.soil, config::RAW_DRY, config::RAW_WET);
#endif
}
void setup() {
    // Set output latch before direction; external bias is still needed at reset.
    writeRelay(false, nullptr);
    pinMode(config::RELAY_PIN, OUTPUT);
    Serial.begin(115200);
#ifdef FIRMWARE_COMPILE_VALIDATION
    // Volatile keeps the production setup path in the compile/link validation.
    volatile bool validationOnly = true;
    if (validationOnly) {
        Serial.println("[E] COMPILE VALIDATION ONLY: no credentials, radio and pump disabled");
        abort();
    }
#endif
    pumpMutex = xSemaphoreCreateMutex();
    if (!pumpMutex) { Serial.println("[E] pump mutex allocation failed"); abort(); }
    ESP_ERROR_CHECK(esp_task_wdt_init(config::WATCHDOG_S, true));
    ESP_ERROR_CHECK(esp_task_wdt_add(nullptr));
    if (xTaskCreatePinnedToCore(safetyTask, "pump-safety", 4096, nullptr,
            configMAX_PRIORITIES - 2, nullptr, 1) != pdPASS) {
        Serial.println("[E] safety task creation failed"); abort();
    }
    if (std::strcmp(MQTT_USER, DEVICE_ID) != 0) {
        Serial.println("[E] MQTT_USER must equal DEVICE_ID for broker ACL"); abort();
    }
    WiFi.mode(WIFI_STA);
    wifi.addAP(WIFI_SSID_1, WIFI_PASS_1); wifi.addAP(WIFI_SSID_2, WIFI_PASS_2);
    socketClient.setTimeout(1);  // This pinned WiFiClient API takes seconds.
#if MQTT_USE_TLS
    socketClient.setCACert(MQTT_CA_PEM); socketClient.setHandshakeTimeout(5);
    mqtt.setServer(MQTT_HOST, MQTT_TLS_PORT); mqtt.setCallback(callback);
#else
    mqtt.setServer(MQTT_HOST, MQTT_PORT); mqtt.setCallback(callback);
#endif
    if (!mqtt.setBufferSize(512)) { Serial.println("[E] MQTT buffer allocation failed"); abort(); }
    mqtt.setKeepAlive(15); mqtt.setSocketTimeout(1);
    baseTopic = std::string("sg/v1/devices/") + DEVICE_ID;
    commandTopic = baseTopic + "/cmd/pump";
    configTime(0, 0, "pool.ntp.org", "time.google.com");
    Wire.begin(config::SDA_PIN, config::SCL_PIN); Wire.setTimeOut(25);
    analogReadResolution(12); analogSetPinAttenuation(config::SOIL_PIN, ADC_11db);
#ifdef LIGHT_ADC_PIN
    analogSetPinAttenuation(LIGHT_ADC_PIN, ADC_11db);
#endif
#if USE_DHT22
    dht.begin();
#endif
    retrySensors();
    Serial.printf("[I] boot: relay off, safety task active; reset_reason=%d tls=%d\n",
                  static_cast<int>(esp_reset_reason()), MQTT_USE_TLS);
}
void loop() {
#if WATCHDOG_SELFTEST
    // Test build only (Phase 11): stop feeding the task watchdog after 60 s; expect a reset within 10 s.
    if (millis() > 60000) { Serial.println("[E] WATCHDOG_SELFTEST: loop hang"); for (;;) {} }
#endif
    ESP_ERROR_CHECK(esp_task_wdt_reset());
    uint32_t now = millis();
    if (WiFi.status() != WL_CONNECTED) {
        mqttReady.store(false); stopIfLost(); wifiWasUp = false;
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
        if (!wifiWasUp) { wifiWasUp = true; wifiUpAt = now; }
        // TLS: give NTP up to 15 s after WiFi comes up. This Arduino 2.0.17 mbedTLS build has
        // MBEDTLS_HAVE_TIME_DATE off, so certificate dates are not checked even when it times out.
        const bool waitNtp = MQTT_USE_TLS && utcNow() == 0 && uint32_t(now - wifiUpAt) < 15000;
        if (!mqtt.connected()) {
            mqttReady.store(false); stopIfLost();
            if (!waitNtp && uint32_t(now - lastMqttTry) >= mqttBackoff) {
                lastMqttTry = now;
                const uint32_t started = millis();
                if (mqtt.connect(DEVICE_ID, MQTT_USER, MQTT_PASS,
                        (baseTopic + "/status").c_str(), 0, true, "{\"online\":false}")) {
                    const uint32_t connectMs = millis() - started;
                    const bool subscribed = mqtt.subscribe(commandTopic.c_str(), 1);
                    const bool statusSent = publish("/status", encodeStatus(WiFi.localIP().toString().c_str(), WiFi.RSSI()), true);
                    mqttReady.store(subscribed && statusSent);
                    if (!mqttReady.load()) mqtt.disconnect();
                    else {
                        mqttBackoff = 1000;
                        // Publish a reading right away so the app shows real data at (re)connect (E1).
                        lastTelemetry = millis() - config::TELEMETRY_INTERVAL_S * 1000;
                        Serial.printf("[I] mqtt connected tls=%d ntp=%d connect_ms=%lu free_heap=%u min_free_heap=%u\n",
                                      MQTT_USE_TLS, utcNow() != 0, static_cast<unsigned long>(connectMs),
                                      ESP.getFreeHeap(), ESP.getMinFreeHeap());
                    }
                } else mqttBackoff = std::min(mqttBackoff * 2, uint32_t(30000));
            }
        } else {
            if (!mqtt.loop()) { mqttReady.store(false); stopIfLost(); Serial.println("[W] mqtt lost"); }
            else flushAck();
        }
    }
    stopIfLost();
    now = millis();
    if (uint32_t(now - lastSensorRetry) >= 60000) { lastSensorRetry = now; retrySensors(); }
    if (uint32_t(now - lastTelemetry) >= config::TELEMETRY_INTERVAL_S * 1000) {
        lastTelemetry = now; telemetry();
    }
    if (faultReported.exchange(false)) {
        xSemaphoreTake(pumpMutex, portMAX_DELAY);
        const uint32_t late = pump.lastOverrunMs(), ran = pump.lastRunMs();
        xSemaphoreGive(pumpMutex);
        Serial.printf("[E] relay deadline overrun: ran_ms=%lu overrun_ms=%lu; new ON inhibited until reset\n",
                      static_cast<unsigned long>(ran), static_cast<unsigned long>(late));
    }
    vTaskDelay(1);
}
#endif
