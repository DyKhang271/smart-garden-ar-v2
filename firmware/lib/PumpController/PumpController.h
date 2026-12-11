#pragma once
#include <array>
#include <cstddef>
#include <cstdint>
#include "config.h"

namespace garden {
enum class Action { On, Off, Invalid };
enum class Validation { Valid, InvalidPayload, InvalidDuration, Uncorrelatable };
struct Command {
    char id[37]{};
    Action action = Action::Invalid;
    int duration = 0;
    Validation validation = Validation::Uncorrelatable;
};
struct Ack {
    char id[37]{};
    const char* status = "accepted";
    const char* reason = nullptr;
    const char* stopReason = nullptr;
    uint32_t ranSeconds = 0;
    uint32_t retrySeconds = 0;
    uint32_t ts = 0;
};
bool validUuid(const char* value);
class PumpController {
 public:
    using Relay = void (*)(bool on, void* context);
    explicit PumpController(Relay relay = nullptr, void* context = nullptr);
    void handleCommand(const Command& cmd, uint32_t nowMs, uint32_t ts);
    void tick(uint32_t nowMs, uint32_t ts);
    void onConnectionLost(uint32_t nowMs, uint32_t ts, bool wifiLost = false);
    // Soil reached the auto-stop threshold: same terminal ack as an OFF command (off_cmd).
    void autoStop(uint32_t nowMs, uint32_t ts);
    bool isOn() const { return on_; }
    bool safetyFault() const { return fault_; }
    uint32_t lastRunMs() const { return lastRunMs_; }
    uint32_t lastOverrunMs() const { return overrunMs_; }
    size_t pendingAcks() const { return count_; }
    const Ack* frontAck() const { return count_ ? &outbox_[head_] : nullptr; }
    void confirmAck();  // Only after the cloud write of frontAck() is confirmed (HTTP 200).
 private:
    static constexpr size_t CAPACITY = 32;
    Relay relay_;
    void* context_;
    bool on_ = false, cooling_ = false, fault_ = false;
    uint32_t started_ = 0, stopped_ = 0, durationMs_ = 0;
    uint32_t lastRunMs_ = 0, overrunMs_ = 0;
    char activeId_[37]{};
    std::array<std::array<char, 37>, 8> recent_{};
    size_t recentNext_ = 0;
    std::array<Ack, CAPACITY> outbox_{};
    size_t head_ = 0, count_ = 0;
    void push(const Ack& ack);
    bool seen(const char* id) const;
    void finish(uint32_t nowMs, uint32_t ts, const char* reason);
};
}
