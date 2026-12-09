"""Observe AdamW updates without trusting GradScaler.step's return value.

Stdlib only: real optimizer/scaler objects are supplied by the granted runtime;
pure tests supply stateful fakes that deliberately skip updates.
"""
import math

SMOKE_MAX_UPDATE_ATTEMPTS = 8


def optimizer_step_total(optimizer):
    total = 0
    for state in optimizer.state.values():
        value = state.get("step", 0)
        if hasattr(value, "item"):
            value = value.item()
        if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value) or value < 0 or int(value) != value:
            raise ValueError("Invalid AdamW state step counter")
        total += int(value)
    return total


def observed_scaled_step(optimizer, scaler):
    before = optimizer_step_total(optimizer); scale_before = float(scaler.get_scale())
    scaler.step(optimizer)
    scaler.update()
    after = optimizer_step_total(optimizer)
    if after < before:
        raise ValueError("AdamW state step counters regressed")
    return {"applied": after > before, "optimizer_step_total_before": before, "optimizer_step_total_after": after,
            "amp_scale_before": scale_before, "amp_scale_after": float(scaler.get_scale())}


def advance_scheduler_after_updates(scheduler, applied_updates):
    if type(applied_updates) is not int or applied_updates < 1:
        raise RuntimeError("ZERO_APPLIED_OPTIMIZER_UPDATES: epoch/scheduler must not advance")
    if scheduler is not None:
        scheduler.step()
