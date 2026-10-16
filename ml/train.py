"""Two-stage ImageNet transfer learning, deterministic epoch resume, CSV evidence."""
import argparse
import csv
import json
import os
import platform
import random
import time

import numpy as np
import torch
import torchvision
import yaml
from sklearn.metrics import accuracy_score, f1_score
from torch.utils.data import DataLoader

from common import (Images, LABELS, ROOT, inference_transform, make_model, read_split,
                    save_json, seed_all, sha256, training_transform)


def worker_seed(worker_id):
    seed = torch.initial_seed() % (2**32)
    np.random.seed(seed)
    random.seed(seed)


def run_identity(cfg):
    splits = ("pv_train", "pv_val", "plantdoc_train")
    return dict(config=cfg, splits={n: sha256(ROOT / "data/splits" / f"{n}.csv") for n in splits})


def verify_completed_run(out, checkpoint_dir, identity):
    previous = json.loads((out / "environment.json").read_text(encoding="utf-8"))
    if previous["identity"] != identity:
        raise ValueError("Completed run config/split differs; choose a new run")
    completed = json.loads((out / "training_complete.json").read_text())
    if sha256(checkpoint_dir / "best.pt") != completed["best_checkpoint_sha256"]:
        raise ValueError("Completed checkpoint missing or changed")


