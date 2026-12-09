-- Repeatable additive migration. Leave unknown receipt times NULL.
BEGIN;
SELECT pg_advisory_xact_lock(840081);
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_attribute WHERE attrelid = 'readings'::regclass
            AND attname = 'received_at' AND NOT attisdropped
    ) THEN
        ALTER TABLE readings ADD COLUMN received_at TIMESTAMPTZ;
        -- Previous versions could open sensor alerts based on pre-binding samples.
        -- Close those unverifiable conditions once, retaining their alert history.
        UPDATE alerts AS alert
        SET resolved_at = GREATEST(clock_timestamp(), alert.created_at)
        FROM plants AS plant
        WHERE alert.plant_id = plant.id AND alert.resolved_at IS NULL
            AND alert.kind <> 'offline' AND plant.archived_at IS NULL
            AND plant.device_id IS NOT NULL AND plant.device_bound_at IS NOT NULL;
    END IF;
END $$;
CREATE INDEX IF NOT EXISTS readings_device_received_idx
    ON readings (device_id, received_at DESC NULLS LAST, time DESC);
COMMIT;
