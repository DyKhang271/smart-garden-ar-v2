#include "GardenWifi.h"
#include <Arduino.h>
#include <WiFiMulti.h>
#include <atomic>
#include <esp32-hal-bt.h>
#include <esp_bt.h>
#include <esp_bt_main.h>
#include <esp_gap_ble_api.h>
#include <esp_gatts_api.h>
#include <esp_wifi.h>
#include <mbedtls/gcm.h>
#include <mbedtls/md.h>
#include <mbedtls/platform_util.h>
#include <nvs.h>

namespace {
constexpr uint32_t windowMs = 180000;
constexpr uint8_t bootPin = 0;
constexpr size_t tagSize = 16;
struct Network {
    // WiFiMulti::addAP in Arduino-ESP32 2.x accepts at most 31 SSID bytes.
    char ssid[32], password[64];
    bool valid() const {
        return ssid[0] && !ssid[31] && !password[63] && strlen(password) >= 8;
    }
};
static_assert(sizeof(Network) == 96, "SGW1 wire size");

// One AES-256-GCM record. 16-byte tag immediately follows ciphertext.
bool cryptRecord(bool seal, const uint8_t key[32], const uint8_t iv[12],
                 void* clear, size_t len, uint8_t* record) {
    mbedtls_gcm_context ctx;
    mbedtls_gcm_init(&ctx);
    int rc = mbedtls_gcm_setkey(&ctx, MBEDTLS_CIPHER_ID_AES, key, 256);
    auto bytes = static_cast<uint8_t*>(clear);
    if (!rc) {
        rc = seal ? mbedtls_gcm_crypt_and_tag(&ctx, MBEDTLS_GCM_ENCRYPT, len,
                         iv, 12, nullptr, 0, bytes, record, tagSize, record + len)
                  : mbedtls_gcm_auth_decrypt(&ctx, len, iv, 12, nullptr, 0,
                         record + len, tagSize, record, bytes);
    }
    mbedtls_gcm_free(&ctx);
    return rc == 0;
}

// Only generate with a radio active so esp_fill_random has hardware entropy.
bool loadKey(nvs_handle_t store, const char* name, uint8_t* key, size_t length, bool create) {
    size_t size = length;
    esp_err_t rc = nvs_get_blob(store, name, key, &size);
    if (create && rc == ESP_ERR_NVS_NOT_FOUND) {
        esp_fill_random(key, length);
        return nvs_set_blob(store, name, key, length) == ESP_OK && nvs_commit(store) == ESP_OK;
    }
    return rc == ESP_OK && size == length;
}

// One atomic NVS blob. A separate random local key avoids plaintext records;
// protection against physical flash extraction still requires flash encryption.
bool storage(Network& network, bool save) {
    nvs_handle_t store;
    if (nvs_open("garden-wifi", save ? NVS_READWRITE : NVS_READONLY, &store) != ESP_OK)
        return false;
    uint8_t key[32], blob[12 + sizeof(Network) + tagSize];
    bool ok = loadKey(store, "key", key, sizeof(key), save);
    if (ok && save) {
        esp_fill_random(blob, 12);
        ok = cryptRecord(true, key, blob, &network, sizeof(network), blob + 12)
          && nvs_set_blob(store, "network", blob, sizeof(blob)) == ESP_OK
          && nvs_commit(store) == ESP_OK;
    } else if (ok) {
        size_t size = sizeof(blob);
        ok = nvs_get_blob(store, "network", blob, &size) == ESP_OK && size == sizeof(blob)
          && cryptRecord(false, key, blob, &network, sizeof(network), blob + 12)
          && network.valid();
    }
    mbedtls_platform_zeroize(key, sizeof(key));
    nvs_close(store);
    return ok;
}

// SGW1: read board nonce, write phone nonce, read authenticated board proof,
// write six acknowledged chunks (20,20,20,20,20,12), poll authenticated result.
// K = HMAC-SHA256(USB code, "SGW1" || board ID || board nonce || phone nonce).
// Each 96-bit IV is a distinct record type followed by 11 zeroes, once per K.
uint8_t code[16], transcript[44] = {'S','G','W','1'}, sessionKey[32];
uint8_t request[sizeof(Network) + tagSize], reply[1 + tagSize];
size_t received;
bool paired;
Network candidate;
uint32_t opened;
// Only GATT callbacks own the handshake. Publish one verified request to setup(),
// then leave its buffers alone until setup() publishes the sealed result.
enum State { Starting, Ready, Testing, Finished, Failed };
std::atomic<State> state{Starting};

bool sealReply(uint8_t type, uint8_t value) {
    const uint8_t iv[12] = {type};
    return cryptRecord(true, sessionKey, iv, &value, 1, reply);
}

bool acceptWrite(const uint8_t* data, size_t length) {
    if (state != Ready || millis() - opened >= windowMs) return false;
    if (!paired) {
        if (length != 16) return false;
        memcpy(transcript + 28, data, 16);
        const auto* sha = mbedtls_md_info_from_type(MBEDTLS_MD_SHA256);
        paired = sha && !mbedtls_md_hmac(sha, code, sizeof(code), transcript,
                                         sizeof(transcript), sessionKey) && sealReply(1, 0);
        return paired;
    }
    const size_t left = sizeof(request) - received;
    if (!left || length != (left < 20 ? left : 20)) return false;
    memcpy(request + received, data, length);
    received += length;
    if (received < sizeof(request)) return true;
    const uint8_t iv[12] = {2};
    if (!cryptRecord(false, sessionKey, iv, &candidate, sizeof(candidate), request)
        || !candidate.valid()) {
        mbedtls_platform_zeroize(&candidate, sizeof(candidate));
        return false;
    }
    state = Testing;
    return true;
}

// 31 bytes: flags, complete 128-bit service UUID (little endian), esp32-NN.
uint8_t advert[31] = {2, 1, 6, 17, 7,
    0x5c,0x26,0xee,0xc8,0x00,0xa8,0x64,0xb8,0x32,0x4a,0x2e,0xe1,0x01,0x00,0x47,0x53,
    9, 9};
uint8_t characteristic[16];
uint16_t primary = ESP_GATT_UUID_PRI_SERVICE, declaration = ESP_GATT_UUID_CHAR_DECLARE;
uint8_t properties = ESP_GATT_CHAR_PROP_BIT_READ | ESP_GATT_CHAR_PROP_BIT_WRITE;
const esp_gatts_attr_db_t attributes[] = {
    {{ESP_GATT_AUTO_RSP}, {2, reinterpret_cast<uint8_t*>(&primary),
        ESP_GATT_PERM_READ, 16, 16, advert + 5}},
    {{ESP_GATT_AUTO_RSP}, {2, reinterpret_cast<uint8_t*>(&declaration),
        ESP_GATT_PERM_READ, 1, 1, &properties}},
    {{ESP_GATT_RSP_BY_APP}, {16, characteristic, ESP_GATT_PERM_READ | ESP_GATT_PERM_WRITE,
        20, 0, nullptr}}
};
uint16_t handle;
constexpr uint16_t noPeer = 0xffff;
std::atomic<uint32_t> peer{noPeer}, progress{0};
esp_gatt_if_t serverIf;

void expireIdlePeer() {
    const uint16_t id = peer.load();
    uint32_t last = progress.load();
    const uint32_t now = millis();
    if (id != noPeer && now - last >= 15000 && progress.compare_exchange_strong(last, now)
        && state == Ready && peer == id)
        esp_ble_gatts_close(serverIf, id);
}

void respond(esp_gatt_if_t server, uint16_t id, uint32_t transaction,
             esp_gatt_status_t status, esp_gatt_rsp_t* response = nullptr) {
    if (esp_ble_gatts_send_response(server, id, transaction, status, response) != ESP_OK)
        esp_ble_gatts_close(server, id);
}

void advertise() {
    esp_ble_adv_params_t params = {0x60, 0x90, ADV_TYPE_IND, BLE_ADDR_TYPE_PUBLIC, {},
        BLE_ADDR_TYPE_PUBLIC, ADV_CHNL_ALL, ADV_FILTER_ALLOW_SCAN_ANY_CON_ANY};
    if (esp_ble_gap_start_advertising(&params) != ESP_OK) state = Failed;
}

void gap(esp_gap_ble_cb_event_t event, esp_ble_gap_cb_param_t* p) {
    if (event == ESP_GAP_BLE_ADV_DATA_RAW_SET_COMPLETE_EVT) {
        if (p->adv_data_raw_cmpl.status == ESP_BT_STATUS_SUCCESS) advertise();
        else state = Failed;
    } else if (event == ESP_GAP_BLE_ADV_START_COMPLETE_EVT) {
        state = p->adv_start_cmpl.status == ESP_BT_STATUS_SUCCESS ? Ready : Failed;
    }
}

void gatt(esp_gatts_cb_event_t event, esp_gatt_if_t server, esp_ble_gatts_cb_param_t* p) {
    switch (event) {
    case ESP_GATTS_REG_EVT:
        serverIf = server;
        if (p->reg.status != ESP_GATT_OK ||
            esp_ble_gatts_create_attr_tab(attributes, server, 3, 0) != ESP_OK) state = Failed;
        break;
    case ESP_GATTS_CREAT_ATTR_TAB_EVT:
        if (p->add_attr_tab.status != ESP_GATT_OK || p->add_attr_tab.num_handle != 3) {
            state = Failed;
            break;
        }
        handle = p->add_attr_tab.handles[2];
        if (esp_ble_gatts_start_service(p->add_attr_tab.handles[0]) != ESP_OK) state = Failed;
        break;
    case ESP_GATTS_START_EVT:
        if (p->start.status != ESP_GATT_OK ||
            esp_ble_gap_config_adv_data_raw(advert, sizeof(advert)) != ESP_OK) state = Failed;
        break;
    case ESP_GATTS_CONNECT_EVT:
        if (state != Ready || peer != noPeer) {
            esp_ble_gatts_close(server, p->connect.conn_id);
            break;
        }
        progress = millis();
        peer = p->connect.conn_id;
        esp_fill_random(transcript + 12, 16);
        paired = false;
        received = 0;
        break;
    case ESP_GATTS_DISCONNECT_EVT:
        if (p->disconnect.conn_id != peer) break;
        peer = noPeer;
        if (state == Ready) {
            mbedtls_platform_zeroize(sessionKey, sizeof(sessionKey));
            advertise();
        }
        break;
    case ESP_GATTS_READ_EVT: {
        const auto& r = p->read;
        if (r.handle != handle) break;
        esp_gatt_rsp_t response = {};
        auto& value = response.attr_value;
        value.handle = handle;
        const State current = state.load();
        esp_gatt_status_t status = ESP_GATT_OK;
        if (r.conn_id != peer || r.offset || current == Failed) status = ESP_GATT_READ_NOT_PERMIT;
        else if (current == Testing) value.len = 1; // 0 = pending, never final
        else {
            value.len = paired ? sizeof(reply) : 16;
            memcpy(value.value, paired ? reply : transcript + 12, value.len);
        }
        respond(server, r.conn_id, r.trans_id, status, &response);
        break;
    }
    case ESP_GATTS_WRITE_EVT: {
        const auto& w = p->write;
        if (w.handle != handle || !w.need_rsp) break;
        bool ok = w.conn_id == peer && !w.offset && !w.is_prep && acceptWrite(w.value, w.len);
        if (ok) progress = millis(); // Reads or malformed writes cannot extend the handshake.
        respond(server, w.conn_id, w.trans_id, ok ? ESP_GATT_OK : ESP_GATT_WRITE_NOT_PERMIT);
        break;
    }
    case ESP_GATTS_EXEC_WRITE_EVT:
        respond(server, p->exec_write.conn_id, p->exec_write.trans_id, ESP_GATT_REQ_NOT_SUPPORTED);
        break;
    case ESP_GATTS_RESPONSE_EVT:
        if (p->rsp.status != ESP_GATT_OK && peer != noPeer)
            esp_ble_gatts_close(server, peer);
        break;
    default: break;
    }
}

bool startSetup(const char* id) {
    if (!id || strlen(id) != 8 || strncmp(id, "esp32-", 6) || !isdigit(id[6]) || !isdigit(id[7]))
        return false;
    memcpy(advert + 23, id, 8);
    memcpy(characteristic, advert + 5, 16);
    characteristic[12] = 2;
    memcpy(transcript + 4, id, 8);
    // Referencing the Arduino BT HAL keeps initArduino() from releasing the controller.
    esp_bt_controller_config_t config = BT_CONTROLLER_INIT_CONFIG_DEFAULT();
    config.mode = ESP_BT_MODE_BLE;
    config.ble_max_conn = 1;
    if (btStarted() || esp_bt_controller_mem_release(ESP_BT_MODE_CLASSIC_BT) != ESP_OK
        || esp_bt_controller_init(&config) != ESP_OK
        || esp_bt_controller_enable(ESP_BT_MODE_BLE) != ESP_OK
        || esp_bluedroid_init() != ESP_OK || esp_bluedroid_enable() != ESP_OK
        || esp_ble_gap_register_callback(gap) != ESP_OK
        || esp_ble_gatts_register_callback(gatt) != ESP_OK) return false;
    nvs_handle_t store;
    if (nvs_open("garden-wifi", NVS_READWRITE, &store) != ESP_OK) return false;
    bool ok = loadKey(store, "proof", code, sizeof(code), true);
    nvs_close(store);
    if (!ok) return false;
    opened = millis();
    if (esp_ble_gap_set_device_name(id) != ESP_OK || esp_ble_gatts_app_register(0) != ESP_OK)
        return false;
    while (state == Starting && millis() - opened < 5000) delay(10);
    if (state != Ready) return false;
    Serial.printf("[I] %s private board code (keep safe): ", id);
    for (auto byte : code) Serial.printf("%02X", byte);
    Serial.println();
    return true;
}

uint8_t testNetwork() {
    if (!WiFi.mode(WIFI_STA) || esp_wifi_set_storage(WIFI_STORAGE_RAM) != ESP_OK)
        return 2;
    WiFi.setAutoReconnect(false);
    if (WiFi.begin(candidate.ssid, candidate.password) == WL_CONNECT_FAILED) return 2;
    const uint32_t started = millis();
    while (millis() - started < 18000) {
        wifi_ap_record_t ap;
        if (WiFi.status() == WL_CONNECTED && uint32_t(WiFi.localIP()) != 0
            && esp_wifi_sta_get_ap_info(&ap) == ESP_OK && ap.authmode >= WIFI_AUTH_WPA2_PSK
            && strncmp(reinterpret_cast<char*>(ap.ssid), candidate.ssid, sizeof(candidate.ssid)) == 0)
            return storage(candidate, true) ? 1 : 3;
        delay(100);
    }
    return 2;
}

bool requested() {
    pinMode(bootPin, INPUT_PULLUP);
    const uint32_t start = millis();
    while (digitalRead(bootPin) == HIGH) {
        if (millis() - start >= 2000) return false;
        delay(10);
    }
    const uint32_t pressed = millis();
    // Require release: a stuck input must not keep reopening setup on reboot.
    while (digitalRead(bootPin) == LOW) {
        if (millis() - pressed > 5000) return false;
        delay(10);
    }
    return millis() - pressed >= 1000;
}
} // namespace

