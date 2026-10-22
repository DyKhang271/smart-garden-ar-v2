"""Fine-only guarded selection and resume contracts. Standard library only."""
import copy
import hashlib
import json
import math

PROTOCOL = {
    "version": "revision02-fine-only-pv-guard-v1",
    "eligible_stage": "fine",
    "order": ["pd_select_macro_f1", "pv_val_macro_f1"],
    "strict_improvement": True,
    "identical_score": "keep_earlier_checkpoint_and_increment_bad",
    "patience": "after_first_eligible_every_nonimproving_fine_epoch_including_guard_failure",
    "no_eligible": "stop_after_max_fine_without_calibration_test_or_export",
    "old_tests": "development_and_regression_only_not_blind_field",
}


class NoEligibleCandidate(RuntimeError):
    """A validation decision, never permission to export a fallback."""


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(",", ":"),
                                      ensure_ascii=False).encode()).hexdigest()


def stage_for(epoch, policy):
    if type(epoch) is not int or not 0 <= epoch < policy["head_epochs"] + policy["fine_epochs"]:
        raise ValueError("Epoch outside fixed head/fine budget")
    return "head" if epoch < policy["head_epochs"] else "fine"


def initial_selection():
    return dict(version=PROTOCOL["version"], last_epoch=-1, stage="head",
                fine_started=False, best=None, bad=0, stopped=False)


def valid_sha(value):
    return isinstance(value, str) and len(value) == 64 and all(c in "0123456789abcdef" for c in value)


def validate_selection(state, policy):
    if state["version"] != PROTOCOL["version"]:
        raise ValueError("Selection protocol changed")
    epoch = state["last_epoch"]
    if type(epoch) is not int or epoch < -1:
        raise ValueError("Invalid last epoch")
    expected = stage_for(epoch, policy) if epoch >= 0 else "head"
    if (state["stage"] != expected or type(state["fine_started"]) is not bool
            or type(state["stopped"]) is not bool or state["fine_started"] != (expected == "fine")):
        raise ValueError("Selection stage/boundary mismatch")
    if type(state["bad"]) is not int or state["bad"] < 0:
        raise ValueError("Invalid patience counter")
    best = state["best"]
    if best is None:
        if state["bad"] != 0:
            raise ValueError("Patience must not start before first eligible")
    else:
        if (not state["fine_started"] or stage_for(best["epoch"], policy) != "fine"
                or best["epoch"] > epoch or not valid_sha(best["sha256"])
                or best["file"] != "checkpoints/" + best["sha256"] + ".pt"):
            raise ValueError("Invalid eligible best checkpoint identity")
        score = best["score"]
        if (len(score) != 2 or any(not math.isfinite(v) or not 0 <= v <= 1 for v in score)
                or score[1] < policy["baseline_pv_val_macro_f1"] - policy["pv_val_macro_f1_drop_guard"]):
            raise ValueError("Stored best fails validation guard")
        if state["bad"] > epoch - best["epoch"]:
            raise ValueError("Patience incompatible with best epoch")
    should_stop = epoch == policy["head_epochs"] + policy["fine_epochs"] - 1 or (
        best is not None and state["bad"] >= policy["patience"])
    if state["stopped"] != should_stop:
        raise ValueError("Stored stopping decision changed")
    return state


def observe_epoch(state, epoch, pd_f1, pv_f1, policy):
    """Return an uncommitted transition; bind the new checkpoint SHA before saving."""
    validate_selection(state, policy)
    if state["stopped"] or epoch != state["last_epoch"] + 1:
        raise ValueError("Stopped or nonsequential selection transition")
    if any(not math.isfinite(v) or not 0 <= v <= 1 for v in (pd_f1, pv_f1)):
        raise ValueError("Nonfinite/out-of-range validation score")
    result = copy.deepcopy(state)
    stage = stage_for(epoch, policy)
    if stage == "fine" and not result["fine_started"]:
        result.update(fine_started=True, best=None, bad=0)
    result.update(stage=stage, last_epoch=epoch)
    floor = policy["baseline_pv_val_macro_f1"] - policy["pv_val_macro_f1_drop_guard"]
    eligible = stage == "fine" and pv_f1 >= floor
    score = [float(pd_f1), float(pv_f1)]
    improved = eligible and (result["best"] is None or tuple(score) > tuple(result["best"]["score"]))
    if improved:
        result.update(best=dict(epoch=epoch, score=score, sha256=None, file=None), bad=0)
    elif stage == "fine" and result["best"] is not None:
        result["bad"] += 1
    result["stopped"] = epoch == policy["head_epochs"] + policy["fine_epochs"] - 1 or (
        result["best"] is not None and result["bad"] >= policy["patience"])
    return result, dict(stage=stage, eligible=eligible, improved=improved, stop=result["stopped"])


