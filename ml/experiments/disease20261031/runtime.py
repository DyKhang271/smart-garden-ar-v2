"""Lazy ML runtime, never executed by pure tests or source preparation.

Epoch-atomic resume follows the independently reviewed revision02 selection
semantics. This is a new isolated implementation; no historical files change.
"""
import math
import random
import time
from importlib.metadata import version
from pathlib import Path

from data import probabilities
from protocol import (BASELINE_SHA, LABELS, PREPROCESS, ROOT, atomic_json, calibrate,
                      commit_checkpoint, digest, file_sha, metrics, read_json, verify_pointer)
from protocol import regression_comparison, softmax, wilson
from preprocess_parity import oriented_rgb, smoke_api_preprocess_parity
from optimizer_updates import (SMOKE_MAX_UPDATE_ATTEMPTS, advance_scheduler_after_updates,
                               observed_scaled_step, optimizer_step_total)
from selection import (bind_best, initial_selection, observe_epoch, stage_for,
                       validate_resume, validate_selection)


def capture_rng(np, torch):
    state = np.random.get_state()
    return {"random": random.getstate(), "numpy": [state[0], state[1].tolist(), state[2], state[3], state[4]],
            "torch": torch.get_rng_state().tolist(), "cuda": [v.tolist() for v in torch.cuda.get_rng_state_all()]}


def restore_rng(saved, np, torch):
    random.setstate(saved["random"])
    name, keys, pos, gauss, cached = saved["numpy"]
    np.random.set_state((name, np.asarray(keys, dtype=np.uint32), pos, gauss, cached))
    torch.set_rng_state(torch.tensor(saved["torch"], dtype=torch.uint8))
    torch.cuda.set_rng_state_all([torch.tensor(v, dtype=torch.uint8) for v in saved["cuda"]])


