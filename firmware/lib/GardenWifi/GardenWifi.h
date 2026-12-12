#pragma once

// setup(): outputs OFF, Serial.begin(115200), compile-only guard, then
// GardenWifi::setupIfRequested(DEVICE_ID) BEFORE watchdog/tasks, WiFi or TLS.
// Press and release EN, wait 0.5 s, hold BOOT (GPIO0) for 2 s, then release.
// Setup accepts requests for 3 min, then allows an accepted request its full
// 18 s test. It prints the board's reusable 32-hex code once via local USB
// serial (keep it private), then restarts. No code printed on normal boot.
// Normal boot: keep WiFi.mode(WIFI_STA) and existing wifi.addAP(...) calls,
// then GardenWifi::addSaved(wifi) LAST (WiFiMulti checks duplicates in reverse).
// When saved, that network gets a direct boot attempt (up to 10 s) before
// WiFiMulti's usual strongest-signal fallback. Existing backoff still applies.
// No loop hook or new dependencies. Use huge_app.csv if needed on 4 MB boards.
// Android: com.smartgarden.ar.v2.GardenWifiSetup.open(Activity, boolean light). DialogFragment,
// no new Activity. BLUETOOTH_SCAN (neverForLocation) + BLUETOOTH_CONNECT,
// BLUETOOTH + BLUETOOTH_ADMIN + ACCESS_FINE_LOCATION through API 30 only.

class WiFiMulti;

namespace GardenWifi {
void setupIfRequested(const char* deviceId);
void addSaved(WiFiMulti& wifi);
}
