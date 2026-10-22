"""Real ESP32 telemetry -> WS reading latency, joined by seq against the USB serial log."""
import argparse
import asyncio
import math
import re
import statistics
import threading
import time

from common import api, config, event, fresh, main, write_csv, write_json, ws

# Firmware prints this line right after PubSubClient.publish() returned true.
SENT = re.compile(r'\[I\] telemetry seq=(\d+) .*mqtt=sent')


def parse_sent(line):
    match = SENT.search(line)
    return int(match.group(1)) if match else None


def join(serial_ns, ws_ns):
    rows = [dict(device_id='esp32-01', seq=seq, serial_ns=serial_ns[seq], ws_receive_ns=at,
                 ws_minus_serial_ms=(at - serial_ns[seq]) / 1e6)
            for seq, at in sorted(ws_ns.items()) if seq in serial_ns]
    if not rows:
        raise ValueError('No joined ESP32 samples')
    return rows


def offset_stats(values):
    """Like common.stats but signed: WS may legitimately beat the serial line (negative offset)."""
    values = sorted(values)
    if not values or not all(math.isfinite(v) for v in values):
        raise ValueError('Missing or invalid offset samples')
    return dict(n=len(values), median=statistics.median(values), p95=values[math.ceil(.95 * len(values)) - 1],
                min=values[0], max=values[-1], negative=sum(v < 0 for v in values))


def read_serial(port, sink, stop):
    import serial
    s = serial.Serial()
    s.port, s.baudrate, s.timeout = port, 115200, 0.2
    s.dtr = s.rts = False  # never reset the board or pull IO0
    s.open()
    try:
        buffer = b''
        while not stop.is_set():
            # read(n) with n > available blocks until the 0.2 s timeout and skews the stamp; read what arrived.
            buffer += s.read(s.in_waiting or 1)
            at = time.perf_counter_ns()
            *lines, buffer = buffer.split(b'\n')
            for line in lines:
                seq = parse_sent(line.decode('utf-8', 'replace'))
                if seq is not None:
                    sink.setdefault(seq, at)
    finally:
        s.close()


async def run(args):
    out = fresh(args.output)
    cfg = config()
    serial_ns, ws_ns, stop = {}, {}, threading.Event()
    reader = threading.Thread(target=read_serial, args=(args.port, serial_ns, stop), daemon=True)
    async with api(cfg) as client, ws(cfg) as sock:
        plant = (await client.get('/api/v1/plants/plant-01')).json()
        assert plant['device_id'] == 'esp32-01' and plant['device_online'], 'ESP32 must be online first'
        reader.start()
        try:
            async with asyncio.timeout(args.n * 10 * 2 + 60):
                while len([s for s in ws_ns if s in serial_ns]) < args.n:
                    assert reader.is_alive(), 'serial reader thread died (pyserial missing or COM port busy)'
                    e, at = await event(sock, lambda e: e.get('type') == 'reading' and e.get('plant_id') == 'plant-01', 60)
                    ws_ns.setdefault(e['latest']['seq'], at)
                    print('esp32 telemetry samples', len([s for s in ws_ns if s in serial_ns]), flush=True)
        finally:
            stop.set()
            reader.join(timeout=2)
    rows = join(serial_ns, ws_ns)
    write_csv(out / 'esp32_telemetry.csv', rows)
    summary = dict(unit='ms', quantity='WS receive minus USB-serial line receive, same PC clock',
                   publisher='real ESP32 esp32-01 over Windows hotspot 2.4GHz WPA2',
                   meaning='serial line is printed after publish() returned and then crosses UART (~6.5 ms/line at '
                           '115200) + CH340 USB buffering. Negative = WS frame beat the serial line, i.e. the '
                           'WiFi->broker->backend->WS path is faster than the serial path. This is NOT a one-way '
                           'latency; real-hardware round trip is measured by esp32 pump accept latency.',
                   serial_lines=len(serial_ns), ws_readings=len(ws_ns),
                   statistics=offset_stats([r['ws_minus_serial_ms'] for r in rows]))
    write_json(out / 'summary.json', summary)
    print(summary, flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--output', required=True)
    p.add_argument('--port', default='COM9')
    p.add_argument('--n', type=int, default=100)
    args = p.parse_args()
    if args.n < 100:
        p.error('n >= 100 required')
    main(run(args))
