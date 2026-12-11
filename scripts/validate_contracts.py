"""Validate local Draft 2020-12 schemas, fixtures and v1 semantic invariants.

This is a contract oracle for synthetic examples, not backend runtime code.
All references resolve from an offline registry; network retrieval is disabled.
"""
import json
import sys
from datetime import datetime, timedelta, timezone
from pathlib import Path

from jsonschema import Draft202012Validator, FormatChecker
from referencing import Registry, Resource

ROOT = Path(__file__).resolve().parents[1]
CONTRACTS = ROOT / 'docs/contracts'
EXPECTED_LABELS = ['tomato_' + suffix for suffix in (
    'bacterial_spot', 'early_blight', 'late_blight', 'leaf_mold',
    'septoria_leaf_spot', 'spider_mites', 'target_spot',
    'yellow_leaf_curl_virus', 'mosaic_virus', 'healthy')]
PROFILES = [('soil', 'soil_moisture_pct', 40, 70, 20, .5),
            ('temp', 'temp_c', 18, 30, 8, .3), ('light', 'light_lux', 5000, 50000, 4000, .2)]


def load(path):
    return json.loads(path.read_text(encoding='utf-8'))


def instant(value):
    return datetime.fromisoformat(value)


def require(condition, message):
    if not condition:
        raise ValueError(message)


def health_oracle(reading, now, last_seen, diagnosis=None, lwt_offline=False):
    """Independent implementation of CONTRACTS §7 solely for fixture checking."""
    at = instant(reading['time'])
    hour = at.astimezone(timezone(timedelta(hours=7))).hour
    day = 6 <= hour < 18
    components, terms = {}, []
    for name, key, lo, hi, margin, weight in PROFILES:
        x = reading[key]
        if x is None or (name == 'light' and not day):
            components[name] = None
            continue
        score = max(0, 1 - max(lo - x, x - hi, 0) / margin)
        components[name] = score
        terms.append((score, weight))
    capped = bool(diagnosis and not diagnosis['uncertain'] and not diagnosis['label'].endswith('_healthy')
                  and 0 <= (instant(now) - instant(diagnosis['created_at'])).total_seconds() <= 86400)
    # Offline health is defined even when there are no components to normalize.
    if lwt_offline or (instant(now) - instant(last_seen)).total_seconds() > 45:
        return {'value': None, 'state': 'unknown', 'components': components, 'disease_capped': capped}
    # ADR-003/v1.1: online without any usable component is unknown too.
    if not terms:
        return {'value': None, 'state': 'unknown', 'components': components, 'disease_capped': capped}
    value = round(sum(s*w for s, w in terms) / sum(w for _, w in terms), 3)
    if capped:
        value = min(value, .6)
    state = 'healthy' if value >= .7 else 'warning' if value >= .4 else 'critical'
    return {'value': value, 'state': state, 'components': components, 'disease_capped': capped}


def check_prediction(value):
    top = value['top_k']
    require(len({x['label'] for x in top}) == 3, 'duplicate top_k labels')
    require(all(top[i]['p'] >= top[i+1]['p'] for i in range(2)), 'top_k is not descending')
    require(sum(x['p'] for x in top) <= 1 + 1e-9, 'top_k probability sum exceeds 1')
    require(value['label'] == top[0]['label'] and abs(value['confidence'] - top[0]['p']) < 1e-9,
            'label/confidence must equal top_k[0]')


def check_uncertainty(value):
    if value["model_version"].startswith("mnv3l-"):
        threshold = .6  # Legacy fixture configuration.
    else:
        release = load(CONTRACTS.parents[1] / "ml/artifacts/disease-mobile-a/release.json")
        require(value["model_version"] == release["model_version"], "unrecognized model calibration")
        threshold = release["confidence_threshold"]
    require(value["uncertain"] == (value["confidence"] < threshold), "uncertain differs from model threshold")


def check_plant(value):
    # Summaries carry the persisted decision, without the model version needed to recompute it.
    if value['latest'] is None:
        require(value['health']['value'] is None and value['health']['state'] == 'unknown',
                'no latest reading must not claim a numeric health')
        return
    # Fixtures have no server clock field. Their observation time is latest.time;
    # device_online is authoritative (offline fixtures may represent retained LWT).
    at = value['latest']['time']
    expected = health_oracle(value['latest'], at, at, value['last_diagnosis'], not value['device_online'])
    require(value['health'] == expected, f'health differs from contract formula: expected {expected}')


