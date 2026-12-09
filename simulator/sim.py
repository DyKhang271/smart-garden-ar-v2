import argparse
import asyncio
import logging
import math
import os
import re
import sys

try:
    from .device import Device
    from .scenarios import NAMES
except ImportError:
    from device import Device
    from scenarios import NAMES


def configuration(argv=None):
    parser = argparse.ArgumentParser(description='MQTT v1 simulator; device:scenario overrides default scenario')
    parser.add_argument('--devices', nargs='+', default=['esp32-02'])
    parser.add_argument('--scenario', choices=NAMES, default='normal')
    parser.add_argument('--interval', type=float, default=10)
    parser.add_argument('--publish-log', help='Append local JSONL timing sidecar; payload unchanged')
    parser.add_argument('--host', default=os.getenv('MQTT_HOST', 'localhost'))
    parser.add_argument('--port', type=int, default=int(os.getenv('MQTT_PORT', '1883')))
    parser.add_argument('--tls-ca', default=os.getenv('MQTT_TLS_CA') or None,
                        help='CA file: connect with TLS (use the 8883 listener port)')
    args = parser.parse_args(argv)
    if not math.isfinite(args.interval) or args.interval <= 0:
        parser.error('--interval must be a positive finite number')
    credentials = {}
    for pair in os.getenv('MQTT_DEVICE_CREDENTIALS', '').split(','):
        name, sep, password = pair.partition(':')
        if sep and password:
            credentials[name] = password
    specs = []
    seen = set()
    for spec in args.devices:
        name, sep, scenario = spec.partition(':')
        if not re.fullmatch(r'[a-z0-9-]{3,32}', name) or name in seen or name not in credentials:
            parser.error('Each device must be unique, valid and have MQTT_DEVICE_CREDENTIALS')
        scenario = scenario if sep else args.scenario
        if scenario not in NAMES:
            parser.error('Unknown per-device scenario')
        seen.add(name)
        specs.append((name, credentials[name], scenario))
    return args, specs


async def main(args, specs):
    async with asyncio.TaskGroup() as group:
        for name, password, scenario in specs:
            device = Device(name, password, scenario, args.interval, args.host, args.port,
                            int(os.getenv('PUMP_MAX_S', '30')), int(os.getenv('PUMP_COOLDOWN_S', '60')),
                            args.publish_log, args.tls_ca)
            group.create_task(device.run())


if __name__ == '__main__':
    logging.basicConfig(level=logging.INFO, format='%(asctime)s %(levelname)s %(message)s')
    if sys.platform == 'win32':
        asyncio.set_event_loop_policy(asyncio.WindowsSelectorEventLoopPolicy())
    args, specs = configuration()
    try:
        asyncio.run(main(args, specs))
    except KeyboardInterrupt:
        pass
