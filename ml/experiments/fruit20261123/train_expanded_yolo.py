"""Train on the frozen, capture-group-separated expanded fruit dataset."""
import hashlib
import json
from pathlib import Path

from ultralytics import YOLO

ROOT=Path(__file__).resolve().parent

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def main():
    dataset=ROOT/"data/expanded-01"
    split=dataset/"split.json"
    if sha(split)!=json.loads((dataset/"split-audit.json").read_text())["manifest_sha256"]:
        raise ValueError("Fruit split changed")
    weights=ROOT/"data/yolo11n.pt"
    if sha(weights)!="0ebbc80d4a7680d14987a577cd21342b65ecfd94632bd9a8da63ae6417644ee1":
        raise ValueError("Generic initialization checkpoint changed")
    dest=ROOT/"data/training-nov26"
    dest.mkdir(exist_ok=False)
    settings=dict(epochs=8,imgsz=512,batch=4,device=0,workers=0,seed=20261126,optimizer="AdamW",
                  lr0=.001,amp=False,cache=False,plots=False,save=True,patience=8)
    (dest/"protocol.json").write_text(json.dumps(dict(settings=settings,split=sha(split),initial=sha(weights),
            selection="best validation fitness",evaluation="one fixed operating point score .45, NMS .45, class agnostic; compare same images",test_unit="unique rendered image"),indent=2))
    YOLO(str(weights)).train(data=str(dataset/"dataset.yaml"),project=str(dest),name="fit",**settings)

if __name__=="__main__":main()