def semantic(name, value):
    if name == 'plant_summary':
        check_plant(value)
    elif name == 'plant_list':
        for field in ('id', 'device_id', 'marker_id'):
            require(len({p[field] for p in value}) == len(value), f'duplicate {field}')
        for plant in value:
            check_plant(plant)
    elif name in ('diagnosis', 'predict_response'):
        check_prediction(value)
        if name == 'diagnosis':
            check_uncertainty(value)
    elif name == 'model_info':
        expected = EXPECTED_LABELS
        if value['model_version'].startswith('mnv3s-a4-'):
            expected = [EXPECTED_LABELS[i] for i in (0, 1, 2, 9)]
        require(value['labels'] == expected, 'model label order differs from labels.json')
        require(value['preprocess']['center_crop'] == value['input_size'], 'input_size/crop mismatch')
        semantic('preprocess', value['preprocess'])
    elif name == 'preprocess':
        require(value['resize'] >= value['center_crop'], 'resize smaller than center_crop')
    elif name == 'readings':
        times = [instant(p['time']) for p in value['points']]
        require(all(a < b for a, b in zip(times, times[1:])), 'reading times must increase')
    elif name == 'pump_command_status':
        requested = instant(value['requested_at'])
        acked = instant(value['acked_at']) if value['acked_at'] else None
        done = instant(value['done_at']) if value['done_at'] else None
        require(acked is None or acked >= requested, 'ack precedes request')
        require(done is None or done >= (acked or requested), 'done precedes request/ack')
        if value['status'] == 'done' and value['action'] == 'off':
            require(value['ran_s'] == 0, 'off command must finish with ran_s=0')
        # ADR-003: ran_s records actual observed runtime, including late task ticks;
        # schema still enforces the absolute 30s bound. Never clamp to requested.
    elif name == 'ws_event':
        kind = value['type']
        if kind == 'reading':
            # WS reading does not carry diagnosis context. Verify its supplied
            # cap flag against the environmental score, without inventing context.
            at = value['latest']['time']
            expected = health_oracle(value['latest'], at, at, lwt_offline=not value['device_online'])
            expected['disease_capped'] = value['health']['disease_capped']
            if expected['value'] is not None and expected['disease_capped']:
                expected['value'] = min(expected['value'], .6)
                expected['state'] = 'warning' if expected['value'] >= .4 else 'critical'
            require(value['health'] == expected, 'WS health differs from score/cap flag')
        elif kind == 'diagnosis':
            require(value['plant_id'] == value['diagnosis']['plant_id'], 'nested diagnosis plant differs')
            semantic('diagnosis', value['diagnosis'])
        elif kind == 'pump':
            require((value['reason'] is not None) == (value['status'] == 'rejected'), 'pump reason/status mismatch')
            require((value['stop_reason'] is not None) == (value['status'] == 'done'), 'pump stop_reason/status mismatch')


def validators():
    schemas = {p.stem: load(p) for p in sorted((CONTRACTS / 'schemas').glob('*.json'))}
    registry = Registry().with_resources((s['$id'], Resource.from_contents(s)) for s in schemas.values())
    result = {}
    for name, schema in schemas.items():
        Draft202012Validator.check_schema(schema)
        result[name] = Draft202012Validator(schema, registry=registry, format_checker=FormatChecker())
    return result


def validate(name, value, checks):
    if name == 'common' or name not in checks:
        raise ValueError(f'no payload schema for {name}')
    checks[name].validate(value)
    semantic(name, value)


def main():
    failures, valid_count, invalid_count = [], 0, 0
    try:
        checks = validators()
        require(load(CONTRACTS / 'labels.json') == EXPECTED_LABELS, 'labels changed without updating v1 contract')
        fixtures = sorted((CONTRACTS / 'fixtures').rglob('*.json'))
        require(bool(fixtures), 'no fixtures found')
        covered = set()
        for path in fixtures:
            name = path.name.split('.')[0]
            expected_invalid = path.parent.name == 'invalid'
            # Unknown schemas, unreadable JSON and unresolved refs are infrastructure
            # failures, never evidence that a negative fixture was rejected correctly.
            require(name in checks and name != 'common', f'unknown fixture prefix: {path.name}')
            value = load(path)
            errors = list(checks[name].iter_errors(value))
            why = errors[0].message if errors else None
            if not errors:
                try:
                    semantic(name, value)
                except ValueError as exc:
                    why = str(exc)
            rejected = why is not None
            ok = rejected == expected_invalid
            if not ok:
                failures.append(str(path.relative_to(CONTRACTS)))
            if expected_invalid:
                invalid_count += 1
            else:
                valid_count += 1
                covered.add(name)
            print(f'{"PASS" if ok else "FAIL":4} | {"reject" if expected_invalid else "accept":6} | '
                  f'{path.relative_to(CONTRACTS)}' + (f' | {why}' if why else ''))
        require(covered == set(checks) - {'common'}, f'schemas without positive fixtures: {set(checks)-covered-{"common"}}')
        require(invalid_count >= 6, 'at least six negative fixtures required')
        vectors = load(CONTRACTS / 'health_vectors.json')
        require([v['id'] for v in vectors] == list(range(1, 9)), 'expected eight health vectors 1..8')
        for vector in vectors:
            require(vector['timezone'] == 'Asia/Ho_Chi_Minh', 'unexpected health vector timezone')
            require(instant(vector['local_time']) == instant(vector['now']), 'local/UTC vector time mismatch')
            require(instant(vector['local_time']).utcoffset() == timedelta(hours=7), 'local offset must be +07:00')
            actual = health_oracle({'time': vector['now'], **vector['input']}, vector['now'],
                                  vector['last_seen'], vector['last_diagnosis'], vector['lwt_offline'])
            require(actual == vector['expected'], f'health vector {vector["id"]}: {actual}')
        demo = load(CONTRACTS / 'fixtures/plant_list.demo.json')
        require([(p['id'], p['device_id'], p['marker_id']) for p in demo] ==
                [('plant-01','esp32-01','pot-01'), ('plant-02','esp32-02','pot-02')], 'demo seed mapping differs')
        points = load(CONTRACTS / 'fixtures/readings.24h_15m.json')['points']
        require(len(points) == 96 and all(instant(b['time']) - instant(a['time']) == timedelta(minutes=15)
                for a,b in zip(points, points[1:])), 'expected 96 consecutive 15-minute buckets')
        print(f'Schemas: {len(checks)}; valid fixtures: {valid_count}; invalid fixtures: {invalid_count}; health vectors: 8')
    except Exception as exc:
        failures.append(f'{type(exc).__name__}: {exc}')
    for failure in failures:
        print('FAIL | ' + failure)
    print(f'RESULT: {"FAIL" if failures else "PASS"} ({len(failures)} failures)')
    return 1 if failures else 0


if __name__ == '__main__':
    sys.exit(main())
