"""Short real-image GPU measurement, NOT a training accuracy result."""
import argparse
import math
import time

import torch
from torch.utils.data import DataLoader

from common import Images, ROOT, make_model, save_json, training_transform


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--steps", type=int, default=40)
    ap.add_argument("--batch-size", type=int, default=24)
    args = ap.parse_args()
    assert torch.cuda.is_available(), "CUDA unavailable"
    torch.set_num_threads(4)
    rows = [{"path": str(p.relative_to(ROOT)), "label": "tomato_healthy"}
            for p in (ROOT / "data/raw/plantvillage/Tomato___healthy").glob("*.JPG")]
    if not rows:
        rows = [{"path": str(p.relative_to(ROOT)), "label": "tomato_healthy"}
                for p in (ROOT / "data/raw/plantvillage/Tomato___healthy").glob("*") if p.is_file()]
    results = {}
    for aug in ("baseline", "robust"):
        loader = DataLoader(Images(rows, training_transform({"augmentation": aug})),
                            batch_size=args.batch_size, num_workers=0, drop_last=True)
        model = make_model().cuda().train()
        opt = torch.optim.AdamW(model.parameters(), lr=.0001)
        scaler = torch.amp.GradScaler("cuda")
        times = []
        for i, (x, y) in enumerate(loader):
            if i >= args.steps + 5:
                break
            start = time.perf_counter()
            x, y = x.cuda(), y.cuda()
            opt.zero_grad(set_to_none=True)
            with torch.autocast("cuda", dtype=torch.float16):
                loss = torch.nn.functional.cross_entropy(model(x), y, label_smoothing=.1)
            scaler.scale(loss).backward()
            scaler.step(opt)
            scaler.update()
            torch.cuda.synchronize()
            # This loop timer omits CPU data loading; end-to-end measured separately below.
            if i >= 5:
                times.append(time.perf_counter() - start)
        torch.cuda.synchronize()
        start = time.perf_counter()
        for i, (x, y) in enumerate(loader):
            if i >= args.steps:
                break
            opt.zero_grad(set_to_none=True)
            with torch.autocast("cuda", dtype=torch.float16):
                loss = torch.nn.functional.cross_entropy(model(x.cuda()), y.cuda(), label_smoothing=.1)
            scaler.scale(loss).backward()
            scaler.step(opt)
            scaler.update()
        torch.cuda.synchronize()
        elapsed = time.perf_counter() - start
        steps = min(args.steps, len(loader))
        results[aug] = dict(steps=steps, batch_size=args.batch_size,
                            end_to_end_step_s=elapsed/steps,
                            gpu_step_s=sum(times)/len(times),
                            estimated_epoch_12712_images_s=elapsed/steps * math.ceil(12712/args.batch_size))
        del model, opt, scaler
        torch.cuda.empty_cache()
        print(aug, results[aug], flush=True)
    save_json(ROOT / "artifacts/laptop_benchmark.json", {
        "gpu": torch.cuda.get_device_name(0), "torch": torch.__version__,
        "note": "Real PV images, random weights, no metrics; 12712 is 70% of 18160 BEFORE dedup. num_workers=0. Short estimate, not sustained thermal test.",
        "results": results})


if __name__ == "__main__":
    main()
