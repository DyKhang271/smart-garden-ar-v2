-- Repeatable additive migration. Apply to existing databases before the new API.
BEGIN;
SELECT pg_advisory_xact_lock(840081);
ALTER TABLE plants ADD COLUMN IF NOT EXISTS device_bound_at TIMESTAMPTZ;
ALTER TABLE plants ADD COLUMN IF NOT EXISTS marker_png BYTEA;
ALTER TABLE plants ADD COLUMN IF NOT EXISTS archived_at TIMESTAMPTZ;
ALTER TABLE plants ADD COLUMN IF NOT EXISTS create_request_id UUID;
-- Older builds could leave the previous binding's alerts open.
UPDATE alerts AS alert
SET resolved_at = plant.device_bound_at
FROM plants AS plant
WHERE alert.plant_id = plant.id AND alert.resolved_at IS NULL
    AND alert.created_at < plant.device_bound_at;
ALTER TABLE plants DROP CONSTRAINT IF EXISTS plants_device_id_key;
CREATE UNIQUE INDEX IF NOT EXISTS plants_active_device_key ON plants(device_id)
    WHERE archived_at IS NULL AND device_id IS NOT NULL;
CREATE UNIQUE INDEX IF NOT EXISTS plants_create_request_key ON plants(create_request_id);
CREATE SEQUENCE IF NOT EXISTS plant_identity_seq START 3;
-- Never move a previously used sequence backwards (including archived rows).
SELECT setval('plant_identity_seq', GREATEST(
    (SELECT last_value FROM plant_identity_seq),
    COALESCE((SELECT max(substring(id FROM '^plant-([0-9]+)$')::bigint) + 1 FROM plants), 3)
), false);
COMMIT;
