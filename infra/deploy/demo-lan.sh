#!/usr/bin/env bash
# Phương án B (ADR-004): run the whole stack on this laptop for a hotspot demo, then smoke-test it.
# Prerequisites: Windows Mobile hotspot ON, 2.4 GHz, Power saving OFF (laptop IP 192.168.137.1).
# Usage (Git Bash, repo root): bash infra/deploy/demo-lan.sh [--sim]
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$root"
py="${PYTHON:-python}"; [ -x .venv/Scripts/python ] && py=.venv/Scripts/python
host="${DEMO_HOST:-192.168.137.1}"
"$py" infra/deploy/check_env.py
compose=(docker compose --env-file infra/.env -f infra/docker-compose.yml)
"${compose[@]}" up -d --build --wait mosquitto db api model-server
if [ "${1:-}" = "--sim" ]; then "${compose[@]}" --profile sim up -d --build simulator; fi
api_port="$(grep -E '^API_PUBLISHED_PORT=' infra/.env | cut -d= -f2-)"
mqtt_port="$(grep -E '^MQTT_PUBLISHED_PORT=' infra/.env | cut -d= -f2-)"
"$py" infra/deploy/smoke_test.py --api "http://$host:${api_port:-8000}" --mqtt-host "$host" --mqtt-port "${mqtt_port:-1883}"
if [ -f infra/mosquitto/certs/ca.crt ]; then
  tls_port="$(grep -E '^MQTT_TLS_PUBLISHED_PORT=' infra/.env | cut -d= -f2- || true)"
  "$py" infra/deploy/smoke_test.py --api "http://$host:${api_port:-8000}" --mqtt-host "$host" --mqtt-port "${tls_port:-8883}" \
    --tls-ca infra/mosquitto/certs/ca.crt
fi
echo "App: Cài đặt -> URL http://$host:${api_port:-8000}, API key = API_KEY trong infra/.env, tắt Dữ liệu mẫu."
