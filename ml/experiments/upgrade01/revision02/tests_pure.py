"""Protocol/I/O/AST checks only; importing any ML package is forbidden."""
import ast
import copy
import csv
import hashlib
import importlib.abc
import importlib.util
import io
import json
import math
import random
import sys
import tempfile
import types
import unittest
import zlib
from pathlib import Path
from unittest import mock

BLOCKED = {"torch", "torchvision", "numpy", "onnx", "onnxruntime", "PIL", "matplotlib", "sklearn", "imagehash"}


class DenyFrameworks(importlib.abc.MetaPathFinder):
    def find_spec(self, fullname, path=None, target=None):
        if fullname.split(".")[0] in BLOCKED:
            raise AssertionError("ML import forbidden in pure checks: " + fullname)


sys.meta_path.insert(0, DenyFrameworks())

from selection import (PROTOCOL, NoEligibleCandidate, bind_best, choose_candidate,
    digest, initial_selection, observe_epoch, replay_history,
    require_training_coordination, stage_for, validate_complete, validate_resume,
    validate_selection)
import runtime
from compose import compose_sources

HERE = Path(__file__).resolve().parent
BASE = HERE.parent
POLICY = json.loads((BASE/"policy.json").read_text(encoding="utf-8"))
SHA = hashlib.sha256(b"PURE_STUB_NOT_A_MODEL").hexdigest()


def file_sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def advance(state, history, pd=.5, pv=.97):
    epoch = state["last_epoch"]+1
    new, decision = observe_epoch(state, epoch, pd, pv, POLICY)
    if decision["improved"]:
        new = bind_best(new, SHA, POLICY)
    record = dict(epoch=epoch+1, pd_select_macro_f1=pd, pv_val_macro_f1=pv,
                  new_best_sha256=SHA if decision["improved"] else None,
                  selection_after=copy.deepcopy(new))
    return new, history + [record], decision


def through(epoch, eligible=True):
    state, history = initial_selection(), []
    for _ in range(epoch+1):
        state, history, _ = advance(state, history,
            pd=.4 + (state["last_epoch"]+2)*.01, pv=.97 if eligible else .90)
    return state, history


def saved_fixture(epoch=4, eligible=True, identity=None):
    state, history = through(epoch, eligible)
    rng = dict(random=random.Random(12).getstate(), numpy=["MT19937",[1,2,3],0,0,0.],
               torch=[1,2,3], cuda=[[1,2,3]])
    return dict(identity=identity or {"source_id":"pure-source"}, epoch=epoch, stage=state["stage"],
        selection=state, history=history, model={"PURE_STUB":True},
        optimizer={"state":{},"param_groups":[]}, scaler={},
        scheduler={"last_epoch":epoch-POLICY["head_epochs"]+1} if state["stage"]=="fine" else None,
        rng=rng, rng_sha256=digest(rng))


def complete_fixture(identity, eligible=True):
    state, history = through(POLICY["head_epochs"]+POLICY["fine_epochs"]-1, eligible)
    done = dict(identity=identity, selection=state, final_epoch=state["last_epoch"]+1,
                status="ELIGIBLE_VALIDATION_CANDIDATE" if eligible else "NO_ELIGIBLE_CANDIDATE",
                best_sha256=SHA if eligible else None)
    if eligible:
        done.update(pd_select={"macro_f1":state["best"]["score"][0]},
                    pv_val={"macro_f1":state["best"]["score"][1]})
    return done, history


