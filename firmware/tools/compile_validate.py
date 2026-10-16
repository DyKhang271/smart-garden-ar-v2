"""Compile adapter with fake credentials in ignored .pio; never upload anything."""
from pathlib import Path
import subprocess
import sys

root = Path(__file__).resolve().parents[1]
generated = root / '.pio'
generated.mkdir(exist_ok=True)
header = generated / 'compile_validation.h'
header.write_text('''#pragma once
#define FIRMWARE_COMPILE_VALIDATION 1
#define WIFI_SSID_1 "compile-only-no-network"
#define WIFI_PASS_1 "compile-only-not-a-secret"
#define WIFI_SSID_2 "compile-only-no-hotspot"
#define WIFI_PASS_2 "compile-only-not-a-secret"
#define MQTT_HOST "192.0.2.1"
#define MQTT_PORT 1884
#define MQTT_USER "esp32-01"
#define MQTT_PASS "compile-only-not-a-secret"
#define DEVICE_ID "esp32-01"
''', encoding='utf-8')
ini = generated / 'compile-validation.ini'
ini.write_text((root / 'platformio.ini').read_text(encoding='utf-8') + '''
[env:compile_validation]
extends = env:esp32dev
build_flags = ${env.build_flags} -include .pio/compile_validation.h

[env:compile_validation_dht]
extends = env:compile_validation
build_flags = ${env:compile_validation.build_flags} -DUSE_DHT22=1 -DRELAY_ACTIVE_LOW=1
''', encoding='utf-8')
target = 'compile_validation_dht' if '--dht' in sys.argv[1:] else 'compile_validation'
raise SystemExit(subprocess.call([sys.executable, '-m', 'platformio', 'run',
    '--project-dir', str(root), '--project-conf', str(ini), '-e', target], cwd=root))
