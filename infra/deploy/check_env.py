"""Fail if infra/.env misses a key from infra/.env.example or still has a 'change-me' placeholder. Prints names only."""
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]


def keys(path):
    pairs = {}
    for line in Path(path).read_text(encoding='utf-8').splitlines():
        if '=' in line and not line.lstrip().startswith('#'):
            k, v = line.split('=', 1)
            pairs[k.strip()] = v.strip()
    return pairs


def main(extra=()):
    example, env = keys(ROOT / 'infra/.env.example'), keys(ROOT / 'infra/.env')
    missing = sorted(set(example) - set(env))
    placeholder = sorted(k for k, v in env.items() if 'change-me' in v)
    for name in extra:
        if not env.get(name):
            missing.append(name)
    if missing or placeholder:
        print('ENV FAIL missing=' + ','.join(missing) + ' placeholder=' + ','.join(placeholder))
        return 1
    print(f'ENV OK ({len(env)} keys)')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
