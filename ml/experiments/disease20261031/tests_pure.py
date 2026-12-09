"""Actual protocol/I/O tests with stdlib fakes, not pretend model accuracy tests."""
import ast
import copy
import io
import json
import math
import os
import random
import sys
import tempfile
import unittest
from datetime import datetime, timedelta, timezone
from pathlib import Path
from unittest.mock import patch

import data
import protocol as p
import selection as s

POLICY = p.read_json(p.ROOT / "policy.json")


def row(index, label=None, role="auto", domain="legacy_field"):
    rng = random.Random(731 + index)
    return {"path": f"images/{index}.jpg", "label": label or p.LABELS[0], "sha256": p.digest(index), "phash": f"{rng.getrandbits(64):016x}",
            "domain": domain, "role": role, "source": "fixture", "source_version": "v1", "origin_id": f"origin:{index}", "capture_group": f"leaf:{index}",
            "license": "test-fixture-only", "rights_reviewed_by": "test", "annotation_reviewed_by": "test", "lineage": "new_reviewed_capture_groups"}


def observed(state, epoch, f1=.6, pv=.98):
    state, decision = s.observe_epoch(state, epoch, f1, pv, POLICY)
    checksum = p.digest(epoch) if decision["improved"] else None
    if checksum:
        state = s.bind_best(state, checksum, POLICY)
    history = {"epoch": epoch + 1, "pd_select_macro_f1": f1, "pv_val_macro_f1": pv, "new_best_sha256": checksum, "selection_after": state}
    return state, decision, history


class DataTests(unittest.TestCase):
    def test_bktree_matches_brute_force_and_transitive_duplicate_groups(self):
        values = [random.Random(i).getrandbits(64) for i in range(200)] + [0, 1, 3, 7]
        tree = data.BKTree()
        for i, value in enumerate(values):
            self.assertEqual(set(tree.near(value, 4)), {j for j in range(i) if (values[j] ^ value).bit_count() <= 4})
            tree.add(value, i)

    def test_group_split_is_order_independent_and_group_disjoint(self):
        rows = [row(i) for i in range(60)]
        rows[1]["capture_group"] = rows[0]["capture_group"]
        first = data.prepare(rows, POLICY); second = data.prepare(list(reversed(rows)), POLICY)
        self.assertEqual(first, second)
        groups = {}
        for r in first["rows"]:
            self.assertEqual(groups.setdefault(r["group_id"], r["role"]), r["role"])

    def test_frozen_test_never_filtered_and_overlapping_train_quarantined(self):
        test, train = row(1, role="pv_test", domain="pv"), row(2, role="train", domain="pv")
        train["sha256"] = test["sha256"]
        plan = data.prepare([test, train], POLICY)
        self.assertEqual(plan["rows"][0]["path"], test["path"])
        self.assertEqual(plan["quarantine"][0]["path"], train["path"])

    def test_conflicting_duplicate_labels_quarantined(self):
        rows = [row(1), row(2, p.LABELS[1])]; rows[1]["phash"] = rows[0]["phash"]
        self.assertEqual(len(data.prepare(rows, POLICY)["quarantine"]), 2)

    def test_multiple_labels_on_same_plant_capture_group_stay_together(self):
        rows = [row(10), row(11, p.LABELS[1])]; rows[1]["capture_group"] = rows[0]["capture_group"]
        result = data.prepare(rows, POLICY)
        self.assertEqual(len(result["rows"]), 2); self.assertEqual(len(result["quarantine"]), 0)
        self.assertEqual(result["rows"][0]["role"], result["rows"][1]["role"])

    def test_missing_blind_data_is_explicitly_not_ready(self):
        plan = data.prepare([row(i) for i in range(30)], POLICY)
        self.assertFalse(plan["blind_quality_ready"]); self.assertFalse(plan["old_tests_are_blind"])

    def test_field_lineage_review_and_safe_paths_required(self):
        for mutation in [{"path": "../release/model.onnx"}, {"path": "C:/data/x.jpg"}, {"rights_reviewed_by": ""}, {"domain": "field", "lineage": "unreviewed"}]:
            value = {**row(1), **mutation}
            with self.assertRaises(ValueError):
                data.prepare([value], POLICY)

    def test_domain_balance_repeat_cap_and_impossible_capacity(self):
        rows = [row(i, p.LABELS[i % 10], "train", "pv" if i < 800 else "legacy_field") for i in range(1000)]
        probabilities = data.probabilities(rows, POLICY)
        self.assertAlmostEqual(sum(probabilities[:800]), .8); self.assertAlmostEqual(sum(probabilities), 1)
        self.assertLessEqual(max(probabilities) * len(rows), POLICY["expected_repeat_cap"] + 1e-8)
        with self.assertRaises(ValueError):
            data.probabilities(rows[:800] + [rows[800]], {**POLICY, "expected_repeat_cap": 1})


