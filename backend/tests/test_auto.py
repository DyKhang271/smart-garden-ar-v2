from types import SimpleNamespace
from unittest.mock import AsyncMock, MagicMock

import pytest

from app.alerts import auto_water
from app.db import utcnow


@pytest.mark.parametrize(
    "enabled,recent,called", [(False, False, False), (True, True, False), (True, False, True)]
)
async def test_auto_default_and_ten_minute_guard(enabled, recent, called):
    session = AsyncMock()
    session.scalar.return_value = "existing" if recent else None
    manager = AsyncMock()
    manager.__aenter__.return_value = session
    runtime = SimpleNamespace(
        settings=SimpleNamespace(auto_water_enabled=enabled),
        now=utcnow,
        db=SimpleNamespace(sessions=MagicMock(return_value=manager)),
        pump=SimpleNamespace(request=AsyncMock()),
    )
    await auto_water(runtime, "plant-02")
    assert runtime.pump.request.called == called
    if called:
        args = runtime.pump.request.call_args.args
        assert args[1].duration_s == 5 and args[2] == "auto"
    if not enabled:
        runtime.db.sessions.assert_not_called()
