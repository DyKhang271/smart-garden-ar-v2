#pragma once
// Pure (no Arduino) helpers for the Firebase Realtime Database REST transport.
// Contract: docs/contracts/firebase-rtdb.md; rules: firebase/database.rules.json.
#include <cstddef>
#include <cstdint>
#include <string>

namespace garden {
namespace fb {

// ---- Identity, URLs and request bodies ----
// Physical board ids only: ^esp32-[0-9]{2,}$
bool validDeviceId(const char* deviceId);
// One board account owns its original RTDB id and optional -ch2 and -ch3 paths.
std::string deviceEmail(const char* deviceId);
std::string channelDeviceId(const char* boardId, size_t channel);
std::string urlEncode(const std::string& value);
// "/devices/<dev>/<leaf>.json"
std::string devicePath(const char* deviceId, const char* leaf);
// "/devices/<dev>/acks/<cmd_id>.json"
std::string ackPath(const char* deviceId, const char* cmdId);
// "/history/<dev>.json" (POST target: server generates the push id)
std::string historyPath(const char* deviceId);
// base (trailing '/' ignored) + path + "?auth=<token>" [+ "&print=silent"]
std::string dbUrl(const char* baseUrl, const std::string& path, const std::string& idToken, bool silent = false);
std::string signInUrl(const char* apiKey);
std::string refreshUrl(const char* apiKey);
std::string signInBody(const char* email, const char* password);         // application/json
std::string refreshBody(const std::string& refreshToken);                  // x-www-form-urlencoded

// ---- Auth responses and session ----
struct TokenResponse {
    bool ok = false;
    std::string idToken, refreshToken;
    uint32_t expiresInS = 0;
};
// accounts:signInWithPassword: idToken, refreshToken, expiresIn ("3600").
TokenResponse parseSignIn(const char* body, size_t length);
// securetoken token refresh: id_token, refresh_token, expires_in ("3600").
TokenResponse parseRefresh(const char* body, size_t length);

class Session {
 public:
    explicit Session(uint32_t refreshMarginS = 300) : marginMs_(refreshMarginS * 1000) {}
    // Keeps the previous refresh token when the response carries none.
    void accept(const TokenResponse& token, uint32_t nowMs);
    bool usable(uint32_t nowMs) const;      // ID token present and not expired
    bool refreshDue(uint32_t nowMs) const;  // no usable token, or within the margin of expiry
    void invalidate() { id_.clear(); }      // HTTP 401: next request needs a new token
    void forgetRefresh() { refresh_.clear(); }  // refresh rejected: next auth is a full sign-in
    bool canRefresh() const { return !refresh_.empty(); }
    const std::string& idToken() const { return id_; }
    const std::string& refreshToken() const { return refresh_; }
 private:
    uint32_t marginMs_;
    std::string id_, refresh_;
    uint32_t obtainedMs_ = 0, lifetimeMs_ = 0, refreshAfterMs_ = 0;
};

// Doubling retry delay (millis rollover safe).
class Backoff {
 public:
    Backoff(uint32_t minMs, uint32_t maxMs) : min_(minMs), max_(maxMs), delay_(minMs) {}
    bool ready(uint32_t nowMs) const { return !waiting_ || uint32_t(nowMs - last_) >= delay_; }
    void fail(uint32_t nowMs);
    void reset() { waiting_ = false; delay_ = min_; }
    uint32_t delayMs() const { return delay_; }
 private:
    uint32_t min_, max_, delay_, last_ = 0;
    bool waiting_ = false;
};

// ---- Payloads (device -> cloud) ----
// Telemetry JSON + "server_ts": {".sv":"timestamp"}. Empty string on invalid input.
std::string latestBody(const std::string& telemetryJson);
// Status JSON + "last_seen": {".sv":"timestamp"}.
std::string statusBody(const std::string& statusJson);
// Telemetry JSON with "ts" replaced by {".sv":"timestamp"} (server ms).
std::string historyBody(const std::string& telemetryJson);
// 200 (echo) or 204 (print=silent).
inline bool writeSucceeded(int httpCode) { return httpCode == 200 || httpCode == 204; }
// Refresh/sign-in answers that mean the credential itself is rejected (not a network error).
inline bool authRejected(int httpCode) { return httpCode == 400 || httpCode == 401 || httpCode == 403; }

// ---- Commands (cloud -> device) ----
enum class Polled { Empty, Command, Malformed };
struct PolledCommand {
    Polled kind = Polled::Malformed;
    std::string stripped;      // {cmd_id, action, duration_s?} for parseCommand
    std::string cmdId;         // as stored (empty when missing / not a string)
    bool isOn = false;         // action == "on"
    bool hasRequestedAt = false;
    double requestedAtMs = 0;  // server ms written by the app
};
// GET /devices/<dev>/cmd.json body: "null" or the command object.
PolledCommand stripCommand(const char* body, size_t length);

// Decides which polled commands reach PumpController. Repeated cmd_ids are still
// forwarded so PumpController's dedup stays authoritative; the gate only drops
// commands that are too old to act on:
//  - Ignore the boot snapshot if its age is unknown or an ON predates this boot.
//  - "on" older than maxAgeS (or further than maxAgeS in the future) is ignored.
//  - "off" is never dropped by age.
class CommandGate {
 public:
    bool admit(const PolledCommand& command, uint32_t utcNowS, uint32_t maxAgeS, uint32_t uptimeMs = UINT32_MAX);
 private:
    bool polled_ = false;
    bool haveBaseline_ = false;
    std::string baseline_;
};

// ---- Connection health ----
// Per command path. Success on a sibling path cannot extend this deadline.
class PollHealth {
 public:
    explicit PollHealth(uint32_t failLimit = 3) : limit_(failLimit) {}
    bool success(uint32_t nowMs) {
        const bool reconnected = !connected_ || lost();
        connected_ = true; lastOkMs_ = nowMs; failures_ = 0;
        return reconnected;
    }
    void disconnect() { connected_ = false; }
    void failure() { if (failures_ < limit_) ++failures_; }
    bool lost() const { return failures_ >= limit_; }
    bool ready(uint32_t nowMs, uint32_t staleMs) const {
        return connected_ && !lost() && uint32_t(nowMs - lastOkMs_) < staleMs;
    }
    uint32_t failures() const { return failures_; }
 private:
    uint32_t limit_, failures_ = 0, lastOkMs_ = 0;
    bool connected_ = false;
};

// ---- Auto-stop (moved from the backend, ADR-011) ----
// Pump running and a valid soil reading at/above the threshold.
bool shouldAutoStop(bool pumpOn, float soilPct, float thresholdPct);

}  // namespace fb
}  // namespace garden
