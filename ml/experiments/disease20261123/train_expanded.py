"""Train the expanded field specialist; retain the established independent partitions."""
from argparse import ArgumentParser
from collections import Counter, defaultdict
from pathlib import Path
import json

import numpy as np
from sklearn.linear_model import LogisticRegression
from sklearn.preprocessing import StandardScaler
from threadpoolctl import threadpool_limits

import run_adapter as a
from data import BKTree

ML = a.ROOT.parents[1]
RAW = ML / "data/raw/expansion-20261123"
PLAN = a.PREVIOUS / "outputs/run-20261123-d3/plan.json"
FIELD = RAW / "bangladesh-leaf-index.jsonl"
THRESHOLD = .6
POLICY = dict(field_mass=[.25, .5], C=[.1,1.], blend=[.25,.5,.75,1.],
              specialist_temperature=[.75,1.,1.5,2.,2.5,3.],
              pv_coverage_max_drop=.05, pv_f1_max_drop=.01)


def split():
    old = a.read_json(PLAN)
    assert a.digest(old)==a.read_json(PLAN.with_name("preparation.json"))["plan_sha256"]
    rows = list(old["rows"])
    tree = BKTree()
    for i,r in enumerate(rows):
        tree.add(int(r["phash"],16),i)
    for line in FIELD.read_text(encoding="utf8").splitlines():
        r=json.loads(line)
        if r["role"]=="quarantine":
            continue
        value=int(r["phash"],16)
        if list(tree.near(value,4)):
            raise ValueError("New field record overlaps another perceptual group")
        tree.add(value,len(rows))
        role="train" if r["role"]=="field_training_candidate" else "ood_stress"
        rows.append({**r,"role":role,"domain":"field","group_id":"bangladesh-jttrv2w27r-v2","source":"Mendeley field 2025"})
    partitions = defaultdict(list)
    for row in rows:
        partitions[row["role"]].append(row)
    # Stress examples come from the same new source as training and are reported separately.
    for key in ("group_id","sha256"):
        roles=defaultdict(set)
        for row in rows:
            if row["role"]!="ood_stress":
                roles[row[key]].add(row["role"])
        if any(len(v)>1 for v in roles.values()):
            raise ValueError("Group crosses supervised partitions")
    return partitions


def params(head, gate, scaler, blend, temperature):
    return dict(mean=scaler.mean_.tolist(),scale=scaler.scale_.tolist(),gate_weight=gate.coef_[0].tolist(),
                gate_bias=float(gate.intercept_[0]),class_weight=(head.coef_/temperature).tolist(),
                class_bias=(head.intercept_/temperature).tolist(),blend=blend)


def main():
    parser=ArgumentParser()
    parser.add_argument("run",type=Path)
    args=parser.parse_args()
    run=args.run.resolve()
    if not run.is_relative_to(a.ROOT/"outputs"): raise ValueError("Use research outputs directory")
    run.mkdir(parents=True,exist_ok=False)
    d=split()
    a.atomic_json(run/"split.json",d)
    a.atomic_json(run/"protocol.json",dict(policy=POLICY,threshold=THRESHOLD,script=a.file_sha(__file__),
                  split_sha=a.file_sha(run/"split.json"),roles={k:len(v) for k,v in d.items()},
                  baseline=a.BASELINE_SHA,selection="field select macro F1, ties prefer PV F1 then smaller blend; calibrate by field calibration NLL subject to PV validation coverage and F1"))
    model=ML/"artifacts/release/model.onnx"
    assert a.file_sha(model)==a.BASELINE_SHA
    features=a.feature_session(model)
    train_base,train_features=a.collect(features,d["train"],ML,"train")
    select=a.collect(features,d["select"],ML,"select")
    pv=a.collect(features,d["pv_val"],ML,"pv_val")
    cal=a.collect(features,d["cal"],ML,"cal")
    def measure(role, logits):
        return a.metrics(a.scored(d[role],logits))
    pv_base=measure("pv_val",pv[0])
    select_base=measure("select",select[0])
    def pv_ok(m):
        return (m["macro_f1"]>=pv_base["macro_f1"]-POLICY["pv_f1_max_drop"] and
                m["coverage"]>=pv_base["coverage"]-POLICY["pv_coverage_max_drop"])
    scaler=StandardScaler().fit(train_features)
    x=scaler.transform(train_features).astype(np.float64)
    domain=np.array([r["domain"]!="pv" for r in d["train"]])
    y=np.array([a.LABELS.index(r["label"]) for r in d["train"]])
    best=None; best_key=None
    with threadpool_limits(limits=2):
        gate=LogisticRegression(C=.1,class_weight="balanced",max_iter=800).fit(x,domain)
        for mass in POLICY["field_mass"]:
            for c in POLICY["C"]:
                head=LogisticRegression(C=c,max_iter=800).fit(x,y,sample_weight=a.train_weights(y,domain,mass))
                assert head.n_iter_.max()<800 and gate.n_iter_.max()<800
                for blend in POLICY["blend"]:
                    par=params(head,gate,scaler,blend,1.)
                    p=measure("pv_val",a.adapted(par,*pv))
                    f=measure("select",a.adapted(par,*select))
                    key=(f["macro_f1"],p["macro_f1"],-blend)
                    if pv_ok(p) and (best is None or key>best_key):
                        best=(head,blend,mass,c);best_key=key
    if best is None: raise RuntimeError("No variant met validation retention")
    head,blend,mass,c=best
    choices=[]
    for t in POLICY["specialist_temperature"]:
        par=params(head,gate,scaler,blend,t)
        if pv_ok(measure("pv_val",a.adapted(par,*pv))):
            choices.append((measure("cal",a.adapted(par,*cal))["nll"],t))
    _,t=min(choices)
    par=params(head,gate,scaler,blend,t)
    candidate=run/"candidate.onnx"
    a.export_model(model,par,1.,candidate)
    a.atomic_json(run/"locked-selection.json",dict(model=a.file_sha(candidate),split=a.file_sha(run/"split.json"),mass=mass,C=c,
                  blend=blend,specialist_temperature=t,select_baseline=select_base,select=measure("select",a.adapted(par,*select)),
                  cal=measure("cal",a.adapted(par,*cal))))
    result={}
    for role in ("pv_test","legacy_test","ood_stress"):
        base,emb=a.collect(features,d[role],ML,role)
        adapted=a.adapted(par,base,emb)
        if role=="ood_stress":
            from scipy.special import softmax
            result[role]={arm:dict(n=len(logits),accepted=int((softmax(logits,axis=1).max(1)>=THRESHOLD).sum()))
                          for arm,logits in (("baseline",base),("candidate",adapted))}
        else:
            result[role]=dict(baseline=measure(role,base),candidate=measure(role,adapted))
    result["runtime"]=a.runtime_checks(features,(d["legacy_test"]+d["pv_test"])[:200],ML,par,1.,candidate,a.read_json(a.PREVIOUS/"policy.json"))
    a.atomic_json(run/"result.json",result)
    print("Evaluation recorded",flush=True)


if __name__=="__main__":
    main()
