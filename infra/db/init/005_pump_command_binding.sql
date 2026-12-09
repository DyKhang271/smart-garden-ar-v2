-- Historical commands cannot be attributed to the plant's current binding.
BEGIN;
SELECT pg_advisory_xact_lock(840081);
ALTER TABLE pump_commands ADD COLUMN IF NOT EXISTS binding_known BOOLEAN NOT NULL DEFAULT FALSE;
ALTER TABLE pump_commands ADD COLUMN IF NOT EXISTS device_bound_at TIMESTAMPTZ;
COMMIT;
