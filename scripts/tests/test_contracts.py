"""Regression checks for contract boundaries that JSON Schema cannot express."""
import copy
import contextlib
import importlib.util
import io
import json
import shutil
import tempfile
import unittest
from datetime import timedelta
from pathlib import Path
from unittest.mock import patch

SCRIPT = Path(__file__).resolve().parents[1] / 'validate_contracts.py'
spec = importlib.util.spec_from_file_location('contracts', SCRIPT)
c = importlib.util.module_from_spec(spec)
spec.loader.exec_module(c)


class ContractBoundaryTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.checks = c.validators()
        cls.base = c.load(c.CONTRACTS / 'health_vectors.json')[0]

    def oracle(self, **changes):
        v = copy.deepcopy(self.base)
        v.update(changes)
        return c.health_oracle({'time': v['now'], **v['input']}, v['now'], v['last_seen'],
                               v['last_diagnosis'], v['lwt_offline'])

    def test_all_eight_published_vectors(self):
        values = [1., .75, .35, .7, .859, .6, .625, None]
        for v, expected in zip(c.load(c.CONTRACTS / 'health_vectors.json'), values):
            with self.subTest(vector=v['id']):
                result = self.oracle(**v)
                self.assertEqual(expected, result['value'])
                self.assertEqual(v['expected'], result)

    def test_day_boundaries(self):
        readings = {'soil_moisture_pct': 55, 'temp_c': 25, 'light_lux': 0}
        for utc, expected in [('2026-11-01T22:59:59Z', 1.), ('2026-11-01T23:00:00Z', .8),
                              ('2026-11-01T10:59:59Z', .8), ('2026-11-01T11:00:00Z', 1.)]:
            with self.subTest(utc=utc):
                self.assertEqual(expected, self.oracle(input=readings, now=utc, last_seen=utc)['value'])

    def test_offline_threshold_and_lwt(self):
        at = c.instant(self.base['now'])
        for age, expected in [(45, 1.), (46, None)]:
            seen = (at-timedelta(seconds=age)).isoformat().replace('+00:00','Z')
            self.assertEqual(expected, self.oracle(last_seen=seen)['value'])
        self.assertIsNone(self.oracle(lwt_offline=True)['value'])

    def test_missing_sensor_renormalizes(self):
        inputs = {'soil_moisture_pct': None, 'temp_c': 34, 'light_lux': 20000}
        self.assertEqual(.7, self.oracle(input=inputs)['value'])
        self.assertIsNone(self.oracle(input=dict.fromkeys(inputs))['value'])

    def test_offline_all_null_oracle_lwt_and_stale(self):
        inputs = dict.fromkeys(('soil_moisture_pct', 'temp_c', 'light_lux'))
        at = c.instant(self.base['now'])
        for lwt, age in ((True, 0), (True, 45), (False, 46), (False, 120)):
            with self.subTest(lwt=lwt, age=age):
                seen = (at-timedelta(seconds=age)).isoformat().replace('+00:00', 'Z')
                self.assertEqual({'value': None, 'state': 'unknown',
                                  'components': dict.fromkeys(('soil', 'temp', 'light')),
                                  'disease_capped': False},
                                 self.oracle(input=inputs, last_seen=seen, lwt_offline=lwt))
        # ADR-003: exactly 45 seconds remains online, but all-null is unknown.
        seen = (at-timedelta(seconds=45)).isoformat().replace('+00:00', 'Z')
        self.assertIsNone(self.oracle(input=inputs, last_seen=seen)['value'])

    def test_offline_all_null_rest_list_and_ws(self):
        plant = c.load(c.CONTRACTS / 'fixtures/plant_summary.offline.json')
        for key in ('soil_moisture_pct', 'temp_c', 'humidity_pct', 'light_lux'):
            plant['latest'][key] = None
        plant['health']['components'] = dict.fromkeys(('soil', 'temp', 'light'))
        event = {'type': 'reading', 'plant_id': plant['id'], 'latest': plant['latest'],
                 'health': plant['health'], 'device_online': False}
        for name, payload in [('plant_summary', plant), ('plant_list', [plant]), ('ws_event', event)]:
            with self.subTest(schema=name):
                c.validate(name, payload, self.checks)

    def test_offline_all_null_preserves_disease_context(self):
        inputs = dict.fromkeys(('soil_moisture_pct', 'temp_c', 'light_lux'))
        diagnosis = {'label': 'tomato_early_blight', 'uncertain': False, 'created_at': self.base['now']}
        result = self.oracle(input=inputs, last_diagnosis=diagnosis, lwt_offline=True)
        self.assertIsNone(result['value'])
        self.assertEqual('unknown', result['state'])
        self.assertTrue(result['disease_capped'])

    def test_disease_age_and_uncertainty(self):
        at = c.instant(self.base['now'])
        for age, uncertain, expected in [(86400, False, .6), (86401, False, 1.),
                                          (-1, False, 1.), (0, True, 1.)]:
            diagnosis = {'label': 'tomato_early_blight', 'uncertain': uncertain,
                         'created_at': (at-timedelta(seconds=age)).isoformat().replace('+00:00','Z')}
            self.assertEqual(expected, self.oracle(last_diagnosis=diagnosis)['value'])

    def test_confidence_threshold(self):
        c.check_uncertainty({'model_version': 'mnv3s-a4-v1-20261204', 'confidence': .6, 'uncertain': False})
        c.check_uncertainty({'model_version': 'mnv3s-a4-v1-20261204', 'confidence': .599, 'uncertain': True})
        with self.assertRaises(ValueError):
            c.check_uncertainty({'model_version': 'mnv3s-a4-v1-20261204', 'confidence': .6, 'uncertain': True})

    def test_top_k_duplicate_sort_and_sum(self):
        base = c.load(c.CONTRACTS / 'fixtures/predict_response.ok.json')
        for mutation in ('duplicate', 'sort', 'sum'):
            item = copy.deepcopy(base)
            if mutation == 'duplicate':
                item['top_k'][1]['label'] = item['label']
            elif mutation == 'sort':
                item['top_k'][2]['p'] = .06
            else:
                item['top_k'][1]['p'] = .1
            with self.subTest(mutation=mutation), self.assertRaises(ValueError):
                c.validate('predict_response', item, self.checks)

    def test_pump_action_and_status_shapes(self):
        base = c.load(c.CONTRACTS / 'fixtures/pump_command_status.done.json')
        for changes in [{'action': 'off'}, {'status': 'accepted'}, {'reason': 'busy'}, {'ran_s': 31}]:
            with self.subTest(changes=changes), self.assertRaises(Exception):
                c.validate('pump_command_status', {**base, **changes}, self.checks)
        c.validate('pump_command_status', {**base, 'ran_s': 11}, self.checks)
        for seconds in (1, 30):
            c.validate('pump_request', {'action': 'on', 'duration_s': seconds}, self.checks)

    def test_utc_z_required(self):
        base = c.load(c.CONTRACTS / 'fixtures/plant_summary.online.json')
        base['latest']['time'] = '2026-11-01T03:00:00+00:00'
        with self.assertRaises(Exception):
            c.validate('plant_summary', base, self.checks)

    def test_nested_ws_plant_identity(self):
        base = c.load(c.CONTRACTS / 'fixtures/ws_event.diagnosis.json')
        base['plant_id'] = 'plant-02'
        with self.assertRaisesRegex(ValueError, 'plant differs'):
            c.validate('ws_event', base, self.checks)

    def test_ws_disease_cap_without_diagnosis_context(self):
        base = c.load(c.CONTRACTS / 'fixtures/ws_event.reading.json')
        base['health'].update(value=.6, state='warning', disease_capped=True)
        c.validate('ws_event', base, self.checks)
        base['health']['value'] = .5
        with self.assertRaises(ValueError):
            c.validate('ws_event', base, self.checks)

    def test_cli_fails_for_malformed_negative_or_missing_reference(self):
        for mode in ('malformed', 'unknown_schema', 'unresolved_ref', 'valid_negative'):
            with self.subTest(mode=mode), tempfile.TemporaryDirectory(dir=SCRIPT.parent / 'tests') as directory:
                contracts = Path(directory) / 'contracts'
                shutil.copytree(c.CONTRACTS, contracts)
                if mode == 'malformed':
                    (contracts/'fixtures/invalid/telemetry.broken.json').write_text('{', encoding='utf-8')
                elif mode == 'unknown_schema':
                    (contracts/'fixtures/invalid/unknown.broken.json').write_text('{}', encoding='utf-8')
                elif mode == 'unresolved_ref':
                    path = contracts/'schemas/telemetry.json'
                    schema = c.load(path)
                    schema['properties']['fw'] = {'$ref': 'missing.json'}
                    path.write_text(json.dumps(schema), encoding='utf-8')
                else:
                    shutil.copyfile(contracts/'fixtures/telemetry.normal.json',
                                    contracts/'fixtures/invalid/telemetry.actually_valid.json')
                with patch.object(c, 'CONTRACTS', contracts), contextlib.redirect_stdout(io.StringIO()):
                    self.assertEqual(1, c.main())


if __name__ == '__main__':
    unittest.main()
