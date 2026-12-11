"""Verify field photos against Mendeley metadata and the previously frozen disease partition."""
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path
import sys

from PIL import Image
import imagehash

ML = Path(__file__).resolve().parents[1]
ROOT = ML / "data/raw/expansion-20261123"
sys.path.insert(0, str(ML/"experiments/disease20261031"))
from data import BKTree

LABELS = {
    "Bacteiral Spot": "tomato_bacterial_spot",
    "Healthy": "tomato_healthy",
    "Late Blight": "tomato_late_blight",
    "Early Blight": "tomato_early_blight",
    "Curl": "tomato_yellow_leaf_curl_virus",
    "Leaf Miner Flies": "__reject__",
    "Magnesium Deficiency": "__reject__",
}


def main():
    meta = json.loads((ROOT / "bangladesh-v2-source.json").read_bytes())
    if meta["version"] != 2 or len(meta["files"]) != 2995:
        raise ValueError("Unexpected Mendeley version or file count")
    plan = json.loads((ML/"experiments/disease20261031/outputs/run-20261123-d3/plan.json").read_bytes())
    prior = BKTree()
    for i, row in enumerate(plan["rows"]):
        prior.add(int(row["phash"],16),i)
    new = BKTree()
    rows = []
    parent = []
    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    for i, item in enumerate(meta["files"]):
        h = item["content_details"]["sha256_hash"]
        path = ROOT/"bangladesh-field-v2"/(h+".jpg")
        if hashlib.sha256(path.read_bytes()).hexdigest() != h:
            raise ValueError("Field photo checksum mismatch")
        with Image.open(path) as im:
            ph = int(str(imagehash.phash(im.convert("RGB"))), 16)
        label = LABELS[item["filename"].split("_")[0]]
        rows.append(dict(path=path.relative_to(ML).as_posix(), sha256=h, phash=f"{ph:016x}", source_file=item["filename"],
                         source_id=item["id"],label=label, old_match=any(True for _ in prior.near(ph,4))))
        parent.append(i)
        for j in new.near(ph,4):
            parent[find(j)] = find(i)
        new.add(ph,i)
    groups = defaultdict(list)
    for i,row in enumerate(rows):
        groups[find(i)].append(row)
    for members in groups.values():
        conflict = len({r["label"] for r in members})>1
        overlap = any(r["old_match"] for r in members)
        for i,row in enumerate(sorted(members,key=lambda r:r["sha256"])):
            if conflict or overlap or i:
                row["role"]="quarantine"
            else:
                row["role"]="out_of_scope_example" if row["label"]=="__reject__" else "field_training_candidate"
    with (ROOT/"bangladesh-leaf-index.jsonl").open("w",encoding="utf-8") as out:
        for row in rows:
            out.write(json.dumps(row)+"\n")
    print(dict(Counter(r["role"] for r in rows)))


if __name__ == "__main__":
    main()
