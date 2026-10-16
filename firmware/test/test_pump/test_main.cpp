#include <unity.h>
#include "PumpController.h"
#include <cstdio>
#include <cstring>
#include <vector>
using namespace garden;
void setUp() {}
void tearDown() {}
static Command command(int n = 1, int seconds = 3, Action action = Action::On) {
    Command c;
    std::snprintf(c.id, sizeof(c.id), "%08x-2222-4333-8444-555555555555", n);
    c.duration = seconds; c.action = action; c.validation = Validation::Valid; return c;
}
static Ack pop(PumpController& p) {
    TEST_ASSERT_NOT_NULL(p.frontAck());
    Ack a = *p.frontAck(); p.confirmAck(); return a;
}
static void relay(bool on, void* context) { static_cast<std::vector<bool>*>(context)->push_back(on); }
void accepted_completion_and_cooldown() {
    std::vector<bool> edges; PumpController p(relay, &edges);
    p.handleCommand(command(), 1000, 100); TEST_ASSERT_TRUE(p.isOn());
    TEST_ASSERT_EQUAL_STRING("accepted", pop(p).status);
    p.tick(3999, 102); TEST_ASSERT_TRUE(p.isOn());
    p.tick(4000, 103); TEST_ASSERT_FALSE(p.isOn());
    Ack a = pop(p); TEST_ASSERT_EQUAL_STRING("completed", a.stopReason);
    TEST_ASSERT_EQUAL_UINT32(3, a.ranSeconds); TEST_ASSERT_EQUAL_UINT32(103, a.ts);
    TEST_ASSERT_EQUAL(2, edges.size()); TEST_ASSERT_FALSE(edges.back());
    p.handleCommand(command(2), 4000, 103); a = pop(p);
    TEST_ASSERT_EQUAL_STRING("cooldown", a.reason); TEST_ASSERT_EQUAL_UINT32(60, a.retrySeconds);
    p.handleCommand(command(3), 63999, 163); TEST_ASSERT_EQUAL_UINT32(1, pop(p).retrySeconds);
    p.handleCommand(command(4), 64000, 163); TEST_ASSERT_TRUE(p.isOn());
}
void invalid_duration_busy_off() {
    for (int duration : {-1, 0, 31, 100000}) {
        PumpController p; p.handleCommand(command(1, duration), 0, 0);
        TEST_ASSERT_FALSE(p.isOn()); TEST_ASSERT_EQUAL_STRING("invalid_duration", pop(p).reason);
    }
    PumpController p; p.handleCommand(command(1, 10), 1000, 100); pop(p);
    p.handleCommand(command(2), 1100, 100); TEST_ASSERT_EQUAL_STRING("busy", pop(p).reason);
    p.handleCommand(command(3, 0, Action::Off), 3500, 102);
    Ack a = pop(p); TEST_ASSERT_EQUAL_STRING(command(1).id, a.id);
    TEST_ASSERT_EQUAL_STRING("off_cmd", a.stopReason); TEST_ASSERT_EQUAL_UINT32(2, a.ranSeconds);
    a = pop(p); TEST_ASSERT_EQUAL_STRING(command(3).id, a.id); TEST_ASSERT_EQUAL_UINT32(0, a.ranSeconds);
}
void idle_off_no_cooldown() {
    PumpController p; p.handleCommand(command(1, 0, Action::Off), 100, 0); pop(p);
    p.handleCommand(command(2), 100, 0); TEST_ASSERT_TRUE(p.isOn());
}
void dedup_eight_and_case() {
    PumpController p;
    Command c = command(0xab, 0, Action::Off);
    p.handleCommand(c, 0, 0); pop(p);
    std::strcpy(c.id, "000000AB-2222-4333-8444-555555555555");
    p.handleCommand(c, 0, 0); TEST_ASSERT_EQUAL(0, p.pendingAcks());
    for (int i = 1; i <= 7; ++i) { p.handleCommand(command(i, 0, Action::Off), 0, 0); pop(p); }
    p.handleCommand(c, 0, 0); TEST_ASSERT_EQUAL(0, p.pendingAcks());
    p.handleCommand(command(8, 0, Action::Off), 0, 0); pop(p);
    p.handleCommand(c, 0, 0); TEST_ASSERT_EQUAL(1, p.pendingAcks());
}
void duplicate_never_restarts_and_active_id_survives_flood() {
    PumpController p; p.handleCommand(command(), 1000, 0); pop(p);
    for (int i = 2; i <= 10; ++i) { p.handleCommand(command(i), 1500, 0); pop(p); }
    p.handleCommand(command(), 3999, 0); TEST_ASSERT_EQUAL(0, p.pendingAcks());
    p.tick(4000, 0); TEST_ASSERT_FALSE(p.isOn()); TEST_ASSERT_EQUAL_UINT32(3, pop(p).ranSeconds);
}
void disconnect_and_pending_ack() {
    for (bool wifiLost : {false, true}) {
        std::vector<bool> edges; PumpController p(relay, &edges);
        p.handleCommand(command(1, 10), 1000, 100); pop(p);
        p.onConnectionLost(3999, 102, wifiLost);
        TEST_ASSERT_FALSE(p.isOn()); TEST_ASSERT_FALSE(edges.back());
        TEST_ASSERT_EQUAL(1, p.pendingAcks());
        p.tick(8000, 106); TEST_ASSERT_EQUAL(1, p.pendingAcks());
        Ack a = pop(p); TEST_ASSERT_EQUAL_STRING(wifiLost ? "wifi_lost" : "mqtt_lost", a.stopReason);
        TEST_ASSERT_EQUAL_UINT32(2, a.ranSeconds);
        p.onConnectionLost(9000, 107, wifiLost); TEST_ASSERT_EQUAL(0, p.pendingAcks());
    }
}
void rollover_deadline_cooldown_and_early_stop() {
    for (uint32_t start : {uint32_t(0), uint32_t(1000), uint32_t(1100), uint32_t(1300),
                          uint32_t(10200), uint32_t(1300500), uint32_t(1048575900), UINT32_MAX - 1500}) {
        for (int seconds : {1, 2, 3, 10, 30}) {
            PumpController p; p.handleCommand(command(1, seconds), start, 100); pop(p);
            uint32_t end = start + uint32_t(seconds * 1000);
            p.tick(end - 1, 100); TEST_ASSERT_TRUE(p.isOn());
            p.tick(end, 130); TEST_ASSERT_EQUAL_UINT32(seconds, pop(p).ranSeconds);
            p.handleCommand(command(2), end + 59999, 190); TEST_ASSERT_EQUAL_UINT32(1, pop(p).retrySeconds);
            p.handleCommand(command(3), end + 60000, 190); TEST_ASSERT_TRUE(p.isOn());
            p.onConnectionLost(end + 62999, 192); TEST_ASSERT_EQUAL_STRING("accepted", pop(p).status);
            TEST_ASSERT_EQUAL_UINT32(2, pop(p).ranSeconds);
        }
    }
}
void delayed_tick_reports_actual_physical_stop_and_latches_fault() {
    std::vector<bool> edges; PumpController p(relay, &edges);
    p.handleCommand(command(), 1000, 100); pop(p);
    p.tick(11000, 110); Ack a = pop(p);
    TEST_ASSERT_FALSE(edges.back()); TEST_ASSERT_EQUAL_UINT32(10, a.ranSeconds);
    TEST_ASSERT_EQUAL_UINT32(110, a.ts); TEST_ASSERT_EQUAL_UINT32(7000, p.lastOverrunMs());
    TEST_ASSERT_TRUE(p.safetyFault());
    p.handleCommand(command(2), 71000, 170);
    TEST_ASSERT_FALSE(p.isOn()); TEST_ASSERT_EQUAL_STRING("invalid_payload", pop(p).reason);
}
void bounded_outbox_keeps_terminal_ack_and_off_always_stops() {
    PumpController p; p.handleCommand(command(1, 30), 0, 0);
    for (int i = 2; i < 1000; ++i) p.handleCommand(command(i), 1, 0);
    TEST_ASSERT_TRUE(p.pendingAcks() <= 30);
    p.handleCommand(command(1001, 0, Action::Off), 1000, 1);
    TEST_ASSERT_FALSE(p.isOn()); bool found = false;
    while (p.pendingAcks()) { Ack a = pop(p); if (!std::strcmp(a.id, command(1).id) && a.stopReason) found = true; }
    TEST_ASSERT_TRUE(found);
}
void invalid_and_uncorrelatable_and_boot() {
    PumpController p; TEST_ASSERT_FALSE(p.isOn());
    Command c = command(); c.validation = Validation::InvalidPayload;
    p.handleCommand(c, 0, 0); TEST_ASSERT_EQUAL_STRING("invalid_payload", pop(p).reason);
    c = command(2); c.validation = Validation::Uncorrelatable;
    p.handleCommand(c, 0, 0); TEST_ASSERT_EQUAL(0, p.pendingAcks());
    TEST_ASSERT_FALSE(validUuid("11111111-2222-1333-8444-555555555555"));
}
void maximum_duration_and_pending_publish_retry() {
    PumpController p; p.handleCommand(command(1, 30), UINT32_MAX - 100, 100);
    const Ack original = *p.frontAck();
    p.tick(200, 100);  // no publish confirmation: same front must survive
    TEST_ASSERT_EQUAL_STRING(original.id, p.frontAck()->id);
    TEST_ASSERT_EQUAL(1, p.pendingAcks()); pop(p);
    p.tick(uint32_t(UINT32_MAX - 100 + uint32_t(30000)), 130);
    TEST_ASSERT_EQUAL_UINT32(30, pop(p).ranSeconds); TEST_ASSERT_FALSE(p.isOn());
}
void late_disconnect_is_real_loss_not_virtual_completion() {
    for (bool wifi : {true, false}) {
        PumpController p; p.handleCommand(command(), 1000, 100); pop(p);
        p.onConnectionLost(11000, 110, wifi);
        Ack a = pop(p); TEST_ASSERT_EQUAL_UINT32(10, a.ranSeconds);
        TEST_ASSERT_EQUAL_UINT32(110, a.ts);
        TEST_ASSERT_EQUAL_STRING(wifi ? "wifi_lost" : "mqtt_lost", a.stopReason);
    }
}
void invalid_off_cannot_stop_and_long_idle_clears_old_cooldown() {
    PumpController p; p.handleCommand(command(), 1000, 100); pop(p);
    Command bad = command(2, 0, Action::Off); bad.validation = Validation::InvalidPayload;
    p.handleCommand(bad, 1500, 100); TEST_ASSERT_TRUE(p.isOn()); pop(p);
    p.tick(4000, 103); pop(p); p.tick(64000, 163);
    // A full uint32 cycle later at the same low bits must not resurrect cooldown.
    p.handleCommand(command(3), 4001, 0); TEST_ASSERT_TRUE(p.isOn());
}
void early_stop_floor_matrix() {
    for (uint32_t start : {uint32_t(1100), uint32_t(1048575900), UINT32_MAX - 1000}) {
        for (uint32_t elapsed : {750u, 1750u, 2999u, 3999u}) {
            for (int event = 0; event < 3; ++event) {
                PumpController p; p.handleCommand(command(1, 30), start, 100); pop(p);
                if (event == 0) p.handleCommand(command(2, 0, Action::Off), start + elapsed, 103);
                else p.onConnectionLost(start + elapsed, 103, event == 2);
                Ack a = pop(p);
                TEST_ASSERT_FALSE(p.isOn()); TEST_ASSERT_EQUAL_UINT32(elapsed / 1000, a.ranSeconds);
                TEST_ASSERT_EQUAL_STRING(event == 0 ? "off_cmd" : event == 1 ? "mqtt_lost" : "wifi_lost", a.stopReason);
                TEST_ASSERT_EQUAL_UINT32(elapsed, p.lastRunMs());
            }
        }
    }
}
int main() {
    UNITY_BEGIN();
    RUN_TEST(accepted_completion_and_cooldown);
    RUN_TEST(invalid_duration_busy_off);
    RUN_TEST(idle_off_no_cooldown);
    RUN_TEST(dedup_eight_and_case);
    RUN_TEST(duplicate_never_restarts_and_active_id_survives_flood);
    RUN_TEST(disconnect_and_pending_ack);
    RUN_TEST(rollover_deadline_cooldown_and_early_stop);
    RUN_TEST(delayed_tick_reports_actual_physical_stop_and_latches_fault);
    RUN_TEST(bounded_outbox_keeps_terminal_ack_and_off_always_stops);
    RUN_TEST(invalid_and_uncorrelatable_and_boot);
    RUN_TEST(maximum_duration_and_pending_publish_retry);
    RUN_TEST(late_disconnect_is_real_loss_not_virtual_completion);
    RUN_TEST(invalid_off_cannot_stop_and_long_idle_clears_old_cooldown);
    RUN_TEST(early_stop_floor_matrix);
    return UNITY_END();
}
