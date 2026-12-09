"""Offline shell regressions: every external command is replaced inside a temporary fixture."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
BASH = shutil.which('bash') or ('C:/Program Files/Git/bin/bash.exe' if os.name == 'nt' else None)


def shell_path(path):
    value = Path(path).resolve().as_posix()
    return '/' + value[0].lower() + value[2:] if os.name == 'nt' else value


@unittest.skipUnless(BASH and Path(BASH).is_file(), 'bash is required for shell regressions')
class OperationalScriptTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.bin = self.root / 'fakebin'
        self.bin.mkdir()
        (self.root / 'infra/backup').mkdir(parents=True)
        (self.root / 'infra/deploy').mkdir(parents=True)
        for relative in ('infra/backup/backup.sh', 'infra/backup/database_target.py',
                         'infra/backup/database_target.sh',
                         'infra/backup/restore.sh', 'infra/backup/verify_restore.sh',
                         'infra/deploy/demo-lan.sh', 'infra/deploy/deploy.sh'):
            shutil.copyfile(ROOT / relative, self.root / relative)
        (self.root / 'infra/.env').write_text(
            'POSTGRES_DB=live_db\nAPI_PUBLISHED_PORT=8002\nMQTT_PUBLISHED_PORT=1884\n'
            'MQTT_TLS_PUBLISHED_PORT=9883\nAPI_DOMAIN=api.example.test\n', encoding='utf-8')
        self.log = self.root / 'commands.txt'
        self.env = dict(os.environ, TEST_LOG=shell_path(self.log), PYTHON='python3',
                        TEST_NATIVE_PYTHON=shell_path(sys.executable), TEST_BASH=BASH,
                        TEST_FAKE_DOCKER=str(self.bin / 'docker'))
        (self.root / 'infra/backup/run-resolver-test.py').write_text('''
import os
import runpy
import subprocess
import sys

check_output = subprocess.check_output

def invoke(command, **kwargs):
    if command[0] == 'docker':
        command = [os.environ['TEST_BASH'], os.environ['TEST_FAKE_DOCKER'], *command[1:]]
    return check_output(command, **kwargs)

subprocess.check_output = invoke
runpy.run_path(sys.argv[1], run_name='__main__')
''', encoding='utf-8')
        self.command('docker', '''
printf 'docker %s\n' "$*" >> "$TEST_LOG"
case "$*" in
  *"config --format json"*)
    printf '{"services":{"api":{"environment":{"DATABASE_URL":"%s"}}}}\n' \
      "${ACTIVE_DB_URL:-postgresql+asyncpg://garden:test%40key@db:5432/live_db}"
    ;;
  *"ps --status running -q api"*) printf '%s' "${RUNNING_API:-}" ;;
  *DATABASE_URL*) printf '%s' "${RUNNING_DB_URL:-postgresql+asyncpg://garden:test%40key@db:5432/live_db}" ;;
  *POSTGRES_DB*) printf 'live_db\n' ;;
  *pg_dump*) printf 'fake archive contents' ;;
  *pg_restore*) cat >/dev/null; exit "${RESTORE_FAILURE:-0}" ;;
  *psql*)
    sql="$(cat)"
    printf '%s\n' "$sql" >> "$TEST_LOG"
    if [[ "$sql" == *"SELECT 'plants'"* ]]; then
      if [ "${VERIFY_COUNT_FAILURE:-0}" = 1 ]; then
        echo 'ERROR: relation does not exist (fixture)' >&2
        [[ "$*" == *ON_ERROR_STOP=1* ]] && exit 39 || exit 0
      fi
      printf 'alerts<=cutoff 0\ndiagnoses<=cutoff 0\nplants 2\npump_commands<=cutoff 0\nreadings<=cutoff 0\n'
    fi
    ;;
esac
''')
        self.command('git', 'printf "git %s\\n" "$*" >> "$TEST_LOG"\n')
        self.command('python3', '''
printf 'python %s\n' "$*" >> "$TEST_LOG"
if [ "${1:-}" = -m ] && [ "${2:-}" = venv ]; then
  mkdir -p "$3/bin"
  cp "$0" "$3/bin/python"
fi
if [[ "${1:-}" == */database_target.py ]]; then
  exec "$TEST_NATIVE_PYTHON" "${1%/*}/run-resolver-test.py" "$@"
fi
if [ "${1:-}" = -c ]; then exec "$TEST_NATIVE_PYTHON" "$@"; fi
''')

    def command(self, name, source):
        path = self.bin / name
        path.write_text('#!/usr/bin/env bash\nset -euo pipefail\n' + source, encoding='utf-8')
        path.chmod(0o755)

    def run_script(self, relative, *args):
        return subprocess.run(
            [BASH, '-c', 'export PATH="$1:$PATH"; shift; exec bash "$@"', '--',
             shell_path(self.bin), shell_path(self.root / relative), *map(str, args)],
            cwd=self.root, env=self.env, text=True, capture_output=True, timeout=45)

    def test_restore_failure_propagates_without_success_or_post_hook(self):
        dump = self.root / 'backup.dump'
        dump.write_bytes(b'invalid archive')
        self.env['RESTORE_FAILURE'] = '37'
        result = self.run_script('infra/backup/restore.sh', shell_path(dump))
        self.assertEqual(37, result.returncode, result.stderr)
        self.assertNotIn('restored ', result.stdout)
        calls = self.log.read_text()
        self.assertIn('--exit-on-error', calls)
        self.assertIn('timescaledb_pre_restore()', calls)
        self.assertNotIn('timescaledb_post_restore()', calls)

    def test_restore_success_runs_post_hook_and_reports_success(self):
        dump = self.root / 'backup.dump'
        dump.write_bytes(b'fixture')
        result = self.run_script('infra/backup/restore.sh', shell_path(dump))
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn('restored ', result.stdout)
        self.assertIn('timescaledb_post_restore()', self.log.read_text())

    def test_missing_dump_is_rejected_before_database_mutation(self):
        result = self.run_script('infra/backup/restore.sh', shell_path(self.root / 'missing.dump'))
        self.assertNotEqual(0, result.returncode)
        self.assertFalse(self.log.exists(), 'no Docker/SQL before checking the archive can be read')

    def test_restore_live_guard_still_prevents_mutation(self):
        dump = self.root / 'backup.dump'
        dump.write_bytes(b'fixture')
        result = self.run_script('infra/backup/restore.sh', shell_path(dump), 'live_db')
        self.assertEqual(2, result.returncode)
        self.assertNotIn('DROP DATABASE', self.log.read_text() if self.log.exists() else '')

    def test_restore_live_guard_uses_container_db_when_env_is_quoted_or_changed(self):
        dump = self.root / 'backup.dump'
        dump.write_bytes(b'fixture')
        (self.root / 'infra/.env').write_text('POSTGRES_DB="different_db_after_restart"\n', encoding='utf-8')
        result = self.run_script('infra/backup/restore.sh', shell_path(dump), 'live_db')
        self.assertEqual(2, result.returncode, result.stdout + result.stderr)
        self.assertNotIn('DROP DATABASE', self.log.read_text() if self.log.exists() else '')

    def test_backup_uses_candidate_when_api_is_stopped(self):
        del self.env['PYTHON']  # VPS baseline has python3, with no explicit interpreter override.
        self.env['ACTIVE_DB_URL'] = 'postgresql+asyncpg://garden:private%40key@db:5432/sg_candidate_%31'
        result = self.run_script('infra/backup/backup.sh')
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn('sh sg_candidate_1', self.log.read_text())
        self.assertNotIn('private', result.stdout + result.stderr + self.log.read_text())

    def test_restore_guards_active_candidate_and_original(self):
        dump = self.root / 'backup.dump'
        dump.write_bytes(b'fixture')
        self.env['ACTIVE_DB_URL'] = 'postgresql+asyncpg://garden:test@db/sg_candidate_1'
        for database in ('live_db', 'sg_candidate_1'):
            result = self.run_script('infra/backup/restore.sh', shell_path(dump), database)
            self.assertEqual(2, result.returncode, result.stderr)
        self.assertNotIn('DROP DATABASE', self.log.read_text())

    def test_invalid_url_fails_closed_without_exposing_credentials(self):
        dump = self.root / 'backup.dump'
        dump.write_bytes(b'fixture')
        for url in (
            'postgresql+asyncpg://garden:private@wrong-host:5432/live_db',
            'postgresql+asyncpg://garden:private@db:6543/live_db',
            'postgresql+asyncpg://garden:private@db:5432/live_db%2Fother',
        ):
            self.env['ACTIVE_DB_URL'] = url
            result = self.run_script('infra/backup/restore.sh', shell_path(dump), 'scratch')
            self.assertEqual(2, result.returncode, result.stderr)
            self.assertNotIn('private', result.stdout + result.stderr)
        self.assertNotIn('DROP DATABASE', self.log.read_text())

    def test_backup_fails_on_running_api_config_drift(self):
        self.env['RUNNING_API'] = 'container-id'
        self.env['ACTIVE_DB_URL'] = 'postgresql+asyncpg://garden:test@db/sg_candidate_1'
        result = self.run_script('infra/backup/backup.sh')
        self.assertNotEqual(0, result.returncode)
        self.assertIn('Cannot verify the active and initial Compose databases', result.stderr)
        self.assertNotIn('pg_dump', self.log.read_text())

    def test_force_restore_requires_protected_api_to_be_stopped(self):
        dump = self.root / 'backup.dump'
        dump.write_bytes(b'fixture')
        self.env.update(FORCE_LIVE='1', RUNNING_API='container-id')
        result = self.run_script('infra/backup/restore.sh', shell_path(dump), 'live_db')
        self.assertEqual(2, result.returncode)
        self.assertNotIn('DROP DATABASE', self.log.read_text())

    def test_verifier_rejects_scratch_when_it_is_the_active_database(self):
        self.env['ACTIVE_DB_URL'] = 'postgresql+asyncpg://garden:test@db/smartgarden_restore_check'
        result = self.run_script('infra/backup/verify_restore.sh')
        self.assertEqual(2, result.returncode)
        self.assertNotIn('pg_dump', self.log.read_text())
        self.assertNotIn('DROP DATABASE', self.log.read_text())

    def prepare_verify(self):
        # The verifier itself is real. Only dump/restore side effects and Docker are fixtures.
        for name, body in [('backup.sh', 'echo "backup fixture.dump 1 bytes"'), ('restore.sh', ':')]:
            path = self.root / 'infra/backup' / name
            path.write_text('#!/usr/bin/env bash\n' + body + '\n', encoding='utf-8')
            path.chmod(0o755)

    def test_restore_verifier_fails_when_count_query_errors(self):
        self.prepare_verify()
        self.env['VERIFY_COUNT_FAILURE'] = '1'
        result = self.run_script('infra/backup/verify_restore.sh')
        self.assertEqual(39, result.returncode,
                         result.stderr + result.stdout + (self.log.read_text() if self.log.exists() else ''))
        self.assertNotIn('RESTORE_VERIFY: PASS', result.stdout)
        self.assertNotIn('DROP DATABASE', self.log.read_text())

    def test_restore_verifier_success_compares_counts_and_cleans_scratch(self):
        self.prepare_verify()
        result = self.run_script('infra/backup/verify_restore.sh')
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn('RESTORE_VERIFY: PASS', result.stdout)
        self.assertIn('DROP DATABASE smartgarden_restore_check', self.log.read_text())

    def test_lan_tls_probe_uses_configured_published_port(self):
        cert = self.root / 'infra/mosquitto/certs/ca.crt'
        cert.parent.mkdir(parents=True)
        cert.write_text('fixture', encoding='utf-8')
        result = self.run_script('infra/deploy/demo-lan.sh')
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn('--mqtt-port 9883 --tls-ca', self.log.read_text())

    def test_vps_smoke_dependencies_use_isolated_venv_before_deploy(self):
        certs = self.root / 'infra/mosquitto/certs'
        certs.mkdir(parents=True)
        for name in ('ca.crt', 'server.crt', 'server.key'):
            (certs / name).write_text('test-only fixture')
        result = self.run_script('infra/deploy/deploy.sh')
        self.assertEqual(0, result.returncode, result.stderr)
        calls = self.log.read_text()
        self.assertIn('-m venv .venv', calls)
        self.assertIn('-m pip install -r infra/deploy/requirements-smoke.txt', calls)
        self.assertLess(calls.index('-m pip install'), calls.index('docker compose'))
        self.assertIn('smoke_test.py --api https://api.example.test', calls)


if __name__ == '__main__':
    unittest.main()