class SelectionTests(unittest.TestCase):
    def test_head_high_score_is_never_eligible_even_when_guard_passes(self):
        state, history = initial_selection(), []
        for _ in range(POLICY["head_epochs"]):
            state, history, decision = advance(state, history, .99, .99)
            self.assertFalse(decision["eligible"])
            self.assertIsNone(state["best"])
            self.assertEqual(state["bad"], 0)
        state, history, decision = advance(state, history, .3, .96)
        self.assertTrue(decision["improved"])
        self.assertEqual(state["best"]["epoch"], 3)
        self.assertEqual(state["best"]["score"], [.3,.96])
        self.assertEqual(replay_history(history,POLICY),state)

    def test_warmup_fails_guard_fine_lower_pd_wins(self):
        state, history = through(2, eligible=False)
        state, _, decision = advance(state,history,.25,.96)
        self.assertTrue(decision["improved"])
        self.assertEqual(state["best"]["score"],[.25,.96])

    def test_guard_floor_inclusive_and_below_rejected(self):
        state, history = through(2)
        floor = POLICY["baseline_pv_val_macro_f1"]-POLICY["pv_val_macro_f1_drop_guard"]
        rejected, _, decision = advance(state,history,.8,floor-1e-12)
        self.assertFalse(decision["eligible"])
        self.assertIsNone(rejected["best"])
        accepted, _, decision = advance(state,history,.2,floor)
        self.assertTrue(decision["improved"])
        self.assertEqual(accepted["best"]["score"],[.2,floor])

    def test_tuple_pd_primary_pv_tie_break_and_identical_keeps_earlier(self):
        state, history = through(2)
        state, history, _ = advance(state,history,.5,.96)
        state, history, decision = advance(state,history,.5,.97)
        self.assertTrue(decision["improved"])
        self.assertEqual(state["bad"],0)
        epoch = state["best"]["epoch"]
        state, history, decision = advance(state,history,.5,.97)
        self.assertFalse(decision["improved"])
        self.assertEqual(state["best"]["epoch"],epoch)
        self.assertEqual(state["bad"],1)
        state, history, decision = advance(state,history,.49,.99)
        self.assertFalse(decision["improved"])
        self.assertEqual(state["bad"],2)
        state, history, decision = advance(state,history,.51,.95)
        self.assertTrue(decision["improved"])
        self.assertEqual(state["bad"],0)

    def test_guard_failure_after_eligible_counts_patience(self):
        state, history = through(3)
        for bad in range(1,5):
            state, history, decision = advance(state,history,.99,.90)
            self.assertEqual(state["bad"],bad)
            self.assertEqual(decision["stop"],bad==4)
        with self.assertRaises(ValueError):
            advance(state,history,.99,.99)

    def test_no_eligible_runs_all_fine_epochs_no_early_stop(self):
        state, history = initial_selection(), []
        total = POLICY["head_epochs"]+POLICY["fine_epochs"]
        for index in range(total):
            state, history, decision = advance(state,history,.99,.90)
            self.assertEqual(state["bad"],0)
            self.assertIsNone(state["best"])
            self.assertEqual(decision["stop"],index==total-1)
        self.assertEqual(replay_history(history,POLICY),state)

    def test_transition_does_not_mutate_input_and_sha_is_required(self):
        state, history = through(2)
        before=copy.deepcopy(state)
        pending,decision=observe_epoch(state,3,.5,.97,POLICY)
        self.assertEqual(before,state)
        with self.assertRaises(ValueError): validate_selection(pending,POLICY)
        with self.assertRaises(ValueError): bind_best(pending,"bad",POLICY)
        committed=bind_best(pending,SHA,POLICY)
        with self.assertRaises(ValueError): bind_best(committed,SHA,POLICY)

    def test_nonfinite_scores_and_illegal_epochs_fail(self):
        state=initial_selection()
        for score in (math.nan,math.inf,-.1,1.1):
            with self.subTest(score=score),self.assertRaises(ValueError):
                observe_epoch(state,0,score,.97,POLICY)
        for epoch in (-1,True,15,1.5):
            with self.assertRaises(ValueError): stage_for(epoch,POLICY)
        with self.assertRaises(ValueError): observe_epoch(state,1,.5,.97,POLICY)

    def test_resume_at_head_fine_boundary_matches_uninterrupted(self):
        saved=saved_fixture(2)
        self.assertEqual(validate_resume(saved,saved["identity"],POLICY),3)
        restored=json.loads(json.dumps(saved))
        self.assertEqual(validate_resume(restored,saved["identity"],POLICY),3)
        actual,_,_=advance(restored["selection"],restored["history"],.2,.96)
        expected,_,_=advance(saved["selection"],saved["history"],.2,.96)
        self.assertEqual(actual,expected)
        self.assertTrue(actual["fine_started"])
        self.assertEqual(actual["bad"],0)

    def test_resume_fine_does_not_reset_best_or_patience(self):
        saved=saved_fixture(3)
        state,history,_=advance(saved["selection"],saved["history"],.3,.91)
        saved.update(epoch=4,stage="fine",selection=state,history=history)
        self.assertEqual(validate_resume(saved,saved["identity"],POLICY),5)
        restored=copy.deepcopy(saved)
        next_state,_,_=advance(restored["selection"],restored["history"],.3,.91)
        self.assertEqual(next_state["bad"],2)
        self.assertEqual(next_state["best"],state["best"])

    def test_resume_rejects_identity_stage_epoch_rng_scheduler_history_mutation(self):
        valid=saved_fixture()
        mutations=[("source",lambda s:s["identity"].update(source_id="other")),
            ("stage",lambda s:s.update(stage="head")),("epoch",lambda s:s.update(epoch=9)),
            ("rng",lambda s:s["rng"]["torch"].append(9)),
            ("rngmissing",lambda s:s["rng"].pop("cuda")),
            ("scheduler",lambda s:s.update(scheduler=None)),
            ("optimizer",lambda s:s.pop("optimizer")),
            ("history",lambda s:s["history"].pop()),
            ("bestscore",lambda s:s["selection"]["best"]["score"].__setitem__(0,.99)),
            ("bestsha",lambda s:s["selection"]["best"].update(sha256="0"*64,file="checkpoints/"+"0"*64+".pt"))]
        for name,mutate in mutations:
            changed=copy.deepcopy(valid)
            mutate(changed)
            with self.subTest(name=name),self.assertRaises((ValueError,KeyError)):
                validate_resume(changed,valid["identity"],POLICY)

    def test_replay_detects_tampered_bad_and_new_checkpoint(self):
        saved=saved_fixture(3)
        state,history,_=advance(saved["selection"],saved["history"],.1,.90)
        history[-1]["selection_after"]["bad"]=0
        with self.assertRaises(ValueError): replay_history(history,POLICY)
        state,history=through(1)
        history[-1]["new_best_sha256"]=SHA
        with self.assertRaises(ValueError): replay_history(history,POLICY)

    def test_complete_invalid_or_noeligible_cannot_be_selected(self):
        done,_=complete_fixture({"source_id":"x"},False)
        validate_complete(done,done["identity"],POLICY)
        with self.assertRaises(NoEligibleCandidate): choose_candidate({"natural":done},POLICY)
        changed=copy.deepcopy(done)
        changed["status"]="ELIGIBLE_VALIDATION_CANDIDATE"
        with self.assertRaises(ValueError): validate_complete(changed,done["identity"],POLICY)

    def test_candidate_exact_tie_keeps_fixed_recipe_order(self):
        first,_=complete_fixture({"source_id":"x"})
        second=copy.deepcopy(first)
        self.assertEqual(choose_candidate({"natural":first,"balanced":second},POLICY),"natural")

    def test_no_training_coordination_even_if_gpu_is_free(self):
        for grant in (None,{},dict(source_id="x",resource_owner="ml-revision02",
                                  manager_released_resources=True,other_gpu_build_jobs_held=False)):
            with self.assertRaises(RuntimeError): require_training_coordination(grant,"x")
        grant=dict(source_id="x",resource_owner="ml-revision02",manager_released_resources=True,other_gpu_build_jobs_held=True)
        require_training_coordination(grant,"x")
        with self.assertRaises(RuntimeError): require_training_coordination(grant,"different")

    def test_every_identity_component_is_checked_before_resume(self):
        identity=dict(source_id="pure-source",policy=copy.deepcopy(POLICY),candidate=POLICY["candidates"][0],
                      splits={"pv_train":"split-sha"},selection_protocol=PROTOCOL)
        saved=saved_fixture(identity=identity)
        for key,value in (("source_id","changed"),("policy",dict(POLICY,seed=123)),
                          ("candidate",POLICY["candidates"][1]),("splits",{"pv_train":"changed"}),
                          ("selection_protocol",dict(PROTOCOL,version="changed"))):
            changed=copy.deepcopy(identity)
            changed[key]=value
            with self.subTest(key=key),self.assertRaises(ValueError): validate_resume(saved,changed,POLICY)


class RuntimeTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory(prefix="pure-",dir=HERE)
        self.addCleanup(self.temp.cleanup)
        self.out=Path(self.temp.name)
        self.partitions={name:[{"path":name}] for name in ("pd_cal","pd_select","pv_val","pv_test","plantdoc_test")}
        self.patch=mock.patch.multiple(runtime,create=True,OUT=self.out,POLICY=POLICY,SOURCE_ID="pure-source",
            PARTITIONS=self.partitions,LABELS=["a","b"],canonical_hash=digest,file_sha=file_sha)
        self.patch.start()
        self.addCleanup(self.patch.stop)

    def make_runs(self,eligible=True):
        results={}
        for candidate in POLICY["candidates"]:
            folder=self.out/"runs"/candidate["name"]
            folder.mkdir(parents=True)
            done,history=complete_fixture(runtime.checkpoint_identity(candidate),eligible)
            runtime.atomic_json(folder/"complete.json",done)
            if eligible:
                checkpoint=folder/done["selection"]["best"]["file"]
                checkpoint.parent.mkdir(parents=True)
                checkpoint.write_bytes(b"PURE_STUB_NOT_A_MODEL")
                (folder/"best.pt").write_bytes(b"PURE_STUB_NOT_A_MODEL")
            results[candidate["name"]]=done
        return results

    def test_noeligible_lock_stops_before_any_calibration_model_or_coordination(self):
        self.make_runs(False)
        forbidden=mock.Mock(side_effect=AssertionError("No ML/calibration call allowed"))
        with mock.patch.multiple(runtime,create=True,new_model=forbidden,infer_rows=forbidden,fit_temperature=forbidden):
            with self.assertRaises(NoEligibleCandidate): runtime.lock_candidate()
        forbidden.assert_not_called()
        status=json.loads((self.out/"selection_status.json").read_text(encoding="utf-8"))
        self.assertFalse(status["test_run"])
        self.assertFalse((self.out/"calibration").exists())
        self.assertFalse((self.out/"locked_selection.json").exists())

    def test_lock_and_test_stamp_block_new_train_before_framework_use(self):
        for name in ("locked_selection.json","test_started.json"):
            path=self.out/name
            path.write_text("{}",encoding="utf-8")
            with self.subTest(name=name),self.assertRaisesRegex(RuntimeError,"No training"):
                runtime.train_candidate(POLICY["candidates"][0])
            path.unlink()
        with self.assertRaisesRegex(RuntimeError,"coordinate"):
            runtime.train_candidate(POLICY["candidates"][0])
        self.assertFalse((self.out/"runs").exists())

    def test_completed_skip_validates_identity_and_best_bytes_without_ml(self):
        self.make_runs()
        candidate=POLICY["candidates"][0]
        with mock.patch("sys.stdout",new=io.StringIO()): runtime.train_candidate(candidate)
        folder=self.out/"runs"/candidate["name"]
        (folder/"best.pt").write_bytes(b"changed")
        with self.assertRaises(ValueError): runtime.train_candidate(candidate)
        with mock.patch.object(runtime,"SOURCE_ID","different"):
            with self.assertRaises(ValueError): runtime.train_candidate(candidate)

    def test_test_stamp_without_original_lock_prevents_reselection(self):
        (self.out/"test_started.json").write_text("{}",encoding="utf-8")
        with self.assertRaisesRegex(RuntimeError,"select again"): runtime.lock_candidate()

    def test_pointer_rejects_path_escape_and_corrupted_bytes(self):
        for pointer in (dict(sha256="bad",file="resume/bad.pt"),dict(sha256=SHA,file="../outside.pt")):
            with self.assertRaises(ValueError): runtime.verify_pointer(self.out,pointer,"resume")
        target=self.out/"resume"/(SHA+".pt")
        target.parent.mkdir()
        target.write_bytes(b"corrupt")
        with self.assertRaises(ValueError): runtime.verify_pointer(self.out,dict(sha256=SHA,file="resume/"+SHA+".pt"),"resume")

    def fake_save(self,value,stream):
        stream.write(json.dumps(value,sort_keys=True).encode())

    def test_interrupted_checkpoint_before_pointer_commit_keeps_previous_resume(self):
        with mock.patch.object(runtime,"torch",types.SimpleNamespace(save=self.fake_save),create=True):
            old=runtime.commit_resume(self.out,{"epoch":1})
            old_bytes=(self.out/"latest.json").read_bytes()
            with mock.patch.object(runtime,"atomic_json",side_effect=OSError("simulated interruption")):
                with self.assertRaises(OSError): runtime.commit_resume(self.out,{"epoch":2})
            self.assertEqual((self.out/"latest.json").read_bytes(),old_bytes)
            runtime.verify_pointer(self.out,old,"resume")
            current=runtime.commit_resume(self.out,{"epoch":2})
            self.assertNotEqual(old,current)
            self.assertFalse((self.out/old["file"]).exists())
            runtime.verify_pointer(self.out,current,"resume")

    def test_new_best_does_not_overwrite_old_resume_best_target(self):
        with mock.patch.object(runtime,"torch",types.SimpleNamespace(save=self.fake_save),create=True):
            first=runtime.store_checkpoint(self.out,"checkpoints",{"epoch":4})
            second=runtime.store_checkpoint(self.out,"checkpoints",{"epoch":5})
            self.assertNotEqual(first,second)
            runtime.verify_pointer(self.out,first,"checkpoints")
            runtime.verify_pointer(self.out,second,"checkpoints")

    def test_best_metadata_epoch_and_score_must_match_pointer(self):
        results=self.make_runs()
        candidate=POLICY["candidates"][0]
        done=results[candidate["name"]]
        state=dict(identity=done["identity"],labels=["a","b"],epoch=done["selection"]["best"]["epoch"],
                   pd_select=done["pd_select"],pv_val=done["pv_val"],model={})
        with mock.patch.object(runtime,"torch",types.SimpleNamespace(load=lambda *a,**k:state),create=True):
            runtime.verify_best(self.out/"runs"/candidate["name"],done["selection"],done["identity"])
            state["epoch"]-=1
            with self.assertRaises(ValueError): runtime.verify_best(self.out/"runs"/candidate["name"],done["selection"],done["identity"])

    def test_rng_capture_digest_and_restore_with_only_stdlib_stubs(self):
        class Array(list):
            def tolist(self): return list(self)
        numpy_state=("MT19937",Array([1,2,3]),2,0,0.)
        calls={}
        numpy=types.SimpleNamespace(uint32="uint32",asarray=lambda values,dtype:list(values),
            random=types.SimpleNamespace(get_state=lambda:numpy_state,set_state=lambda value:calls.update(numpy=value)))
        torch=types.SimpleNamespace(uint8="uint8",tensor=lambda value,dtype:list(value),
            get_rng_state=lambda:Array([4,5]),set_rng_state=lambda value:calls.update(torch=value),
            cuda=types.SimpleNamespace(get_rng_state_all=lambda:[Array([6,7])],
                                       set_rng_state_all=lambda value:calls.update(cuda=value)))
        original=random.getstate()
        try:
            random.seed(456)
            with mock.patch.multiple(runtime,create=True,np=numpy,torch=torch):
                state=runtime.capture_rng()
                checksum=digest(state)
                expected=[random.random() for _ in range(5)]
                random.seed(999)
                runtime.restore_rng(state)
                self.assertEqual([random.random() for _ in range(5)],expected)
                self.assertEqual(checksum,digest(state))
            self.assertEqual(calls["numpy"],("MT19937",[1,2,3],2,0,0.))
            self.assertEqual(calls["torch"],[4,5])
            self.assertEqual(calls["cuda"],[[6,7]])
        finally:
            random.setstate(original)

    def test_lock_calibration_only_and_reuse_no_refit_or_changed_source(self):
        results=self.make_runs()
        candidate=POLICY["candidates"][0]
        done=results[candidate["name"]]
        checkpoint=dict(identity=done["identity"],labels=["a","b"],epoch=done["selection"]["best"]["epoch"],
                        pd_select=done["pd_select"],pv_val=done["pv_val"],model={})
        class Array(list):
            def tolist(self): return list(self)
        class Model:
            def load_state_dict(self,state): pass
        calls=[]
        def infer(model,rows,device):
            calls.append(rows)
            return Array([[2.,0.],[0.,2.]]*10),[0,1]*10
        spec=importlib.util.spec_from_file_location("frozen_pure_protocol",BASE/"protocol.py")
        pure=importlib.util.module_from_spec(spec)
        spec.loader.exec_module(pure)
        grant=dict(source_id="pure-source",resource_owner="ml-revision02",manager_released_resources=True,other_gpu_build_jobs_held=True)
        def save_predictions(path,rows,logits,truth): runtime.atomic_json(path,{"PURE_STUB":True,"rows":rows})
        helpers=dict(torch=types.SimpleNamespace(load=lambda *a,**k:checkpoint,cuda=types.SimpleNamespace(empty_cache=lambda:None)),
            TRAINING_COORDINATION=grant,new_model=Model,infer_rows=infer,save_predictions=save_predictions,
            fit_temperature=pure.fit_temperature,softmax_values=pure.softmax_values,
            coverage_rows=pure.coverage_rows,threshold_from_calibration=pure.threshold_from_calibration)
        with mock.patch.multiple(runtime,create=True,**helpers):
            locked=runtime.lock_candidate()
            self.assertEqual(calls,[self.partitions["pd_cal"]])
            self.assertEqual(locked["candidate"],candidate["name"])
            with mock.patch.object(runtime,"infer_rows",side_effect=AssertionError("No refit")):
                self.assertEqual(runtime.lock_candidate(),locked)
            with mock.patch.object(runtime,"SOURCE_ID","changed"):
                with self.assertRaises(ValueError): runtime.lock_candidate()
            with mock.patch.object(runtime,"POLICY",dict(POLICY,head_lr=.123)):
                with self.assertRaises(ValueError): runtime.lock_candidate()
            (self.out/"locked_selection.json").write_text("{}",encoding="utf-8")
            with self.assertRaises(ValueError): runtime.lock_candidate()


