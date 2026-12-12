#include "FirebaseLink.h"
#include <ArduinoJson.h>
#include <cmath>
#include <cstring>

namespace garden {
namespace fb {

bool validDeviceId(const char* id) {
    static const char prefix[] = "esp32-";
    if (!id || std::strncmp(id, prefix, sizeof(prefix) - 1) != 0) return false;
    const char* digits = id + sizeof(prefix) - 1;
    size_t count = 0;
    for (; digits[count]; ++count)
        if (digits[count] < '0' || digits[count] > '9') return false;
    return count >= 2;
}

std::string deviceEmail(const char* deviceId) {
    return std::string(deviceId ? deviceId : "") + "@devices.smartgarden";
}

std::string channelDeviceId(const char* boardId, size_t channel) {
    if (!validDeviceId(boardId) || channel < 1 || channel > 3) return {};
    if (channel == 1) return boardId;
    return std::string(boardId) + (channel == 2 ? "-ch2" : "-ch3");
}

std::string urlEncode(const std::string& value) {
    static const char hex[] = "0123456789ABCDEF";
    std::string out;
    out.reserve(value.size());
    for (unsigned char ch : value) {
        const bool unreserved = (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') ||
                                (ch >= '0' && ch <= '9') || ch == '-' || ch == '_' || ch == '.' || ch == '~';
        if (unreserved) out += static_cast<char>(ch);
        else { out += '%'; out += hex[ch >> 4]; out += hex[ch & 0x0F]; }
    }
    return out;
}

std::string devicePath(const char* deviceId, const char* leaf) {
    return std::string("/devices/") + deviceId + "/" + leaf + ".json";
}

std::string ackPath(const char* deviceId, const char* cmdId) {
    return std::string("/devices/") + deviceId + "/acks/" + cmdId + ".json";
}

std::string historyPath(const char* deviceId) {
    return std::string("/history/") + deviceId + ".json";
}

std::string dbUrl(const char* baseUrl, const std::string& path, const std::string& idToken, bool silent) {
    std::string url(baseUrl ? baseUrl : "");
    while (!url.empty() && url.back() == '/') url.pop_back();
    url += path;
    url += "?auth=";
    url += urlEncode(idToken);
    if (silent) url += "&print=silent";
    return url;
}

std::string signInUrl(const char* apiKey) {
    return "https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key=" +
           urlEncode(apiKey ? apiKey : "");
}

std::string refreshUrl(const char* apiKey) {
    return "https://securetoken.googleapis.com/v1/token?key=" + urlEncode(apiKey ? apiKey : "");
}

std::string signInBody(const char* email, const char* password) {
    JsonDocument d;
    d["email"] = email; d["password"] = password; d["returnSecureToken"] = true;
    std::string out; serializeJson(d, out); return out;
}

std::string refreshBody(const std::string& refreshToken) {
    return "grant_type=refresh_token&refresh_token=" + urlEncode(refreshToken);
}

static bool parseSeconds(JsonVariantConst value, uint32_t& out) {
    if (value.is<const char*>()) {
        const char* s = value.as<const char*>();
        if (!*s || std::strlen(s) > 6) return false;
        uint32_t n = 0;
        for (; *s; ++s) {
            if (*s < '0' || *s > '9') return false;
            n = n * 10 + uint32_t(*s - '0');
        }
        out = n; return true;
    }
    if (value.is<uint32_t>()) { out = value.as<uint32_t>(); return true; }
    return false;
}

static TokenResponse parseToken(const char* body, size_t length, const char* idKey,
                                const char* refreshKey, const char* expiresKey) {
    TokenResponse r;
    if (!body) return r;
    JsonDocument d;
    if (deserializeJson(d, body, length, DeserializationOption::NestingLimit(4)) || !d.is<JsonObject>()) return r;
    const char* id = d[idKey].as<const char*>();
    const char* refresh = d[refreshKey].as<const char*>();
    uint32_t expires = 0;
    // Firebase answers with a decimal string; a token outside (0, 24 h] is not trusted.
    if (!id || !*id || !parseSeconds(d[expiresKey], expires) || expires == 0 || expires > 86400) return r;
    r.idToken = id;
    if (refresh) r.refreshToken = refresh;
    r.expiresInS = expires;
    r.ok = true;
    return r;
}

TokenResponse parseSignIn(const char* body, size_t length) {
    return parseToken(body, length, "idToken", "refreshToken", "expiresIn");
}

TokenResponse parseRefresh(const char* body, size_t length) {
    return parseToken(body, length, "id_token", "refresh_token", "expires_in");
}

void Session::accept(const TokenResponse& token, uint32_t nowMs) {
    if (!token.ok || token.idToken.empty()) return;
    id_ = token.idToken;
    if (!token.refreshToken.empty()) refresh_ = token.refreshToken;
    obtainedMs_ = nowMs;
    lifetimeMs_ = token.expiresInS * 1000;
    // Refresh `margin` before expiry; for unusually short tokens, at half-life.
    refreshAfterMs_ = lifetimeMs_ > 2 * marginMs_ ? lifetimeMs_ - marginMs_ : lifetimeMs_ / 2;
}

bool Session::usable(uint32_t nowMs) const {
    return !id_.empty() && uint32_t(nowMs - obtainedMs_) < lifetimeMs_;
}

bool Session::refreshDue(uint32_t nowMs) const {
    return !usable(nowMs) || uint32_t(nowMs - obtainedMs_) >= refreshAfterMs_;
}

void Backoff::fail(uint32_t nowMs) {
    if (waiting_) delay_ = delay_ >= max_ / 2 ? max_ : delay_ * 2;
    else delay_ = min_;
    waiting_ = true;
    last_ = nowMs;
}

static std::string withServerTime(const std::string& json, const char* key) {
    JsonDocument d;
    if (deserializeJson(d, json) || !d.is<JsonObject>()) return {};
    JsonObject sv = d[key].to<JsonObject>();
    sv[".sv"] = "timestamp";
    std::string out; serializeJson(d, out); return out;
}

std::string latestBody(const std::string& telemetryJson) { return withServerTime(telemetryJson, "server_ts"); }
std::string statusBody(const std::string& statusJson) { return withServerTime(statusJson, "last_seen"); }
std::string historyBody(const std::string& telemetryJson) { return withServerTime(telemetryJson, "ts"); }

PolledCommand stripCommand(const char* body, size_t length) {
    PolledCommand c;
    if (!body || length > 1024) return c;
    JsonDocument d;
    if (deserializeJson(d, body, length, DeserializationOption::NestingLimit(4))) return c;
    if (d.isNull()) { c.kind = Polled::Empty; return c; }
    if (!d.is<JsonObject>()) return c;
    c.kind = Polled::Command;
    JsonDocument out;
    out.to<JsonObject>();
    for (JsonPairConst p : d.as<JsonObjectConst>()) {
        // Values are copied untouched so parseCommand still judges types and ranges.
        if (p.key() == "cmd_id" || p.key() == "action" || p.key() == "duration_s") out[p.key()] = p.value();
    }
    serializeJson(out, c.stripped);
    if (d["cmd_id"].is<const char*>()) c.cmdId = d["cmd_id"].as<const char*>();
    c.isOn = d["action"].is<const char*>() && std::strcmp(d["action"].as<const char*>(), "on") == 0;
    JsonVariantConst requested = d["requested_at"];
    if (requested.is<int64_t>() || requested.is<double>()) {
        c.requestedAtMs = requested.as<double>();
        c.hasRequestedAt = std::isfinite(c.requestedAtMs);
    }
    return c;
}

bool CommandGate::admit(const PolledCommand& c, uint32_t utcNowS, uint32_t maxAgeS, uint32_t uptimeMs) {
    const bool first = !polled_;
    polled_ = true;
    if (c.kind != Polled::Command) return false;
    const bool ageKnown = utcNowS != 0 && c.hasRequestedAt;
    // UTC is rounded down to seconds. A fast reboot must not replay a still-fresh ON.
    if (first && (!ageKnown || (c.isOn && c.requestedAtMs < double(utcNowS) * 1000.0 + 999 - uptimeMs))) {
        haveBaseline_ = true;
        baseline_ = c.cmdId;
    }
    // The relay is off at boot, so ignoring a pre-boot OFF is also safe.
    if (haveBaseline_ && c.cmdId == baseline_) return false;
    if (!c.isOn || !ageKnown) return true;
    const double nowMs = double(utcNowS) * 1000.0, limitMs = double(maxAgeS) * 1000.0;
    return c.requestedAtMs <= nowMs + limitMs && nowMs - c.requestedAtMs <= limitMs;
}

bool shouldAutoStop(bool pumpOn, float soilPct, float thresholdPct) {
    return pumpOn && std::isfinite(soilPct) && soilPct >= thresholdPct;
}

}  // namespace fb
}  // namespace garden
