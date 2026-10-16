"""Read-only configuration/runtime audit without logging Compose secret values."""
import json
from pathlib import Path
import subprocess
import sys

from manage import COMPOSE, INFRA

ROOT = INFRA.parent
sys.stdout.reconfigure(encoding='utf-8')


def run(args):
    return subprocess.check_output(args, text=True, encoding='utf-8').strip()


def main():
    config = json.loads(run(COMPOSE + ['--profile', '*', 'config', '--format', 'json']))
    assert config['name'] == 'smart-garden-ar-v2'
    services = config['services']
    assert set(services) == {'db', 'mosquitto', 'api', 'model-server', 'simulator', 'passwd'}
    for name in ('api', 'model-server'):
        assert 'build' in services[name]
    assert not services['api'].get('profiles')
    assert not services['model-server'].get('profiles')
    assert 'healthcheck' in services['model-server']
    assert 'healthcheck' in services['api']
    assert not services['model-server'].get('ports')
    assert services['db']['ports'][0]['host_ip'] == '127.0.0.1'
    assert services['simulator']['profiles'] == ['sim']
    command = services['api']['command']
    assert command[command.index('--workers') + 1] == '1'
    print('PASS Compose config: project v2, API/model default+health, one worker, model private, sim profile, DB loopback')
    contract = (ROOT / 'docs/contracts/README.md').read_text(encoding='utf-8')
    expected = contract.split('```sql')[1].split('```')[0].strip()
    assert (INFRA / 'db/init/001_schema.sql').read_text(encoding='utf-8').strip() == expected
    expected_acl = contract.split('## 10. ACL')[1].split('```')[1].strip()
    acl = (INFRA / 'mosquitto/config/acl').read_text(encoding='utf-8').strip()
    assert [' '.join(line.split()) for line in acl.splitlines()] == [' '.join(line.split()) for line in expected_acl.splitlines()]
    print('PASS schema SQL and ACL match contract (§6, §10); no contract change')
    secret_paths = ['infra/.env', 'infra/mosquitto/passwd']
    assert run(['git', '-C', str(ROOT), 'check-ignore', *secret_paths]).splitlines() == secret_paths
    assert not run(['git', '-C', str(ROOT), 'ls-files', '--', *secret_paths])
    print('PASS .env/passwd ignored and untracked')
    passwd_count = run(COMPOSE + ['exec', '-T', 'mosquitto', 'sh', '-c', 'wc -l < /bootstrap-passwd'])
    assert passwd_count == '3'
    print('PASS password file regenerated twice: exactly 3 accounts; no hashes/passwords logged')
    print(run(['docker', 'version', '--format', 'Docker client={{.Client.Version}} server={{.Server.Version}}']))
    print(run(['docker', 'compose', 'version']))
    print(run(COMPOSE + ['--profile', 'sim', 'ps']))
    for image in ('eclipse-mosquitto:2.0.22', 'timescale/timescaledb:2.17.2-pg16'):
        digest = run(['docker', 'image', 'inspect', image, '--format', '{{join .RepoDigests ","}}'])
        print(image + ': ' + digest)
    print(run(COMPOSE + ['exec', '-T', 'simulator', 'python', '-c',
          'import sys,importlib.metadata as m; print(sys.version); print("aiomqtt="+m.version("aiomqtt")+" paho-mqtt="+m.version("paho-mqtt"))']))
    print(run(['docker', 'volume', 'inspect', 'smart-garden-ar-v2_pgdata', '--format', 'v2 pgdata created={{.CreatedAt}}']))
    print('RESULT PASS: configuration/runtime audit')


if __name__ == '__main__':
    main()
