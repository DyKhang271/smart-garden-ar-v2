"""Native-notebook ML definitions. Imported/executed only on user Colab GPU."""
import json
import os
import platform
import random
import time
from collections import Counter

import numpy as np
import torch
import torchvision
from PIL import Image
from sklearn.metrics import accuracy_score, f1_score
from torch import nn
from torch.utils.data import DataLoader, Dataset, WeightedRandomSampler
from torchvision import models, transforms as T


def deterministic_seed(seed):
    os.environ["CUBLAS_WORKSPACE_CONFIG"] = ":4096:8"
    random.seed(seed)
    np.random.seed(seed)
    torch.manual_seed(seed)
    torch.cuda.manual_seed_all(seed)
    torch.backends.cudnn.benchmark = False
    torch.backends.cudnn.deterministic = True
    torch.use_deterministic_algorithms(True)


def inference_transform():
    return T.Compose([T.Resize(256), T.CenterCrop(224), T.ToTensor(),
                      T.Normalize(PREPROCESS["mean"], PREPROCESS["std"])])


def mixed_transform():
    # Fixed moderate recipe for both candidates: isolate sampler ablation.
    return T.Compose([T.RandomResizedCrop(224, scale=(.7, 1.)), T.RandomHorizontalFlip(),
        T.RandomRotation(15), T.ColorJitter(.2, .2, .2, .04), T.ToTensor(),
        T.Normalize(PREPROCESS["mean"], PREPROCESS["std"])])


def new_model(pretrained=False):
    model = models.mobilenet_v3_large(weights=models.MobileNet_V3_Large_Weights.IMAGENET1K_V1 if pretrained else None)
    model.classifier[-1] = nn.Linear(model.classifier[-1].in_features, len(LABELS))
    return model


class CandidateImages(Dataset):
    def __init__(self, rows, transform):
        self.rows, self.transform = rows, transform

    def __len__(self):
        return len(self.rows)

    def __getitem__(self, index):
        row = self.rows[index]
        with Image.open(RESOLVED[row["path"]]) as image:
            tensor = self.transform(image.convert("RGB"))
        return tensor, LABELS.index(row["label"])


def metrics_for(truth, probabilities):
    truth, probabilities = np.asarray(truth), np.asarray(probabilities)
    pred = probabilities.argmax(1)
    supported = sorted(set(truth.tolist()))
    return dict(n=len(truth), correct=int((pred == truth).sum()),
        accuracy=float(accuracy_score(truth, pred)), accuracy_wilson95=wilson(int((pred == truth).sum()), len(truth)),
        macro_f1=float(f1_score(truth, pred, labels=supported, average="macro", zero_division=0)),
        supported_labels=[LABELS[i] for i in supported],
        per_class={name: dict(support=int((truth == i).sum()), correct=int(((truth == i) & (pred == i)).sum()),
            recall=float((pred[truth == i] == i).mean()) if (truth == i).any() else None,
            f1=float(f1_score(truth == i, pred == i, zero_division=0))) for i, name in enumerate(LABELS)})


def infer_rows(model, rows, device="cpu"):
    model.to(device).eval()
    logits, truth = [], []
    with torch.inference_mode():
        for x, y in DataLoader(CandidateImages(rows, inference_transform()), batch_size=24, num_workers=0):
            logits.append(model(x.to(device)).float().cpu().numpy())
            truth.extend(y.tolist())
    return np.concatenate(logits), truth


def save_predictions(path, rows, logits, truth):
    write_json(path, [dict(path=r["path"], sha256=r["sha256"], truth=LABELS[y],
        logits=[float(v) for v in l]) for r, l, y in zip(rows, logits, truth, strict=True)])


def checkpoint_identity(candidate):
    return dict(source_id=SOURCE_ID, policy=POLICY, candidate=candidate,
                splits={n: canonical_hash(r) for n, r in PARTITIONS.items()})


