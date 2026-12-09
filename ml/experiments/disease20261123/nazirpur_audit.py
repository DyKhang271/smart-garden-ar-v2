"""External, source-separated disease audit; three unambiguous labels in Nazirpur v1."""
import argparse
import hashlib
import io
import json
import tarfile
from collections import Counter
from pathlib import Path
import imagehash
import numpy as np
from PIL import Image, ImageOps
import run_adapter as a
from data import BKTree
from types import SimpleNamespace

LABEL_MAP={"Bacterial_Spot":"tomato_bacterial_spot","Disease_Free":"tomato_healthy",
           "Septoria_Leaf_Spot":"tomato_septoria_leaf_spot"}

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("archive",type=Path)
    parser.add_argument("run",type=Path)
    args=parser.parse_args()
    src=args.run
    model=src/"candidate.onnx"
    lock=a.read_json(src/"locked-selection.json")
    assert lock["model"]==a.file_sha(model) and lock["split"]==a.file_sha(src/"split.json")
    split=a.read_json(src/"split.json")
    tree=BKTree()
    for rows in split.values():
        for row in rows:tree.add(int(row["phash"],16),0)
    omitted=Counter()
    retained=[]
    with tarfile.open(args.archive) as archive:
        for f in sorted(archive.getmembers(),key=lambda f:f.name):
            if not f.isfile():continue
            group=Path(f.name).parent.name
            if group not in LABEL_MAP:
                omitted[group]+=1
                continue
            payload=archive.extractfile(f).read()
            with Image.open(io.BytesIO(payload)) as im:
                ph=int(str(imagehash.phash(im.convert("RGB"))),16)
            if list(tree.near(ph,4)):
                omitted["duplicate_or_near_match"]+=1
                continue
            tree.add(ph,0)
            retained.append(dict(path=f.name,label=LABEL_MAP[group],sha256=hashlib.sha256(payload).hexdigest()))
        a.atomic_json(src/"nazirpur-split.json",dict(source="10.17632/74zvtzx9pr.1",model=lock["model"],rows=retained,excluded=omitted))
        results={}
        for arm,path in (("baseline",a.REPO/"ml/artifacts/release/model.onnx"),("candidate",model)):
            session=a.session(str(path),2)
            prep=a.serving_preprocess()
            rows=[]
            for row in retained:
                with Image.open(io.BytesIO(archive.extractfile(row["path"]).read())) as im:
                    x=prep(a.oriented_rgb(im,ImageOps),SimpleNamespace(**a.PREPROCESS))
                logits=session.run(["logits"],{session.get_inputs()[0].name:x})[0][0].tolist()
                rows.append(dict(**row,logits=logits))
            results[arm]=a.metrics(rows)
        a.atomic_json(src/"nazirpur-result.json",results)
        print({arm:(r["n"],round(r["accuracy"]*r["n"]),r["accepted"],r["accepted_accuracy"]) for arm,r in results.items()})

if __name__=="__main__": main()
