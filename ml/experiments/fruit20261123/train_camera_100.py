"""Train 100/30 on square camera captures and stream a human-readable epoch log."""
import csv
import json
import os
from datetime import datetime
from pathlib import Path
from ultralytics import YOLO
from expanded_audit import ROOT, capture, sha

def main():
    source=ROOT/"data/expanded-01"
    run=ROOT/"data/fruit-100-p30"
    run.mkdir(exist_ok=False)
    log=run/"training.log"
    def note(msg):
        with log.open("a",encoding="utf-8") as f:
            f.write(f"{datetime.now().isoformat(timespec='seconds')} {msg}\n")
    note("Preparing camera crops. max_epochs=100 patience=30")
    manifest=source/"split.json"
    assert sha(manifest)==json.loads((source/"split-audit.json").read_text())["manifest_sha256"]
    counts={}
    for r in json.loads(manifest.read_text()):
        group=r["split"]
        if group not in ("train","val"): continue
        p=source/r["image"]
        assert sha(p)==r["image_sha256"]
        im,boxes=capture(p,r["boxes"])
        image_dir=run/"images"/group
        label_dir=run/"labels"/group
        image_dir.mkdir(parents=True,exist_ok=True)
        label_dir.mkdir(parents=True,exist_ok=True)
        im.save(image_dir/(r["id"]+".jpg"),quality=94)
        (label_dir/(r["id"]+".txt")).write_text("".join(f"0 {(l+b)/2:.8f} {(t+d)/2:.8f} {b-l:.8f} {d-t:.8f}\n" for l,t,b,d in boxes))
        counts[group]=counts.get(group,0)+1
    config=run/"dataset.yaml"
    config.write_text(f"path: {run.as_posix()}\ntrain: images/train\nval: images/val\nnames: [tomato]\n")
    weights=ROOT/"data/training-nov26/fit/weights/best.pt"
    model=YOLO(str(weights))
    settings=dict(epochs=100,patience=30,imgsz=512,batch=8,device=0,workers=0,optimizer="AdamW",
        lr0=.0005,cos_lr=True,amp=False,seed=20261126,cache=False,mosaic=.5,close_mosaic=10,
        plots=False,save=True)
    (run/"protocol.json").write_text(json.dumps(dict(settings=settings,initial_sha=sha(weights),manifest=sha(manifest),counts=counts),indent=2))
    note(f"Starting YOLO11n from previous best. {counts}")
    def epoch(trainer):
        metrics={k:round(float(v),5) for k,v in trainer.metrics.items() if k.startswith("metrics/")}
        note(f"epoch={trainer.epoch+1}/100 metrics={metrics} best_epoch={trainer.stopper.best_epoch}")
    model.add_callback("on_fit_epoch_end",epoch)
    model.train(data=str(config),project=str(run),name="fit",**settings)
    note("Training finished; selected weights: fit/weights/best.pt")

if __name__=="__main__":
    main()
