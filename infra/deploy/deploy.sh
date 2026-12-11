#!/usr/bin/env bash
# Phương án A (VPS): update + rebuild + wait healthy + smoke test. Run as the deploy user in the repo on the VPS.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$root"
git pull --ff-only
python3 infra/deploy/check_env.py API_DOMAIN ACME_EMAIL
# The public MQTT listener needs these host files before the broker starts.
for cert in ca.crt server.crt server.key; do
  if [ ! -s "infra/mosquitto/certs/$cert" ]; then
    printf 'Missing MQTT certificate file: infra/mosquitto/certs/%s\n' "$cert" >&2
    exit 1
  fi
done
# Bootstrap installs Python + venv support; keep smoke dependencies out of the system interpreter.
if [ ! -x .venv/bin/python ]; then python3 -m venv .venv; fi
.venv/bin/python -m pip install -r infra/deploy/requirements-smoke.txt
compose=(docker compose --env-file infra/.env -f infra/docker-compose.yml -f infra/docker-compose.prod.yml)
"${compose[@]}" up -d --build --wait
domain="$(grep -E '^API_DOMAIN=' infra/.env | cut -d= -f2-)"
.venv/bin/python infra/deploy/smoke_test.py --api "https://$domain" --mqtt-host "$domain" --mqtt-port 8883 --tls-system
