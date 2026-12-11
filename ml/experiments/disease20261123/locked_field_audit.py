"""Audit a finished research ONNX on exactly the same locked Nazirpur images as the prior experiment."""
import argparse
import hashlib
import io
import os
import tarfile
from pathlib import Path
from types import SimpleNamespace
from PIL import Image, ImageOps
import run_adapter as a


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("run",type=Path)
    args=parser.parse_args()
    previous=a.ROOT/"outputs/expanded-01"
    manifest=a.read_json(previous/"nazirpur-split.json")
    model=args.run/"candidate.onnx"
    parity=a.read_json(args.run/"parity.json")
    if parity["sha256"]!=a.file_sha(model) or parity["top1_matches"]!=parity["n"]:raise ValueError("Model parity not verified")
    session=a.session(str(model),2)
    prep=a.serving_preprocess()
    rows=[]
    with tarfile.open(Path(os.environ["TEMP"])/"sg-nazirpur-v1.tar") as archive:
        for row in manifest["rows"]:
            data=archive.extractfile(row["path"]).read()
            if hashlib.sha256(data).hexdigest()!=row["sha256"]:raise ValueError("Holdout changed")
            with Image.open(io.BytesIO(data)) as im:
                x=prep(a.oriented_rgb(im,ImageOps),SimpleNamespace(**a.PREPROCESS))
            logits=session.run(["logits"],{"input":x})[0][0].tolist()
            rows.append({**row,"logits":logits})
    result=a.metrics(rows)
    a.atomic_json(args.run/"nazirpur-result.json",dict(candidate=result,model=parity["sha256"],
        baseline=a.read_json(previous/"nazirpur-result.json")["baseline"],manifest_sha=a.file_sha(previous/"nazirpur-split.json")))
    print("Nazirpur accuracy:",result["accuracy"],"n:",result["n"])


if __name__=="__main__": main()
