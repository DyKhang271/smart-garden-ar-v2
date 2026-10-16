"""Global pHash dedup BEFORE splits; preserve official PlantDoc partition membership."""
import csv
import json
from collections import Counter, defaultdict

import imagehash
import numpy as np
from PIL import Image
from sklearn.model_selection import train_test_split

from common import LABELS, ROOT, save_json, sha256


class BKTree:
    """Exact Hamming-radius search on 64-bit pHashes."""
    def __init__(self):
        self.root = None

    def add(self, value, index):
        node = self.root
        if node is None:
            self.root = (value, [index], {})
            return
        while True:
            d = (node[0] ^ value).bit_count()
            if d == 0:
                node[1].append(index)
                return
            if d not in node[2]:
                node[2][d] = (value, [index], {})
                return
            node = node[2][d]

    def query(self, value, radius=4):
        found, stack = [], [self.root] if self.root else []
        while stack:
            node = stack.pop()
            d = (node[0] ^ value).bit_count()
            if d <= radius:
                found.extend(node[1])
            stack.extend(child for edge, child in node[2].items() if d-radius <= edge <= d+radius)
        return found


def deduplicate(rows):
    """Union all near-duplicate pairs (including transitive); quarantine label conflicts.

    Held-out PlantDoc test has priority. Other copies in its connected component are
    removed, never moved into training. PV same-leaf views also collapse to one image.
    """
    parent = list(range(len(rows)))

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    def union(x, y):
        parent[find(y)] = find(x)

    tree, leaves = BKTree(), {}
    for i, row in enumerate(rows):
        h = int(row["phash"], 16)
        for j in tree.query(h):
            union(i, j)
        tree.add(h, i)
        if row.get("leaf_id"):
            key = (row["label"], row["leaf_id"])
            if key in leaves:
                union(i, leaves[key])
            leaves[key] = i
    groups = defaultdict(list)
    for i in range(len(rows)):
        groups[find(i)].append(i)
    keep, removed = [], []
    priority = {"plantdoc_test": 0, "plantdoc_train": 1, "pv": 2, "field": 3}
    for ids in groups.values():
        conflict = len({rows[i]["label"] for i in ids}) > 1
        winner = min(ids, key=lambda i: (priority[rows[i]["source"]], rows[i]["path"]))
        for i in ids:
            if not conflict and i == winner:
                keep.append(rows[i])
            else:
                removed.append(dict(rows[i], reason="label_conflict" if conflict else "duplicate_or_same_leaf",
                                    representative="" if conflict else rows[winner]["path"]))
    return sorted(keep, key=lambda r: r["path"]), removed


def stratify(rows, seed=42):
    labels = [r["label"] for r in rows]
    train, rest = train_test_split(rows, test_size=.3, random_state=seed, stratify=labels)
    val, test = train_test_split(rest, test_size=.5, random_state=seed,
                                 stratify=[r["label"] for r in rest])
    return dict(pv_train=train, pv_val=val, pv_test=test)


def leaf_identity(filename, class_name, leaf_map):
    # Same normalization as upstream plant_village.py (pinned revision).
    key = filename.replace("_final_masked", "").split("___")[-1].split("copy")[0]
    key = key.replace(".jpg", "").replace(".JPG", "").replace(".png", "").replace(".PNG", "").strip().lower()
    suggestions = [v for v in leaf_map.get(key, []) if v.startswith(class_name + ":::")]
    if len(set(suggestions)) > 1:
        raise ValueError(f"Ambiguous physical leaf: {filename}")
    return suggestions[0] if suggestions else ""


