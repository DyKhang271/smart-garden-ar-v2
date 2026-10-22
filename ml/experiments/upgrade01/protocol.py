"""Pure stdlib protocol checks: no torch, images, network, or inference on import."""
import hashlib
import json
import math
import random
from collections import Counter, defaultdict


def canonical_hash(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False).encode()).hexdigest()


class HammingTree:
    def __init__(self):
        self.root = None

    def add(self, value, index):
        if self.root is None:
            self.root = [value, [index], {}]
            return
        node = self.root
        while True:
            distance = (node[0] ^ value).bit_count()
            if distance == 0:
                node[1].append(index)
                return
            if distance not in node[2]:
                node[2][distance] = [value, [index], {}]
                return
            node = node[2][distance]

    def query(self, value, radius):
        result, stack = [], [self.root] if self.root else []
        while stack:
            key, ids, children = stack.pop()
            distance = (key ^ value).bit_count()
            if distance <= radius:
                result.extend(ids)
            stack.extend(child for edge, child in children.items() if distance-radius <= edge <= distance+radius)
        return result


def audited_partitions(base, seed=20261018, radius=4):
    """Group SHA/pHash/PV physical-leaf BEFORE new PD train/select/cal split.

    Frozen tests never change. Conflicting labels are quarantined; groups touching
    test retain the original test image and remove every non-test member. PlantDoc
    has no verified physical-leaf identity: grouping there is duplicate-component
    grouping, not proof of distinct farms/plants/subjects.
    """
    required = {"pv_train", "pv_val", "pv_test", "plantdoc_train", "plantdoc_test"}
    if set(base) != required:
        raise ValueError("Exactly five audited baseline partitions required")
    rows = [dict(row, original_split=name) for name in sorted(base) for row in base[name]]
    if len({r["path"] for r in rows}) != len(rows):
        raise ValueError("Repeated path in baseline partitions")
    parent = list(range(len(rows)))
    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    def join(i, j):
        parent[find(j)] = find(i)
    tree, exact, leaves = HammingTree(), {}, {}
    for i, row in enumerate(rows):
        value = int(row["phash"], 16)
        for j in tree.query(value, radius):
            join(i, j)
        tree.add(value, i)
        if row["sha256"] in exact:
            join(i, exact[row["sha256"]])
        exact[row["sha256"]] = i
        if row.get("leaf_id"):
            key = row["leaf_id"]
            if key in leaves:
                join(i, leaves[key])
            leaves[key] = i
    components = defaultdict(list)
    for i, row in enumerate(rows):
        components[find(i)].append(row)
    partitions = {n: [] for n in ("pv_train", "pv_val", "pv_test", "pd_train", "pd_select", "pd_cal", "plantdoc_test")}
    removed, pd_groups = [], []
    priority = {"pv_val": 0, "plantdoc_train": 1, "pv_train": 2}
    for group in components.values():
        gid = canonical_hash(sorted(r["path"] for r in group))
        tests = [r for r in group if r["original_split"].endswith("test")]
        conflict = len({r["label"] for r in group}) > 1
        if tests:
            if len(tests) != 1 or conflict:
                raise ValueError("Frozen test duplicate/conflict: investigate source, never filter test")
            winner = tests[0]
        elif conflict:
            removed.extend(dict(r, reason="label_conflict", group_id=gid) for r in group)
            continue
        else:
            winner = min(group, key=lambda r: (priority[r["original_split"]], r["path"]))
        removed.extend(dict(r, reason="duplicate_component", group_id=gid) for r in group if r is not winner)
        winner = dict(winner, group_id=gid)
        if winner["original_split"] == "plantdoc_train":
            pd_groups.append(winner)
        else:
            partitions[winner["original_split"]].append(winner)
    per_class = defaultdict(list)
    for row in pd_groups:
        per_class[row["label"]].append(row)
    rare = []
    for label, records in sorted(per_class.items()):
        records = sorted(records, key=lambda r: r["group_id"])
        random.Random(f"{seed}:{label}").shuffle(records)
        n = len(records)
        if n < 3:
            partitions["pd_train"].extend(records)
            rare.append(dict(label=label, groups=n, action="train_only; no PD validation/calibration claim"))
            continue
        n_select = max(1, math.floor(n*.15))
        n_cal = max(1, math.floor(n*.15))
        partitions["pd_select"].extend(records[:n_select])
        partitions["pd_cal"].extend(records[n_select:n_select+n_cal])
        partitions["pd_train"].extend(records[n_select+n_cal:])
    for name in partitions:
        partitions[name].sort(key=lambda r: r["path"])
    for name in ("pv_test", "plantdoc_test"):
        expected = {(r["path"], r["sha256"], r["label"]) for r in base[name]}
        actual = {(r["path"], r["sha256"], r["label"]) for r in partitions[name]}
        if expected != actual:
            raise ValueError("Frozen test changed")
    memberships = {}
    for name, records in partitions.items():
        for row in records:
            if row["group_id"] in memberships:
                raise ValueError("Duplicate group survived across partitions")
            memberships[row["group_id"]] = name
    return partitions, dict(removed=removed, rare_classes=rare,
        support={name: dict(Counter(r["label"] for r in records)) for name, records in partitions.items()},
        no_new_blind_test=True, field_images=0, grouping_limit="PD duplicate components only; physical subjects unknown")


