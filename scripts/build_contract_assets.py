"""Rebuild Phase 01 schemas and synthetic fixtures from the v1 contract."""
import copy
import json
from datetime import datetime, timedelta, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
C = ROOT / 'docs/contracts'
LABELS = ['tomato_' + x for x in ['bacterial_spot', 'early_blight', 'late_blight', 'leaf_mold',
    'septoria_leaf_spot', 'spider_mites', 'target_spot', 'yellow_leaf_curl_virus', 'mosaic_virus', 'healthy']]


def write(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')


def obj(props, required=None):
    return {'type': 'object', 'properties': props,
            'required': list(props) if required is None else required, 'additionalProperties': False}


def enum(*values):
    return {'enum': list(values)}


def nullable(s):
    return {'anyOf': [s, {'type': 'null'}]}


def ref(name):
    return {'$ref': 'common.json#/$defs/' + name}


def arr(item, **kw):
    return {'type': 'array', 'items': item, **kw}


def number(lo=None, hi=None, kind='number'):
    return {'type': kind, **({'minimum': lo} if lo is not None else {}),
            **({'maximum': hi} if hi is not None else {})}


TEXT = {'type': 'string', 'minLength': 1}
BOOL = {'type': 'boolean'}
NULL = {'type': 'null'}
PROB = number(0, 1)
INT = number(0, kind='integer')
TIME = ref('iso_time')
CMD = ref('cmd_id')
PLANT = ref('plant_id')
PUMP_BINDING = ref('pump_binding')
NULLABLE_PUMP_BINDING = ref('nullable_pump_binding')
REASONS = enum('cooldown', 'busy', 'invalid_duration', 'invalid_payload')
STOPS = enum('completed', 'off_cmd', 'mqtt_lost', 'wifi_lost', 'max_duration')
STATES = enum('sent', 'accepted', 'rejected', 'done', 'timeout')
SENSORS = {'soil_moisture_pct': nullable(number(0, 100)), 'temp_c': nullable(number(-20, 80)),
           'humidity_pct': nullable(number(0, 100)), 'light_lux': nullable(number(0, 200000))}
SOURCES = arr(obj({'title': TEXT, 'url': {'type': 'string', 'format': 'uri', 'pattern': '^https?://'}}), minItems=1)
SEVERITY = enum('none', 'low', 'medium', 'high')
ADVICE = obj({'summary': TEXT, 'actions': arr(TEXT), 'prevention': arr(TEXT),
              'severity': SEVERITY, 'sources': SOURCES})
PRED = {'label': ref('label'), 'confidence': PROB, 'top_k': arr(ref('top_k_item'), minItems=3, maxItems=3),
        'model_version': ref('model_version'), 'inference_ms': number(0)}
LAST_DIAG = obj({'label': ref('label'), 'label_vi': TEXT, 'confidence': PROB,
                 'uncertain': BOOL, 'created_at': TIME})


def schema(name, body):
    write(C / 'schemas' / (name + '.json'), {'$schema': 'https://json-schema.org/draft/2020-12/schema',
          '$id': 'https://smart-garden.local/contracts/' + name + '.json', **body})


def fixture(name, body):
    write(C / 'fixtures' / (name + '.json'), body)


def main():
    write(C / 'labels.json', LABELS)
    schema('common', {'$defs': {
        'plant_id': {'type': 'string', 'pattern': '^plant-[0-9]{2}$'},
        'device_id': {'type': 'string', 'pattern': '^[a-z0-9-]{3,32}$'},
        'marker_id': {'type': 'string', 'pattern': '^pot-[0-9]{2}$'},
        'cmd_id': {'type': 'string', 'format': 'uuid',
                   'pattern': '^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-4[0-9a-fA-F]{3}-[89abAB][0-9a-fA-F]{3}-[0-9a-fA-F]{12}$'},
        'iso_time': {'type': 'string', 'format': 'date-time',
                     'pattern': '^\\d{4}-\\d{2}-\\d{2}T\\d{2}:\\d{2}:\\d{2}(?:\\.\\d+)?Z$'},
        'nullable_iso_time': nullable(TIME),
        'pump_binding': obj({'device_id': ref('device_id'), 'device_bound_at': ref('nullable_iso_time')}),
        'nullable_pump_binding': nullable(PUMP_BINDING),
        'label': enum(*LABELS),
        'model_version': {'type': 'string', 'pattern': '^(mnv3l|mnv3s-a4)-v[1-9][0-9]*-[0-9]{8}$'},
        'top_k_item': obj({'label': ref('label'), 'p': PROB}),
        'latest': obj({'time': TIME, 'seq': nullable(INT), **SENSORS, 'pump_on': BOOL}),
        'health': {**obj({'value': nullable(PROB), 'state': enum('healthy', 'warning', 'critical', 'unknown'),
                         'components': obj({x: nullable(PROB) for x in ('soil', 'temp', 'light')}),
                         'disease_capped': BOOL}),
                   'allOf': [
                       {'if': {'properties': {'state': {'const': 'unknown'}}},
                        'then': {'properties': {'value': NULL}},
                        'else': {'properties': {'value': PROB}}},
                       *[{'if': {'properties': {'state': {'const': state}}},
                          'then': {'properties': {'value': bounds}}}
                         for state, bounds in [('healthy', number(.7, 1)),
                             ('warning', {'type': 'number', 'minimum': .4, 'exclusiveMaximum': .7}),
                             ('critical', {'type': 'number', 'minimum': 0, 'exclusiveMaximum': .4})]]]}
    }})
    schema('telemetry', obj({'ts': nullable(INT), 'seq': INT, **SENSORS,
                             'soil_raw': nullable({'type': 'integer'}), 'pump_on': BOOL, 'fw': TEXT}))
    schema('status', {'oneOf': [obj({'online': {'const': False}}), obj({'online': {'const': True},
             'ip': {'type': 'string', 'format': 'ipv4'}, 'rssi': {'type': 'integer'}, 'fw': TEXT})]})
    pump_branches = [obj({'action': {'const': 'on'}, 'duration_s': number(1, 30, 'integer')}),
                     obj({'action': {'const': 'off'}})]
    pump_on_request = obj({**pump_branches[0]['properties'], 'expected_binding': {
        **PUMP_BINDING, 'description': 'Copy both binding fields from the confirmed plant summary. '
                                       'Omission is supported only on an unchanged seed binding.'
    }}, pump_branches[0]['required'])
    schema('pump_request', {'oneOf': [pump_on_request, pump_branches[1]]})
    schema('pump_command', {'oneOf': [obj({'cmd_id': CMD, **b['properties']}) for b in pump_branches]})
    schema('pump_ack', {'oneOf': [
        obj({'cmd_id': CMD, 'status': {'const': 'accepted'}, 'ts': INT}),
        {**obj({'cmd_id': CMD, 'status': {'const': 'rejected'}, 'reason': REASONS,
                'retry_after_s': INT, 'ts': INT}, ['cmd_id', 'status', 'reason', 'ts']),
         'allOf': [{'if': {'properties': {'reason': {'const': 'cooldown'}}}, 'then': {'required': ['retry_after_s']}}]},
        obj({'cmd_id': CMD, 'status': {'const': 'done'}, 'ran_s': number(0, 30, 'integer'),
             'stop_reason': STOPS, 'ts': INT})]})
    plant = obj({'id': PLANT, 'name': TEXT, 'species': {'const': 'tomato'},
          'device_id': ref('device_id'), 'marker_id': ref('marker_id'), 'map': obj({'x': PROB, 'y': PROB}),
          'device_online': BOOL, 'latest': nullable(ref('latest')), 'health': ref('health'),
          'last_diagnosis': nullable(LAST_DIAG)})
    plant['allOf'] = [{'if': {'properties': {'device_online': {'const': False}}},
                      'then': {'properties': {'health': {'properties': {'value': NULL, 'state': {'const': 'unknown'}}}}}}]
    schema('plant_summary', plant)
    schema('plant_list', arr({'$ref': 'plant_summary.json'}))
    schema('readings', obj({'plant_id': PLANT, 'bucket': enum('raw', '1m', '5m', '15m', '1h'),
                           'points': arr(obj({'time': TIME, **SENSORS}), maxItems=2000)}))
    schema('pump_accepted', obj({'cmd_id': CMD, 'status': {'const': 'sent'}, 'binding': PUMP_BINDING},
                               ['cmd_id', 'status']))
    command_status_fields = {'cmd_id': CMD, 'plant_id': PLANT, 'action': enum('on', 'off'),
         'duration_s': nullable(number(1, 30, 'integer')), 'source': enum('app', 'auto'), 'status': STATES,
         'reason': nullable(REASONS), 'stop_reason': nullable(STOPS), 'ran_s': nullable(number(0, 30, 'integer')),
         'requested_at': TIME, 'acked_at': nullable(TIME), 'done_at': nullable(TIME)}
    command_status = obj({**command_status_fields, 'binding': NULLABLE_PUMP_BINDING}, list(command_status_fields))
    command_status['allOf'] = [
        {'if': {'properties': {'action': {'const': 'on'}}}, 'then': {'properties': {'duration_s': number(1, 30, 'integer')}},
         'else': {'properties': {'duration_s': NULL}}},
        {'if': {'properties': {'status': {'const': 'rejected'}}}, 'then': {'properties': {'reason': REASONS, 'acked_at': TIME}},
         'else': {'properties': {'reason': NULL}}},
        {'if': {'properties': {'status': {'const': 'accepted'}}}, 'then': {'properties': {'acked_at': TIME}}},
        {'if': {'properties': {'status': {'const': 'sent'}}}, 'then': {'properties': {'acked_at': NULL}}},
        {'if': {'properties': {'status': {'const': 'done'}}},
         'then': {'properties': {'stop_reason': STOPS, 'ran_s': number(0, 30, 'integer'), 'done_at': TIME}},
         'else': {'properties': {'stop_reason': NULL, 'ran_s': NULL, 'done_at': NULL}}}]
    schema('pump_command_status', command_status)
    diagnosis = obj({'id': {'type': 'string', 'format': 'uuid'}, 'plant_id': PLANT, 'created_at': TIME,
                     **PRED, 'label_vi': TEXT, 'uncertain': BOOL, 'advice': nullable(ADVICE)})
    diagnosis['allOf'] = [{'if': {'properties': {'uncertain': {'const': True}}},
                           'then': {'properties': {'advice': NULL}}, 'else': {'properties': {'advice': ADVICE}}}]
    schema('diagnosis', diagnosis)
    schema('disease_kb_entry', obj({'label_vi': TEXT, 'summary': TEXT, 'symptoms': arr(TEXT),
                      'actions': arr(TEXT), 'prevention': arr(TEXT), 'severity': SEVERITY, 'sources': SOURCES}))
    # The contract calls code STRING; keep open for future route-specific 404 codes.
    error = obj({'code': TEXT, 'message': TEXT, 'retry_after_s': INT}, ['code', 'message'])
    error['allOf'] = [{'if': {'properties': {'code': enum('PUMP_COOLDOWN', 'PUMP_BUSY', 'RATE_LIMITED')}},
                       'then': {'required': ['retry_after_s']}}]
    schema('error', obj({'error': error}))
    ws = {
        'reading': {'plant_id': PLANT, 'latest': ref('latest'), 'health': ref('health'), 'device_online': BOOL},
        'device_status': {'device_id': ref('device_id'), 'plant_id': PLANT, 'online': BOOL, 'time': TIME},
        'pump': {'cmd_id': CMD, 'plant_id': PLANT, 'status': STATES, 'reason': nullable(REASONS),
                 'stop_reason': nullable(STOPS), 'binding': NULLABLE_PUMP_BINDING,
                 'acked_at': nullable(TIME), 'done_at': nullable(TIME)},
        'diagnosis': {'plant_id': PLANT, 'diagnosis': {'$ref': 'diagnosis.json'}},
        'alert': {'plant_id': PLANT, 'kind': TEXT, 'message': TEXT, 'time': TIME}, 'ping': {}}
    schema('ws_event', {'oneOf': [obj({'type': {'const': t}, **p},
                                    ['type', *[k for k in p if k not in ('binding', 'acked_at', 'done_at')]])
                                for t, p in ws.items()]})
    mobile = {'properties': {'model_version': {'pattern': '^mnv3s-a4-'}}}
    threshold = {'type': 'number', 'exclusiveMinimum': 0, 'maximum': 1}
    schema('predict_response', {**obj({**PRED, 'confidence_threshold': threshold}, list(PRED)),
                                'if': mobile, 'then': {'required': ['confidence_threshold']}})
    preprocessing = {'resize': number(1, kind='integer'), 'center_crop': number(1, kind='integer'),
        'color': {'const': 'RGB'}, 'mean': arr({'type': 'number'}, minItems=3, maxItems=3),
        'std': arr({'type': 'number', 'exclusiveMinimum': 0}, minItems=3, maxItems=3), 'layout': {'const': 'NCHW'}}
    schema('preprocess', obj({**preprocessing, 'resize_mode': enum('center_crop', 'stretch')}, list(preprocessing)))
    info = obj({'model_version': ref('model_version'), 'labels': arr(ref('label'), uniqueItems=True),
                'input_size': {'const': 224}, 'preprocess': {'$ref': 'preprocess.json'}, 'dummy': BOOL})
    schema('model_info', {**info, 'if': mobile,
                          'then': {'properties': {'labels': {'minItems': 4, 'maxItems': 4}}},
                          'else': {'properties': {'labels': {'minItems': 10, 'maxItems': 10}}}})

    t = '2026-11-01T03:00:00Z'
    ts = int(datetime.fromisoformat(t).timestamp())
    cmd = '7b0c1111-2222-4333-8444-555555555555'
    tele = {'ts': ts, 'seq': 1234, 'soil_moisture_pct': 55, 'soil_raw': 2310,
            'temp_c': 25, 'humidity_pct': 71, 'light_lux': 20000, 'pump_on': False, 'fw': '1.0.0'}
    for suffix, changes in [('normal', {}), ('dry', {'soil_moisture_pct': 25, 'soil_raw': 3300}),
                            ('sensor_null', {'temp_c': None}), ('no_ntp', {'ts': None})]:
        fixture('telemetry.' + suffix, {**tele, **changes})
    fixture('status.online', {'online': True, 'ip': '192.168.1.50', 'rssi': -61, 'fw': '1.0.0'})
    fixture('status.lwt', {'online': False})
    binding = {'device_id': 'esp32-01', 'device_bound_at': None}
    for action in ('on', 'off'):
        req = {'action': action, **({'duration_s': 10} if action == 'on' else {})}
        fixture('pump_request.' + action, {**req, **({'expected_binding': binding} if action == 'on' else {})})
        fixture('pump_command.' + action, {'cmd_id': cmd, **req})
    for suffix, fields in [('accepted', {'status': 'accepted'}),
         ('rejected_cooldown', {'status': 'rejected', 'reason': 'cooldown', 'retry_after_s': 42}),
         ('done_completed', {'status': 'done', 'ran_s': 10, 'stop_reason': 'completed'}),
         ('done_mqtt_lost', {'status': 'done', 'ran_s': 3, 'stop_reason': 'mqtt_lost'})]:
        fixture('pump_ack.' + suffix, {'cmd_id': cmd, 'ts': ts + (15 if suffix.startswith('done') else 5), **fields})
    latest = {'time': t, **{k: tele[k] for k in ('seq', *SENSORS, 'pump_on')}}
    health = {'value': 1.0, 'state': 'healthy', 'components': {'soil': 1., 'temp': 1., 'light': 1.}, 'disease_capped': False}
    plant1 = {'id': 'plant-01', 'name': 'Cà chua 1', 'species': 'tomato', 'device_id': 'esp32-01', 'marker_id': 'pot-01',
              'map': {'x': .25, 'y': .4}, 'device_online': True, 'latest': latest, 'health': health, 'last_diagnosis': None}
    plant2 = copy.deepcopy(plant1)
    plant2.update(id='plant-02', name='Cà chua 2', device_id='esp32-02', marker_id='pot-02', map={'x': .75, 'y': .4})
    plant2['latest']['soil_moisture_pct'] = 25
    plant2['health'].update(value=.625, state='warning', components={'soil': .25, 'temp': 1., 'light': 1.})
    fixture('plant_list.demo', [plant1, plant2])
    fixture('plant_summary.online', plant1)
    offline = copy.deepcopy(plant1)
    offline.update(device_online=False)
    offline['health'].update(value=None, state='unknown')
    fixture('plant_summary.offline', offline)
    offline_null = copy.deepcopy(offline)
    for key in SENSORS:
        offline_null['latest'][key] = None
    offline_null['health']['components'] = dict.fromkeys(('soil', 'temp', 'light'))
    fixture('plant_summary.offline_all_null', offline_null)
    fixture('plant_list.offline_all_null', [offline_null, plant2])
    fixture('ws_event.reading_offline_all_null', {'type': 'reading', 'plant_id': offline_null['id'],
            'latest': offline_null['latest'], 'health': offline_null['health'], 'device_online': False})
    empty = copy.deepcopy(offline)
    empty['latest'] = None
    empty['health']['components'] = dict.fromkeys(('soil', 'temp', 'light'))
    fixture('plant_summary.no_data', empty)
    points = []
    start = datetime.fromisoformat(t) - timedelta(days=1)
    for i in range(96):
        points.append({'time': (start + timedelta(minutes=15*i)).isoformat().replace('+00:00', 'Z'),
                       **{k: tele[k] for k in SENSORS}})
    fixture('readings.24h_15m', {'plant_id': 'plant-01', 'bucket': '15m', 'points': points})
    fixture('pump_accepted.sent', {'cmd_id': cmd, 'status': 'sent', 'binding': binding})
    cs = {'cmd_id': cmd, 'plant_id': 'plant-01', 'action': 'on', 'duration_s': 10, 'source': 'app',
          'status': 'done', 'reason': None, 'stop_reason': 'completed', 'ran_s': 10,
          'requested_at': t, 'acked_at': '2026-11-01T03:00:01Z', 'done_at': '2026-11-01T03:00:11Z'}
    for state in ('sent', 'accepted', 'rejected', 'done', 'timeout'):
        item = {**cs, 'status': state}
        if state != 'done':
            item.update(stop_reason=None, ran_s=None, done_at=None)
        if state in ('sent', 'timeout'):
            item['acked_at'] = None
        if state == 'rejected':
            item['reason'] = 'cooldown'
        if state == 'done':
            item['binding'] = binding
        if state == 'timeout':
            item['binding'] = None
        fixture('pump_command_status.' + state, item)
    advice = {'summary': 'Dữ liệu minh họa giao tiếp; chưa phải tri thức đã duyệt.',
              'actions': ['Chụp lại lá để xác nhận.'], 'prevention': ['Theo dõi cây.'], 'severity': 'medium',
              'sources': [{'title': 'Nguồn minh họa, Phase 06 cần thay bằng nguồn đã duyệt', 'url': 'https://example.org/fixture-only'}]}
    for suffix, label, confidence, other in [('early_blight', LABELS[1], .91, [.05, .02]),
         ('uncertain', LABELS[1], .45, [.3, .2]), ('healthy', LABELS[-1], .88, [.07, .03])]:
        pred = {'label': label, 'confidence': confidence,
                'top_k': [{'label': label, 'p': confidence}, {'label': LABELS[6], 'p': other[0]}, {'label': LABELS[4], 'p': other[1]}],
                'model_version': 'mnv3l-v1-20261101', 'inference_ms': 14.2}
        diag = {'id': '11111111-2222-4333-8444-555555555555', 'plant_id': 'plant-01', 'created_at': t,
                **pred, 'label_vi': 'Lá khỏe' if suffix == 'healthy' else 'Bệnh đốm vòng',
                'uncertain': confidence < .6, 'advice': None if confidence < .6 else {**advice, 'severity': 'none' if suffix == 'healthy' else 'medium'}}
        fixture('diagnosis.' + suffix, diag)
        if suffix == 'early_blight':
            fixture('predict_response.ok', pred)
            fixture('ws_event.diagnosis', {'type': 'diagnosis', 'plant_id': 'plant-01', 'diagnosis': diag})
    fixture('disease_kb_entry.early_blight', {'label_vi': 'Bệnh đốm vòng', **advice, 'symptoms': ['Dữ liệu giả lập.']})
    pre = {'resize': 256, 'center_crop': 224, 'color': 'RGB', 'mean': [.485, .456, .406],
           'std': [.229, .224, .225], 'layout': 'NCHW'}
    fixture('preprocess.default', pre)
    fixture('model_info.v1', {'model_version': 'mnv3l-v1-20261101', 'labels': LABELS, 'input_size': 224,
                            'preprocess': pre, 'dummy': True})
    fixture('error.cooldown', {'error': {'code': 'PUMP_COOLDOWN', 'message': 'Bơm đang nghỉ.', 'retry_after_s': 42}})
    fixture('error.device_offline', {'error': {'code': 'DEVICE_OFFLINE', 'message': 'Thiết bị mất kết nối.'}})
    fixture('ws_event.reading', {'type': 'reading', 'plant_id': 'plant-01', 'latest': latest, 'health': health, 'device_online': True})
    fixture('ws_event.device_status', {'type': 'device_status', 'plant_id': 'plant-01', 'device_id': 'esp32-01', 'online': False, 'time': t})
    fixture('ws_event.pump', {'type': 'pump', 'plant_id': 'plant-01', 'cmd_id': cmd, 'binding': binding,
                              'status': 'accepted', 'reason': None, 'stop_reason': None,
                              'acked_at': cs['acked_at'], 'done_at': None})
    fixture('ws_event.pump_done', {'type': 'pump', 'plant_id': 'plant-01', 'cmd_id': cmd, 'binding': binding,
                                   'status': 'done', 'reason': None, 'stop_reason': cs['stop_reason'],
                                   'acked_at': cs['acked_at'], 'done_at': cs['done_at']})
    fixture('ws_event.alert', {'type': 'alert', 'plant_id': 'plant-02', 'kind': 'soil_dry', 'message': 'Đất khô (25%)', 'time': t})
    fixture('ws_event.ping', {'type': 'ping'})
    vectors = []
    rows = [(55,25,20000,9,1.,'healthy',(1.,1.,1.)), (30,25,20000,9,.75,'healthy',(.5,1.,1.)),
            (20,34,20000,9,.35,'critical',(0.,.5,1.)), (35,32,3000,9,.7,'healthy',(.75,.75,.5)),
            (55,15,0,22,.859,'healthy',(1.,.625,None)), (55,25,20000,9,.6,'warning',(1.,1.,1.)),
            (25,25,20000,9,.625,'warning',(.25,1.,1.)), (55,25,20000,9,None,'unknown',(1.,1.,1.))]
    for i, (soil,temp,light,hour,value,state,components) in enumerate(rows, 1):
        local = f'2026-11-01T{hour:02}:00:00+07:00'
        at = datetime.fromisoformat(local).astimezone(timezone.utc)
        vectors.append({'id': i, 'input': {'soil_moisture_pct': soil, 'temp_c': temp, 'light_lux': light},
             'local_time': local, 'timezone': 'Asia/Ho_Chi_Minh', 'now': at.isoformat().replace('+00:00','Z'),
             'last_seen': (at - timedelta(seconds=120 if i == 8 else 0)).isoformat().replace('+00:00','Z'),
             'lwt_offline': False,
             'last_diagnosis': {'label': LABELS[1], 'confidence': .9, 'uncertain': False,
                                'created_at': (at-timedelta(minutes=5)).isoformat().replace('+00:00','Z')} if i == 6 else None,
             'expected': {'value': value, 'state': state, 'components': dict(zip(('soil','temp','light'), components)), 'disease_capped': i == 6}})
    write(C / 'health_vectors.json', vectors)
    # Negative examples include both structural and semantic failures.
    missing = dict(tele); del missing['seq']
    negatives = {'telemetry.missing_seq': missing, 'telemetry.range': {**tele, 'temp_c': 81},
        'pump_request.duration31': {'action': 'on', 'duration_s': 31},
        'pump_request.off_duration': {'action': 'off', 'duration_s': 10},
        'pump_request.binding_missing_timestamp': {'action': 'on', 'duration_s': 10,
                                                   'expected_binding': {'device_id': 'esp32-01'}},
        'pump_request.binding_null': {'action': 'on', 'duration_s': 10, 'expected_binding': None},
        'pump_request.off_binding': {'action': 'off', 'expected_binding': binding},
        'pump_ack.enum': {'cmd_id': cmd, 'status': 'bad', 'ts': ts},
        'pump_command.uuid': {'cmd_id': 'not-a-uuid', 'action': 'off'},
        'plant_summary.device_id': {**plant1, 'device_id': 'ESP32_01'},
        'status.extra': {'online': False, 'extra': True},
        'plant_summary.bad_time': {**plant1, 'latest': {**latest, 'time': '2026-02-30T03:00:00Z'}},
        'plant_summary.health_math': {**plant1, 'health': {**health, 'value': .8}},
        'predict_response.top_mismatch': {**pred, 'confidence': .7},
        'diagnosis.uncertainty': {**diag, 'uncertain': True, 'advice': None},
        'model_info.labels_order': {'model_version': 'mnv3l-v1-20261101', 'labels': LABELS[::-1], 'input_size': 224, 'preprocess': pre, 'dummy': True},
        'pump_command_status.time_order': {**cs, 'done_at': '2026-10-31T03:00:00Z'},
        'error.retry_missing': {'error': {'code': 'RATE_LIMITED', 'message': 'Thử lại sau.'}}}
    for name, value in negatives.items():
        fixture('invalid/' + name, value)


if __name__ == '__main__':
    main()
