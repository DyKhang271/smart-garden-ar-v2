from datetime import datetime, timezone
from pathlib import Path

from sqlalchemy.ext.asyncio import async_sessionmaker, create_async_engine

MIGRATIONS = (
    "003_self_service_plants.sql",
    "004_reading_receipt.sql",
    "005_pump_command_binding.sql",
    "006_light_raw.sql",
)


def utcnow():
    return datetime.now(timezone.utc)


def iso(value):
    return value.astimezone(timezone.utc).isoformat().replace("+00:00", "Z") if value else None


class Database:
    def __init__(self, url):
        self.engine = create_async_engine(url, pool_pre_ping=True, hide_parameters=True)
        self.sessions = async_sessionmaker(self.engine, expire_on_commit=False)

    async def migrate(self):
        # Ship the exact repeatable migrations in the installed package/image too.
        # It runs before MQTT/API startup; a failure prevents partial new-version service.
        connection = await self.engine.raw_connection()
        try:
            for name in MIGRATIONS:
                migration = (Path(__file__).parent / "migrations" / name).read_text(encoding="utf-8")
                await connection.driver_connection.execute(migration)
        finally:
            connection.close()
