"""Portable equivalent of Make targets; requires only Python + Docker Compose."""
import argparse
from pathlib import Path
import secrets
import subprocess

from backup.database_target import targets

INFRA = Path(__file__).resolve().parent
COMPOSE = ['docker', 'compose', '--env-file', str(INFRA / '.env'), '-f', str(INFRA / 'docker-compose.yml')]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('action', choices=['init', 'passwd', 'up', 'down', 'logs', 'sim', 'psql', 'mqtt-sub', 'ps'])
    args = parser.parse_args()
    if args.action == 'init':
        target = INFRA / '.env'
        if target.exists():
            raise SystemExit('infra/.env already exists; left unchanged')
        db, backend, first, second, api = [secrets.token_hex(24) for _ in range(5)]
        content = (INFRA / '.env.example').read_text(encoding='utf-8')
        content = content.replace('POSTGRES_PASSWORD=change-me', f'POSTGRES_PASSWORD={db}')
        content = content.replace('sg:change-me@db', f'sg:{db}@db')
        content = content.replace('MQTT_BACKEND_PASSWORD=change-me', f'MQTT_BACKEND_PASSWORD={backend}')
        content = content.replace('esp32-01:change-me,esp32-02:change-me', f'esp32-01:{first},esp32-02:{second}')
        target.write_text(content.replace('API_KEY=change-me', f'API_KEY={api}'), encoding='utf-8')
        print('Created ignored infra/.env with random credentials (not printed).')
        return
    commands = {
        'passwd': ['--profile', 'tools', 'run', '--rm', 'passwd'],
        'up': ['up', '-d', '--build', '--wait', 'mosquitto', 'db', 'api', 'model-server'],
        'down': ['--profile', 'sim', 'down'],  # preserve volumes
        'logs': ['logs', '-f'], 'ps': ['--profile', 'sim', 'ps'],
        'sim': ['--profile', 'sim', 'up', '-d', '--build', 'simulator'],
        'mqtt-sub': ['exec', 'mosquitto', 'sh', '-c', 'exec mosquitto_sub -h localhost -u "$MQTT_BACKEND_USER" -P "$MQTT_BACKEND_PASSWORD" -t "sg/v1/#" -v'],
    }
    if args.action == 'psql':
        try:
            active, _ = targets(COMPOSE)
        except (subprocess.SubprocessError, OSError, KeyError, ValueError, TypeError, AttributeError):
            raise SystemExit('Cannot verify the active and initial Compose databases') from None
        commands['psql'] = ['exec', 'db', 'sh', '-c', 'exec psql -U "$POSTGRES_USER" -d "$1"', 'sh', active]
    raise SystemExit(subprocess.call(COMPOSE + commands[args.action]))


if __name__ == '__main__':
    main()
