"""No downloads. Import reviewed metadata; group duplicate images before assigning splits."""
import csv
import io
import json
import math
import zlib
from collections import Counter, defaultdict
from pathlib import Path, PurePosixPath

from protocol import LABELS, REPO, atomic_json, digest, file_sha


class BKTree:
    def __init__(self):
        self.root = None

    def near(self, value, radius):
        pending = [self.root] if self.root else []
        while pending:
            item, indices, children = pending.pop(); distance = (value ^ item).bit_count()
            if distance <= radius:
                yield from indices
            pending.extend(child for edge, child in children.items() if distance - radius <= edge <= distance + radius)

    def add(self, value, index):
        if self.root is None:
            self.root = [value, [index], {}]; return
        node = self.root
        while True:
            distance = (value ^ node[0]).bit_count()
            if distance == 0:
                node[1].append(index); return
            if distance not in node[2]:
                node[2][distance] = [value, [index], {}]; return
            node = node[2][distance]


def legacy_metadata():
    """Only compressed CSV metadata; never opens images or checkpoint/model files."""
    path = REPO / "ml/experiments/upgrade01/baseline_metadata.zlib"
    metadata = json.loads(zlib.decompress(path.read_bytes()))
    mapping = {"pv_train": "train", "pv_val": "pv_val", "pv_test": "pv_test", "plantdoc_train": "auto", "plantdoc_test": "legacy_test"}
    rows = []
    for split, text in metadata["base_csv"].items():
        for row in csv.DictReader(io.StringIO(text)):
            pv = split.startswith("pv_")
            rows.append({"path": row["path"], "label": row["label"], "sha256": row["sha256"], "phash": row["phash"],
                         "domain": "pv" if pv else "legacy_field", "role": mapping[split], "original_split": split,
                         "source": "plantvillage" if pv else "plantdoc", "source_version": digest(metadata["provenance"]),
                         "origin_id": "legacy:" + row["sha256"], "capture_group": "pv:" + row["leaf_id"] if pv and row.get("leaf_id") else "legacy:" + row["sha256"],
                         "license": "CC-BY-SA-3.0" if pv else "CC-BY-4.0", "rights_reviewed_by": "historical-phase05-provenance",
                         "annotation_reviewed_by": "source-labels-not-field-expert", "lineage": "legacy_not_blind"})
    return {"metadata_sha256": file_sha(path), "provenance": metadata["provenance"], "rows": rows}


def validate_rows(rows):
    seen = set()
    for row in rows:
        path = PurePosixPath(row["path"])
        if path.is_absolute() or ".." in path.parts or "\\" in row["path"] or ":" in row["path"]:
            raise ValueError("Paths must be relative to explicitly selected data root")
        if row["path"] in seen:
            raise ValueError("Duplicate path in input manifest")
        seen.add(row["path"])
        if row["domain"] not in {"pv", "legacy_field", "field", "ood"} or row["label"] not in LABELS + ["__reject__"] or (row["label"] == "__reject__") != (row["domain"] == "ood"):
            raise ValueError("Unknown label or OOD/domain mismatch")
        for key, size in (("sha256", 64), ("phash", 16)):
            if len(row[key]) != size or any(c not in "0123456789abcdef" for c in row[key]):
                raise ValueError("Invalid image digest")
        for key in ("source", "source_version", "origin_id", "capture_group", "license", "rights_reviewed_by", "annotation_reviewed_by"):
            if not isinstance(row.get(key), str) or not row[key].strip():
                raise ValueError("Missing provenance/review field: " + key)
        if row["domain"] in {"field", "ood"} and row.get("lineage") != "new_reviewed_capture_groups":
            raise ValueError("New field/OOD data must carry verified capture lineage, not legacy source labels")
        if row["role"] not in {"auto", "field_auto", "ood_auto", "train", "pv_val", "pv_test", "legacy_test"}:
            raise ValueError("Roles are assigned by preparation, not by a user-supplied blind/test flag")


