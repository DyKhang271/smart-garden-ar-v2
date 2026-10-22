import asyncio
import json
from pathlib import Path
import sys
from types import SimpleNamespace

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from common import stats
from telemetry_to_ws import join
import esp32_telemetry_latency as esp32
from simulator.device import Device


def test_nearest_rank_and_reject_unusable_measurements():
    assert stats(list(range(1, 101))) == dict(n=100, median=50.5, p95=95, min=1, max=100)
    for values in ([], [-1], [float('nan')], [float('inf')]):
        with pytest.raises(ValueError):
            stats(values)


def test_join_uses_seq_and_publish_start_not_file_order_or_publish_completion():
    published = [dict(device_id='esp32-02', seq=2, publish_start_ns=10_000_000,
                      publish_end_ns=14_000_000),
                 dict(device_id='esp32-02', seq=1, publish_start_ns=1_000_000,
                      publish_end_ns=2_000_000)]
    rows = join(published, {1: 4_000_000, 2: 12_000_000})
    assert [r['latency_ms'] for r in rows] == [3, 2]
    # WS may arrive before await publish resumes: publish_end is not origin.
    with pytest.raises(ValueError):
        join(published * 2, {1: 4_000_000})
    with pytest.raises(KeyError):
        join(published, {3: 4_000_000})
    with pytest.raises(ValueError):
        join(published, {1: 0})


def test_publish_sidecar_keeps_mqtt_payload_unchanged_and_no_secret(tmp_path):
    async def probe():
        path = tmp_path / 'publish.jsonl'
        d = Device('esp32-02', 'private-do-not-log', publish_log=path)
        sent = []
        async def publish(*args, **kwargs):
            sent.append((args, kwargs))
        task = asyncio.create_task(d.heartbeat(SimpleNamespace(publish=publish)))
        while not path.exists():
            await asyncio.sleep(0)
        task.cancel()
        await asyncio.gather(task, return_exceptions=True)
        payload = json.loads(sent[0][0][1])
        assert set(payload) == {'ts', 'seq', 'soil_moisture_pct', 'soil_raw', 'temp_c',
                                'humidity_pct', 'light_lux', 'pump_on', 'fw'}
        row = json.loads(path.read_text())
        assert row['seq'] == payload['seq'] == 0
        assert row['device_id'] == 'esp32-02'
        assert row['publish_end_ns'] >= row['publish_start_ns'] > 0
        assert 'private-do-not-log' not in path.read_text()
    asyncio.run(probe())


def test_failed_publish_not_logged_as_success(tmp_path):
    async def probe():
        path = tmp_path / 'publish.jsonl'
        d = Device('esp32-02', 'private', publish_log=path)
        async def publish(*args, **kwargs):
            raise RuntimeError('failure')
        with pytest.raises(RuntimeError):
            await d.heartbeat(SimpleNamespace(publish=publish))
        assert not path.exists() and d.seq == 0
    asyncio.run(probe())


def test_esp32_serial_line_only_counts_published_telemetry():
    assert esp32.parse_sent('[I] telemetry seq=27 temp_c=23.4 humidity_pct=59.0 mqtt=sent') == 27
    assert esp32.parse_sent('[I] telemetry seq=3 temp_c=nan humidity_pct=nan mqtt=not-connected') is None
    assert esp32.parse_sent('[ 7418][E][WiFiMulti.cpp:191] run(): [WIFI] no matching wifi found!') is None


def test_esp32_join_drops_ws_frames_without_serial_and_uses_seq():
    rows = esp32.join({5: 1_000_000, 6: 11_000_000}, {6: 31_000_000, 5: 13_000_000, 9: 99_000_000})
    assert [(r['seq'], r['ws_minus_serial_ms']) for r in rows] == [(5, 12.0), (6, 20.0)]
    with pytest.raises(ValueError):
        esp32.join({1: 0}, {2: 5})


def test_esp32_offset_keeps_negative_samples_instead_of_failing():
    rows = esp32.join({1: 10_000_000, 2: 20_000_000}, {1: 7_000_000, 2: 25_000_000})
    summary = esp32.offset_stats([r['ws_minus_serial_ms'] for r in rows])
    assert summary['negative'] == 1 and summary['min'] == -3.0 and summary['max'] == 5.0
