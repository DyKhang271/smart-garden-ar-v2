"""Train a separate fruit-only proposal model. Uses authored VOC boxes and a pinned local COCO backbone."""
import argparse
import hashlib
import io
import json
import random
import sys
import zipfile
from pathlib import Path

import torch
from PIL import Image
from torchvision.models.detection import fasterrcnn_resnet50_fpn_v2
from torchvision.models.detection.faster_rcnn import FastRCNNPredictor
from torchvision.transforms.functional import pil_to_tensor

from external_audit import ARCHIVE_SHA, SAMPLE, score, square_capture

ROOT = Path(__file__).resolve().parent
SEED = 20261123


def tensor(image):
    return pil_to_tensor(image).float().div_(255)


def save(path, obj):
    with path.open("x", encoding="utf-8") as dest:
        json.dump(obj, dest, indent=2)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("archive", "checkpoint", "run"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    with args.archive.open("rb") as f:
        assert hashlib.file_digest(f, "sha256").hexdigest() == ARCHIVE_SHA
    with args.checkpoint.open("rb") as f:
        source = hashlib.file_digest(f, "sha256").hexdigest()
    if not source.startswith("dd69338a"):
        raise ValueError("Expected torchvision COCO Faster R-CNN v2 checkpoint")
    args.run.mkdir(parents=True, exist_ok=False)
    torch.manual_seed(SEED)
    torch.set_num_threads(2)
    device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
    with zipfile.ZipFile(args.archive) as archive:
        ordered = sorted((n for n in archive.namelist() if n.endswith(".xml")), key=lambda n: hashlib.sha256(n.encode()).digest())
        images = {Path(n).name: n for n in archive.namelist() if n.endswith(".png")}
        # The old external sample is excluded from training. Keep it for a development comparison.
        test, train = ordered[:SAMPLE], ordered[SAMPLE:SAMPLE+256]
        save(args.run / "protocol.json", dict(source=source, archive=ARCHIVE_SHA, train=train, test=test, seed=SEED,
             source_file_sha256=hashlib.sha256(Path(__file__).read_bytes()).hexdigest(), epochs=2,
             minimum_score=.5, nms_iou=.45, note="Shared Kaggle source, possible correlated images; research evaluation only."))
        model = fasterrcnn_resnet50_fpn_v2(weights=None, weights_backbone=None, min_size=448, max_size=448,
                                            box_score_thresh=.5, box_nms_thresh=.45, box_detections_per_img=150)
        model.load_state_dict(torch.load(args.checkpoint, map_location="cpu", weights_only=True))
        model.requires_grad_(False)
        original = model.roi_heads.box_predictor
        predictor = FastRCNNPredictor(original.cls_score.in_features, 2)
        # Initialize from COCO background and apple, then learn the tomato decision and box offsets.
        with torch.no_grad():
            for attr in ("weight", "bias"):
                getattr(predictor.cls_score, attr).copy_(getattr(original.cls_score, attr)[[0, 53]])
                getattr(predictor.bbox_pred, attr).copy_(getattr(original.bbox_pred, attr)[[0,1,2,3,212,213,214,215]])
        model.roi_heads.box_predictor = predictor
        model.to(device)
        optimizer = torch.optim.AdamW(predictor.parameters(), lr=.0003, weight_decay=.001)
        history = []
        for epoch in range(2):
            model.train()
            model.backbone.eval()
            model.rpn.eval()
            model.roi_heads.box_head.eval()
            epoch_order = train.copy()
            random.Random(SEED + epoch).shuffle(epoch_order)
            total = 0.
            for name in epoch_order:
                capture, boxes = square_capture(archive, name, images)
                target = dict(boxes=torch.tensor(boxes, device=device, dtype=torch.float32).reshape(-1,4)*512,
                              labels=torch.ones(len(boxes), device=device, dtype=torch.int64))
                optimizer.zero_grad(set_to_none=True)
                losses = model([tensor(capture).to(device)], [target])
                loss = losses["loss_classifier"] + losses["loss_box_reg"]
                if not torch.isfinite(loss):
                    raise ValueError("Non-finite loss")
                loss.backward()
                optimizer.step()
                total += loss.item()
            history.append(total/len(epoch_order))
            print("epoch", epoch+1, "loss", history[-1], flush=True)
        head = args.run / "tomato_roi_head.pt"
        torch.save(predictor.state_dict(), head)
        save(args.run / "selection-lock.json", dict(head_sha256=hashlib.sha256(head.read_bytes()).hexdigest(), losses=history))
        model.eval()
        def detect(image):
            with torch.inference_mode():
                output = model([tensor(image).to(device)])[0]
            return [dict(box=b, score=s) for b,s in zip((output["boxes"]/512).clamp(0,1).cpu().tolist(),
                                                         output["scores"].cpu().tolist()) if b[0]<b[2] and b[1]<b[3]]
        results = {}
        for group in ("kaggle", "agrob_leaf_regression"):
            rows = []
            if group == "kaggle":
                samples = ((name, *square_capture(archive, name, images)) for name in test)
            else:
                manifest = json.loads((ROOT/"data/calibration-verified/manifest.json").read_text(encoding="utf-8"))
                def reviewed():
                    for row in manifest:
                        path = ROOT / row["path"]
                        if not path.is_file():
                            path = ROOT.parent/"fruit20261103"/row["path"]
                        data = path.read_bytes()
                        assert hashlib.sha256(data).hexdigest() == row["sha256"]
                        with Image.open(io.BytesIO(data)) as image:
                            yield row["id"], image.convert("RGB"), row["boxes"]
                samples = reviewed()
            for name, image, boxes in samples:
                assert image.size == (512,512)
                rows.append(dict(id=name, n=len(boxes), **score(detect(image), boxes)))
            totals = {key:sum(r[key] for r in rows) for key in ("tp","fp","fn","absolute_error")}
            results[group] = dict(summary=dict(**totals, n=len(rows), mae=totals["absolute_error"]/len(rows)), rows=rows)
            print(group, results[group]["summary"], flush=True)
        save(args.run/"metrics.json", results)


if __name__ == "__main__":
    main()
