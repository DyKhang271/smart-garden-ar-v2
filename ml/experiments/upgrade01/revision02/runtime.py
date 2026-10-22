"""Runtime overrides composed with frozen upgrade01 helpers. No ML imports here.

Do not invoke model functions until manager grants exclusive resources. All
torch/np/model/loader/data globals come from the reviewed base native cells.
"""
import json
import os
import random
import shutil
import uuid
from datetime import datetime, timezone
from pathlib import Path

from selection import (PROTOCOL, NoEligibleCandidate, bind_best, choose_candidate,
    digest, initial_selection, observe_epoch, require_training_coordination,
    stage_for, valid_sha, validate_complete, validate_resume, validate_selection)


def checkpoint_identity(candidate):
    return dict(source_id=SOURCE_ID, policy=POLICY, candidate=candidate,
                selection_protocol=PROTOCOL,
                splits={name: canonical_hash(rows) for name, rows in PARTITIONS.items()})


def atomic_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(path.name + "." + uuid.uuid4().hex + ".tmp")
    with temporary.open("x", encoding="utf-8") as stream:
        json.dump(value, stream, indent=2, ensure_ascii=False)
        stream.flush()
        os.fsync(stream.fileno())
    os.replace(temporary, path)


def store_checkpoint(folder, category, value):
    """Content-addressed files: replacing latest.json cannot destroy its old target."""
    if category not in ("checkpoints", "resume"):
        raise ValueError("Checkpoint category outside this run")
    directory = folder/category
    directory.mkdir(parents=True, exist_ok=True)
    temporary = directory/("pending-" + uuid.uuid4().hex + ".tmp")
    with temporary.open("xb") as stream:
        torch.save(value, stream)
        stream.flush()
        os.fsync(stream.fileno())
    checksum = file_sha(temporary)
    target = directory/(checksum + ".pt")
    if target.exists():
        if file_sha(target) != checksum:
            raise ValueError("Existing content-addressed checkpoint corrupted")
        temporary.unlink()
    else:
        os.replace(temporary, target)
    return dict(file=target.relative_to(folder).as_posix(), sha256=checksum)


def verify_pointer(folder, pointer, category):
    checksum = pointer["sha256"]
    expected = category + "/" + str(checksum) + ".pt"
    if not valid_sha(checksum) or pointer["file"] != expected:
        raise ValueError("Checkpoint pointer path/SHA invalid")
    path = folder/expected
    if not path.is_file() or path.is_symlink() or file_sha(path) != checksum:
        raise ValueError("Checkpoint pointer content missing/changed")
    return path


def commit_resume(folder, saved):
    pointer = store_checkpoint(folder, "resume", saved)
    old = json.loads((folder/"latest.json").read_text(encoding="utf-8")) if (folder/"latest.json").exists() else None
    atomic_json(folder/"latest.json", pointer)
    # Only delete the previous, verified own resume file AFTER the atomic pointer commit.
    if old and old != pointer:
        verify_pointer(folder, old, "resume").unlink()
    return pointer


def capture_rng():
    numpy_state = np.random.get_state()
    return dict(random=random.getstate(),
        numpy=[numpy_state[0], [int(v) for v in numpy_state[1]], int(numpy_state[2]),
               int(numpy_state[3]), float(numpy_state[4])],
        torch=torch.get_rng_state().tolist(), cuda=[state.tolist() for state in torch.cuda.get_rng_state_all()])


def restore_rng(state):
    random.setstate(state["random"])
    name, keys, position, gauss, cached = state["numpy"]
    np.random.set_state((name, np.asarray(keys, dtype=np.uint32), position, gauss, cached))
    torch.set_rng_state(torch.tensor(state["torch"], dtype=torch.uint8))
    torch.cuda.set_rng_state_all([torch.tensor(value, dtype=torch.uint8) for value in state["cuda"]])


def verify_best(folder, selection, identity):
    best = selection["best"]
    if best is None:
        return None
    path = verify_pointer(folder, best, "checkpoints")
    checkpoint = torch.load(path, map_location="cpu", weights_only=True)
    if (checkpoint["identity"] != identity or checkpoint["labels"] != LABELS
            or checkpoint["epoch"] != best["epoch"]
            or [checkpoint["pd_select"]["macro_f1"], checkpoint["pv_val"]["macro_f1"]] != best["score"]):
        raise ValueError("Eligible best checkpoint metadata mismatch")
    return checkpoint