def train_candidate(candidate):
    if not torch.cuda.is_available():
        raise RuntimeError("Use Colab GPU; full laptop training is not authorized in upgrade01")
    folder = OUT/"runs"/candidate["name"]
    folder.mkdir(parents=True, exist_ok=True)
    identity = checkpoint_identity(candidate)
    latest, best_path = folder/"latest.pt", folder/"best.pt"
    complete_path = folder/"complete.json"
    if complete_path.exists():
        done = json.loads(complete_path.read_text(encoding="utf-8"))
        if done["identity"] != identity or file_sha(best_path) != done["best_sha256"]:
            raise ValueError("Completed candidate config/split/source/weights changed")
        print(candidate["name"], "already completed; resume skip")
        return
    if (OUT/"locked_selection.json").exists():
        raise RuntimeError("Selection already locked: no training after test protocol lock")
    deterministic_seed(POLICY["seed"])
    torch.set_num_threads(POLICY["cpu_threads"])
    data = PARTITIONS["pv_train"] + PARTITIONS["pd_train"]
    weights = sampler_probabilities(data, POLICY) if candidate["sampler"] == "domain_class" else [1/len(data)]*len(data)
    write_json(folder/"sampling.json", dict(mode=candidate["sampler"],
        expected_draws=len(data), expected_max_image_repeats=max(weights)*len(data),
        domain_mass={d: sum(p for p,r in zip(weights,data,strict=True) if ("pd" if r["original_split"]=="plantdoc_train" else "pv")==d) for d in ("pv","pd")},
        class_mass={label: sum(p for p,r in zip(weights,data,strict=True) if r["label"]==label) for label in LABELS},
        raw_support=dict(Counter(r["label"] for r in data))))
    model = new_model(pretrained=not latest.exists()).cuda()
    scaler = torch.amp.GradScaler("cuda")
    saved = torch.load(latest, map_location="cpu", weights_only=False) if latest.exists() else None
    start, best, bad = 0, -1., 0
    if saved:
        if saved["identity"] != identity:
            raise ValueError("Resume identity mismatch")
        model.load_state_dict(saved["model"])
        scaler.load_state_dict(saved["scaler"])
        start, best, bad = saved["epoch"]+1, saved["best"], saved["bad"]
        random.setstate(saved["random"])
        np.random.set_state(saved["numpy"])
        torch.set_rng_state(saved["torch"])
        torch.cuda.set_rng_state_all(saved["cuda"])
    write_json(folder/"environment.json", dict(identity=identity, python=platform.python_version(),
        torch=torch.__version__, torchvision=torchvision.__version__, numpy=np.__version__,
        gpu=torch.cuda.get_device_name(0), pretrained="IMAGENET1K_V1", amp=True, deterministic=True,
        workers=0, backbone="mobilenet_v3_large", label_smoothing=POLICY["label_smoothing"]))
    old_stage, optimizer, scheduler = None, None, None
    end = POLICY["head_epochs"]+POLICY["fine_epochs"]
    if saved and saved["stage"] == "fine" and bad >= POLICY["patience"]:
        end = start
    epoch = start-1
    for epoch in range(start, end):
        stage = "head" if epoch < POLICY["head_epochs"] else "fine"
        if stage != old_stage:
            for p in model.parameters():
                p.requires_grad = stage == "fine"
            for p in model.classifier.parameters():
                p.requires_grad = True
            groups = [{"params": model.classifier.parameters(), "lr": POLICY["head_lr"]}] if stage == "head" else [
                {"params": model.features.parameters(), "lr": POLICY["fine_backbone_lr"]},
                {"params": model.classifier.parameters(), "lr": POLICY["fine_classifier_lr"]}]
            optimizer = torch.optim.AdamW(groups, weight_decay=POLICY["weight_decay"])
            scheduler = torch.optim.lr_scheduler.CosineAnnealingLR(optimizer, T_max=POLICY["fine_epochs"]) if stage == "fine" else None
            if saved and saved["stage"] == stage:
                optimizer.load_state_dict(saved["optimizer"])
                if scheduler:
                    scheduler.load_state_dict(saved["scheduler"])
            old_stage = stage
        generator = torch.Generator().manual_seed(POLICY["seed"]+epoch)
        sampler = WeightedRandomSampler(weights, num_samples=len(data), replacement=True, generator=generator) if candidate["sampler"] == "domain_class" else None
        loader = DataLoader(CandidateImages(data, mixed_transform()), batch_size=POLICY["batch_size"],
            sampler=sampler, shuffle=sampler is None, generator=generator, num_workers=0,
            drop_last=len(data) % POLICY["batch_size"] == 1)
        model.train()
        if stage == "head":
            model.features.eval()
        start_time, loss_sum, count = time.perf_counter(), 0., 0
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
        score = pd_metrics["macro_f1"]
        if score > best:
            best, bad = score, 0
            temp = best_path.with_suffix(".tmp")
            torch.save(dict(model=model.state_dict(), identity=identity, epoch=epoch,
                            pd_select=pd_metrics, pv_val=pv_metrics, labels=LABELS), temp)
            os.replace(temp, best_path)
        elif stage == "fine":
            bad += 1
        record = dict(epoch=epoch+1, stage=stage, loss=loss_sum/count,
            pd_select_macro_f1=score, pd_select_accuracy=pd_metrics["accuracy"],
            pv_val_macro_f1=pv_metrics["macro_f1"], seconds=time.perf_counter()-start_time)
        if scheduler:
            scheduler.step()
        history_file = folder/"history.json"
        history = json.loads(history_file.read_text(encoding="utf-8")) if history_file.exists() else []
        history = [r for r in history if r["epoch"] < epoch+1] + [record]
        write_json(history_file, history)
        state = dict(model=model.state_dict(), identity=identity, epoch=epoch, stage=stage,
            best=best, bad=bad, optimizer=optimizer.state_dict(), scheduler=scheduler.state_dict() if scheduler else None,
            scaler=scaler.state_dict(), random=random.getstate(), numpy=np.random.get_state(),
            torch=torch.get_rng_state(), cuda=torch.cuda.get_rng_state_all())
        temp = latest.with_suffix(".tmp")
        torch.save(state, temp)
        os.replace(temp, latest)
        print(candidate["name"], json.dumps(record), flush=True)
        if stage == "fine" and bad >= POLICY["patience"]:
            break
    # Own checkpoints only. Candidate ZIP readers must use weights_only=True for best.pt.
    best_state = torch.load(best_path, map_location="cpu", weights_only=True)
    model.load_state_dict(best_state["model"])
    for name in ("pd_select", "pv_val"):
        logits, truth = infer_rows(model, PARTITIONS[name], "cuda")
        save_predictions(folder/(name+"_predictions.json"), PARTITIONS[name], logits, truth)
    write_json(complete_path, dict(identity=identity, final_epoch=epoch+1,
        best_sha256=file_sha(best_path), pd_select=best_state["pd_select"], pv_val=best_state["pv_val"]))
    del model, optimizer, scaler
    torch.cuda.empty_cache()