def validation(model, loader, device):
    truth, pred = [], []
    model.eval()
    with torch.inference_mode():
        for x, y in loader:
            logits = model(x.to(device))  # full FP32 validation matches export
            truth.extend(y.tolist())
            pred.extend(logits.argmax(1).cpu().tolist())
    return accuracy_score(truth, pred), f1_score(truth, pred, labels=list(range(10)), average="macro", zero_division=0)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--config", required=True)
    ap.add_argument("--run", required=True)
    ap.add_argument("--resume", action="store_true")
    args = ap.parse_args()
    cfg = yaml.safe_load(open(args.config, encoding="utf-8"))
    if cfg["head_epochs"] != 3 or cfg["fine_epochs"] < 1:
        raise ValueError("Release schedule requires 3 head epochs and >=1 fine epoch")
    seed_all(cfg["seed"])
    torch.set_num_threads(cfg.get("cpu_threads", 4))
    device = "cuda" if torch.cuda.is_available() else "cpu"
    if device == "cpu" and not cfg.get("allow_cpu", False):
        raise RuntimeError("No CUDA GPU: select GPU runtime (CPU only via explicit allow_cpu)")
    train_rows = read_split("pv_train")
    if cfg.get("plantdoc_train", False):
        train_rows += read_split("plantdoc_train")
    trainset = Images(train_rows, training_transform(cfg))
    valset = Images(read_split("pv_val"), inference_transform())
    workers = cfg.get("workers", 2)
    batch = cfg.get("batch_size", 24)
    val_loader = DataLoader(valset, batch_size=batch, num_workers=workers,
                            pin_memory=device == "cuda", worker_init_fn=worker_seed)
    out = ROOT / "artifacts/runs" / args.run
    out.mkdir(parents=True, exist_ok=True)
    checkpoint_dir = ROOT / "artifacts/checkpoints" / args.run
    checkpoint_dir.mkdir(parents=True, exist_ok=True)
    latest = checkpoint_dir / "latest.pt"
    identity = run_identity(cfg)
    if args.resume and (out / "training_complete.json").exists():
        verify_completed_run(out, checkpoint_dir, identity)
        print(args.run, "already complete", flush=True)
        return
    if (out / "history.csv").exists() and not args.resume:
        raise FileExistsError("Run exists; choose a new --run or --resume")
    model = make_model(pretrained=not (args.resume and latest.exists())).to(device)
    scaler = torch.amp.GradScaler("cuda", enabled=device == "cuda")
    resume = torch.load(latest, map_location="cpu", weights_only=False) if args.resume and latest.exists() else None
    start, best, bad = 0, -1., 0
    if resume:
        if resume["identity"] != identity:
            raise ValueError("Config/split changed; resume refused")
        model.load_state_dict(resume["model"])
        start, best, bad = resume["epoch"] + 1, resume["best_f1"], resume["bad"]
        scaler.load_state_dict(resume["scaler"])
        random.setstate(resume["rng_random"])
        np.random.set_state(resume["rng_numpy"])
        torch.set_rng_state(resume["rng_torch"])
        if device == "cuda":
            torch.cuda.set_rng_state_all(resume["rng_cuda"])
    save_json(out / "environment.json", dict(identity=identity, python=platform.python_version(),
        torch=torch.__version__, torchvision=torchvision.__version__, numpy=np.__version__,
        gpu=torch.cuda.get_device_name(0) if device == "cuda" else None,
        deterministic=True, amp=device == "cuda", initial_weights="IMAGENET1K_V1"))
    optimizer, scheduler, old_stage = None, None, None
    epoch = start - 1
    stop = cfg["head_epochs"] + cfg["fine_epochs"]
    if resume and resume["stage"] == "fine" and bad >= cfg["patience"]:
        stop = start
    for epoch in range(start, stop):
        stage = "head" if epoch < cfg["head_epochs"] else "fine"
        if stage != old_stage:
            for parameter in model.parameters():
                parameter.requires_grad = stage == "fine"
            for parameter in model.classifier.parameters():
                parameter.requires_grad = True
            optimizer = torch.optim.AdamW([p for p in model.parameters() if p.requires_grad],
                lr=cfg["head_lr"] if stage == "head" else cfg["fine_lr"], weight_decay=cfg["weight_decay"])
            scheduler = torch.optim.lr_scheduler.CosineAnnealingLR(optimizer, T_max=cfg["fine_epochs"]) if stage == "fine" else None
            if resume and resume["stage"] == stage:
                optimizer.load_state_dict(resume["optimizer"])
                if scheduler:
                    scheduler.load_state_dict(resume["scheduler"])
            old_stage = stage
        generator = torch.Generator().manual_seed(cfg["seed"] + epoch)
        loader = DataLoader(trainset, batch_size=batch, shuffle=True, generator=generator,
            num_workers=workers, worker_init_fn=worker_seed, pin_memory=device == "cuda",
            drop_last=len(trainset) % batch == 1)
        model.train()
        if stage == "head":
            # Frozen features must not update BatchNorm running statistics.
            model.features.eval()
        started, total_loss, count = time.perf_counter(), 0., 0
        for x, y in loader:
            x, y = x.to(device), y.to(device)
            optimizer.zero_grad(set_to_none=True)
            with torch.autocast(device_type=device, enabled=device == "cuda", dtype=torch.float16):
                loss = torch.nn.functional.cross_entropy(model(x), y, label_smoothing=.1)
            scaler.scale(loss).backward()
            scaler.step(optimizer)
            scaler.update()
            total_loss += loss.item() * len(y)
            count += len(y)
        acc, f1 = validation(model, val_loader, device)
        elapsed = time.perf_counter() - started
        improved = f1 > best
        if improved:
            best, bad = f1, 0
            torch.save(dict(model=model.state_dict(), labels=LABELS, config=cfg, epoch=epoch,
                            val_f1=f1, identity=identity), checkpoint_dir / "best.pt")
        elif stage == "fine":
            bad += 1
        record = dict(epoch=epoch+1, stage=stage, loss=total_loss/count, val_accuracy=acc,
                      val_macro_f1=f1, lr=optimizer.param_groups[0]["lr"], seconds=elapsed)
        if scheduler:
            scheduler.step()
        # Reconcile interrupted CSV writes from latest checkpoint on resume.
        records = []
        if (out / "history.csv").exists():
            with (out / "history.csv").open(newline="") as f:
                records = [r for r in csv.DictReader(f) if int(r["epoch"]) < epoch+1]
        with (out / "history.csv").open("w", newline="") as f:
            writer = csv.DictWriter(f, fieldnames=list(record))
            writer.writeheader()
            writer.writerows(records + [record])
        state = dict(model=model.state_dict(), optimizer=optimizer.state_dict(),
            scheduler=scheduler.state_dict() if scheduler else None, scaler=scaler.state_dict(),
            epoch=epoch, stage=stage, best_f1=best, bad=bad, identity=identity,
            rng_random=random.getstate(), rng_numpy=np.random.get_state(), rng_torch=torch.get_rng_state(),
            rng_cuda=torch.cuda.get_rng_state_all() if device == "cuda" else [])
        tmp = latest.with_suffix(".tmp")
        torch.save(state, tmp)
        os.replace(tmp, latest)
        print(args.run, json.dumps(record), flush=True)
        if stage == "fine" and bad >= cfg["patience"]:
            break
    save_json(out / "training_complete.json", dict(best_val_macro_f1=best, final_epoch=epoch+1,
              best_checkpoint_sha256=sha256(checkpoint_dir / "best.pt")))


if __name__ == "__main__":
    main()
