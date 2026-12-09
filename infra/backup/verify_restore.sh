#!/usr/bin/env bash
# Phase 11 DoD: real backup -> restore into a scratch DB -> compare per-table row counts -> drop scratch.
# Rows written between dump and count (live telemetry) are excluded by counting only up to the dump time.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
infra="$(cd "$here/.." && pwd)"
compose=(docker compose --env-file "$infra/.env" -f "$infra/docker-compose.yml")
scratch=smartgarden_restore_check
source "$here/database_target.sh"
targets="$(database_targets)"
read -r live initial <<< "$targets"
[[ "$scratch" != "$live" && "$scratch" != "$initial" ]] || { echo "scratch DB overlaps a protected database" >&2; exit 2; }
cutoff="$(date -u +%Y-%m-%dT%H:%M:%SZ)"
sleep 1
dump="$("$here/backup.sh" | awk '/^backup /{print $2}')"
"$here/restore.sh" "$dump" "$scratch" >/dev/null
count_sql="SELECT 'plants', count(*) FROM plants
UNION ALL SELECT 'readings<=cutoff', count(*) FROM readings WHERE time <= '$cutoff'
UNION ALL SELECT 'pump_commands<=cutoff', count(*) FROM pump_commands WHERE requested_at <= '$cutoff'
UNION ALL SELECT 'diagnoses<=cutoff', count(*) FROM diagnoses WHERE created_at <= '$cutoff'
UNION ALL SELECT 'alerts<=cutoff', count(*) FROM alerts WHERE created_at <= '$cutoff'
ORDER BY 1;"
count() { "${compose[@]}" exec -T db sh -c 'exec psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$1" -At -F " "' sh "$1" <<< "$count_sql"; }
a="$(count "$live")"; b="$(count "$scratch")"
echo "dump: $dump"; echo "cutoff: $cutoff"
paste <(echo "$a") <(echo "$b") | awk '{printf "%-24s live=%-8s restored=%-8s %s\n", $1, $2, $4, ($2==$4?"OK":"MISMATCH")}'
"${compose[@]}" exec -T db sh -c 'exec psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d postgres -q' <<< "DROP DATABASE $scratch;"
[ "$a" = "$b" ] && echo "RESTORE_VERIFY: PASS" || { echo "RESTORE_VERIFY: FAIL"; exit 1; }
