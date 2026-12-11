#pragma once
// Copy to secrets.h (ignored). Never commit credentials.
#define WIFI_SSID_1 "replace-home-ssid"
#define WIFI_PASS_1 "replace-home-password"
#define WIFI_SSID_2 "replace-hotspot-ssid"
#define WIFI_PASS_2 "replace-hotspot-password"
// Firebase project (docs/contracts/firebase-rtdb.md). Database URL without a trailing path, e.g.
// https://<project>-default-rtdb.asia-southeast1.firebasedatabase.app or https://<project>.firebaseio.com
#define FIREBASE_DB_URL "https://replace-project-default-rtdb.asia-southeast1.firebasedatabase.app"
// Web API key from Project settings > General (identifies the project; not an admin secret).
#define FIREBASE_API_KEY "replace-web-api-key"
// Device id must match esp32-NN; the Firebase Auth account must be <DEVICE_ID>@devices.smartgarden.
#define DEVICE_ID "esp32-01"
#define DEVICE_EMAIL "esp32-01@devices.smartgarden"
#define DEVICE_PASSWORD "replace-device-password"
