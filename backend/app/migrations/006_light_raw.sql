-- Preserve old lux measurements and leave unmeasured ADC values NULL.
ALTER TABLE readings ADD COLUMN IF NOT EXISTS light_raw INTEGER CHECK (light_raw BETWEEN 0 AND 4095);
