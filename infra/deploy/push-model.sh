#!/usr/bin/env bash
# Push the release ONNX model directory to the VPS and restart model-server.
# Usage: bash infra/deploy/push-model.sh garden@vps.example.com [/opt/smart-garden]
set -euo pipefail
target="${1:?usage: push-model.sh user@host [remote_repo]}"
remote="${2:-/opt/smart-garden}"
root="$(cd "$(dirname "$0")/../.." && pwd)"
scp -r "$root/ml/artifacts/release/." "$target:$remote/ml/artifacts/release/"
ssh "$target" "cd $remote && docker compose --env-file infra/.env -f infra/docker-compose.yml -f infra/docker-compose.prod.yml up -d --wait model-server"