def prepare(rows, policy):
    validate_rows(rows)
    rows = sorted((dict(row) for row in rows), key=lambda r: r["path"])
    parents = list(range(len(rows))); tree = BKTree(); identities = {}
    def find(i):
        while parents[i] != i:
            parents[i] = parents[parents[i]]; i = parents[i]
        return i
    def join(i, j):
        parents[find(i)] = find(j)
    for i, row in enumerate(rows):
        for key in ("sha256", "origin_id"):
            token = (key, row[key])
            if token in identities:
                join(i, identities[token])
            else:
                identities[token] = i
        value = int(row["phash"], 16)
        for previous in tree.near(value, policy["dedup_hamming"]):
            join(i, previous)
        tree.add(value, i)
    duplicate_components = defaultdict(list)
    for i, row in enumerate(rows):
        duplicate_components[find(i)].append(i)
    protected = {"pv_val", "pv_test", "legacy_test"}
    bad = set(); quarantine = []
    for indices in duplicate_components.values():
        if len({rows[i]["label"] for i in indices}) > 1:
            if any(rows[i]["role"] in protected for i in indices):
                raise ValueError("Conflicting labels overlap a frozen observation; manual audit required")
            bad.update(indices)
            quarantine.extend({**rows[i], "reason": "conflicting_duplicate_labels"} for i in indices)
    captures = {}
    for i, row in enumerate(rows):
        if i in bad:
            continue
        if row["capture_group"] in captures:
            join(i, captures[row["capture_group"]])
        else:
            captures[row["capture_group"]] = i
    components = defaultdict(list)
    for i, row in enumerate(rows):
        if i not in bad:
            components[find(i)].append(row)
    groups = defaultdict(list); result = []
    for component in components.values():
        group_id = digest(sorted(r["sha256"] for r in component))
        keep = [r for r in component if r["role"] in protected]
        if len({r["role"] for r in keep}) > 1:
            raise ValueError("Frozen legacy splits overlap; do not silently filter a test")
        if keep:
            result.extend({**r, "group_id": group_id} for r in keep)
            quarantine.extend({**r, "reason": "overlap_with_frozen_partition"} for r in component if r not in keep)
        elif any(r["domain"] == "ood" for r in component) and any(r["domain"] != "ood" for r in component):
            quarantine.extend({**r, "reason": "id_ood_capture_group_conflict"} for r in component)
        else:
            # A mixed legacy/new component cannot become a blind field observation.
            origin = "auto" if any(r["domain"] == "legacy_field" for r in component) else "train" if any(r["domain"] == "pv" for r in component) else component[0]["role"]
            label = component[0]["label"] if len({r["label"] for r in component}) == 1 else "__mixed_capture_group__"
            groups[(origin, label)].append((group_id, component))
    for (origin, label), values in sorted(groups.items()):
        values.sort(key=lambda pair: digest([policy["split_seed"], pair[0]]))
        count = len(values)
        if origin == "auto":
            roles = ["train", "select", "cal"]; proportions = [.7, .15, .15]; minimum = 3
        elif origin == "field_auto":
            roles = ["train", "select", "cal", "blind"]; proportions = [.6, .15, .1, .15]; minimum = 10
        elif origin == "ood_auto":
            roles = ["ood_train", "ood_cal", "ood_test"]; proportions = [.6, .2, .2]; minimum = 5
        else:
            roles = ["train"]; proportions = [1.]; minimum = 0
        counts = [int(count * v) for v in proportions]
        counts[0] += count - sum(counts)
        if count < minimum:
            counts = [count] + [0] * (len(roles) - 1)
        offset = 0
        for role, amount in zip(roles, counts):
            for group_id, component in values[offset:offset + amount]:
                result.extend({**r, "role": role, "group_id": group_id} for r in component)
            offset += amount
    result.sort(key=lambda r: r["path"])
    support = {label: {"images": sum(r["label"] == label and r["role"] == "blind" for r in result),
                       "groups": len({r["group_id"] for r in result if r["label"] == label and r["role"] == "blind"})} for label in LABELS}
    blind_ready = all(v["images"] >= policy["blind_minimum_images_per_class"] and v["groups"] >= policy["blind_minimum_groups_per_class"] for v in support.values())
    return {"rows": result, "quarantine": quarantine, "split_sha256": digest(result), "role_counts": dict(Counter(r["role"] for r in result)),
            "blind_support": support, "blind_quality_ready": blind_ready, "old_tests_are_blind": False}


def probabilities(rows, policy):
    domains = {"pv": [i for i, r in enumerate(rows) if r["domain"] == "pv"], "field": [i for i, r in enumerate(rows) if r["domain"] != "pv"]}
    if not all(domains.values()):
        raise ValueError("Retention training requires PV and field-domain images")
    output = [0.] * len(rows)
    for domain, indices in domains.items():
        mass = policy["pv_domain_mass"] if domain == "pv" else 1 - policy["pv_domain_mass"]
        support = Counter(rows[i]["label"] for i in indices)
        remaining = set(indices); residual = mass; cap = policy["expected_repeat_cap"] / len(rows)
        if len(indices) * cap < mass - 1e-12:
            raise ValueError("Repeat cap cannot support requested domain mass")
        while remaining:
            weights = {i: 1 / math.sqrt(support[rows[i]["label"]]) for i in remaining}; total = sum(weights.values())
            saturated = [i for i in remaining if residual * weights[i] / total > cap]
            if not saturated:
                for i in remaining:
                    output[i] = residual * weights[i] / total
                break
            for i in saturated:
                output[i] = cap; residual -= cap; remaining.remove(i)
    return output


def write_plan(destination, extra=None):
    from protocol import read_json, ROOT
    legacy = legacy_metadata(); rows = legacy["rows"]
    if extra:
        additions = read_json(extra)["rows"]
        if any(r.get("domain") not in {"field", "ood"} or r.get("role") != ("ood_auto" if r.get("domain") == "ood" else "field_auto") for r in additions):
            raise ValueError("Additional manifests cannot impersonate or replace frozen legacy partitions")
        rows += additions
    plan = prepare(rows, read_json(ROOT / "policy.json")); plan["legacy_metadata_sha256"] = legacy["metadata_sha256"]
    atomic_json(destination, plan)
    return plan
