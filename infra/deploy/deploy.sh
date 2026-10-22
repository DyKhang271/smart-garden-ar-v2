#!/usr/bin/env bash
# Phương án A (VPS): update + rebuild + wait healthy + smoke test. Run as the deploy user in the repo on the VPS.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$root"
git pull --ff-only
python3 infra/deploy/check_env.py API_DOMAIN ACME_EMAIL
compose=(docker compose --env-file infra/.env -f infra/docker-compose.yml -f infra/docker-compose.prod.yml)
"${compose[@]}" up -d --build --wait
"${compose[@]}" --profile sim up -d --build simulator   # plant-02 always has data on the VPS
domain="$(grep -E '^API_DOMAIN=' infra/.env | cut -d= -f2-)"
python3 infra/deploy/smoke_test.py --api "https://$domain" --mqtt-host "$domain" --mqtt-port 8883 --tls-system