class SelectionTests(unittest.TestCase):
    def test_head_never_eligible_and_fine_resets_once(self):
        state = s.initial_selection()
        for epoch in range(POLICY["head_epochs"]):
            state, decision, _ = observed(state, epoch, 1., 1.)
            self.assertFalse(decision["eligible"]); self.assertIsNone(state["best"])
        state, decision, _ = observed(state, POLICY["head_epochs"])
        self.assertTrue(decision["eligible"]); self.assertEqual(state["bad"], 0)
        state, _, _ = observed(state, POLICY["head_epochs"] + 1)
        self.assertEqual(state["bad"], 1)

    def test_pv_guard_applied_when_best_saved(self):
        state = s.initial_selection()
        for epoch in range(3):
            state, decision, _ = observed(state, epoch, 1., .9)
            self.assertFalse(decision["eligible"])
        self.assertIsNone(state["best"])

    def test_tie_keeps_old_best_and_guard_fail_counts_patience(self):
        state = s.initial_selection()
        for epoch in range(3):
            state, _, _ = observed(state, epoch)
        best = copy.deepcopy(state["best"])
        state, _, _ = observed(state, 3); self.assertEqual(state["best"], best)
        for epoch in range(4, 7):
            state, _, _ = observed(state, epoch, 1., .1)
        self.assertTrue(state["stopped"]); self.assertEqual(state["bad"], 4)

    def test_no_eligible_runs_full_budget_then_stops_without_fallback(self):
        state = s.initial_selection()
        for epoch in range(12):
            state, _, _ = observed(state, epoch, .8, .7)
            self.assertEqual(state["stopped"], epoch == 11)
        self.assertIsNone(state["best"])

    def test_resume_binds_identity_rng_and_replayed_history(self):
        state = s.initial_selection(); history = []
        for epoch in range(4):
            state, _, record = observed(state, epoch); history.append(record)
        rng = {"random": [1], "numpy": [2], "torch": [3], "cuda": [[4]]}
        saved = {"identity": {"source": "fixed"}, "selection": state, "epoch": 3, "stage": "fine", "model": {}, "optimizer": {}, "scaler": {},
                 "scheduler": {}, "rng": rng, "rng_sha256": p.digest(rng), "history": history}
        self.assertEqual(s.validate_resume(saved, saved["identity"], POLICY), 4)
        for key, value in [("identity", {}), ("rng_sha256", "0" * 64), ("history", history[:-1])]:
            changed = copy.deepcopy(saved); changed[key] = value
            with self.assertRaises(ValueError):
                s.validate_resume(changed, saved["identity"], POLICY)


