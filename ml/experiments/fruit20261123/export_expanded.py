"""Export the selected development detector and check real 512px inputs on CPU."""
import argparse
from pathlib import Path
import hashlib
import json
import statistics
import time

import numpy as np
import onnxruntime as ort
import torch
from torchvision.ops import nms, box_convert
from ultralytics import YOLO
from expanded_audit import ROOT,capture


def kept(x):
    boxes=x[0,:4].T
    scores=x[0,4]
    usable=scores>=.45
    boxes=box_convert(boxes[usable],"cxcywh","xyxy").clamp(0,512)
    scores=scores[usable]
    return boxes[nms(boxes,scores,.45)[:512]]


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run", type=Path, default=ROOT/"data/training-nov26")
    run=parser.parse_args().run.resolve()
    best=run/"fit/weights/best.pt"
    model=YOLO(str(best))
    output=Path(model.export(format="onnx",imgsz=512,batch=1,device="cpu",opset=17,simplify=False,dynamic=False))
    model=YOLO(str(best)).model.float().eval().fuse(verbose=False)
    torch.set_num_threads(2)
    options=ort.SessionOptions()
    options.intra_op_num_threads=2
    session=ort.InferenceSession(str(output),sess_options=options,providers=["CPUExecutionProvider"])
    name=session.get_inputs()[0].name
    ds=ROOT/"data/expanded-01"
    validation={r["image_sha256"]:r for r in json.loads((ds/"split.json").read_text()) if r["split"]=="val"}
    chosen=[validation[h] for h in sorted(validation)[:32]]
    stats=[]
    for row in chosen:
        im,_=capture(ds/row["image"],row["boxes"])
        tensor=torch.from_numpy(np.ascontiguousarray(np.asarray(im).transpose(2,0,1)[None])).float()/255
        with torch.inference_mode():
            raw=model(tensor)[0]
        tic=time.perf_counter()
        x=torch.from_numpy(session.run(None,{name:tensor.numpy()})[0])
        elapsed=(time.perf_counter()-tic)*1000
        assert raw.shape==x.shape==(1,5,5376)
        ref,actual=kept(raw),kept(x)
        stats.append(dict(id=row["id"],count_equal=len(ref)==len(actual),raw_box_error=float((raw[:,:4]-x[:,:4]).abs().max()),
                          score_error=float((raw[:,4:]-x[:,4:]).abs().max()),forward_ms=elapsed))
    report=dict(sha256=hashlib.sha256(output.read_bytes()).hexdigest(),inputs=len(stats),
                count_matches=sum(s["count_equal"] for s in stats),max_score_error=max(s["score_error"] for s in stats),
                max_raw_box_error_px=max(s["raw_box_error"] for s in stats),median_forward_ms=statistics.median(s["forward_ms"] for s in stats),
                rows=stats)
    (run/"onnx-parity.json").write_text(json.dumps(report,indent=2))
    print({k:v for k,v in report.items() if k!="rows"})


if __name__=="__main__":main()