def main():
    mappings = {n: json.loads((ROOT / f"{n}.json").read_text()) for n in ("label_map", "plantdoc_map")}
    leaf_map = json.loads((ROOT / "data/raw/plantvillage/leaf-map.json").read_text())
    pd_paths = {x["local"] for x in json.loads((ROOT / "artifacts/plantdoc_files.json").read_text())}
    if len(pd_paths) != 746 or any(not (ROOT / p).is_file() for p in pd_paths):
        raise ValueError("Pinned PlantDoc manifest must contain all 746 existing images")
    rows, corrupt, observed = [], [], {}
    for source, folder, mapping in [
        ("pv", "plantvillage", mappings["label_map"]),
        ("plantdoc_train", "plantdoc/train", mappings["plantdoc_map"]),
        ("plantdoc_test", "plantdoc/test", mappings["plantdoc_map"]),
        ("field", "field", {label: label for label in LABELS}),
    ]:
        directory = ROOT / "data/raw" / folder
        if not directory.exists() and source != "field":
            raise FileNotFoundError(directory)
        folders = sorted(p.name for p in directory.iterdir() if p.is_dir()) if directory.exists() else []
        observed[source] = folders
        unknown = set(folders) - set(mapping)
        if unknown:
            raise ValueError(f"Unmapped folders: {unknown}")
        for name in folders:
            for path in sorted((directory / name).iterdir()):
                if source.startswith("plantdoc") and path.relative_to(ROOT).as_posix() not in pd_paths:
                    continue
                if path.suffix.lower() not in (".jpg", ".jpeg", ".png"):
                    continue
                try:
                    with Image.open(path) as image:
                        image.load()
                        h = str(imagehash.phash(image.convert("RGB")))
                    leaf_id = leaf_identity(path.name, name, leaf_map) if source == "pv" else ""
                    rows.append(dict(path=path.relative_to(ROOT).as_posix(), label=mapping[name],
                                     source=source, phash=h, sha256=sha256(path), leaf_id=leaf_id))
                except (OSError, ValueError) as error:
                    corrupt.append(dict(path=path.relative_to(ROOT).as_posix(), error=str(error)))
    if corrupt:
        save_json(ROOT / "artifacts/corrupt_images.json", corrupt)
        raise ValueError("Unreadable images; see corrupt_images.json; preparation stopped")
    if sum(r["source"] == "pv" for r in rows) != 18160:
        raise ValueError("Incomplete PV raw data")
    kept, removed = deduplicate(rows)
    splits = stratify([r for r in kept if r["source"] == "pv"])
    for s in ("plantdoc_train", "plantdoc_test", "field"):
        splits[s] = [r for r in kept if r["source"] == s]
    if set(r["label"] for r in splits["pv_train"]) != set(LABELS):
        raise ValueError("PV training must contain all 10 labels")
    for name, records in splits.items():
        p = ROOT / "data/splits" / f"{name}.csv"
        p.parent.mkdir(parents=True, exist_ok=True)
        with p.open("w", newline="", encoding="utf-8") as f:
            writer = csv.DictWriter(f, fieldnames=["path", "label", "source", "phash", "sha256", "leaf_id"])
            writer.writeheader()
            writer.writerows(records)
    stats = dict(raw=len(rows), kept=len(kept), removed=len(removed), corrupt=corrupt,
                 folders=observed, split_counts={s: dict(Counter(r["label"] for r in v)) for s, v in splits.items()},
                 split_sha256={s: sha256(ROOT / "data/splits" / f"{s}.csv") for s in splits},
                 pv_leaf_mapping_count=sum(bool(r["leaf_id"]) for r in rows if r["source"] == "pv"))
    save_json(ROOT / "artifacts/data_audit.json", stats)
    save_json(ROOT / "data/splits/removed.json", removed)
    text = "# Dữ liệu sau dedup toàn cục, trước chia tập\n\n"
    text += f"Raw={len(rows)}; giữ={len(kept)}; bỏ={len(removed)}; ảnh lỗi={len(corrupt)}. Seed42, pHash≤4, cùng leaf_id gộp; xung đột nhãn loại cả nhóm.\n\n"
    text += "|Nhãn|" + "|".join(splits) + "|\n|---|" + "---|" * len(splits) + "\n"
    for label in LABELS:
        text += "|"+label+"|"+"|".join(str(stats["split_counts"][s].get(label, 0)) for s in splits)+"|\n"
    text += "\nPlantDoc giữ membership train/test gốc sau loại trùng; target_spot không có trong PlantDoc. Lớp không có support bị loại khỏi macro-F1 PlantDoc, nhưng dự đoán nhầm sang lớp đó vẫn bị tính sai.\n"
    (ROOT / "artifacts/data_stats.md").write_text(text, encoding="utf-8")
    print(text, flush=True)


if __name__ == "__main__":
    np.random.seed(42)
    main()
