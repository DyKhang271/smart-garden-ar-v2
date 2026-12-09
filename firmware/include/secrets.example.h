#pragma once
// Copy to secrets.h (ignored). Never commit credentials.
#define WIFI_SSID_1 "replace-home-ssid"
#define WIFI_PASS_1 "replace-home-password"
#define WIFI_SSID_2 "replace-hotspot-ssid"
#define WIFI_PASS_2 "replace-hotspot-password"
// Use the LAN IP of the broker host, NOT localhost or Docker service name.
// The v2 development broker currently maps host port 1884; verify infra/.env.
#define MQTT_HOST "192.168.1.100"
#define MQTT_PORT 1884
// Used only by TLS builds (env *_tls); broker publishes 8883 when infra/mosquitto/certs exists.
#define MQTT_TLS_PORT 8883
#define MQTT_USER "esp32-01"
#define MQTT_PASS "replace-device-password"
#define DEVICE_ID "esp32-01"
