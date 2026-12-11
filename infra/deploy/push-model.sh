#!/usr/bin/env bash
# Push the current four-class diagnosis model to the VPS and restart model-server.
# Usage: bash infra/deploy/push-model.sh garden@vps.example.com [/opt/smart-garden]
set -euo pipefail
target="${1:?usage: push-model.sh user@host [remote_repo]}"
remote="${2:-/opt/smart-garden}"
root="$(cd "$(dirname "$0")/../.." && pwd)"
model_dir="ml/artifacts/disease-mobile-a"
# Quote the repository location for the remote login shell.
printf -v remote_dir '%q' "$remote"
ssh "$target" "cd $remote_dir && mkdir -p $model_dir"
scp -r "$root/$model_dir/." "$target:$remote/$model_dir/"
# A bind-mounted model is loaded at startup. Recreate to reload updated files and check health.
ssh "$target" "cd $remote_dir && docker compose --env-file infra/.env -f infra/docker-compose.yml -f infra/docker-compose.prod.yml up -d --force-recreate --wait --no-deps model-server"