def bind_best(state, checkpoint_sha, policy):
    result = copy.deepcopy(state)
    if not valid_sha(checkpoint_sha) or result["best"] is None or result["best"]["sha256"] is not None:
        raise ValueError("No pending best checkpoint or invalid SHA")
    result["best"].update(sha256=checkpoint_sha, file="checkpoints/" + checkpoint_sha + ".pt")
    return validate_selection(result, policy)


def validate_resume(saved, identity, policy):
    if saved["identity"] != identity:
        raise ValueError("Resume source/policy/candidate/splits/selection identity mismatch")
    selection = validate_selection(saved["selection"], policy)
    if saved["epoch"] != selection["last_epoch"] or saved["stage"] != selection["stage"]:
        raise ValueError("Resume epoch/stage mismatch")
    for name in ("model", "optimizer", "scaler", "rng", "history"):
        if name not in saved or saved[name] is None:
            raise ValueError("Missing resume state: " + name)
    if set(saved["rng"]) != {"random", "numpy", "torch", "cuda"}:
        raise ValueError("Incomplete RNG state")
    if digest(saved["rng"]) != saved["rng_sha256"]:
        raise ValueError("RNG checksum mismatch")
    if (saved["stage"] == "fine") != isinstance(saved["scheduler"], dict):
        raise ValueError("Scheduler does not match saved stage")
    if saved["stage"] == "head" and saved["scheduler"] is not None:
        raise ValueError("Head checkpoint has a scheduler")
    if [row["epoch"] for row in saved["history"]] != list(range(1, saved["epoch"]+2)):
        raise ValueError("History/checkpoint epoch mismatch")
    if replay_history(saved["history"], policy) != selection:
        raise ValueError("Selection best/tuple/epoch/SHA/patience differs from replayed history")
    return saved["epoch"] + 1


def replay_history(history, policy):
    state = initial_selection()
    for record in history:
        state, decision = observe_epoch(state, record["epoch"]-1,
            record["pd_select_macro_f1"], record["pv_val_macro_f1"], policy)
        if decision["improved"]:
            state = bind_best(state, record["new_best_sha256"], policy)
        elif record.get("new_best_sha256") is not None:
            raise ValueError("Nonimproving epoch cannot introduce a checkpoint")
        if record["selection_after"] != state:
            raise ValueError("Recorded selection transition differs from protocol")
    return validate_selection(state, policy)


def validate_complete(done, identity, policy):
    if done["identity"] != identity:
        raise ValueError("Completed candidate identity mismatch")
    state = validate_selection(done["selection"], policy)
    if not state["stopped"] or done["final_epoch"] != state["last_epoch"] + 1:
        raise ValueError("Candidate completed before stopping decision")
    if state["best"] is None:
        if done["status"] != "NO_ELIGIBLE_CANDIDATE" or done.get("best_sha256") is not None:
            raise ValueError("Ineligible candidate cannot have exported best")
    elif (done["status"] != "ELIGIBLE_VALIDATION_CANDIDATE"
          or done["best_sha256"] != state["best"]["sha256"]
          or [done["pd_select"]["macro_f1"], done["pv_val"]["macro_f1"]] != state["best"]["score"]):
        raise ValueError("Completed best metrics/SHA mismatch")
    return done


def choose_candidate(results, policy):
    for done in results.values():
        validate_complete(done, done["identity"], policy)
    eligible = {name: done for name, done in results.items() if done["status"] == "ELIGIBLE_VALIDATION_CANDIDATE"}
    if not eligible:
        raise NoEligibleCandidate("NO_ELIGIBLE_CANDIDATE: stop at validation, no calibration/test/export")
    # Dict order is the fixed recipe order; exact tuple ties retain the earlier recipe.
    return max(eligible, key=lambda name: tuple(eligible[name]["selection"]["best"]["score"]))


def require_training_coordination(coordination, source_id):
    if (not isinstance(coordination, dict) or coordination.get("source_id") != source_id
            or coordination.get("resource_owner") != "ml-revision02"
            or coordination.get("manager_released_resources") is not True
            or coordination.get("other_gpu_build_jobs_held") is not True):
        raise RuntimeError("Manager must coordinate exclusive ML resources before any model smoke/train/inference")
