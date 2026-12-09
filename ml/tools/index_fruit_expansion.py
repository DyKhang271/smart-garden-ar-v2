"""Index downloaded YOLO archives without extracting or modifying the publisher files."""
from pathlib import Path, PurePosixPath
from collections import Counter, defaultdict
import hashlib
import io
import json
import math
import os
import pyarrow.parquet as pq
import zipfile

from PIL import Image

ML = Path(__file__).resolve().parents[1]
DATA = ML / "data/raw/expansion-20261123"


def descriptor(data):
    with Image.open(io.BytesIO(data)) as image:
        p = image.convert("L").resize((9, 8), Image.Resampling.LANCZOS).tobytes()
    return sum((p[y*9+x] > p[y*9+x+1]) << (8*y+x) for y in range(8) for x in range(8))


class Fingerprints:
    def __init__(self):
        self.parts = defaultdict(set)

    def contains(self, h):
        return any((h ^ old).bit_count() <= 3 for i in range(4)
                   for old in self.parts[(i, (h >> (16*i)) & 65535)])

    def add(self, h):
        for i in range(4):
            self.parts[(i, (h >> (16*i)) & 65535)].add(h)


def main():
    protected = set()
    for file in DATA.glob("unified-*_holdout.txt"):
        protected.update(PurePosixPath(p.strip()).name for p in file.read_text().splitlines())
    rows = []
    for source in ("unified", "greenhouse"):
        with zipfile.ZipFile(DATA/(source+".zip")) as z:
            for name in sorted(n for n in z.namelist() if n.lower().endswith(".jpg")):
                path = PurePosixPath(name)
                if source == "unified":
                    part = path.parts[-3]
                    label = str(path).replace("/images/", "/labels/")[:-4]+".txt"
                    nclasses = {"u_defects":4,"u_sxsc7":1,"u_extra":5,"u_conveyor":1}[path.parts[1]]
                else:
                    part = "unassigned"
                    label = "Annotations/"+path.stem+".txt"
                    nclasses = len(z.read("Annotations/classes.txt").decode().splitlines())
                if path.name in protected:
                    part = "holdout"
                data = z.read(name)
                lines = z.read(label).decode("utf-8-sig").splitlines()
                boxes = [line.split() for line in lines if line.strip()]
                valid = all(len(b)==5 and b[0].isdigit() and int(b[0])<nclasses and
                            all(math.isfinite(float(v)) and 0 <= float(v) <= 1 for v in b[1:]) and
                            all(float(v)>0 for v in b[3:]) for b in boxes)
                rows.append(dict(source=source,path=name,label=label,source_split=part,boxes=len(boxes),
                                 sha256=hashlib.sha256(data).hexdigest(),dhash=descriptor(data),
                                 origin=path.stem.lower().split(".rf.")[0], valid=valid))
    for shard in sorted((DATA/"tomato_adaptive_yolov8_detection").glob("*.parquet")):
        offset = 0
        for batch in pq.ParquetFile(shard).iter_batches(batch_size=4):
            for item in batch.to_pylist():
                src, obj = item["image"], item["objects"]
                boxes, types = obj["bbox"], obj["categories"]
                data = src["bytes"]
                valid = len(boxes)==len(types) and all(
                    len(b)==4 and all(math.isfinite(x) for x in b) and b[2]>0 and b[3]>0
                    and c in (0,1,2) for b,c in zip(boxes,types))
                rows.append(dict(source="openfield_bd",path=shard.name,row=offset,name=src["path"],
                                 label="objects",source_split=item["split"],boxes=len(boxes),
                                 sha256=hashlib.sha256(data).hexdigest(),dhash=descriptor(data),
                                 origin=PurePosixPath(src["path"]).stem.lower().split(".rf.")[0],valid=valid))
                offset+=1
    if sum(r["source"]=="openfield_bd" for r in rows)!=604:
        raise ValueError("Missing OpenField-BD shard")
    known = Fingerprints()
    # Preserve the old Kaggle development/evaluation source used for the previous proposal models.
    previous = Path(os.environ["TEMP"])/"smartgarden-tomato-audit-20261123/kaggle.zip"
    with zipfile.ZipFile(previous) as z:
        for n in z.namelist():
            if n.endswith(".png"):
                known.add(descriptor(z.read(n)))
    for p in (ML/"experiments/fruit20261103/data/agrob").glob("*.jpg"):
        known.add(descriptor(p.read_bytes()))
    # Preserve evaluation rows first, including images deliberately held out from nominal train paths.
    seen, origins = set(), set()
    for r in sorted(rows,key=lambda r:r["source_split"] in ("train","unassigned")):
        h=r["dhash"]
        if not r["valid"]:
            role="invalid_annotation"
        elif r["source_split"] not in ("train","unassigned"):
            role="reserved"
        elif r["sha256"] in seen or r["origin"] in origins or known.contains(h):
            role="overlap_or_near_copy"
        elif r["source_split"]=="unassigned":
            role="needs_capture_split"
        elif not r["boxes"]:
            role="needs_negative_review"
        else:
            role="train_candidate"
        r["role"]=role
        seen.add(r["sha256"]);origins.add(r["origin"]);known.add(h)
    with (DATA/"fruit-archive-index.jsonl").open("w",encoding="utf-8") as f:
        for r in rows:f.write(json.dumps(r)+"\n")
    print({s:dict(Counter(r["role"] for r in rows if r["source"]==s)) for s in ("unified","greenhouse","openfield_bd")})


if __name__=="__main__":
    main()
