"""Resolve the API database for backup and maintenance without exposing credentials."""

import json
from pathlib import Path
import re
import subprocess
from urllib.parse import unquote, urlsplit


INFRA = Path(__file__).resolve().parents[1]
COMPOSE = ('docker', 'compose', '--env-file', str(INFRA / '.env'), '-f', str(INFRA / 'docker-compose.yml'))
DATABASE_NAME = re.compile(r'[a-z_][a-z0-9_]{0,62}')


def database_name(value):
    if not DATABASE_NAME.fullmatch(value) or value in ('postgres', 'template0', 'template1'):
        raise ValueError('unsupported database name')
    return value


def api_database(url):
    parsed = urlsplit(url)
    if parsed.scheme != 'postgresql+asyncpg' or parsed.hostname != 'db' or parsed.port not in (None, 5432):
        raise ValueError('DATABASE_URL must use the Compose db service on port 5432')
    if parsed.query or parsed.fragment or not parsed.path.startswith('/') or parsed.username is None:
        raise ValueError('unsupported DATABASE_URL')
    return database_name(unquote(parsed.path[1:], errors='strict'))


def output(command):
    return subprocess.check_output(command, text=True, encoding='utf-8', stderr=subprocess.PIPE).strip()


def targets(compose=COMPOSE):
    services = json.loads(output([*compose, 'config', '--format', 'json']))['services']
    active = api_database(services['api']['environment']['DATABASE_URL'])
    initial = database_name(output([*compose, 'exec', '-T', 'db', 'sh', '-c', 'printf "%s" "$POSTGRES_DB"']))
    api = output([*compose, 'ps', '--status', 'running', '-q', 'api'])
    if api:
        running_url = output([*compose, 'exec', '-T', 'api', 'sh', '-c', 'printf "%s" "$DATABASE_URL"'])
        if api_database(running_url) != active:
            raise ValueError('running API database differs from Compose configuration')
    return active, initial


if __name__ == '__main__':
    try:
        active, initial = targets()
    except (subprocess.SubprocessError, OSError, KeyError, ValueError, TypeError, AttributeError):
        raise SystemExit('Cannot verify the active and initial Compose databases') from None
    print(active, initial)
