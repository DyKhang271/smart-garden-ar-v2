"""Stdlib-only build/compile. All writes stay in this experiment directory."""
import ast
import base64
import hashlib
import json
import zlib
from pathlib import Path
from textwrap import dedent

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
APPROVED_SHA = "e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2"
SOURCES = ("protocol.py", "data.py", "model.py", "evaluate_candidate.py")


def digest(data):
    return hashlib.sha256(data).hexdigest()


def metadata_bundle():
    baseline = REPO/"ml/artifacts"
    if (baseline/"release/model.onnx.sha256").read_text(encoding="utf-8").split()[0] != APPROVED_SHA:
        raise ValueError("Approved baseline changed; do not silently build from a different release")
    csv_files = {n: (REPO/"ml/data/splits"/(n+".csv")).read_bytes() for n in
                 ("pv_train", "pv_val", "pv_test", "plantdoc_train", "plantdoc_test")}
    predictions = {n:(baseline/"runs/A"/(n+"_predictions.json")).read_bytes() for n in ("pv_test", "plantdoc_test")}
    bundle = dict(base_csv={n:b.decode() for n,b in csv_files.items()},
        base_csv_sha256={n:digest(b) for n,b in csv_files.items()}, baseline_model_sha256=APPROVED_SHA,
        baseline_predictions={n:json.loads(b) for n,b in predictions.items()},
        baseline_prediction_files_sha256={n:digest(b) for n,b in predictions.items()},
        provenance=json.loads((baseline/"provenance.json").read_text(encoding="utf-8")),
        plantdoc_files=json.loads((baseline/"plantdoc_files.json").read_text(encoding="utf-8")),
        plantdoc_map=json.loads((REPO/"ml/plantdoc_map.json").read_text(encoding="utf-8")),
        labels=json.loads((REPO/"docs/contracts/labels.json").read_text(encoding="utf-8")),
        preprocess=json.loads((baseline/"release/preprocess.json").read_text(encoding="utf-8")),
        preprocess_schema=json.loads((REPO/"docs/contracts/schemas/preprocess.json").read_text(encoding="utf-8")),
        baseline_review="Phase05 PASS WITH NOTES aeac415; N1/N2 retained")
    return json.dumps(bundle, sort_keys=True, separators=(",", ":"), ensure_ascii=False).encode()


