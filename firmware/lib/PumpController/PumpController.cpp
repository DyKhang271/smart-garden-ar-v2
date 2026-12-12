#include "PumpController.h"
#include <cctype>
#include <cstring>

namespace garden {
bool validUuid(const char* s) {
    if (!s || std::strlen(s) != 36) return false;
    for (size_t i = 0; i < 36; ++i) {
        if (i == 8 || i == 13 || i == 18 || i == 23) {
            if (s[i] != '-') return false;
        } else if (!std::isxdigit(static_cast<unsigned char>(s[i]))) return false;
    }
    return s[14] == '4' && (s[19] == '8' || s[19] == '9' ||
           std::tolower(static_cast<unsigned char>(s[19])) == 'a' ||
           std::tolower(static_cast<unsigned char>(s[19])) == 'b');
}
static void copyId(char* dest, const char* src) {
    for (size_t i = 0; i < 36; ++i)
        dest[i] = static_cast<char>(std::tolower(static_cast<unsigned char>(src[i])));
    dest[36] = '\0';
}
PumpController::PumpController(Relay relay, void* context) : relay_(relay), context_(context) {}
void PumpController::push(const Ack& ack) {
    // Admission reserves one slot for the active run's terminal acknowledgement.
    if (count_ < CAPACITY) outbox_[(head_ + count_++) % CAPACITY] = ack;
}
void PumpController::confirmAck() {
    if (count_) { head_ = (head_ + 1) % CAPACITY; --count_; }
}
bool PumpController::seen(const char* id) const {
    for (const auto& item : recent_) if (std::strcmp(item.data(), id) == 0) return true;
    return on_ && std::strcmp(activeId_, id) == 0;
}
void PumpController::finish(uint32_t nowMs, uint32_t ts, const char* reason) {
    if (!on_) return;
    // Physical output first; report actual observed elapsed time, never backdate.
    if (relay_) relay_(false, context_);
    lastRunMs_ = nowMs - started_;
    overrunMs_ = lastRunMs_ > durationMs_ ? lastRunMs_ - durationMs_ : 0;
    if (overrunMs_ > 100) fault_ = true;
    Ack ack;
    copyId(ack.id, activeId_);
    ack.status = "done"; ack.stopReason = reason;
    ack.ranSeconds = lastRunMs_ / 1000; ack.ts = ts;
    on_ = false; cooling_ = true; stopped_ = nowMs;
    push(ack);
}
void PumpController::tick(uint32_t nowMs, uint32_t ts) {
    if (cooling_ && uint32_t(nowMs - stopped_) >= config::PUMP_COOLDOWN_S * 1000)
        cooling_ = false;
    if (on_ && uint32_t(nowMs - started_) >= durationMs_) finish(nowMs, ts, "completed");
}
void PumpController::onConnectionLost(uint32_t nowMs, uint32_t ts, bool wifiLost) {
    // Loss wins if detected before a scheduled tick: the actuator is still ON.
    finish(nowMs, ts, wifiLost ? "wifi_lost" : "mqtt_lost");
}
void PumpController::autoStop(uint32_t nowMs, uint32_t ts) {
    finish(nowMs, ts, "off_cmd");
}
void PumpController::handleCommand(const Command& cmd, uint32_t nowMs, uint32_t ts) {
    tick(nowMs, ts);
    if (!validUuid(cmd.id) || cmd.validation == Validation::Uncorrelatable) return;
    char id[37]; copyId(id, cmd.id);
    if (seen(id)) return;
    // No new start/rejection can consume the terminal-ack reserve. OFF must
    // always switch the output off, even during an unbounded command flood.
    const bool validOff = cmd.validation == Validation::Valid && cmd.action == Action::Off;
    const size_t required = on_ && !validOff ? 3 : 2;
    if (CAPACITY - count_ < required) {
        if (cmd.validation == Validation::Valid && cmd.action == Action::Off)
            finish(nowMs, ts, "off_cmd");
        return;
    }
    copyId(recent_[recentNext_].data(), id); recentNext_ = (recentNext_ + 1) % 8;
    Ack ack; copyId(ack.id, id); ack.ts = ts;
    const char* rejection = nullptr;
    if (cmd.validation == Validation::InvalidPayload) rejection = "invalid_payload";
    else if (cmd.validation == Validation::InvalidDuration) rejection = "invalid_duration";
    else if (cmd.action == Action::Off) {
        finish(nowMs, ts, "off_cmd");
        ack.status = "done"; ack.stopReason = "off_cmd"; push(ack); return;
    } else if (cmd.action != Action::On) rejection = "invalid_payload";
    else if (cmd.duration < 1 || cmd.duration > int(config::PUMP_MAX_S)) rejection = "invalid_duration";
    else if (on_) rejection = "busy";
    else if (fault_) rejection = "invalid_payload";
    else if (cooling_) {
        rejection = "cooldown";
        ack.retrySeconds = (config::PUMP_COOLDOWN_S * 1000 - uint32_t(nowMs - stopped_) + 999) / 1000;
    }
    if (rejection) { ack.status = "rejected"; ack.reason = rejection; push(ack); return; }
    copyId(activeId_, id); started_ = nowMs; durationMs_ = uint32_t(cmd.duration) * 1000;
    on_ = true;
    if (relay_) relay_(true, context_);
    push(ack);
}
}
