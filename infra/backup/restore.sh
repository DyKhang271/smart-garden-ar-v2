#!/usr/bin/env bash
# Restore a backup.sh dump into TARGET_DB (default: a scratch DB, never the live one unless asked).
# Usage: infra/backup/restore.sh <dump> [target_db]      e.g. target_db=smartgarden_restore_check
# Restoring over the live DB: stop api first, pass the live DB name and FORCE_LIVE=1.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
infra="$(cd "$here/.." && pwd)"
dump="${1:?usage: restore.sh <dump> [target_db]}"
target="${2:-smartgarden_restore_check}"
[[ -f "$dump" && -r "$dump" ]] || { echo "backup archive is not a readable file" >&2; exit 2; }
compose=(docker compose --env-file "$infra/.env" -f "$infra/docker-compose.yml")
[[ "$target" =~ ^[a-z_][a-z0-9_]{0,62}$ && "$target" != postgres && "$target" != template0 && "$target" != template1 ]] || { echo "invalid target db name" >&2; exit 2; }
source "$here/database_target.sh"
targets="$(database_targets)" || exit 2
read -r live initial <<< "$targets"
if [[ "$target" = "$live" || "$target" = "$initial" ]]; then
  running_api="$("${compose[@]}" ps --status running -q api)" || exit 2
  restarting_api="$("${compose[@]}" ps --status restarting -q api)" || exit 2
  if [[ "${FORCE_LIVE:-0}" != 1 || -n "$running_api$restarting_api" ]]; then
    echo "refusing to overwrite active or initial DB without FORCE_LIVE=1 and a stopped API" >&2
    exit 2
  fi
fi
psql_admin() { "${compose[@]}" exec -T db sh -c "exec psql -v ON_ERROR_STOP=1 -U \"\$POSTGRES_USER\" -d postgres -q $*"; }
psql_target() { "${compose[@]}" exec -T db sh -c "exec psql -v ON_ERROR_STOP=1 -U \"\$POSTGRES_USER\" -d $target -q $*"; }
psql_admin <<SQL
DROP DATABASE IF EXISTS $target;
CREATE DATABASE $target;
SQL
# TimescaleDB: restore hypertables between pre/post hooks (docs: "Backup and restore").
psql_target <<'SQL'
CREATE EXTENSION IF NOT EXISTS timescaledb;
SELECT timescaledb_pre_restore();
SQL
# Fail on the first error (review PR22-02): a restore that did not fully succeed must never print success.
"${compose[@]}" exec -T db sh -c "exec pg_restore -U \"\$POSTGRES_USER\" -d $target --no-owner --exit-on-error" < "$dump"
psql_target <<'SQL'
SELECT timescaledb_post_restore();
SQL
echo "restored $dump into $target"