def build():
    policy = json.loads((HERE/"policy.json").read_text(encoding="utf-8"))
    source_texts = {name:(HERE/name).read_text(encoding="utf-8") for name in SOURCES}
    documents = {name:(HERE/name).read_text(encoding="utf-8") for name in ("README.md","PROVENANCE.md")}
    bundle_bytes = metadata_bundle()
    manifest = dict(experiment="upgrade01", source_files_sha256={n:digest(t.encode()) for n,t in source_texts.items()},
        policy_sha256=digest((HERE/"policy.json").read_bytes()), generator_sha256=digest(Path(__file__).read_bytes()),
        documents_sha256={n:digest(t.encode()) for n,t in documents.items()},
        metadata_sha256=digest(bundle_bytes), baseline_model_sha256=APPROVED_SHA, local_full_training=False,
        created_date="2026-10-18", writable_scope="ml/experiments/upgrade01 only")
    source_id = digest(json.dumps(manifest,sort_keys=True).encode())
    manifest["source_id"] = source_id
    payload = base64.b64encode(zlib.compress(bundle_bytes,9)).decode()
    cells, known_imports = [], set()
    def add(kind, ident, text):
        if kind == "code":
            # Import-first cells, no duplicates; setup already set MPLBACKEND before
            # any framework imports. Definitions remain visible, never exec-loaded.
            tree, imports, statements = ast.parse(text), [], []
            for node in tree.body:
                if isinstance(node,(ast.Import,ast.ImportFrom)):
                    aliases=[]
                    for alias in node.names:
                        key=(type(node).__name__,getattr(node,"module",None),alias.name,alias.asname)
                        if key not in known_imports:
                            aliases.append(alias)
                            known_imports.add(key)
                    if aliases:
                        node.names=aliases
                        imports.append(node)
                elif not (isinstance(node,ast.Expr) and isinstance(node.value,ast.Constant) and isinstance(node.value.value,str)):
                    statements.append(node)
            tree.body=imports+statements
            text=ast.unparse(tree)+"\n"
            compile(text,ident,"exec")
        c=dict(cell_type=kind,id=ident,metadata={},source=text.splitlines(keepends=True))
        if kind=="code":
            c.update(execution_count=None,outputs=[])
        cells.append(c)
    add("markdown","intro","""# Smart Garden — ML upgrade01, candidate riêng

**Chờ quản lý review notebook trước khi chạy.** Sau đó chọn GPU → Runtime → Run all. Không venv, không script .py để train, không pytest trong đường train. Hai ứng viên định trước; dữ liệu công khai PV+PlantDoc-train, không có ảnh field riêng.

Chọn checkpoint trên PD-select, hiệu chỉnh confidence/ngưỡng trên PD-cal, khóa trước khi đọc kết quả test. Test05 đã từng được dùng để chọn model/ngưỡng nên vẫn có selection bias. Không hứa85–90%, không tự thay model đang phục vụ hoặc model trong Unity.

Mặc định output ở VM; SAVE_TO_DRIVE=True trong cell đầu sẽ yêu cầu quyền Drive để giữ checkpoint. Nếu lỗi, ZIPFAILED chỉ để chẩn đoán. ZIPcandidate không có raw/cache/latestcheckpoint; resume qua VM/Drive với cùng source-id.
""")
    setup=dedent('''\
        import os
        import sys
        import json
        import base64
        import zlib
        import hashlib
        import importlib.metadata
        import subprocess
        from pathlib import Path
        SAVE_TO_DRIVE=False
        EXTRA_DATA_ROOTS=[]  # Optional old <project>/ml/data paths, read-only
        os.environ["MPLBACKEND"]="Agg"
        os.environ["CUBLAS_WORKSPACE_CONFIG"]=":4096:8"
        SOURCE_ID=__SOURCE_ID__
        SOURCE_MANIFEST=__MANIFEST__
        SOURCE_TEXTS=__SOURCES__
        DOCUMENTS=__DOCUMENTS__
        POLICY=__POLICY__
        metadata_bytes=zlib.decompress(base64.b64decode(__PAYLOAD__))
        if hashlib.sha256(metadata_bytes).hexdigest()!=SOURCE_MANIFEST["metadata_sha256"]:
            raise ValueError("Metadata bundle hash mismatch")
        BUNDLE=json.loads(metadata_bytes)
        LABELS=BUNDLE["labels"]
        PREPROCESS=BUNDLE["preprocess"]
        PROJECT=Path(os.environ.get("SG_UPGRADE_BASE","/content"))/("sg-ml-upgrade01-"+SOURCE_ID[:16])
        PROJECT.mkdir(parents=True,exist_ok=True)
        CACHE=PROJECT/"cache"
        CACHE.mkdir(exist_ok=True)
        OUT=PROJECT/"outputs"
        if SAVE_TO_DRIVE:
            from google.colab import drive
            drive.mount("/content/drive")
            DRIVE_OUTPUT=Path("/content/drive/MyDrive/SmartGardenAR/ml-upgrade01")/SOURCE_ID[:16]
            (DRIVE_OUTPUT/"outputs").mkdir(parents=True,exist_ok=True)
            if not OUT.exists(): OUT.symlink_to(DRIVE_OUTPUT/"outputs",target_is_directory=True)
            if OUT.resolve()!=(DRIVE_OUTPUT/"outputs").resolve():
                raise RuntimeError("Output already local; keep same setting or start a separate runtime for Drive.")
        OUT.mkdir(exist_ok=True)
        EXISTING_DATA_ROOTS=[str(p) for p in PROJECT.parent.glob("smart-garden-*/ml/data") if p.is_dir()]+EXTRA_DATA_ROOTS
        os.environ["TORCH_HOME"]=str(CACHE/"torch")
        requirements={"ImageHash":"ImageHash==4.3.2","onnx":"onnx==1.19.1","onnxruntime":"onnxruntime==1.23.1",
                      "jsonschema":"jsonschema==4.26.0","scikit-learn":"scikit-learn==1.7.2","matplotlib":"matplotlib==3.10.7"}
        missing=[]
        for package,requirement in requirements.items():
            try: importlib.metadata.version(package)
            except importlib.metadata.PackageNotFoundError: missing.append(requirement)
        if missing: subprocess.check_call([sys.executable,"-m","pip","install","--disable-pip-version-check",*missing])
        print("Candidate output:",OUT,"\\nSource:",SOURCE_ID)
    ''').replace("__SOURCE_ID__",repr(source_id)).replace("__MANIFEST__",repr(manifest)).replace("__SOURCES__",repr(source_texts)).replace("__DOCUMENTS__",repr(documents)).replace("__POLICY__",repr(policy)).replace("__PAYLOAD__",repr(payload))
    add("code","setup",setup)
    add("code","protocol",source_texts["protocol.py"])
    add("code","data-definitions",source_texts["data.py"])
    helpers=dedent('''\
        import contextlib
        import traceback
        import zipfile
        import shutil
        import time
        class Tee:
            def __init__(self,screen,log): self.screen,self.log=screen,log
            def write(self,text): self.screen.write(text);self.log.write(text);self.log.flush();return len(text)
            def flush(self): self.screen.flush();self.log.flush()
        def package_candidate(status):
            write_json(OUT/"status.json",dict(status=status,source_id=SOURCE_ID,auto_promote=False))
            target=PROJECT/("smart-garden-ml-upgrade01-"+SOURCE_ID[:16]+"-candidate.zip")
            with zipfile.ZipFile(target,"w",zipfile.ZIP_DEFLATED) as archive:
                for p in OUT.rglob("*"):
                    if p.is_file() and p.name not in ("latest.pt",) and not p.name.endswith(".tmp"):
                        archive.write(p,p.relative_to(OUT))
            if SAVE_TO_DRIVE: shutil.copy2(target,DRIVE_OUTPUT/target.name)
            print(status,"ZIP:",target,"SHA256:",file_sha(target))
            try:
                from google.colab import files
                files.download(str(target))
            except ImportError: pass
            return target
        def step(name,function):
            (OUT/"logs").mkdir(exist_ok=True)
            try:
                with (OUT/"logs"/(name+".txt")).open("a",encoding="utf-8") as log:
                    with contextlib.redirect_stdout(Tee(sys.stdout,log)),contextlib.redirect_stderr(Tee(sys.stderr,log)):
                        try: return function()
                        except BaseException: traceback.print_exc();raise
            except BaseException:
                package_candidate("FAILED_CANDIDATE_NOT_RELEASE")
                raise
        write_json(OUT/"source_manifest.json",SOURCE_MANIFEST)
        write_json(OUT/"source_cells.json",SOURCE_TEXTS)
        write_json(OUT/"policy.json",POLICY)
        write_json(OUT/"baseline_metadata.json",BUNDLE)
        for name,text in DOCUMENTS.items():
            (OUT/name).write_text(text,encoding="utf-8")
    ''')
    add("code","logging",helpers)
    add("markdown","data-title","## Kiểm nguồn/hash/grouping và chia dữ liệu\nGiữ test05 nguyên vẹn; PD-select và PD-cal chỉ lấy từ originalPD-train. Rare spider-mites2nhóm giữ train-only.")
    add("code","prepare","PARTITIONS,RESOLVED=step('prepare',prepare_upgrade)\n")
    add("code","model-definitions",source_texts["model.py"])
    add("code","gpu-check",dedent('''\
        if not torch.cuda.is_available(): raise RuntimeError("Chọn GPU trong Runtime rồi Run all; không fulltrain laptop.")
        print("GPU:",torch.cuda.get_device_name(0),"torch:",torch.__version__,"torchvision:",torchvision.__version__)
    '''))
    add("markdown","train-title","## Hai ứng viên cố định — không đọc test trong giai đoạn này\nTheo dõi PD-select macro-F1/PV-val trong từng epoch; sampler/classweights ghi ra sampling.json.")
    for i,candidate in enumerate(policy["candidates"]):
        add("code","train-"+candidate["name"],f"step('train-{candidate['name']}',lambda:train_candidate(POLICY['candidates'][{i}]))\n")
    add("markdown","lock-title","## Chọn bằng VAL → calibration → khóa lựa chọn\nTạo lock một lần. Temperature/ngưỡng không được fit bằng test. Nếu valguard hoặc targetconfidence không đạt, phải giữ cờ chưa đạt.")
    add("code","selection-lock","LOCK=step('lock-selection',lock_candidate)\nprint(json.dumps(LOCK,ensure_ascii=False,indent=2))\n")
    add("code","evaluation-definitions",source_texts["evaluate_candidate.py"])
    add("markdown","test-title","## Đánh giá test sau khi khóa, export ONNX riêng\nChỉ đánh giá candidate đã chọn; so với predictions baseline05 trên đúng ảnh. Không tune thêm sau khi thấy kết quả. ONNX chứa temperature trong logits, API không đổi.")
    add("code","evaluate-export","RESULT=step('locked-test-export',candidate_export_and_test)\n")
    add("code","zip","candidate_zip=package_candidate('CANDIDATE_ONLY_NEEDS_INDEPENDENT_REVIEW')\nprint('Gửi ZIP candidate cho quản lý review; chưa thay release hiện hành.')\n")
    notebook=dict(nbformat=4,nbformat_minor=5,metadata=dict(source_id=source_id,
        colab=dict(name="train_upgrade01_native.ipynb"),accelerator="GPU",
        kernelspec=dict(display_name="Python 3",language="python",name="python3"),language_info=dict(name="python")),cells=cells)
    (HERE/"baseline_metadata.zlib").write_bytes(zlib.compress(bundle_bytes,9))
    (HERE/"source_manifest.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
    path=HERE/"train_upgrade01_native.ipynb"
    path.write_text(json.dumps(notebook,ensure_ascii=False,indent=1),encoding="utf-8")
    print("REVIEW_ONLY",path,"bytes",path.stat().st_size,"source_id",source_id)
    return notebook,manifest


if __name__=="__main__":
    build()