class IoMetricsTests(unittest.TestCase):
    def test_interrupted_checkpoint_pointer_preserves_previous_bytes(self):
        with tempfile.TemporaryDirectory() as name:
            folder = Path(name)
            first = p.commit_checkpoint(folder, lambda value, f: f.write(value), b"first")
            with patch.object(p.os, "replace", side_effect=OSError("interrupted before pointer commit")):
                with self.assertRaises(OSError):
                    p.commit_checkpoint(folder, lambda value, f: f.write(value), b"second")
            self.assertEqual(p.read_json(folder / "latest.json"), first)
            self.assertEqual(p.verify_pointer(folder, first).read_bytes(), b"first")
            with patch.object(p, "atomic_json", side_effect=OSError("new file durable but pointer commit interrupted")):
                with self.assertRaises(OSError):
                    p.commit_checkpoint(folder, lambda value, f: f.write(value), b"third")
            self.assertEqual(p.read_json(folder / "latest.json"), first)
            self.assertEqual(p.verify_pointer(folder, first).read_bytes(), b"first")

    def test_tampered_pointer_or_checkpoint_rejected(self):
        with tempfile.TemporaryDirectory() as name:
            pointer = p.commit_checkpoint(Path(name), lambda value, f: f.write(value), b"valid")
            with self.assertRaises(ValueError):
                p.verify_pointer(Path(name), {**pointer, "file": "../release/model.onnx"})
            (Path(name) / pointer["file"]).write_bytes(b"tampered")
            with self.assertRaises(ValueError):
                p.verify_pointer(Path(name), pointer)

    def test_lock_does_not_steal_other_process_and_cleans_own(self):
        with tempfile.TemporaryDirectory() as name:
            with p.process_lock(name):
                with self.assertRaises(FileExistsError):
                    with p.process_lock(name):
                        pass
            self.assertFalse((Path(name) / "process.lock").exists())

    def test_grant_is_bound_to_source_action_and_expiration(self):
        with tempfile.TemporaryDirectory() as name:
            path = Path(name) / "grant.json"; now = datetime.now(timezone.utc)
            grant = {"source_id": p.source_identity(), "resource_owner": "disease20261031", "manager_released_resources": True,
                     "other_gpu_jobs_held": True, "approved_by": "test-fixture-not-real-permission", "allowed_actions": ["train"], "expires_at_utc": (now + timedelta(minutes=1)).isoformat()}
            p.atomic_json(path, grant); p.require_grant(path, "train", now)
            for action, moment in [("smoke", now), ("train", now + timedelta(minutes=2))]:
                with self.assertRaises(RuntimeError):
                    p.require_grant(path, action, moment)

    def test_requirements_changes_source_identity(self):
        with tempfile.TemporaryDirectory() as name, patch.object(p, "ROOT", Path(name)):
            path = Path(name) / "requirements.txt"; path.write_text("torch==2.7.1")
            before = p.source_identity(); path.write_text("torch==0.0.0")
            self.assertNotEqual(before, p.source_identity())

    def test_cli_denies_ungranted_train_before_runtime_import(self):
        import run_local
        with tempfile.TemporaryDirectory() as name, patch.object(run_local, "ROOT", Path(name)):
            with patch.object(sys, "argv", ["run_local.py", "train"]):
                with self.assertRaisesRegex(RuntimeError, "Await manager"):
                    run_local.main()
        self.assertNotIn("runtime", sys.modules)

    def test_stable_softmax_and_metrics_include_absent_class_support(self):
        self.assertAlmostEqual(sum(p.softmax([10000.] + [-10000.] * 9)), 1.)
        result = p.metrics([{"label": p.LABELS[0], "logits": [8.] + [0.] * 9}])
        self.assertEqual(result["accuracy"], 1.); self.assertEqual(result["support"], [1] + [0] * 9)
        self.assertIsNone(result["recall"][1]); self.assertEqual(p.wilson(0, 0), [0., 1.])

    def test_calibration_rejects_test_rows_and_does_not_claim_small_support(self):
        positive = [{"label": p.LABELS[0], "logits": [8.] + [0.] * 9, "role": "cal"}] * 10
        result = p.calibrate(positive, [], POLICY)
        self.assertFalse(result["quality_gate_passed"]); self.assertEqual(result["threshold"], .6)
        with self.assertRaises(ValueError):
            p.calibrate([{**positive[0], "role": "blind"}], [], POLICY)

    def test_pv_regression_and_per_class_loss_block_quality(self):
        baseline = [{"path": str(i), "truth": p.LABELS[0], "probabilities": [.99] + [.01 / 9] * 9} for i in range(30)]
        predictions = [{"path": str(i), "label": p.LABELS[0], "logits": [0., 10.] + [0.] * 8} for i in range(30)]
        result = p.regression_comparison(predictions, baseline, POLICY)
        self.assertFalse(result["pv_guard_passed"]); self.assertEqual(result["maximum_supported_class_recall_drop"], 1.)

    def test_compile_all_sources_and_no_heavy_imports_in_pure_process(self):
        for path in p.ROOT.glob("*.py"):
            compile(path.read_text(encoding="utf-8"), str(path), "exec")
        for name in ("torch", "torchvision", "numpy", "onnx", "onnxruntime", "PIL", "imagehash"):
            self.assertFalse(any(key == name or key.startswith(name + ".") for key in sys.modules), name)
        tree = ast.parse((p.ROOT / "run_local.py").read_text())
        self.assertFalse(any(isinstance(n, ast.ImportFrom) and n.module == "runtime" for n in tree.body))