def execute(args, folder, source_id, grant):
    policy = read_json(ROOT / "policy.json"); plan = read_json(folder / "plan.json")
    requirements = dict(line.split("==", 1) for line in (ROOT / "requirements.txt").read_text().splitlines() if "==" in line and not line.startswith("#"))
    dependencies = {name: version(name) for name in requirements}
    if any(dependencies[name].split("+", 1)[0] != expected for name, expected in requirements.items()):
        raise RuntimeError("Installed dependencies differ from source-bound requirements.txt; do not silently change runtime")
    prepared = read_json(folder / "preparation.json")
    if prepared != {"source_id": source_id, "plan_sha256": digest(plan), "model_loaded": False}:
        raise ValueError("Preparation/source/data manifest changed")
    if args.action == "verify-data":
        # Explicitly deferred until a resource grant: these are image decodes, not pure metadata tests.
        from PIL import Image, ImageOps
        import imagehash
        for row in plan["rows"]:
            path = (args.data_root / row["path"]).resolve()
            if not path.is_relative_to(args.data_root.resolve()) or path.is_symlink() or file_sha(path) != row["sha256"]:
                raise ValueError("Image path/hash changed: " + row["path"])
            with Image.open(path) as image:
                # Legacy pHash was computed on RGB before orientation correction.
                if str(imagehash.phash(image.convert("RGB"))) != row["phash"]:
                    raise ValueError("pHash metadata mismatch: " + row["path"])
                if image.width < 32 or image.height < 32:
                    raise ValueError("Image too small")
        atomic_json(folder / "verified-data.json", {"source_id": source_id, "split_sha256": plan["split_sha256"], "count": len(plan["rows"]), "dependencies": dependencies})
        print("VERIFIED_IMAGE_HASHES", len(plan["rows"])); return
    verified = read_json(folder / "verified-data.json")
    if verified != {"source_id": source_id, "split_sha256": plan["split_sha256"], "count": len(plan["rows"]), "dependencies": dependencies}:
        raise ValueError("Missing/stale image verification stamp")
    import numpy as np
    import torch
    import torchvision
    from PIL import Image, ImageOps, UnidentifiedImageError
    from torch import nn
    from torchvision import transforms as T
    from torchvision.transforms import InterpolationMode

    if not str(torch.__version__).startswith("2.7.1") or not str(torchvision.__version__).startswith("0.22.1"):
        raise RuntimeError("Unreviewed torch/torchvision version; expected existing 2.7.1/0.22.1 environment")
    torch.set_num_threads(policy["cpu_threads"])
    torch.use_deterministic_algorithms(True)
    if args.device == "cuda":
        if not torch.cuda.is_available():
            raise RuntimeError("Coordinated CUDA device unavailable")
        torch.cuda.set_per_process_memory_fraction(policy["cuda_memory_fraction"])
        torch.backends.cudnn.benchmark = False
    random.seed(policy["seed"]); np.random.seed(policy["seed"]); torch.manual_seed(policy["seed"]); torch.cuda.manual_seed_all(policy["seed"])
    inference = T.Compose([T.Resize(256, interpolation=InterpolationMode.BILINEAR), T.CenterCrop(224), T.ToTensor(), T.Normalize(PREPROCESS["mean"], PREPROCESS["std"])])
    augmentation = T.Compose([T.RandomResizedCrop(224, scale=(.75, 1.), ratio=(.85, 1.15), interpolation=InterpolationMode.BILINEAR),
                             T.RandomHorizontalFlip(), T.RandomRotation(12, interpolation=InterpolationMode.BILINEAR),
                             T.ColorJitter(.15, .15, .10, .02), T.ToTensor(), T.Normalize(PREPROCESS["mean"], PREPROCESS["std"])])
    data_root = args.data_root.resolve()
    class Dataset(torch.utils.data.Dataset):
        def __init__(self, rows, train=False, root=None):
            self.rows = rows; self.transform = augmentation if train else inference
            self.root = Path(root).resolve() if root is not None else data_root
        def __len__(self):
            return len(self.rows)
        def __getitem__(self, i):
            row = self.rows[i]; path = (self.root / row["path"]).resolve()
            if not path.is_relative_to(self.root) or file_sha(path) != row["sha256"]:
                raise ValueError("Changed image during execution")
            with Image.open(path) as image:
                value = self.transform(oriented_rgb(image, ImageOps))
            return value, LABELS.index(row["label"]) if row["label"] in LABELS else -1, i
    def loader(rows, train=False, epoch=0):
        generator = torch.Generator().manual_seed(policy["seed"] + epoch)
        sampler = torch.utils.data.WeightedRandomSampler(probabilities(rows, policy), len(rows), replacement=True, generator=generator) if train else None
        return torch.utils.data.DataLoader(Dataset(rows, train), batch_size=policy["batch_size"], sampler=sampler, shuffle=False, num_workers=0)
    partitions = {role: [r for r in plan["rows"] if r["role"] == role] for role in {r["role"] for r in plan["rows"]}}
    for role in ("train", "select", "cal", "pv_val", "pv_test", "legacy_test"):
        if not partitions.get(role):
            raise ValueError("Required development partition absent: " + role)
    def predict(model, rows):
        result = []; model.eval()
        with torch.inference_mode():
            for x, _, indices in loader(rows):
                logits = model(x.to(args.device)).float().cpu().tolist()
                result.extend({**rows[int(i)], "logits": values} for i, values in zip(indices, logits, strict=True))
        return result
    identity = {"source_id": source_id, "policy": policy, "split_sha256": plan["split_sha256"], "labels": LABELS,
                "preprocess": PREPROCESS, "baseline_sha256": BASELINE_SHA, "torch": str(torch.__version__), "torchvision": str(torchvision.__version__), "dependencies": dependencies}
    latest = read_json(folder / "latest.json") if (folder / "latest.json").exists() else None
    saved = torch.load(verify_pointer(folder, latest), map_location="cpu", weights_only=True) if latest else None
    # No network for resume/evaluation, nor implicit weights download in an unapproved environment.
    pretrained = args.action in {"train", "smoke"} and saved is None
    weights = torchvision.models.ConvNeXt_Tiny_Weights.IMAGENET1K_V1
    if pretrained:
        cache = Path(torch.hub.get_dir()) / "checkpoints" / weights.url.rsplit("/", 1)[1]
        if not cache.exists() and not args.allow_weight_download:
            raise RuntimeError("Pretrained weights not cached; explicit --allow-weight-download required after coordination")
        expected_prefix = cache.stem.rsplit("-", 1)[1]
        if cache.exists() and not file_sha(cache).startswith(expected_prefix):
            raise ValueError("Pretrained cache fails official URL hash prefix")
    model = torchvision.models.convnext_tiny(weights=weights if pretrained else None)
    model.classifier[2] = nn.Linear(model.classifier[2].in_features, 10)
    model = model.to(args.device)
    if saved:
        model.load_state_dict(saved["model"])
    if pretrained:
        if not file_sha(cache).startswith(expected_prefix):
            raise ValueError("Downloaded weights fail official URL hash prefix")
        atomic_json(folder / "pretrained.json", {"url": weights.url, "sha256": file_sha(cache), "note": "ImageNet pretraining, not tomato-disease accuracy"})
    identity["pretrained_weights_sha256"] = read_json(folder / "pretrained.json")["sha256"]
    if saved:
        start = validate_resume(saved, identity, policy); selection = saved["selection"]; history = saved["history"]
    else:
        start = 0; selection = initial_selection(); history = []
    atomic_json(folder / "environment.json", {"identity": identity, "grant": grant, "device": args.device,
                "gpu": torch.cuda.get_device_name(0) if args.device == "cuda" else None, "data_root": str(data_root)})
    if args.action == "smoke":
        if latest or any((folder / f).exists() for f in ["locked_selection.json", "test-started.json"]):
            raise RuntimeError("Use a fresh run folder for smoke; never mutate a training run")
        import onnxruntime as ort
        smoke_dir = folder / "smoke"
        def candidate_tensor(path, record):
            row = {**record, "label": LABELS[0]}
            return Dataset([row], root=path.parent)[0][0].detach().cpu().numpy()[None]
        preprocessing_parity = smoke_api_preprocess_parity(smoke_dir / "preprocess-fixtures", candidate_tensor,
                                                           Image, ImageOps, np, UnidentifiedImageError)
        model.train(); x, y, _ = next(iter(loader(partitions["train"])))
        optimizer = torch.optim.AdamW(model.parameters(), lr=1e-5)
        scheduler = torch.optim.lr_scheduler.CosineAnnealingLR(optimizer, policy["fine_epochs"])
        scaler = torch.amp.GradScaler("cuda", enabled=args.device == "cuda")
        def smoke_update():
            attempts = []
            for attempt in range(SMOKE_MAX_UPDATE_ATTEMPTS):
                optimizer.zero_grad(set_to_none=True)
                before = model.classifier[2].weight.detach().clone()
                with torch.autocast(device_type=args.device, enabled=args.device == "cuda"):
                    loss = nn.functional.cross_entropy(model(x.to(args.device)), y.to(args.device))
                scaler.scale(loss).backward()
                record = observed_scaled_step(optimizer, scaler)
                changed = not torch.equal(before, model.classifier[2].weight.detach())
                record.update(attempt=attempt + 1, loss=float(loss.detach()), classifier_parameter_changed=changed)
                attempts.append(record)
                if record["applied"]:
                    if not changed:
                        raise ValueError("AdamW counter advanced without observed classifier parameter delta")
                    advance_scheduler_after_updates(scheduler, 1)
                    return attempts
                if changed:
                    raise ValueError("Classifier parameter changed on a supposedly skipped AMP step")
            raise RuntimeError("SMOKE_NO_REAL_OPTIMIZER_UPDATE within bounded AMP backoff attempts")
        first_attempts = smoke_update(); loss_value = first_attempts[-1]["loss"]; rng = capture_rng(np, torch)
        checkpoint = {"identity": identity, "model": model.state_dict(), "optimizer": optimizer.state_dict(),
                      "scheduler": scheduler.state_dict(), "scaler": scaler.state_dict(), "rng": rng, "rng_sha256": digest(rng)}
        pointer = commit_checkpoint(smoke_dir, torch.save, checkpoint)
        def draw_rng():
            return {"random": random.random(), "numpy": float(np.random.random()), "torch": torch.rand(4).tolist(),
                    "cuda": torch.rand(4, device="cuda").cpu().tolist() if args.device == "cuda" else []}
        expected_random = draw_rng()
        loaded = torch.load(verify_pointer(smoke_dir, pointer), map_location="cpu", weights_only=True)
        if loaded["identity"] != identity or digest(loaded["rng"]) != loaded["rng_sha256"]:
            raise ValueError("Smoke checkpoint identity/RNG corrupted")
        # Reconstruct every stateful object; do not merely reload into the same objects.
        del checkpoint, optimizer, scheduler, scaler, model
        model = torchvision.models.convnext_tiny(weights=None)
        model.classifier[2] = nn.Linear(model.classifier[2].in_features, 10)
        model = model.to(args.device); model.load_state_dict(loaded["model"])
        optimizer = torch.optim.AdamW(model.parameters(), lr=1e-5); optimizer.load_state_dict(loaded["optimizer"])
        scheduler = torch.optim.lr_scheduler.CosineAnnealingLR(optimizer, policy["fine_epochs"]); scheduler.load_state_dict(loaded["scheduler"])
        scaler = torch.amp.GradScaler("cuda", enabled=args.device == "cuda"); scaler.load_state_dict(loaded["scaler"])
        restore_rng(loaded["rng"], np, torch)
        if digest(draw_rng()) != digest(expected_random):
            raise ValueError("Resume RNG sequence differs")
        if any(not torch.equal(value.detach().cpu(), loaded["model"][key]) for key, value in model.state_dict().items()):
            raise ValueError("Reconstructed model differs")
        # Exercise restored optimizer/scaler/scheduler too, rather than only deserializing.
        restored_step_total = optimizer_step_total(optimizer)
        if restored_step_total < 1:
            raise ValueError("Reconstructed optimizer has no committed update state")
        model.train(); resumed_attempts = smoke_update()
        model = model.cpu().eval(); onnx_path = smoke_dir / "smoke.onnx"
        torch.onnx.export(model, x[:1], str(onnx_path), input_names=["input"], output_names=["logits"],
                          dynamic_axes={"input": {0: "batch"}, "logits": {0: "batch"}}, opset_version=17, dynamo=False)
        options = ort.SessionOptions(); options.intra_op_num_threads = 1; options.inter_op_num_threads = 1
        session = ort.InferenceSession(str(onnx_path), sess_options=options, providers=["CPUExecutionProvider"])
        error = 0.
        with torch.inference_mode():
            for amount in [1, 2]:
                sample = x[:amount]; expected = model(sample).softmax(1).numpy(); raw = session.run(None, {"input": sample.numpy()})[0]
                actual = np.exp(raw - raw.max(1, keepdims=True)); actual /= actual.sum(1, keepdims=True)
                error = max(error, float(abs(expected - actual).max()))
                if raw.shape != (amount, 10) or not np.array_equal(expected.argmax(1), actual.argmax(1)) or error >= 1e-4:
                    raise ValueError("Smoke ONNX dynamic-batch parity failed")
        atomic_json(folder / "smoke.json", {"status": "SMOKE_NOT_QUALITY", "loss": loss_value, "identity": identity,
                    "optimizer_step": first_attempts[-1]["applied"], "reconstructed_optimizer_step": resumed_attempts[-1]["applied"], "restored_all_rng": True,
                    "first_update_attempts": first_attempts, "resumed_update_attempts": resumed_attempts,
                    "restored_optimizer_step_total": restored_step_total,
                    "final_optimizer_step_total": optimizer_step_total(optimizer),
                    "checkpoint_sha256": pointer["sha256"], "onnx_sha256": file_sha(onnx_path), "onnx_dynamic_batches": [1, 2],
                    "max_probability_error": error, "test_images_used": False,
                    "preprocessing_api_parity": preprocessing_parity})
        return
    if args.action == "train":
        if any((folder / f).exists() for f in ["locked_selection.json", "test-started.json"]):
            raise RuntimeError("No training after calibration/model lock or test access")
        if (folder / "complete.json").exists():
            raise RuntimeError("Training completed; immutable selection may only be evaluated")
        scaler = torch.amp.GradScaler("cuda", enabled=args.device == "cuda")
        if saved:
            scaler.load_state_dict(saved["scaler"])
        optimizer = scheduler = old_stage = None; restore_pending = saved is not None
        maximum = policy["head_epochs"] + policy["fine_epochs"]
        end = min(maximum, start + args.max_epochs) if args.max_epochs is not None else maximum
        if args.max_epochs is not None and args.max_epochs < 1:
            raise ValueError("max-epochs must be positive")
        try:
            for epoch in range(start, start if selection["stopped"] else end):
                stage = stage_for(epoch, policy)
                if stage != old_stage:
                    for parameter in model.parameters():
                        parameter.requires_grad = stage == "fine"
                    for parameter in model.classifier.parameters():
                        parameter.requires_grad = True
                    groups = [{"params": model.classifier.parameters(), "lr": policy["head_lr"]}] if stage == "head" else [
                        {"params": model.features.parameters(), "lr": policy["fine_backbone_lr"]},
                        {"params": model.avgpool.parameters(), "lr": policy["fine_backbone_lr"]},
                        {"params": model.classifier.parameters(), "lr": policy["fine_classifier_lr"]}]
                    optimizer = torch.optim.AdamW(groups, weight_decay=policy["weight_decay"])
                    scheduler = torch.optim.lr_scheduler.CosineAnnealingLR(optimizer, policy["fine_epochs"]) if stage == "fine" else None
                    if saved and saved["stage"] == stage:
                        optimizer.load_state_dict(saved["optimizer"])
                        if scheduler:
                            scheduler.load_state_dict(saved["scheduler"])
                    old_stage = stage
                if restore_pending:
                    restore_rng(saved["rng"], np, torch); restore_pending = False
                model.train()
                if stage == "head":
                    model.features.eval()
                batches = loader(partitions["train"], True, epoch); optimizer.zero_grad(set_to_none=True)
                outliers = iter(loader(partitions.get("ood_train", []))) if partitions.get("ood_train") else None
                losses = []; epoch_start = time.monotonic(); applied_updates = skipped_updates = 0
                epoch_scale_before = float(scaler.get_scale())
                for step, (x, y, _) in enumerate(batches):
                    with torch.autocast(device_type=args.device, enabled=args.device == "cuda"):
                        logits = model(x.to(args.device)); loss = nn.functional.cross_entropy(logits, y.to(args.device), label_smoothing=policy["label_smoothing"])
                        if outliers and step % policy["ood_every_batches"] == 0:
                            try:
                                ox, _, _ = next(outliers)
                            except StopIteration:
                                outliers = iter(loader(partitions["ood_train"])); ox, _, _ = next(outliers)
                            loss = loss + policy["ood_exposure_weight"] * (-model(ox.to(args.device)).log_softmax(1).mean())
                        # Last partial accumulation window has its actual denominator.
                        window = min(policy["gradient_accumulation"], len(batches) - (step // policy["gradient_accumulation"]) * policy["gradient_accumulation"])
                        scaled = loss / window
                    scaler.scale(scaled).backward(); losses.append(float(loss.detach()))
                    if (step + 1) % policy["gradient_accumulation"] == 0 or step + 1 == len(batches):
                        scaler.unscale_(optimizer); nn.utils.clip_grad_norm_(model.parameters(), 1.0)
                        update = observed_scaled_step(optimizer, scaler)
                        applied_updates += int(update["applied"]); skipped_updates += int(not update["applied"])
                        optimizer.zero_grad(set_to_none=True)
                atomic_json(folder / "epoch-update-audit" / (str(epoch + 1).zfill(2) + ".json"),
                            {"epoch": epoch + 1, "optimizer_updates": applied_updates, "amp_skipped_updates": skipped_updates,
                             "amp_scale_before": epoch_scale_before, "amp_scale_after": float(scaler.get_scale()),
                             "status": "UPDATES_APPLIED_AWAITING_VALIDATION" if applied_updates else "FAILED_ZERO_UPDATES"})
                advance_scheduler_after_updates(scheduler, applied_updates)
                selected = metrics(predict(model, partitions["select"])); pv = metrics(predict(model, partitions["pv_val"]))
                selection, decision = observe_epoch(selection, epoch, selected["macro_f1"], pv["macro_f1"], policy)
                best_sha = None
                if decision["improved"]:
                    pointer = commit_checkpoint(folder, torch.save, {"identity": identity, "model": model.state_dict(), "epoch": epoch,
                                                "pd_select": selected, "pv_val": pv}, "best-pointer.json")
                    best_sha = pointer["sha256"]; selection = bind_best(selection, best_sha, policy)
                history.append({"epoch": epoch + 1, "pd_select_macro_f1": selected["macro_f1"], "pv_val_macro_f1": pv["macro_f1"],
                                "selection_after": selection, "new_best_sha256": best_sha, "loss": sum(losses) / len(losses), "seconds": time.monotonic() - epoch_start,
                                "optimizer_updates": applied_updates, "amp_skipped_updates": skipped_updates,
                                "amp_scale_before": epoch_scale_before, "amp_scale_after": float(scaler.get_scale())})
                rng = capture_rng(np, torch)
                state = {"identity": identity, "selection": selection, "epoch": epoch, "stage": stage, "model": model.state_dict(),
                         "optimizer": optimizer.state_dict(), "scaler": scaler.state_dict(), "scheduler": scheduler.state_dict() if scheduler else None,
                         "rng": rng, "rng_sha256": digest(rng), "history": history}
                commit_checkpoint(folder, torch.save, state)
                atomic_json(folder / "history.json", history)
                atomic_json(folder / "state.json", {"status": "RUNNING", "committed_epoch": epoch + 1, "eligible": selection["best"] is not None})
                print("EPOCH", epoch + 1, history[-1], flush=True)
                if decision["stop"]:
                    break
        except KeyboardInterrupt:
            atomic_json(folder / "state.json", {"status": "INTERRUPTED_RESUME_LAST_COMMITTED_EPOCH", "source_id": source_id})
            raise
        if selection["stopped"]:
            atomic_json(folder / "complete.json", {"identity": identity, "selection": selection,
                        "status": "ELIGIBLE_VALIDATION_CANDIDATE" if selection["best"] else "NO_ELIGIBLE_CANDIDATE"})
        return
    # Validation stop + eligible checkpoint are required even for a diagnostic export.
    done = read_json(folder / "complete.json")
    if done["identity"] != identity or done["selection"] != selection:
        raise ValueError("Completed identity/selection changed")
    validate_selection(selection, policy)
    if not selection["stopped"] or not selection["best"]:
        raise RuntimeError("NO_ELIGIBLE_CANDIDATE: no calibration/test/export fallback")
    best = selection["best"]; checkpoint = torch.load(verify_pointer(folder, best), map_location="cpu", weights_only=True)
    if checkpoint["identity"] != identity or checkpoint["epoch"] != best["epoch"]:
        raise ValueError("Best checkpoint identity changed")
    model.load_state_dict(checkpoint["model"]); model.eval()
    lock_path = folder / "locked_selection.json"
    if lock_path.exists():
        locked = read_json(lock_path)
        if locked["identity"] != identity or locked["best"] != best:
            raise ValueError("Locked candidate changed; no reselection or recalibration")
    else:
        if (folder / "test-started.json").exists():
            raise RuntimeError("Test already accessed without a valid model lock")
        positive = predict(model, partitions["cal"]); negative = predict(model, partitions.get("ood_cal", []))
        calibration = calibrate(positive, negative, policy)
        locked = {"identity": identity, "best": best, "calibration": calibration, "auto_promote": False}
        atomic_json(folder / "calibration-predictions.json", positive + negative)
        atomic_json(lock_path, locked)
    lock_sha = file_sha(lock_path); temperature = locked["calibration"]["temperature"]
    if args.action == "evaluate":
        stamp = folder / "test-started.json"
        if stamp.exists() and read_json(stamp)["lock_sha256"] != lock_sha:
            raise ValueError("Post-test lock mutation")
        atomic_json(stamp, {"lock_sha256": lock_sha, "note": "Selection/calibration locked before first test inference; legacy tests are development only"})
        reports = {}
        for role in ["pv_test", "legacy_test", "blind", "ood_test"]:
            rows = partitions.get(role, []); predictions = predict(model, rows)
            atomic_json(folder / (role + "-predictions.json"), predictions)
            if role == "ood_test":
                false_accepts = sum(max(softmax(r["logits"], temperature)) >= policy["serving_threshold"] for r in predictions)
                reports[role] = {"n": len(rows), "false_accepts": false_accepts, "false_accept_wilson95": wilson(false_accepts, len(rows))}
            else:
                reports[role] = metrics(predictions, temperature)
        import json
        import zlib
        legacy = json.loads(zlib.decompress((ROOT.parent / "upgrade01/baseline_metadata.zlib").read_bytes()))
        comparison = regression_comparison(read_json(folder / "pv_test-predictions.json"), legacy["baseline_predictions"]["pv_test"], policy)
        pv_pass = comparison["pv_guard_passed"]
        blind_comparison = None
        if partitions.get("blind"):
            import onnxruntime as ort
            from protocol import REPO
            baseline_path = REPO / "ml/artifacts/release/model.onnx"
            if file_sha(baseline_path) != BASELINE_SHA:
                raise ValueError("Protected baseline bytes changed")
            options = ort.SessionOptions(); options.intra_op_num_threads = 1; options.inter_op_num_threads = 1
            baseline_session = ort.InferenceSession(str(baseline_path), sess_options=options, providers=["CPUExecutionProvider"])
            baseline_rows = []
            for x, _, indices in loader(partitions["blind"]):
                values = baseline_session.run(None, {"input": x.numpy()})[0].tolist()
                baseline_rows.extend({**partitions["blind"][int(i)], "logits": logits} for i, logits in zip(indices, values, strict=True))
            atomic_json(folder / "blind-baseline-predictions.json", baseline_rows)
            base_metrics = metrics(baseline_rows); candidate_metrics = reports["blind"]
            gain = candidate_metrics["macro_f1"] - base_metrics["macro_f1"]
            blind_comparison = {"baseline_sha256": BASELINE_SHA, "baseline": base_metrics, "candidate": candidate_metrics,
                                "macro_f1_gain": gain, "predeclared_gain_guard_passed": gain >= policy["minimum_blind_macro_f1_gain"]}
        prerequisites = {"pv_retention": pv_pass, "blind_full_support": plan["blind_quality_ready"],
                         "calibration": locked["calibration"]["quality_gate_passed"],
                         "ood_test": reports["ood_test"]["n"] > 0 and reports["ood_test"]["false_accept_wilson95"][1] <= policy["ood_false_accept_wilson_upper_target"],
                         "blind_improvement": bool(blind_comparison and blind_comparison["predeclared_gain_guard_passed"])}
        atomic_json(folder / "evaluation.json", {"lock_sha256": lock_sha, "reports": reports, "pv_accuracy_guard_passed": pv_pass,
                    "paired_pv_comparison": comparison,
                    "blind_quality_ready": plan["blind_quality_ready"], "calibration_gate_passed": locked["calibration"]["quality_gate_passed"],
                    "blind_baseline_comparison": blind_comparison, "quality_prerequisites": prerequisites,
                    "status": "QUALITY_REJECTED_PV_REGRESSION" if not pv_pass else "CANDIDATE_ONLY_NEEDS_INDEPENDENT_REVIEW" if all(prerequisites.values()) else "DEVELOPMENT_CANDIDATE_NOT_FIELD_VALIDATED",
                    "auto_promote": False})
        return
    if args.action == "export":
        import onnxruntime as ort
        if not (folder / "evaluation.json").exists() or read_json(folder / "evaluation.json")["lock_sha256"] != lock_sha:
            raise RuntimeError("Evaluate locked candidate before export")
        class Calibrated(nn.Module):
            def __init__(self, base):
                super().__init__(); self.base = base
            def forward(self, x):
                return self.base(x) / temperature
        calibrated = Calibrated(model.cpu()).eval(); example = torch.zeros(1, 3, 224, 224)
        path = folder / "candidate.onnx"
        torch.onnx.export(calibrated, example, str(path), input_names=["input"], output_names=["logits"],
                          dynamic_axes={"input": {0: "batch"}, "logits": {0: "batch"}}, opset_version=17, dynamo=False)
        options = ort.SessionOptions(); options.intra_op_num_threads = 1; options.inter_op_num_threads = 1
        session = ort.InferenceSession(str(path), sess_options=options, providers=["CPUExecutionProvider"])
        equal = 0; error = 0.; count = 0
        with torch.inference_mode():
            for x, _, _ in loader(partitions["pv_test"][:200]):
                expected = calibrated(x).softmax(1).numpy(); actual = session.run(None, {"input": x.numpy()})[0]
                actual = np.exp(actual - actual.max(1, keepdims=True)); actual /= actual.sum(1, keepdims=True)
                equal += int((expected.argmax(1) == actual.argmax(1)).sum()); error = max(error, float(abs(expected - actual).max())); count += len(x)
        for _ in range(10):
            session.run(None, {"input": example.numpy()})
        times = []
        for _ in range(100):
            start_time = time.perf_counter(); session.run(None, {"input": example.numpy()}); times.append((time.perf_counter() - start_time) * 1000)
        atomic_json(folder / "export.json", {"onnx_sha256": file_sha(path), "labels": LABELS, "preprocess": PREPROCESS, "lock_sha256": lock_sha,
                    "parity_n": count, "parity_equal_argmax": equal, "max_probability_error": error, "parity_passed": count == 200 and equal == count and error < 1e-4,
                    "latency_median_ms": float(np.median(times)), "latency_p95_ms": float(np.percentile(times, 95)),
                    "latency_gate_passed": float(np.percentile(times, 95)) <= policy["cpu_latency_p95_limit_ms"], "auto_promote": False})
