"""Only hand-built boxes/metadata; no images, model libraries, services or GPU."""
import copy
import math
import unittest
from datetime import datetime, timezone

from evaluation import digest, evaluate, iou, validate_manifest, wilson
from run_baseline import MODEL_SHA256, validate_grant


def row(index, positive=True, split="validation", kind="leaf_only"):
    return {"id": str(index), "path": f"images/{index}.png", "sha256": digest(index),
            "source": "synthetic-test", "source_revision": "1", "license": "test-only",
            "annotation_reviewer": "unit-test", "annotation_status": "exhaustive_reviewed",
            "capture_group": str(index), "origin_group": str(index), "near_duplicate_group": str(index),
            "split": split, "kind": "fruit" if positive else kind, "boxes": [[.1, .1, .3, .3]] if positive else []}


def prediction(box=(.1, .1, .3, .3), score=.8):
    return {"box": list(box), "score": score}


class FruitEvaluationTests(unittest.TestCase):
    def test_zero_alarm_is_not_perfect_precision(self):
        out = evaluate([row(1, False)], {"1": []}, "validation")["overall"]
        self.assertEqual(out["negative_false_alarm_rate"], 0)
        self.assertIsNone(out["precision"])
        self.assertIsNone(out["recall"])
        self.assertGreater(out["negative_false_alarm_rate_wilson95"][1], .7)

    def test_leaf_false_alarm_and_count_cancellation(self):
        rows = [row(1), row(2, False), row(3)]
        preds = {"1": [prediction()], "2": [prediction()], "3": []}
        out = evaluate(rows, preds, "validation")["overall"]
        self.assertEqual((out["tp"], out["fp"], out["fn"]), (1, 1, 1))
        self.assertEqual(out["precision"], .5)
        self.assertEqual(out["recall"], .5)
        self.assertEqual(out["negative_false_alarm_rate"], 1)
        self.assertEqual(out["count_bias"], 0)
        self.assertAlmostEqual(out["count_mae"], 2 / 3)

    def test_duplicate_box_is_fp(self):
        out = evaluate([row(1)], {"1": [prediction(), prediction(score=.9)]}, "validation")
        self.assertEqual(out["overall"]["fp"], 1)
        self.assertEqual(out["images"][0]["matches"][0]["prediction"], 1)

    def test_high_score_wrong_box_cannot_match_on_count(self):
        out = evaluate([row(1)], {"1": [prediction((.7, .7, .9, .9), 1)]}, "validation")["overall"]
        self.assertEqual((out["tp"], out["fp"], out["fn"], out["count_mae"]), (0, 1, 1, 0))

    def test_score_zero_does_not_get_silently_thresholded(self):
        self.assertEqual(evaluate([row(1, False)], {"1": [prediction(score=0)]}, "validation")["overall"]["fp"], 1)

    def test_missing_negative_result_rejected(self):
        with self.assertRaises(ValueError):
            evaluate([row(1, False)], {}, "validation")

    def test_extra_image_result_rejected(self):
        with self.assertRaises(ValueError):
            evaluate([row(1)], {"1": [], "2": []}, "validation")

    def test_split_never_implicit(self):
        with self.assertRaises(ValueError):
            evaluate([row(1)], {"1": []}, "test")

    def test_invalid_box_rejected(self):
        for b in ((0, 0, 0, .1), (-.1, 0, .1, .1), (0, 0, 1.1, .1), (0, 0, math.nan, .1), (False, 0, .1, .1)):
            with self.subTest(box=b), self.assertRaises(ValueError):
                evaluate([row(1)], {"1": [prediction(b)]}, "validation")

    def test_invalid_score_rejected(self):
        for score in (True, math.inf, math.nan, -.1, 1.1, None):
            with self.subTest(score=score), self.assertRaises(ValueError):
                evaluate([row(1)], {"1": [prediction(score=score)]}, "validation")

    def test_group_leakage_rejected(self):
        for key in ("sha256", "capture_group", "origin_group", "near_duplicate_group"):
            a, b = row(1), row(2, split="test")
            b[key] = a[key]
            with self.subTest(key=key), self.assertRaises(ValueError):
                validate_manifest([a, b])

    def test_same_group_same_split_allowed(self):
        a, b = row(1), row(2)
        b["capture_group"] = a["capture_group"]
        self.assertEqual(len(validate_manifest([a, b])), 64)

    def test_crop_origin_leakage_rejected(self):
        a, crop = row(1, split="train"), row(2, False, split="test")
        crop["origin_group"] = a["origin_group"]
        with self.assertRaises(ValueError):
            validate_manifest([a, crop])

    def test_unreviewed_or_missing_rights_rejected(self):
        for key in ("annotation_status", "license", "annotation_reviewer", "near_duplicate_group"):
            a = row(1)
            a[key] = ""
            with self.subTest(key=key), self.assertRaises(ValueError):
                validate_manifest([a])

    def test_negative_annotation_cannot_have_fruit(self):
        a = row(1, False)
        a["boxes"] = [[.1, .1, .3, .3]]
        with self.assertRaises(ValueError):
            validate_manifest([a])

    def test_unsafe_paths_rejected(self):
        for path in ("../a.png", "/a.png", "C:/a.png", "a\\b.png"):
            a = row(1)
            a["path"] = path
            with self.subTest(path=path), self.assertRaises(ValueError):
                validate_manifest([a])

    def test_digest_changes_after_label_or_split_change(self):
        a = [row(1)]
        before = validate_manifest(a)
        b = copy.deepcopy(a)
        b[0]["boxes"][0][0] = .11
        self.assertNotEqual(before, validate_manifest(b))
        b = copy.deepcopy(a)
        b[0]["split"] = "test"
        self.assertNotEqual(before, validate_manifest(b))

    def test_kind_breakdown_distinguishes_leaf_soil(self):
        out = evaluate([row(1, False), row(2, False, kind="soil")], {"1": [prediction()], "2": []}, "validation")
        self.assertEqual(out["by_kind"]["leaf_only"]["fp_per_image"], 1)
        self.assertEqual(out["by_kind"]["soil"]["fp_per_image"], 0)

    def test_iou_and_empty_confidence_interval(self):
        self.assertEqual(iou([0, 0, 1, 1], [0, 0, 1, 1]), 1)
        self.assertIsNone(wilson(0, 0))

    def test_tensor_file_ids_cannot_escape_run(self):
        for value in ("../oops", "/root", "C:foo", "a/b"):
            a = row(1)
            a["id"] = value
            with self.subTest(value=value), self.assertRaises(ValueError):
                validate_manifest([a])

    def test_negative_fp_rate_uses_negative_denominator(self):
        rows = [row(1), row(2), row(3, False), row(4, False, kind="soil")]
        out = evaluate(rows, {"1": [prediction(), prediction()], "2": [], "3": [prediction(), prediction()], "4": []}, "validation")["overall"]
        self.assertEqual(out["fp_per_image"], .75)
        self.assertEqual(out["negative_fp_per_image"], 1)

    def test_runner_refuses_without_explicit_scoped_grant(self):
        with self.assertRaises(ValueError):
            validate_grant({}, "manifest", 1)

    def test_runner_pins_manifest_owner_model_and_expiry(self):
        now = datetime(2026, 11, 3, tzinfo=timezone.utc)
        grant = {"authorized": True, "scope": "fruit_cpu_baseline_only", "owner": "/root/fruit_quality_1103",
                 "model_sha256": MODEL_SHA256, "manifest_sha256": "manifest", "expires_utc": "2026-11-03T01:00:00Z",
                 "max_images": 60, "threads": 2, "max_seconds": 600}
        validate_grant(grant, "manifest", 1, now)
        for key, value in (("authorized", False), ("scope", "train"), ("owner", "another-agent"), ("model_sha256", "wrong"),
                           ("manifest_sha256", "changed"), ("expires_utc", "2026-11-02T00:00:00Z"), ("threads", 8), ("max_seconds", 601)):
            bad = dict(grant, **{key: value})
            with self.subTest(key=key), self.assertRaises(ValueError):
                validate_grant(bad, "manifest", 1, now)


if __name__ == "__main__":
    unittest.main()