class PreprocessParityTests(unittest.TestCase):
    def test_exif_orientation_happens_before_rgb_without_loading_pil(self):
        from preprocess_parity import oriented_rgb
        calls = []; result = object()
        class Original:
            def convert(self, color):
                raise AssertionError("RGB conversion before EXIF transpose")
        class Transposed:
            def convert(self, color):
                calls.append(("convert", color)); return result
        class Ops:
            @staticmethod
            def exif_transpose(image):
                self.assertIsInstance(image, Original); calls.append("exif_transpose"); return Transposed()
        self.assertIs(oriented_rgb(Original(), Ops), result)
        self.assertEqual(calls, ["exif_transpose", ("convert", "RGB")])

    def test_actual_dataset_applies_shared_orientation_before_both_transforms(self):
        tree = ast.parse((p.ROOT / "runtime.py").read_text(encoding="utf-8"))
        dataset = next(n for n in ast.walk(tree) if isinstance(n, ast.ClassDef) and n.name == "Dataset")
        item = next(n for n in dataset.body if isinstance(n, ast.FunctionDef) and n.name == "__getitem__")
        transform = next(n for n in ast.walk(item) if isinstance(n, ast.Call) and isinstance(n.func, ast.Attribute) and n.func.attr == "transform")
        self.assertEqual(ast.unparse(transform.args[0]), "oriented_rgb(image, ImageOps)")
        initialize = next(n for n in dataset.body if isinstance(n, ast.FunctionDef) and n.name == "__init__")
        self.assertTrue(any(isinstance(n, ast.IfExp) and ast.unparse(n) == "augmentation if train else inference" for n in ast.walk(initialize)))

    def test_legacy_phash_stays_on_raw_rgb_pixels(self):
        tree = ast.parse((p.ROOT / "runtime.py").read_text(encoding="utf-8"))
        phash = next(n for n in ast.walk(tree) if isinstance(n, ast.Call) and isinstance(n.func, ast.Attribute) and n.func.attr == "phash")
        self.assertEqual(ast.unparse(phash.args[0]), "image.convert('RGB')")

    def test_api_reference_is_actual_reviewed_helpers_without_engine_or_imports(self):
        from preprocess_parity import api_helpers_ast, helpers_digest, EXPECTED_API_HELPERS_SHA256
        source = (p.REPO / "model-server/app/inference.py").read_text(encoding="utf-8")
        tree = api_helpers_ast(source)
        self.assertEqual(helpers_digest(tree), EXPECTED_API_HELPERS_SHA256)
        self.assertFalse(any(isinstance(n, (ast.Import, ast.ImportFrom)) for n in ast.walk(tree)))
        self.assertFalse(any(isinstance(n, ast.ClassDef) and n.name == "Engine" for n in tree.body))
        compile(tree, "reviewed-server-helpers", "exec")
        changed = api_helpers_ast(source.replace("ImageOps.exif_transpose(image).convert(\"RGB\")", "image.convert(\"RGB\")"))
        self.assertNotEqual(helpers_digest(changed), EXPECTED_API_HELPERS_SHA256)