class SourceTests(unittest.TestCase):
    def test_frozen_parent_sources_and_notebook_unchanged(self):
        manifest=json.loads((BASE/"source_manifest.json").read_text(encoding="utf-8"))
        self.assertEqual(manifest["source_id"],"572d6bb9925ed7835670484b39971625ebee9f265b69b07fdfe9be292741e4ec")
        for name,expected in manifest["source_files_sha256"].items():
            self.assertEqual(hashlib.sha256((BASE/name).read_text(encoding="utf-8").encode()).hexdigest(),expected)
        self.assertEqual(file_sha(BASE/"train_upgrade01_native.ipynb"),"ce5273eaf8fb863acb9cb9e3f072066daa4e0743d3b0bd375213a2d5e704b2f7")

    def test_composed_cells_compile_and_unchanged_data_recipe_helpers(self):
        texts=compose_sources()
        for name,source in texts.items(): compile(source,name,"exec")
        self.assertEqual(texts["protocol.py"],(BASE/"protocol.py").read_text(encoding="utf-8"))
        self.assertEqual(texts["data.py"],(BASE/"data.py").read_text(encoding="utf-8"))
        old=ast.parse((BASE/"model.py").read_text(encoding="utf-8"))
        current=ast.parse(texts["model.py"])
        for name in ("deterministic_seed","inference_transform","mixed_transform","new_model","infer_rows","metrics_for"):
            get=lambda tree:ast.dump(next(n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name==name))
            self.assertEqual(get(old),get(current))
        functions=[n.name for n in current.body if isinstance(n,ast.FunctionDef)]
        for name in ("train_candidate","lock_candidate","checkpoint_identity"):
            self.assertEqual(functions.count(name),1)

    def test_training_only_validation_and_atomic_resume_helpers_are_used(self):
        tree=ast.parse((HERE/"runtime.py").read_text(encoding="utf-8"))
        function=next(n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name=="train_candidate")
        calls={ast.unparse(n.func) for n in ast.walk(function) if isinstance(n,ast.Call)}
        for name in ("observe_epoch","bind_best","validate_resume","commit_resume","capture_rng","restore_rng","require_training_coordination"):
            self.assertIn(name,calls)
        partitions=[ast.unparse(n.args[1]) for n in ast.walk(function) if isinstance(n,ast.Call) and ast.unparse(n.func)=="infer_rows"]
        self.assertEqual(partitions,["PARTITIONS['pd_select']","PARTITIONS['pv_val']"])
        self.assertNotIn("pd_cal",ast.unparse(function))
        self.assertNotIn("plantdoc_test",ast.unparse(function))

    def test_eval_requires_lock_and_coordination_before_old_test(self):
        tree=ast.parse(compose_sources()["evaluate_candidate.py"])
        guard=next(n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name=="candidate_export_and_test")
        self.assertEqual(ast.unparse(guard.body[0].value.func),"require_training_coordination")
        self.assertIn("No pre-existing eligible selection lock",ast.unparse(guard))
        self.assertIn("development/regression",ast.unparse(guard))

    def test_real_metadata_splits_identical_without_loading_images(self):
        data=json.loads(zlib.decompress((BASE/"baseline_metadata.zlib").read_bytes()))
        spec=importlib.util.spec_from_file_location("base_partition_audit",BASE/"protocol.py")
        pure=importlib.util.module_from_spec(spec)
        spec.loader.exec_module(pure)
        base={name:list(csv.DictReader(io.StringIO(text))) for name,text in data["base_csv"].items()}
        parts,_=pure.audited_partitions(base,seed=POLICY["split_seed"],radius=POLICY["dedup_hamming"])
        expected=json.loads((BASE/"outputs/local/runtime/sg-ml-upgrade01-572d6bb9925ed783/outputs/splits_identity.json").read_text(encoding="utf-8"))
        self.assertEqual({name:digest(rows) for name,rows in parts.items()},expected)
        self.assertEqual([len(parts[name]) for name in ("pv_train","pv_val","pv_test","pd_train","pd_select","pd_cal","plantdoc_test")],
                         [6673,1430,1431,460,92,92,68])

    def test_all_text_io_utf8_and_no_framework_imported(self):
        for path in HERE.glob("*.py"):
            for node in ast.walk(ast.parse(path.read_text(encoding="utf-8"))):
                if isinstance(node,ast.Call) and isinstance(node.func,ast.Attribute) and node.func.attr in ("read_text","write_text"):
                    self.assertTrue(any(k.arg=="encoding" and isinstance(k.value,ast.Constant) and k.value.value=="utf-8" for k in node.keywords),str(path))
        self.assertFalse(BLOCKED.intersection(sys.modules))


if __name__=="__main__":
    unittest.main(verbosity=2)
