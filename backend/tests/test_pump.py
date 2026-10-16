from datetime import datetime, timedelta
from uuid import uuid4

import pytest

from app.errors import ApiError
from app.models import PumpCommand
from app.pump_service import apply_ack, guard, rate_limit, serialized, timeout_at
from app.schemas import Accepted, Done, Rejected

NOW = datetime.fromisoformat("2026-10-16T10:00:00Z")


def command(status="sent", action="on"):
    return PumpCommand(
        id=uuid4(),
        plant_id="plant-02",
        device_id="esp32-02",
        action=action,
        duration_s=3 if action == "on" else None,
        source="app",
        status=status,
        requested_at=NOW,
        acked_at=NOW if status == "accepted" else None,
    )


@pytest.mark.parametrize(
    "action,online,active,age,code",
    [
        ("off", True, True, 0, None),
        ("off", False, True, 0, "DEVICE_OFFLINE"),
        ("on", True, True, 100, "PUMP_BUSY"),
        ("on", True, False, 59.9, "PUMP_COOLDOWN"),
        ("on", True, False, 60, None),
        ("on", False, False, 100, "DEVICE_OFFLINE"),
    ],
)
def test_guard(action, online, active, age, code):
    if code:
        with pytest.raises(ApiError) as caught:
            guard(action, online, active, NOW - timedelta(seconds=age), NOW, 60)
        assert caught.value.code == code
        if code == "PUMP_COOLDOWN":
            assert caught.value.retry_after_s == 1
    else:
        guard(action, online, active, NOW - timedelta(seconds=age), NOW, 60)


@pytest.mark.parametrize("ts", [0, 1, 1761900000, 999999999999999999999])
def test_ack_receipt_time_done_before_accept_overrun(ts, validate):
    value = command()
    assert apply_ack(
        value,
        "esp32-02",
        Done(cmd_id=str(value.id), ts=ts, status="done", ran_s=10, stop_reason="completed"),
        NOW + timedelta(seconds=10),
    )
    assert value.done_at == NOW + timedelta(seconds=10)
    assert value.ran_s == 10 > value.duration_s
    validate("pump_command_status", serialized(value))
    assert not apply_ack(value, "esp32-02", Accepted(cmd_id=str(value.id), ts=ts, status="accepted"), NOW)


def test_spoof_duplicate_out_of_order(validate):
    value = command()
    ack = Accepted(cmd_id=str(value.id), ts=0, status="accepted")
    assert not apply_ack(value, "esp32-01", ack, NOW)
    assert value.status == "sent"
    assert apply_ack(value, "esp32-02", ack, NOW + timedelta(seconds=1))
    accepted_at = value.acked_at
    assert not apply_ack(value, "esp32-02", ack, NOW + timedelta(seconds=2))
    assert value.acked_at == accepted_at
    validate("pump_command_status", serialized(value))
    assert not apply_ack(
        value, "esp32-02", Rejected(cmd_id=str(value.id), ts=0, status="rejected", reason="busy"), NOW
    )
    done = Done(cmd_id=str(value.id), ts=0, status="done", ran_s=3, stop_reason="off_cmd")
    assert apply_ack(value, "esp32-02", done, NOW + timedelta(seconds=4))
    stopped = value.done_at
    assert not apply_ack(value, "esp32-02", done, NOW + timedelta(seconds=60))
    assert value.done_at == stopped
    validate("pump_command_status", serialized(value))


def test_late_done_after_timeout(validate):
    value = command("timeout")
    assert not apply_ack(value, "esp32-02", Accepted(cmd_id=str(value.id), ts=0, status="accepted"), NOW)
    assert not apply_ack(
        value, "esp32-02", Rejected(cmd_id=str(value.id), ts=0, status="rejected", reason="busy"), NOW
    )
    assert apply_ack(
        value,
        "esp32-02",
        Done(cmd_id=str(value.id), ts=0, status="done", ran_s=1, stop_reason="mqtt_lost"),
        NOW + timedelta(seconds=70),
    )
    assert value.done_at == NOW + timedelta(seconds=70)
    validate("pump_command_status", serialized(value))


@pytest.mark.parametrize(
    "ran,reason,ok", [(0, "off_cmd", True), (1, "off_cmd", False), (0, "completed", False)]
)
def test_off_semantics(ran, reason, ok):
    value = command(action="off")
    assert (
        apply_ack(
            value,
            "esp32-02",
            Done(cmd_id=str(value.id), ts=0, status="done", ran_s=ran, stop_reason=reason),
            NOW,
        )
        is ok
    )


@pytest.mark.parametrize("state,seconds", [("sent", 5), ("accepted", 13)])
def test_deadlines(state, seconds):
    assert timeout_at(command(state), 5) == NOW + timedelta(seconds=seconds)
    assert timeout_at(command("done"), 5) is None


@pytest.mark.parametrize("delay,expected", [(4.999, "accepted"), (5, "timeout"), (5.001, "timeout")])
def test_ack_timeout_checked_at_receipt(delay, expected):
    value = command()
    apply_ack(
        value,
        "esp32-02",
        Accepted(cmd_id=str(value.id), ts=0, status="accepted"),
        NOW + timedelta(seconds=delay),
    )
    assert value.status == expected


def test_rate_six_and_exact_window():
    from collections import deque

    recent = deque()
    for _ in range(6):
        rate_limit(recent, NOW)
    with pytest.raises(ApiError) as caught:
        rate_limit(recent, NOW + timedelta(seconds=59.999))
    assert caught.value.status == 429 and caught.value.retry_after_s == 1
    rate_limit(recent, NOW + timedelta(seconds=60))
    assert len(recent) == 1