class OptimizerUpdateTests(unittest.TestCase):
    class AdamW:
        def __init__(self):
            self.state = {}; self.weight = 1.
        def step(self):
            previous = self.state.get("parameter", {}).get("step", 0)
            self.state["parameter"] = {"step": previous + 1}
            self.weight -= .1

    class Scaler:
        def __init__(self, applied):
            self.applied = iter(applied); self.scale = 65536.; self.skipped = False
        def get_scale(self):
            return self.scale
        def step(self, optimizer):
            self.skipped = not next(self.applied)
            if not self.skipped:
                optimizer.step()
            return None  # AdamW returns None even when an update was applied.
        def update(self):
            if self.skipped:
                self.scale *= .5

    class Scheduler:
        def __init__(self):
            self.calls = 0
        def step(self):
            self.calls += 1

    def test_skipped_amp_step_is_not_reported_as_optimizer_update(self):
        from optimizer_updates import observed_scaled_step, advance_scheduler_after_updates
        optimizer = self.AdamW(); scaler = self.Scaler([False, True]); scheduler = self.Scheduler()
        skipped = observed_scaled_step(optimizer, scaler)
        self.assertFalse(skipped["applied"]); self.assertEqual(optimizer.state, {}); self.assertEqual(optimizer.weight, 1.)
        self.assertEqual(skipped["amp_scale_after"], 32768.)
        with self.assertRaisesRegex(RuntimeError, "ZERO_APPLIED"):
            advance_scheduler_after_updates(scheduler, 0)
        self.assertEqual(scheduler.calls, 0)
        applied = observed_scaled_step(optimizer, scaler)
        self.assertTrue(applied["applied"]); self.assertEqual(applied["optimizer_step_total_after"], 1)
        self.assertNotEqual(optimizer.weight, 1.)
        advance_scheduler_after_updates(scheduler, 1); self.assertEqual(scheduler.calls, 1)

    def test_resumed_optimizer_update_counter_advances_from_committed_state(self):
        from optimizer_updates import optimizer_step_total, observed_scaled_step
        first = self.AdamW(); observed_scaled_step(first, self.Scaler([True]))
        resumed = self.AdamW(); resumed.state = copy.deepcopy(first.state); resumed.weight = first.weight
        before = optimizer_step_total(resumed); record = observed_scaled_step(resumed, self.Scaler([True]))
        self.assertTrue(record["applied"]); self.assertEqual(before, 1)
        self.assertEqual(record["optimizer_step_total_after"], 2); self.assertLess(resumed.weight, first.weight)

    def test_partial_skips_keep_one_epoch_scheduler_advance(self):
        from optimizer_updates import observed_scaled_step, advance_scheduler_after_updates
        optimizer = self.AdamW(); scaler = self.Scaler([False, True, False, True]); scheduler = self.Scheduler()
        applied = skipped = 0
        for _ in range(4):
            result = observed_scaled_step(optimizer, scaler)
            applied += int(result["applied"]); skipped += int(not result["applied"])
        advance_scheduler_after_updates(scheduler, applied)
        self.assertEqual((applied, skipped, scheduler.calls), (2, 2, 1))

    def test_zero_update_epoch_fails_even_in_head_stage(self):
        from optimizer_updates import advance_scheduler_after_updates
        for scheduler in [None, self.Scheduler()]:
            with self.assertRaisesRegex(RuntimeError, "ZERO_APPLIED"):
                advance_scheduler_after_updates(scheduler, 0)
            if scheduler:
                self.assertEqual(scheduler.calls, 0)

    def test_invalid_or_regressed_state_counters_fail_closed(self):
        from optimizer_updates import optimizer_step_total, observed_scaled_step
        optimizer = self.AdamW()
        for invalid in [-1, .5, float("nan"), True]:
            optimizer.state = {"p": {"step": invalid}}
            with self.assertRaises(ValueError):
                optimizer_step_total(optimizer)
        optimizer.state = {"p": {"step": 3}}
        class RegressingScaler(self.Scaler):
            def step(self, optimizer):
                optimizer.state = {"p": {"step": 2}}
        with self.assertRaisesRegex(ValueError, "regressed"):
            observed_scaled_step(optimizer, RegressingScaler([True]))

    def test_smoke_is_bounded_and_result_uses_observed_not_literal_success(self):
        from optimizer_updates import SMOKE_MAX_UPDATE_ATTEMPTS
        self.assertEqual(SMOKE_MAX_UPDATE_ATTEMPTS, 8)
        tree = ast.parse((p.ROOT / "runtime.py").read_text(encoding="utf-8"))
        update = next(n for n in ast.walk(tree) if isinstance(n, ast.FunctionDef) and n.name == "smoke_update")
        self.assertTrue(any(isinstance(n, ast.Call) and ast.unparse(n) == "range(SMOKE_MAX_UPDATE_ATTEMPTS)" for n in ast.walk(update)))
        self.assertTrue(any(isinstance(n, ast.If) and ast.unparse(n.test) == "not changed" and any(isinstance(c, ast.Raise) for c in n.body) for n in ast.walk(update)))
        reports = [(key.value, value) for node in ast.walk(tree) if isinstance(node, ast.Dict) for key, value in zip(node.keys, node.values) if isinstance(key, ast.Constant)]
        for name in ["optimizer_step", "reconstructed_optimizer_step"]:
            value = next(value for key, value in reports if key == name)
            self.assertIsInstance(value, ast.Subscript)
        guard = next(n for n in ast.walk(tree) if isinstance(n, ast.Call) and ast.unparse(n) == "advance_scheduler_after_updates(scheduler, applied_updates)")
        validation = next(n for n in ast.walk(tree) if isinstance(n, ast.Call) and isinstance(n.func, ast.Name) and n.func.id == "observe_epoch")
        self.assertLess(guard.lineno, validation.lineno)


if __name__ == "__main__":
    unittest.main(verbosity=2)
