from types import SimpleNamespace
from unittest.mock import AsyncMock, MagicMock

import pytest

from app.alerts import act, auto_water
from app.db import utcnow

DRY = dict(soil_moisture_pct=20, temp_c=28, pump_on=False)
BINDING = ("esp32-02", None)


def runtime_with(enabled, recent, stop_enabled=True):
    session = AsyncMock()
    session.scalar.return_value = "existing" if recent else None
    manager = AsyncMock()
    manager.__aenter__.return_value = session
    return SimpleNamespace(
        settings=SimpleNamespace(auto_water_enabled=enabled, auto_stop_enabled=stop_enabled),
        now=utcnow,
        db=SimpleNamespace(sessions=MagicMock(return_value=manager)),
        pump=SimpleNamespace(request=AsyncMock()),
    )


@pytest.mark.parametrize(
    "enabled,recent,called", [(False, False, False), (True, True, False), (True, False, True)]
)
async def test_auto_default_and_ten_minute_guard(enabled, recent, called):
    runtime = runtime_with(enabled, recent)
    await auto_water(runtime, "plant-02", DRY, set(), 8, BINDING)
    assert runtime.pump.request.called == called
    if called:
        args = runtime.pump.request.call_args.args
        assert args[1].action == "on" and args[1].duration_s == 5 and args[2] == "auto"
        assert runtime.pump.request.call_args.kwargs["expected_binding"] == BINDING
    if not enabled:
        runtime.db.sessions.assert_not_called()


async def test_policy_veto_skips_db_and_pump():
    runtime = runtime_with(True, False)
    await auto_water(runtime, "plant-02", dict(DRY, temp_c=37), set(), 12, BINDING)
    runtime.pump.request.assert_not_called()
    runtime.db.sessions.assert_not_called()


async def test_act_stops_running_pump_when_soil_moist_even_if_auto_water_off():
    runtime = runtime_with(False, False)
    await act(
        runtime,
        "plant-02",
        dict(latest=dict(soil_moisture_pct=80, pump_on=True), open=set(), hour=9, dry=False, binding=BINDING),
    )
    request = runtime.pump.request.call_args.args[1]
    assert request.action == "off" and runtime.pump.request.call_args.args[2] == "auto"
    assert runtime.pump.request.call_args.kwargs["expected_binding"] == BINDING


async def test_act_stop_can_be_disabled_and_never_stops_idle_pump():
    runtime = runtime_with(True, False, stop_enabled=False)
    await act(
        runtime,
        "plant-02",
        dict(latest=dict(soil_moisture_pct=80, pump_on=True), open=set(), hour=9, dry=False, binding=BINDING),
    )
    runtime.pump.request.assert_not_called()
    runtime = runtime_with(True, False)
    await act(
        runtime,
        "plant-02",
        dict(
            latest=dict(soil_moisture_pct=80, pump_on=False), open=set(), hour=9, dry=False, binding=BINDING
        ),
    )
    runtime.pump.request.assert_not_called()


async def test_act_waters_only_when_dry_alert_raised():
    runtime = runtime_with(True, False)
    await act(runtime, "plant-02", dict(latest=DRY, open={"soil_dry"}, hour=7, dry=True, binding=BINDING))
    assert runtime.pump.request.call_args.args[1].action == "on"
    runtime = runtime_with(True, False)
    await act(runtime, "plant-02", dict(latest=DRY, open=set(), hour=7, dry=False, binding=BINDING))
    runtime.pump.request.assert_not_called()
