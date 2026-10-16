CREATE EXTENSION IF NOT EXISTS timescaledb;
CREATE TABLE devices (
  id TEXT PRIMARY KEY, fw TEXT, online BOOLEAN NOT NULL DEFAULT false,
  last_seen TIMESTAMPTZ, ip TEXT, rssi INT);
CREATE TABLE plants (
  id TEXT PRIMARY KEY, name TEXT NOT NULL, species TEXT NOT NULL,
  device_id TEXT UNIQUE REFERENCES devices(id), marker_id TEXT UNIQUE,
  map_x REAL NOT NULL DEFAULT 0.5, map_y REAL NOT NULL DEFAULT 0.5,
  created_at TIMESTAMPTZ NOT NULL DEFAULT now());
CREATE TABLE readings (
  time TIMESTAMPTZ NOT NULL, device_id TEXT NOT NULL, seq INT,
  soil_moisture_pct REAL, soil_raw INT, temp_c REAL, humidity_pct REAL, light_lux REAL, pump_on BOOLEAN);
SELECT create_hypertable('readings', 'time');
CREATE INDEX ON readings (device_id, time DESC);
CREATE TABLE pump_commands (
  id UUID PRIMARY KEY, plant_id TEXT NOT NULL REFERENCES plants(id), device_id TEXT NOT NULL,
  action TEXT NOT NULL, duration_s INT, source TEXT NOT NULL DEFAULT 'app',
  status TEXT NOT NULL, reason TEXT, stop_reason TEXT, ran_s INT,
  requested_at TIMESTAMPTZ NOT NULL DEFAULT now(), acked_at TIMESTAMPTZ, done_at TIMESTAMPTZ);
CREATE TABLE diagnoses (
  id UUID PRIMARY KEY, plant_id TEXT NOT NULL REFERENCES plants(id),
  created_at TIMESTAMPTZ NOT NULL DEFAULT now(), label TEXT NOT NULL, confidence REAL NOT NULL,
  uncertain BOOLEAN NOT NULL, top_k JSONB NOT NULL, model_version TEXT NOT NULL,
  inference_ms REAL, image_path TEXT);
CREATE TABLE alerts (
  id BIGSERIAL PRIMARY KEY, plant_id TEXT NOT NULL REFERENCES plants(id), kind TEXT NOT NULL,
  message TEXT NOT NULL, created_at TIMESTAMPTZ NOT NULL DEFAULT now(), resolved_at TIMESTAMPTZ);
