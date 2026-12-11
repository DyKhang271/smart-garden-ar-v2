#!/usr/bin/env bash
# Daily DB backup: pg_dump custom format (compressed) from the db container, keep the newest 7.
# Cron on the VPS (Phase 12): 15 3 * * * /opt/smart-garden/infra/backup/backup.sh >> /var/log/sg-backup.log 2>&1
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
infra="$(cd "$here/.." && pwd)"
out="${BACKUP_DIR:-$here/dumps}"
keep="${BACKUP_KEEP:-7}"
compose=(docker compose --env-file "$infra/.env" -f "$infra/docker-compose.yml")
source "$here/database_target.sh"
targets="$(database_targets)"
read -r live _ <<< "$targets"
mkdir -p "$out"
stamp="$(date -u +%Y%m%dT%H%M%SZ)"
file="$out/smartgarden-$stamp.dump"
# Credentials stay inside the container environment; nothing secret is passed on the command line.
"${compose[@]}" exec -T db sh -c 'exec pg_dump -U "$POSTGRES_USER" -d "$1" -Fc -Z 6' sh "$live" > "$file.partial"
mv "$file.partial" "$file"
echo "backup $file $(wc -c < "$file") bytes"
ls -1t "$out"/smartgarden-*.dump | tail -n +"$((keep + 1))" | while read -r old; do rm -f -- "$old"; echo "rotated $old"; done