def lock_candidate():
    path = OUT/"locked_selection.json"
    if path.exists():
        locked = json.loads(path.read_text(encoding="utf-8"))
        checksum = OUT/"locked_selection.sha256.json"
        if not checksum.is_file() or file_sha(path) != json.loads(checksum.read_text(encoding="utf-8"))["sha256"]:
            raise ValueError("Existing selection lock checksum missing/changed; do not reselect after test")
        if locked["source_id"] != SOURCE_ID or locked["splits"] != {n:canonical_hash(r) for n,r in PARTITIONS.items()}:
            raise ValueError("Existing selection lock changed identity")
        if file_sha(OUT/"runs"/locked["candidate"]/"best.pt") != locked["checkpoint_sha256"]:
            raise ValueError("Locked weights changed")
        return locked
    results = {c["name"]: json.loads((OUT/"runs"/c["name"]/"complete.json").read_text(encoding="utf-8")) for c in POLICY["candidates"]}
    for candidate in POLICY["candidates"]:
        result = results[candidate["name"]]
        checkpoint = OUT/"runs"/candidate["name"]/"best.pt"
        if result["identity"] != checkpoint_identity(candidate) or file_sha(checkpoint) != result["best_sha256"]:
            raise ValueError("Candidate identity/checkpoint changed before validation selection")
    floor = POLICY["baseline_pv_val_macro_f1"]-POLICY["pv_val_macro_f1_drop_guard"]
    eligible = [name for name,r in results.items() if r["pv_val"]["macro_f1"] >= floor]
    pool = eligible or list(results)
    winner = max(pool, key=lambda n:(results[n]["pd_select"]["macro_f1"], results[n]["pv_val"]["macro_f1"]))
    checkpoint = OUT/"runs"/winner/"best.pt"
    state = torch.load(checkpoint, map_location="cpu", weights_only=True)
    if state["labels"] != LABELS or state["identity"] != checkpoint_identity(next(c for c in POLICY["candidates"] if c["name"]==winner)):
        raise ValueError("Selected checkpoint labels/identity mismatch")
    model = new_model()
    model.load_state_dict(state["model"])
    logits, truth = infer_rows(model, PARTITIONS["pd_cal"], "cuda")
    save_predictions(OUT/"calibration/pd_cal_logits.json", PARTITIONS["pd_cal"], logits, truth)
    calibration = fit_temperature(logits.tolist(), truth, POLICY["temperature_grid"])
    points = coverage_rows(softmax_values(logits, calibration["temperature"]), truth)
    threshold = threshold_from_calibration(points, POLICY)
    write_json(OUT/"calibration/calibration.json", calibration)
    write_json(OUT/"calibration/coverage.json", points)
    from datetime import datetime, timezone
    locked = dict(source_id=SOURCE_ID, candidate=winner, checkpoint_sha256=file_sha(checkpoint),
        splits={n:canonical_hash(r) for n,r in PARTITIONS.items()}, candidates=results,
        temperature=calibration["temperature"], threshold=threshold,
        pv_validation_guard_passed=bool(eligible), pv_validation_f1_floor=floor,
        calibration_logits_sha256=file_sha(OUT/"calibration/pd_cal_logits.json"),
        locked_at=datetime.now(timezone.utc).isoformat(), test_used_for_selection=False,
        old_test_selection_bias=POLICY["test_selection_bias"], auto_promote=False)
    # Create once, never silently revise a decision after seeing test results.
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("x", encoding="utf-8") as f:
        json.dump(locked, f, indent=2)
    write_json(OUT/"locked_selection.sha256.json", dict(sha256=file_sha(path)))
    del model
    torch.cuda.empty_cache()
    print("Đã khóa bằng VAL trước khi đánh giá test:", winner, threshold)
    return locked
