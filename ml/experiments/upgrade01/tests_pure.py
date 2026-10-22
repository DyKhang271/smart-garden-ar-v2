"""Pure stdlib regressions, safe while Unity owns CPU/GPU/runtime resources."""
import ast
import contextlib
import hashlib
import io
import json
import random
import tempfile
import types
import unittest
import zlib
from pathlib import Path

from protocol import (HammingTree, audited_partitions, canonical_hash, coverage_rows,
                      fit_temperature, sampler_probabilities, softmax_values,
                      threshold_from_calibration)

HERE=Path(__file__).resolve().parent


def row(name, value, label="healthy", leaf=""):
    return dict(path=name,sha256=hashlib.sha256(name.encode()).hexdigest(),phash=f"{value:016x}",label=label,leaf_id=leaf)


class ProtocolTests(unittest.TestCase):
    def setUp(self):
        self.policy=json.loads((HERE/"policy.json").read_text(encoding="utf-8"))

    def fixture(self):
        rng=random.Random(7)
        return dict(pv_train=[row("pvtrain",rng.getrandbits(64))],
            pv_val=[row("pvval",rng.getrandbits(64))],pv_test=[row("pvtest",rng.getrandbits(64))],
            plantdoc_test=[row("pdtest",rng.getrandbits(64))],
            plantdoc_train=[row("pd"+str(i),rng.getrandbits(64)) for i in range(20)] +
            [row("rare"+str(i),rng.getrandbits(64),"rare") for i in range(2)])

    def test_tree_matches_brute_force(self):
        tree=HammingTree()
        vals=[0,15,31,255,2**64-1]
        for i,v in enumerate(vals): tree.add(v,i)
        for q in range(40):
            self.assertEqual(set(tree.query(q,4)),{i for i,v in enumerate(vals) if (q^v).bit_count()<=4})

    def test_partitions_reproducible_group_disjoint_rare_train_only(self):
        base=self.fixture()
        parts,audit=audited_partitions(base)
        self.assertEqual(parts,audited_partitions(base)[0])
        self.assertEqual(len(parts["pd_select"]),3)
        self.assertEqual(len(parts["pd_cal"]),3)
        self.assertEqual(sum(r["label"]=="rare" for r in parts["pd_train"]),2)
        self.assertEqual(audit["rare_classes"][0]["groups"],2)
        ids=[r["group_id"] for group in parts.values() for r in group]
        self.assertEqual(len(ids),len(set(ids)))
        self.assertEqual(parts["pv_test"][0]["path"],base["pv_test"][0]["path"])

    def test_test_duplicate_removes_train_not_test(self):
        base=self.fixture()
        base["pv_train"][0]["phash"]=base["plantdoc_test"][0]["phash"]
        parts,audit=audited_partitions(base)
        self.assertFalse(parts["pv_train"])
        self.assertEqual(len(parts["plantdoc_test"]),1)
        self.assertEqual(len(audit["removed"]),1)

    def test_conflicting_test_is_error_not_filtered(self):
        base=self.fixture()
        base["pv_train"][0].update(phash=base["plantdoc_test"][0]["phash"],label="conflict")
        with self.assertRaises(ValueError): audited_partitions(base)

    def test_training_label_conflict_quarantined(self):
        base=self.fixture()
        base["plantdoc_train"][0]["phash"]=base["plantdoc_train"][1]["phash"]
        base["plantdoc_train"][0]["label"]="conflict"
        _,audit=audited_partitions(base)
        self.assertEqual(sum(r["reason"]=="label_conflict" for r in audit["removed"]),2)

    def test_same_leaf_grouped_before_new_split(self):
        base=self.fixture()
        base["plantdoc_train"][0]["leaf_id"]="same"
        base["plantdoc_train"][1]["leaf_id"]="same"
        _,audit=audited_partitions(base)
        self.assertEqual(len(audit["removed"]),1)

    def test_sampling_domain_mass_and_expected_repeat_cap(self):
        rows=[dict(original_split="pv_train",label="pv") for _ in range(200)]
        rows += [dict(original_split="plantdoc_train",label="common") for _ in range(98)]
        rows += [dict(original_split="plantdoc_train",label="rare") for _ in range(2)]
        p=sampler_probabilities(rows,self.policy)
        self.assertAlmostEqual(sum(p),1)
        self.assertAlmostEqual(sum(p[200:]),.5)
        self.assertLessEqual(max(p)*len(rows),20+1e-9)
        self.assertTrue(all(v>0 for v in p))

    def test_softmax_stable_and_argmax_invariant(self):
        for t in (.5,1,5):
            p=softmax_values([[10000,9999,-10000]],t)[0]
            self.assertAlmostEqual(sum(p),1)
            self.assertEqual(p.index(max(p)),0)

    def test_temperature_only_calibration_grid_and_no_data_mutation(self):
        logits=[[4,0],[4,0],[4,0],[0,4]]
        result=fit_temperature(logits,[0,1,0,1],[.5,1,2,5])
        self.assertIn(result["temperature"],[.5,1,2,5])
        self.assertEqual(result["fitted_on"],"pd_cal ONLY")

    def test_threshold_rejects_cherry_picked_single_correct(self):
        probs=[[.99,.01]]+[[.6,.4] for _ in range(29)]
        truth=[0]+[1]*29
        result=threshold_from_calibration(coverage_rows(probs,truth),self.policy)
        self.assertFalse(result["target_met"])
        self.assertEqual(result["threshold"],.6)

    def test_threshold_requires_support_and_coverage(self):
        result=threshold_from_calibration(coverage_rows([[.9,.1]]*40,[0]*40),self.policy)
        self.assertTrue(result["target_met"])
        self.assertGreaterEqual(result["accepted"],10)
        self.assertGreaterEqual(result["coverage"],.2)

    def test_metadata_actual_splits_and_support(self):
        import csv
        import io
        data=json.loads(zlib.decompress((HERE/"baseline_metadata.zlib").read_bytes()))
        base={n:list(csv.DictReader(io.StringIO(t))) for n,t in data["base_csv"].items()}
        parts,audit=audited_partitions(base)
        self.assertEqual(len(parts["pv_test"]),1431)
        self.assertEqual(len(parts["plantdoc_test"]),68)
        self.assertEqual(sum(len(parts[n]) for n in ("pd_train","pd_select","pd_cal")),644)
        self.assertEqual(audit["support"]["pd_select"].get("tomato_spider_mites",0),0)
        self.assertEqual(audit["support"]["pd_cal"].get("tomato_target_spot",0),0)
        self.assertFalse(audit["removed"])
        (HERE/"evidence").mkdir(exist_ok=True)
        summary=dict(counts={n:len(r) for n,r in parts.items()},support=audit["support"],rare_classes=audit["rare_classes"],
            splits_sha256={n:canonical_hash(r) for n,r in parts.items()},label_audit_not_expert_verified=True)
        (HERE/"evidence/metadata_partitions.json").write_text(json.dumps(summary,indent=2),encoding="utf-8")

    def test_native_cells_compile_identity_and_no_training_subprocess(self):
        nb=json.loads((HERE/"train_upgrade01_native.ipynb").read_text(encoding="utf-8"))
        manifest=json.loads((HERE/"source_manifest.json").read_text(encoding="utf-8"))
        self.assertEqual(nb["metadata"]["source_id"],manifest["source_id"])
        self.assertEqual(hashlib.sha256(zlib.decompress((HERE/"baseline_metadata.zlib").read_bytes())).hexdigest(),manifest["metadata_sha256"])
        for name,expected in manifest["source_files_sha256"].items():
            self.assertEqual(hashlib.sha256((HERE/name).read_text(encoding="utf-8").encode()).hexdigest(),expected)
        for cell in nb["cells"]:
            if cell["cell_type"]!="code":continue
            code="".join(cell["source"])
            compile(code,cell["id"],"exec")
            # Inspect executable AST, not embedded documentation/source strings.
            # A README saying "no pytest/venv" must not trigger a false failure.
            for node in ast.walk(ast.parse(code)):
                if isinstance(node,ast.Name):
                    self.assertNotEqual(node.id,"__file__")
                if isinstance(node,ast.Import):
                    self.assertTrue(all(a.name not in ("pytest","venv") for a in node.names))
                if isinstance(node,ast.Call):
                    self.assertNotIn(ast.unparse(node.func),("exec","subprocess.Popen"))
        train=ast.parse((HERE/"model.py").read_text(encoding="utf-8"))
        function=next(n for n in train.body if isinstance(n,ast.FunctionDef) and n.name=="train_candidate")
        calls=[n for n in ast.walk(function) if isinstance(n,ast.Call) and ast.unparse(n.func)=="infer_rows"]
        self.assertEqual([ast.unparse(n.args[1]) for n in calls],["PARTITIONS['pd_select']","PARTITIONS['pv_val']","PARTITIONS[name]"])
        lock=next(n for n in train.body if isinstance(n,ast.FunctionDef) and n.name=="lock_candidate")
        self.assertNotIn("PARTITIONS['plantdoc_test']",ast.unparse(lock))
        self.assertNotIn("PARTITIONS['pv_test']",ast.unparse(lock))

    def test_all_upgrade_text_io_explicit_utf8(self):
        # Prevent the observed Windows cp1252 AST/source decoding failure recurring.
        for path in HERE.glob("*.py"):
            for node in ast.walk(ast.parse(path.read_text(encoding="utf-8"))):
                if isinstance(node,ast.Call) and isinstance(node.func,ast.Attribute) and node.func.attr in ("read_text","write_text"):
                    self.assertTrue(any(k.arg=="encoding" and isinstance(k.value,ast.Constant) and k.value.value=="utf-8" for k in node.keywords),f"{path.name}:{node.lineno}")

    def test_locked_decision_is_reused_and_mutation_rejected_without_ml(self):
        # Execute only the production lock function in a pure stub namespace.
        # No importtorch, model inference, GPU, files outside this experiment.
        tree=ast.parse((HERE/"model.py").read_text(encoding="utf-8"))
        names={"lock_candidate","checkpoint_identity"}
        module=ast.Module(body=[n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name in names],type_ignores=[])
        namespace={"json":json,"POLICY":self.policy,"SOURCE_ID":"smoke-source","LABELS":["a","b"],
                   "canonical_hash":canonical_hash,"fit_temperature":fit_temperature,
                   "softmax_values":softmax_values,"coverage_rows":coverage_rows,
                   "threshold_from_calibration":threshold_from_calibration}
        def file_sha(path):
            return hashlib.sha256(Path(path).read_bytes()).hexdigest()
        def write_json(path,value):
            Path(path).parent.mkdir(parents=True,exist_ok=True)
            Path(path).write_text(json.dumps(value,ensure_ascii=False),encoding="utf-8")
        class FakeArray(list):
            def tolist(self):return list(self)
        class FakeModel:
            def load_state_dict(self,state):pass
        calls=[]
        def infer(model,rows,device):
            calls.append(rows)
            return FakeArray([[2.,0.],[0.,2.]]*10),[0,1]*10
        namespace.update(file_sha=file_sha,write_json=write_json,new_model=FakeModel,infer_rows=infer,
            save_predictions=lambda path,rows,logits,truth:write_json(path,dict(stub="SMOKE_NOT_RELEASE",rows=rows)))
        with tempfile.TemporaryDirectory(prefix="pure-lock-",dir=HERE) as folder:
            out=Path(folder)
            namespace["OUT"]=out
            namespace["PARTITIONS"]={"pd_cal":[dict(path="cal-only")],"pd_select":[dict(path="select-only")],
                "pv_val":[],"pv_train":[],"pd_train":[],"pv_test":[dict(path="test-never-read")],"plantdoc_test":[]}
            exec(compile(module,"lock-protocol-smoke","exec"),namespace)
            def checkpoint_load(path,**kwargs):
                candidate=next(c for c in self.policy["candidates"] if c["name"]==Path(path).parent.name)
                return dict(model={},labels=namespace["LABELS"],identity=namespace["checkpoint_identity"](candidate))
            namespace["torch"]=types.SimpleNamespace(load=checkpoint_load,cuda=types.SimpleNamespace(empty_cache=lambda:None))
            for i,candidate in enumerate(self.policy["candidates"]):
                folder=out/"runs"/candidate["name"]
                folder.mkdir(parents=True)
                checkpoint=folder/"best.pt"
                checkpoint.write_bytes(b"own-pure-stub")
                write_json(folder/"complete.json",dict(identity=namespace["checkpoint_identity"](candidate),
                    best_sha256=file_sha(checkpoint),pd_select=dict(macro_f1=.4+i*.1),pv_val=dict(macro_f1=.97)))
            with contextlib.redirect_stdout(io.StringIO()):
                locked=namespace["lock_candidate"]()
            self.assertEqual(locked["candidate"],"mix_balanced")
            self.assertEqual(calls,[namespace["PARTITIONS"]["pd_cal"]])
            def forbidden_infer(*args):raise AssertionError("Calibration repeated after lock")
            namespace["infer_rows"]=forbidden_infer
            self.assertEqual(namespace["lock_candidate"](),locked)
            modified=dict(locked,temperature=123)
            write_json(out/"locked_selection.json",modified)
            with self.assertRaisesRegex(ValueError,"checksum"):
                namespace["lock_candidate"]()

    def test_bootstrap_cell_metadata_decode_without_importing_frameworks(self):
        import base64
        nb=json.loads((HERE/"train_upgrade01_native.ipynb").read_text(encoding="utf-8"))
        cell=next(c for c in nb["cells"] if c["id"]=="setup")
        tree=ast.parse("".join(cell["source"]))
        literals={}
        for node in tree.body:
            if isinstance(node,ast.Assign):
                for target in node.targets:
                    if isinstance(target,ast.Name) and target.id in ("SOURCE_ID","SOURCE_MANIFEST","SOURCE_TEXTS","DOCUMENTS","POLICY"):
                        literals[target.id]=ast.literal_eval(node.value)
        self.assertEqual(literals["SOURCE_ID"],nb["metadata"]["source_id"])
        self.assertEqual(literals["POLICY"],self.policy)
        for filename,text in literals["SOURCE_TEXTS"].items():
            self.assertEqual(text,(HERE/filename).read_text(encoding="utf-8"))
        metadata=next(n for n in tree.body if isinstance(n,ast.Assign) and any(isinstance(t,ast.Name) and t.id=="metadata_bytes" for t in n.targets))
        payload=metadata.value.args[0].args[0].value
        decompressed=zlib.decompress(base64.b64decode(payload))
        self.assertEqual(hashlib.sha256(decompressed).hexdigest(),literals["SOURCE_MANIFEST"]["metadata_sha256"])
        decoded=json.loads(decompressed)
        self.assertEqual(len(decoded["labels"]),10)
        self.assertEqual(decoded["preprocess"],dict(resize=256,center_crop=224,color="RGB",mean=[.485,.456,.406],std=[.229,.224,.225],layout="NCHW"))

    def test_completed_resume_checks_identity_and_lock_blocks_new_training(self):
        tree=ast.parse((HERE/"model.py").read_text(encoding="utf-8"))
        module=ast.Module(body=[n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name in ("train_candidate","checkpoint_identity")],type_ignores=[])
        def file_sha(path):return hashlib.sha256(Path(path).read_bytes()).hexdigest()
        ns={"json":json,"POLICY":self.policy,"SOURCE_ID":"pure-resume-smoke","PARTITIONS":{},
            "canonical_hash":canonical_hash,"file_sha":file_sha,
            "torch":types.SimpleNamespace(cuda=types.SimpleNamespace(is_available=lambda:True))}
        exec(compile(module,"resume-gate-pure-smoke","exec"),ns)
        with tempfile.TemporaryDirectory(prefix="pure-resume-",dir=HERE) as temp:
            ns["OUT"]=Path(temp)
            candidate=self.policy["candidates"][0]
            folder=ns["OUT"]/"runs"/candidate["name"]
            folder.mkdir(parents=True)
            best=folder/"best.pt"
            best.write_bytes(b"NOT_A_MODEL_PURE_GUARD_ONLY")
            complete=folder/"complete.json"
            complete.write_text(json.dumps(dict(identity=ns["checkpoint_identity"](candidate),best_sha256=file_sha(best))),encoding="utf-8")
            with contextlib.redirect_stdout(io.StringIO()):
                ns["train_candidate"](candidate)  # Exits before optimizer/inference.
            best.write_bytes(b"changed")
            with self.assertRaisesRegex(ValueError,"changed"):
                ns["train_candidate"](candidate)
            with self.assertRaises(ValueError):
                ns["SOURCE_ID"]="changed-source"
                ns["train_candidate"](candidate)
            complete.unlink()
            (ns["OUT"]/"locked_selection.json").write_text("{}",encoding="utf-8")
            with self.assertRaisesRegex(RuntimeError,"no training after test"):
                ns["train_candidate"](candidate)

    def test_no_framework_loaded_in_local_pure_process(self):
        import sys
        self.assertNotIn("torch",sys.modules)
        self.assertNotIn("numpy",sys.modules)
        self.assertNotIn("onnxruntime",sys.modules)


if __name__=="__main__":
    unittest.main(verbosity=2)