def completed_run(folder, identity):
    done = json.loads((folder/"complete.json").read_text(encoding="utf-8"))
    validate_complete(done, identity, POLICY)
    if done["selection"]["best"] is not None:
        verify_pointer(folder, done["selection"]["best"], "checkpoints")
        if file_sha(folder/"best.pt") != done["best_sha256"]:
            raise ValueError("Completed best alias changed")
    return done


def train_candidate(candidate):
    folder = OUT/"runs"/candidate["name"]
    identity = checkpoint_identity(candidate)
    if (folder/"complete.json").exists():
        completed_run(folder, identity)
        print(candidate["name"], "completed; read-only skip")
        return
    if any((OUT/name).exists() for name in ("locked_selection.json", "test_started.json")):
        raise RuntimeError("No training after selection lock or test stamp")
    require_training_coordination(globals().get("TRAINING_COORDINATION"), SOURCE_ID)
    if not torch.cuda.is_available():
        raise RuntimeError("A coordinated CUDA GPU is required")
    folder.mkdir(parents=True, exist_ok=True)
    deterministic_seed(POLICY["seed"])
    torch.set_num_threads(POLICY["cpu_threads"])
    data = PARTITIONS["pv_train"] + PARTITIONS["pd_train"]
    weights = sampler_probabilities(data, POLICY) if candidate["sampler"] == "domain_class" else [1/len(data)]*len(data)
    atomic_json(folder/"sampling.json", dict(mode=candidate["sampler"], expected_draws=len(data),
        expected_max_image_repeats=max(weights)*len(data),
        domain_mass={d:sum(p for p,r in zip(weights,data,strict=True) if ("pd" if r["original_split"]=="plantdoc_train" else "pv")==d) for d in ("pv","pd")},
        class_mass={label:sum(p for p,r in zip(weights,data,strict=True) if r["label"]==label) for label in LABELS},
        raw_support=dict(Counter(r["label"] for r in data))))
    saved, selection, history, start = None, initial_selection(), [], 0
    if (folder/"latest.json").exists():
        pointer = json.loads((folder/"latest.json").read_text(encoding="utf-8"))
        path = verify_pointer(folder, pointer, "resume")
        # Only our checksum-verified, source-bound local optimizer/RNG checkpoint.
        saved = torch.load(path, map_location="cpu", weights_only=False)
        start = validate_resume(saved, identity, POLICY)
        selection, history = saved["selection"], saved["history"]
        verify_best(folder, selection, identity)
        atomic_json(folder/"history.json", history)
    model = new_model(pretrained=saved is None).cuda()
    scaler = torch.amp.GradScaler("cuda")
    if saved:
        model.load_state_dict(saved["model"])
        scaler.load_state_dict(saved["scaler"])
    atomic_json(folder/"environment.json", dict(identity=identity, python=platform.python_version(),
        torch=torch.__version__, torchvision=torchvision.__version__, numpy=np.__version__,
        gpu=torch.cuda.get_device_name(0), pretrained="IMAGENET1K_V1", amp=True, deterministic=True,
        workers=0, backbone="mobilenet_v3_large", label_smoothing=POLICY["label_smoothing"],
        benchmark_scope="development/regression; old tests not blind field",
        resource_coordination=TRAINING_COORDINATION))
    optimizer, scheduler, old_stage = None, None, None
    restore_pending = saved is not None
    end = start if selection["stopped"] else POLICY["head_epochs"]+POLICY["fine_epochs"]
    for epoch in range(start, end):
        stage = stage_for(epoch, POLICY)
        if stage != old_stage:
            for parameter in model.parameters():
                parameter.requires_grad = stage == "fine"
            for parameter in model.classifier.parameters():
                parameter.requires_grad = True
            groups = [{"params":model.classifier.parameters(),"lr":POLICY["head_lr"]}] if stage == "head" else [
                {"params":model.features.parameters(),"lr":POLICY["fine_backbone_lr"]},
                {"params":model.classifier.parameters(),"lr":POLICY["fine_classifier_lr"]}]
            optimizer = torch.optim.AdamW(groups, weight_decay=POLICY["weight_decay"])
            scheduler = torch.optim.lr_scheduler.CosineAnnealingLR(optimizer, T_max=POLICY["fine_epochs"]) if stage == "fine" else None
            if saved and saved["stage"] == stage:
                optimizer.load_state_dict(saved["optimizer"])
                if scheduler:
                    scheduler.load_state_dict(saved["scheduler"])
            old_stage = stage
        if restore_pending:
            # Restore AFTER model/optimizer setup, once; a fine resume is not a new fine stage.
            restore_rng(saved["rng"])
            restore_pending = False
        generator = torch.Generator().manual_seed(POLICY["seed"]+epoch)
        sampler = WeightedRandomSampler(weights, num_samples=len(data), replacement=True, generator=generator) if candidate["sampler"] == "domain_class" else None
        loader = DataLoader(CandidateImages(data, mixed_transform()), batch_size=POLICY["batch_size"],
            sampler=sampler, shuffle=sampler is None, generator=generator, num_workers=0,
            drop_last=len(data) % POLICY["batch_size"] == 1)
        model.train()
        if stage == "head":
            model.features.eval()
        started, loss_sum, count = time.perf_counter(), 0., 0
        for x, y in loader:
            optimizer.zero_grad(set_to_none=True)
            with torch.autocast("cuda", dtype=torch.float16):
                loss = nn.functional.cross_entropy(model(x.cuda()), y.cuda(), label_smoothing=POLICY["label_smoothing"])
            scaler.scale(loss).backward()
            scaler.step(optimizer)
            scaler.update()
            loss_sum += loss.item()*len(y)
            count += len(y)
        pd_logits, pd_truth = infer_rows(model, PARTITIONS["pd_select"], "cuda")
        pv_logits, pv_truth = infer_rows(model, PARTITIONS["pv_val"], "cuda")
        pd_metrics = metrics_for(pd_truth, softmax_values(pd_logits))
        pv_metrics = metrics_for(pv_truth, softmax_values(pv_logits))
        selection, decision = observe_epoch(selection, epoch, pd_metrics["macro_f1"], pv_metrics["macro_f1"], POLICY)
        best_sha = None
        if decision["improved"]:
            pointer = store_checkpoint(folder, "checkpoints", dict(model=model.state_dict(),
                identity=identity, labels=LABELS, epoch=epoch, pd_select=pd_metrics, pv_val=pv_metrics))
            best_sha = pointer["sha256"]
            selection = bind_best(selection, best_sha, POLICY)
        validate_selection(selection, POLICY)
        record = dict(epoch=epoch+1, stage=stage, loss=loss_sum/count,
            pd_select_macro_f1=pd_metrics["macro_f1"], pd_select_accuracy=pd_metrics["accuracy"],
            pv_val_macro_f1=pv_metrics["macro_f1"], seconds=time.perf_counter()-started,
            new_best_sha256=best_sha, selection_after=selection)
        history = history + [record]
        if scheduler:
            scheduler.step()
        rng = capture_rng()
        checkpoint = dict(identity=identity, model=model.state_dict(), epoch=epoch, stage=stage,
            selection=selection, history=history, optimizer=optimizer.state_dict(),
            scheduler=scheduler.state_dict() if scheduler else None,
            scaler=scaler.state_dict(), rng=rng, rng_sha256=digest(rng))
        validate_resume(checkpoint, identity, POLICY)
        commit_resume(folder, checkpoint)
        atomic_json(folder/"history.json", history)
        print(candidate["name"], json.dumps(record), flush=True)
        if selection["stopped"]:
            break
    if selection["best"] is None:
        done = dict(status="NO_ELIGIBLE_CANDIDATE", identity=identity,
            selection=selection, final_epoch=selection["last_epoch"]+1, best_sha256=None)
    else:
        best = verify_best(folder, selection, identity)
        original = verify_pointer(folder, selection["best"], "checkpoints")
        alias_tmp = folder/("best-"+uuid.uuid4().hex+".tmp")
        shutil.copyfile(original, alias_tmp)
        if file_sha(alias_tmp) != selection["best"]["sha256"]:
            raise ValueError("Best alias copy corrupt")
        os.replace(alias_tmp, folder/"best.pt")
        done = dict(status="ELIGIBLE_VALIDATION_CANDIDATE", identity=identity,
            selection=selection, final_epoch=selection["last_epoch"]+1,
            best_sha256=selection["best"]["sha256"], pd_select=best["pd_select"], pv_val=best["pv_val"])
    validate_complete(done, identity, POLICY)
    atomic_json(folder/"complete.json", done)
    del model, optimizer, scaler
    torch.cuda.empty_cache()


