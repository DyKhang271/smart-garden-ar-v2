"""Validate synthetic JSON emitted by the native test binary, not hardware."""
import json
from pathlib import Path
import subprocess
import sys

root = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(root / 'scripts'))
from validate_contracts import validators, validate  # noqa: E402

binary = root / 'firmware/.pio/build/native/program'
if sys.platform == 'win32':
    binary = binary.with_suffix('.exe')
if len(sys.argv) == 3 and sys.argv[1] == '--log':
    output = Path(sys.argv[2]).read_text(encoding='utf-8')
else:
    output = subprocess.run([str(binary)], capture_output=True, text=True, check=True).stdout
checks = validators()
count = 0
for line in output.splitlines():
    if not line.startswith('SAMPLE '):
        continue
    _, name, raw = line.split(' ', 2)
    validate(name, json.loads(raw), checks)
    count += 1
if count != 6:
    raise SystemExit(f'Expected6 emitted samples, got{count}; run pio test -e native -f test_payload first')
print(f'PASS: {count} synthetic native payloads schema+semantic validated (NOT device data)')
