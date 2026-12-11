"""Paired release/candidate test on identical 512-square captures with one count per image."""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path
import numpy as np
from PIL import Image
from external_audit import score
from reflection import cpu_session, decode, prepare_rgb, ROOT


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def test_images():
    dataset=ROOT/"data/expanded-01"
    groups=defaultdict(list)
    split=dataset/"split.json"
    assert sha(split)==json.loads((dataset/"split-audit.json").read_text())["manifest_sha256"]
    for r in json.loads(split.read_text()):
        if r["split"]=="test":groups[r["image_sha256"]].append(r)
    for rows in groups.values():
        r=rows[0]
        if any(sorted(row["boxes"])!=sorted(r["boxes"]) for row in rows):
            # Exclude contradictory annotations on byte-identical photos.
            continue
        p=dataset/r["image"]
        assert sha(p)==r["image_sha256"]
        yield "test",r["source"],r["id"],p,r["boxes"]
    for r in json.loads((ROOT/"data/calibration-verified/manifest.json").read_text()):
        p=ROOT/r["path"]
        if not p.is_file():p=ROOT.parent/"fruit20261103"/r["path"]
        assert sha(p)==r["sha256"]
        yield "regression",r["kind"],r["id"],p,r["boxes"]


def capture(p,boxes):
    with Image.open(p) as im:
        w,h=im.size
        side=min(w,h)
        x,y=(w-side)//2,(h-side)//2
        photo=im.convert("RGB").crop((x,y,x+side,y+side)).resize((512,512),Image.Resampling.BILINEAR)
    visible=[]
    for l,t,r,b in boxes:
        a=max(0,(l*w-x)/side);b0=max(0,(t*h-y)/side)
        c=min(1,(r*w-x)/side);d=min(1,(b*h-y)/side)
        if c>a and d>b0:visible.append([a,b0,c,d])
    return photo,visible


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("arm",choices=["baseline","candidate"])
    parser.add_argument("--run", type=Path, default=ROOT/"data/training-nov26")
    args=parser.parse_args()
    run=args.run.resolve()
    if args.arm=="baseline":
        session=cpu_session()
        def infer(im):
            raw=session.run(["output0"],{"images":prepare_rgb(np,im)})[0]
            return decode(raw,512,512,threshold=.45)
    else:
        from ultralytics import YOLO
        weights=run/"fit/weights/best.pt"
        model=YOLO(str(weights))
        def infer(im):
            b=model.predict(im,imgsz=512,conf=.45,iou=.45,agnostic_nms=True,device=0,verbose=False,max_det=512)[0].boxes
            return [dict(box=box,score=s) for box,s in zip(b.xyxyn.clamp(0,1).cpu().tolist(),b.conf.cpu().tolist()) if box[2]>box[0] and box[3]>box[1]]
    rows=[]
    for group,source,id_,p,boxes in test_images():
        im,boxes=capture(p,boxes)
        det=infer(im)
        rows.append(dict(group=group,source=source,id=id_,n=len(boxes),det=len(det),**score(det,boxes)))
    summary={}
    for group in ("test","regression"):
        subset=[r for r in rows if r["group"]==group]
        totals={k:sum(r[k] for r in subset) for k in ("tp","fp","fn","n","absolute_error")}
        neg=[r for r in subset if not r["n"]]
        summary[group]=dict(**totals,images=len(subset),mae=totals["absolute_error"]/len(subset),negative_images=len(neg),
                            negative_alarms=sum(r["det"]>0 for r in neg))
    output=run/(args.arm+"-audit.json")
    with output.open("x") as f:json.dump(dict(model_sha256=sha(weights) if args.arm=="candidate" else __import__("reflection").MODEL_SHA256,
                                              summary=summary,rows=rows),f,indent=2)
    print(summary)


if __name__=="__main__":main()