def sampler_probabilities(rows, policy):
    """50/50 domains with sqrt class balancing; cap EXPECTED repeats, not hard draws."""
    if not rows:
        raise ValueError("Empty training set")
    result = [0.0] * len(rows)
    domains = defaultdict(list)
    for i, row in enumerate(rows):
        domains["pd" if row["original_split"] == "plantdoc_train" else "pv"].append(i)
    if set(domains) != {"pd", "pv"}:
        raise ValueError("Both domains required")
    cap = policy["expected_repeat_cap"] / len(rows)
    for domain, ids in domains.items():
        mass = policy["pd_domain_mass"] if domain == "pd" else 1-policy["pd_domain_mass"]
        if len(ids)*cap < mass-1e-12:
            raise ValueError("Repeat cap incompatible with desired domain mass")
        counts = Counter(rows[i]["label"] for i in ids)
        raw = {i: counts[rows[i]["label"]] ** (-policy["class_balance_power"]) for i in ids}
        remaining, active = mass, set(ids)
        while active:
            total = sum(raw[i] for i in active)
            capped = {i for i in active if remaining*raw[i]/total > cap+1e-15}
            if not capped:
                for i in active:
                    result[i] = remaining*raw[i]/total
                break
            for i in capped:
                result[i] = cap
            remaining -= cap*len(capped)
            active -= capped
    if abs(sum(result)-1) > 1e-9:
        raise ValueError("Sampler mass error")
    return result


def softmax_values(logits, temperature=1.0):
    if not math.isfinite(temperature) or temperature <= 0:
        raise ValueError("Temperature must be positive")
    result = []
    for row in logits:
        values = [float(v)/temperature for v in row]
        maximum = max(values)
        exps = [math.exp(v-maximum) for v in values]
        total = sum(exps)
        result.append([v/total for v in exps])
    return result


def fit_temperature(logits, truth, grid):
    if not truth or len(logits) != len(truth):
        raise ValueError("Calibration needs nonempty aligned data")
    scores = []
    for temperature in grid:
        probabilities = softmax_values(logits, temperature)
        nll = -sum(math.log(max(p[y], 1e-12)) for p, y in zip(probabilities, truth, strict=True))/len(truth)
        scores.append(dict(temperature=temperature, nll=nll))
    best = min(scores, key=lambda s: (s["nll"], abs(s["temperature"]-1)))
    return dict(temperature=best["temperature"], grid=scores, fitted_on="pd_cal ONLY")


def wilson(correct, n):
    if not n:
        return None
    z = 1.959963984540054
    p = correct/n
    center = (p+z*z/(2*n))/(1+z*z/n)
    radius = z*math.sqrt((p*(1-p)+z*z/(4*n))/n)/(1+z*z/n)
    return [max(0., center-radius), min(1., center+radius)]


def coverage_rows(probabilities, truth):
    if not truth or len(probabilities) != len(truth):
        raise ValueError("Nonempty aligned coverage data required")
    points = []
    for i in range(101):
        threshold = i/100
        accepted = [(max(range(len(p)), key=p.__getitem__) == y) for p, y in zip(probabilities, truth, strict=True) if max(p) >= threshold]
        correct, n = sum(accepted), len(accepted)
        points.append(dict(threshold=threshold, accepted=n, total=len(truth), coverage=n/len(truth),
                           accuracy=correct/n if n else None, wilson95=wilson(correct, n)))
    return points


def threshold_from_calibration(points, policy):
    minimum = max(policy["threshold_minimum_accepted"], math.ceil(policy["threshold_minimum_coverage"]*points[0]["total"]))
    eligible = [p for p in points if p["accepted"] >= minimum and p["accuracy"] >= policy["threshold_target_accuracy"]]
    if eligible:
        return dict(eligible[0], target_met=True, fitted_on="pd_cal ONLY", minimum_accepted=minimum)
    return dict(threshold=policy["fallback_threshold"], target_met=False, minimum_accepted=minimum,
                fitted_on="pd_cal ONLY", reason="No calibrated validation threshold meets prespecified accuracy/coverage/support. Fallback is not validated.")