def lock_candidate():
    path = OUT/"locked_selection.json"
    if path.exists():
        locked = json.loads(path.read_text(encoding="utf-8"))
        if file_sha(path) != json.loads((OUT/"locked_selection.sha256.json").read_text(encoding="utf-8"))["sha256"]:
            raise ValueError("Existing selection lock checksum changed")
        if (locked["source_id"] != SOURCE_ID or locked["selection_protocol"] != PROTOCOL
                or locked["splits"] != {name:canonical_hash(rows) for name,rows in PARTITIONS.items()}):
            raise ValueError("Existing selection lock identity changed")
        if file_sha(OUT/"runs"/locked["candidate"]/"best.pt") != locked["checkpoint_sha256"]:
            raise ValueError("Locked best checkpoint changed")
        if file_sha(OUT/"calibration/pd_cal_logits.json") != locked["calibration_logits_sha256"]:
            raise ValueError("Locked calibration evidence changed")
        return locked
    if (OUT/"test_started.json").exists():
        raise RuntimeError("Cannot select again after test started without original lock")
    results = {candidate["name"]:completed_run(OUT/"runs"/candidate["name"], checkpoint_identity(candidate))
               for candidate in POLICY["candidates"]}
    try:
        winner = choose_candidate(results, POLICY)
    except NoEligibleCandidate:
        atomic_json(OUT/"selection_status.json", dict(status="NO_ELIGIBLE_CANDIDATE",
            source_id=SOURCE_ID, candidates=results, calibration_run=False, test_run=False, export_run=False))
        raise
    require_training_coordination(globals().get("TRAINING_COORDINATION"), SOURCE_ID)
    candidate = next(c for c in POLICY["candidates"] if c["name"] == winner)
    checkpoint = OUT/"runs"/winner/"best.pt"
    state = verify_best(OUT/"runs"/winner, results[winner]["selection"], checkpoint_identity(candidate))
    model = new_model()
    model.load_state_dict(state["model"])
    logits, truth = infer_rows(model, PARTITIONS["pd_cal"], "cuda")
    save_predictions(OUT/"calibration/pd_cal_logits.json", PARTITIONS["pd_cal"], logits, truth)
    calibration = fit_temperature(logits.tolist(), truth, POLICY["temperature_grid"])
    points = coverage_rows(softmax_values(logits, calibration["temperature"]), truth)
    threshold = threshold_from_calibration(points, POLICY)
    atomic_json(OUT/"calibration/calibration.json", calibration)
    atomic_json(OUT/"calibration/coverage.json", points)
    locked = dict(source_id=SOURCE_ID, selection_protocol=PROTOCOL, candidate=winner,
        checkpoint_sha256=file_sha(checkpoint), candidates=results,
        splits={name:canonical_hash(rows) for name,rows in PARTITIONS.items()},
        temperature=calibration["temperature"], threshold=threshold,
        pv_validation_guard_passed=True,
        pv_validation_f1_floor=POLICY["baseline_pv_val_macro_f1"]-POLICY["pv_val_macro_f1_drop_guard"],
        calibration_logits_sha256=file_sha(OUT/"calibration/pd_cal_logits.json"),
        locked_at=datetime.now(timezone.utc).isoformat(), test_used_for_selection=False,
        benchmark_scope="development/regression only; not blind field", old_test_selection_bias=POLICY["test_selection_bias"], auto_promote=False)
    with path.open("x", encoding="utf-8") as stream:
        json.dump(locked, stream, indent=2, ensure_ascii=False)
        stream.flush()
        os.fsync(stream.fileno())
    atomic_json(OUT/"locked_selection.sha256.json", dict(sha256=file_sha(path)))
    del model
    torch.cuda.empty_cache()
    return locked