void GardenWifi::setupIfRequested(const char* deviceId) {
    WiFi.persistent(false); // Prevent separate plaintext Wi-Fi driver writes, including on normal boot.
    if (!requested()) {
        esp_bt_mem_release(ESP_BT_MODE_BTDM);
        return;
    }
    if (startSetup(deviceId)) {
        while (state == Ready && millis() - opened < windowMs) {
            expireIdlePeer();
            delay(25);
        }
        if (state == Testing) {
            const uint8_t result = testNetwork();
            mbedtls_platform_zeroize(&candidate, sizeof(candidate));
            state = sealReply(3, result) ? Finished : Failed;
            delay(5000); // Allow the phone to read the authenticated outcome.
        }
    } else Serial.println("[E] BLE setup unavailable");
    ESP.restart(); // Tear down both radio stacks before any cloud or actuator tasks.
}

void GardenWifi::addSaved(WiFiMulti& wifi) {
    Network saved;
    if (storage(saved, false)) {
        if (!wifi.addAP(saved.ssid, saved.password))
            Serial.println("[W] Unable to register saved network");
        // WiFiMulti otherwise picks the strongest known SSID, even on first boot.
        if (WiFi.begin(saved.ssid, saved.password) != WL_CONNECT_FAILED)
            WiFi.waitForConnectResult(10000);
    }
    mbedtls_platform_zeroize(&saved, sizeof(saved));
}
