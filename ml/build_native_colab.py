"""Generate visible, directly executable notebook cells; no .py training subprocesses.

The user explicitly requested notebook-native training after Colab wrapper failures.
AST conversion only removes CLI/import glue; ML definitions stay visible in cells.
"""
import ast
import hashlib
import json
from pathlib import Path
from textwrap import dedent

REPO = Path(__file__).resolve().parent.parent


def native_source(filename):
    tree = ast.parse((REPO / "ml" / filename).read_text(encoding="utf-8"))
    body = []
    for node in tree.body:
        if isinstance(node, ast.ImportFrom) and node.module in ("common", "evaluate"):
            continue
        if isinstance(node, ast.Import) and any(a.name == "argparse" for a in node.names):
            continue
        if isinstance(node, ast.If) and "__name__" in ast.unparse(node.test):
            continue
        if isinstance(node, ast.Assign) and any(isinstance(t, ast.Name) and t.id in ("ROOT", "REPO") for t in node.targets):
            continue
        if isinstance(node, ast.FunctionDef) and node.name == "main":
            if filename == "train.py":
                node.name = "train_notebook"
                node.args = ast.parse("def f(config, run, resume=True): pass").body[0].args
                start = next(i for i, n in enumerate(node.body) if isinstance(n, ast.Assign) and ast.unparse(n.targets[0]) == "cfg")
                node.body = ast.parse("args = SimpleNamespace(config=config, run=run, resume=resume)").body + node.body[start:]
            elif filename == "export_onnx.py":
                node.name = "export_notebook"
                node.args = ast.parse("def f(runs=('A', 'B')): pass").body[0].args
                start = next(i for i, n in enumerate(node.body) if isinstance(n, ast.Expr) and ast.unparse(n.value) == "torch.set_num_threads(1)")
                node.body = ast.parse("args = SimpleNamespace(runs=runs)").body + node.body[start:]
            elif filename == "prepare_data.py":
                node.name = "prepare_notebook"
        body.append(node)
    # Notebook-defined Dataset/functions use num_workers=0 for portable pickling,
    # no notebook-function multiprocessing/spawn surprises on Colab/Windows.
    class Workers(ast.NodeTransformer):
        def visit_Assign(self, node):
            if any(isinstance(t, ast.Name) and t.id == "workers" for t in node.targets):
                return None
            return self.generic_visit(node)

        def visit_keyword(self, node):
            if node.arg == "num_workers":
                node.value = ast.Constant(0)
            return self.generic_visit(node)
    tree.body = body
    tree = Workers().visit(tree)
    ast.fix_missing_locations(tree)
    return ast.unparse(tree) + "\n"


def native_notebook():
    sources = {n: native_source(n) for n in ("common.py", "download_data.py", "prepare_data.py", "train.py", "evaluate.py", "export_onnx.py")}
    assets = {n: (REPO / n).read_text(encoding="utf-8") for n in (
        "docs/contracts/labels.json", "docs/contracts/schemas/preprocess.json",
        "docs/contracts/README.md", "ml/label_map.json", "ml/plantdoc_map.json",
        "ml/DATASETS.md", "ml/configs/A.yaml", "ml/configs/B.yaml")}
    # Native Dataset workers=0; source config records the actual setting.
    assets = {n: text.replace("workers: 2", "workers: 0") if n.endswith(".yaml") else text for n, text in assets.items()}
    generator_sha = hashlib.sha256(Path(__file__).read_bytes()).hexdigest()
    identity = hashlib.sha256(json.dumps(dict(sources=sources, assets=assets, generator_sha256=generator_sha), sort_keys=True).encode()).hexdigest()
    cells = []
    known_imports = set()
    def add(kind, ident, text):
        if kind == "code":
            # Present each cell with imports first, without repeated imports or
            # module docstrings interpreted as extra executable statements.
            tree = ast.parse(text)
            imports, statements = [], []
            for node in tree.body:
                if isinstance(node, (ast.Import, ast.ImportFrom)):
                    aliases = []
                    for alias in node.names:
                        key = (type(node).__name__, getattr(node, "module", None), alias.name, alias.asname)
                        if key not in known_imports:
                            aliases.append(alias)
                            known_imports.add(key)
                    if aliases:
                        node.names = aliases
                        imports.append(node)
                elif not (isinstance(node, ast.Expr) and isinstance(node.value, ast.Constant) and isinstance(node.value.value, str)):
                    statements.append(node)
            tree.body = imports + statements
            text = ast.unparse(tree) + "\n"
        c = dict(cell_type=kind, id=ident, metadata={}, source=text.splitlines(keepends=True))
        if kind == "code":
            c.update(execution_count=None, outputs=[])
        cells.append(c)
    add("markdown", "intro", """# Smart Garden — Train trực tiếp trong notebook Colab

Chọn **GPU**, rồi **Runtime → Run all**. Mã tải dữ liệu, train, evaluate, export nằm trực tiếp trong các cell bên dưới. Không tạo venv, không gọi shell/script `.py`, không chạy pytest trước train.

Mặc định giữ checkpoint trong VM và tải ZIP về khi xong. Đặt `SAVE_TO_DRIVE=True` trong cell cấu hình nếu muốn lưu qua Drive; Colab sẽ hỏi quyền. Đừng sửa thông số A/B giữa chừng nếu muốn resume. Python/PyTorch dùng bản sẵn có của Colab; notebook ghi phiên bản thực vào artifact, không hạ cấp PyTorch/NumPy/Pillow của kernel.

Đã có dữ liệu tải từ notebook cũ trong cùng VM: notebook có thể dùng lại cache và kiểm hash; không cần xóa phiên. Phần huấn luyện: A/B và A-repeat cùng seed, mỗi lần tối đa15epoch. Kết quả thật phải qua review độc lập, không tự mởTask06.
""")
    setup = dedent('''\
        import os
        import sys
        import json
        import hashlib
        import importlib.metadata
        import subprocess
        from pathlib import Path
        from types import SimpleNamespace
        SAVE_TO_DRIVE = False
        os.environ["MPLBACKEND"] = "Agg"  # BEFORE importing matplotlib
        os.environ["CUBLAS_WORKSPACE_CONFIG"] = ":4096:8"
        NATIVE_ID = __IDENTITY__
        ASSETS = __ASSETS__
        NATIVE_SOURCES = __SOURCES__
        REPO = Path(os.environ.get("SG_NATIVE_BASE", "/content")) / ("smart-garden-native-" + NATIVE_ID[:16])
        ROOT = REPO / "ml"
        ROOT.mkdir(parents=True, exist_ok=True)
        # Only fill absent packages. Do not replace already loaded kernel libraries.
        packages = {"ImageHash": "ImageHash==4.3.2", "onnx": "onnx==1.19.1",
                    "onnxruntime": "onnxruntime==1.23.1", "PyYAML": "PyYAML==6.0.3",
                    "jsonschema": "jsonschema==4.26.0", "scikit-learn": "scikit-learn==1.7.2",
                    "matplotlib": "matplotlib==3.10.7"}
        missing = []
        for name, requirement in packages.items():
            try:
                importlib.metadata.version(name)
            except importlib.metadata.PackageNotFoundError:
                missing.append(requirement)
        if missing:
            subprocess.check_call([sys.executable, "-m", "pip", "install", "--disable-pip-version-check", *missing])
        artifacts = ROOT / "artifacts"
        if SAVE_TO_DRIVE:
            from google.colab import drive
            drive.mount("/content/drive")
            DRIVE_OUTPUT = Path("/content/drive/MyDrive/SmartGardenAR/phase05-native") / NATIVE_ID[:16]
            (DRIVE_OUTPUT / "artifacts").mkdir(parents=True, exist_ok=True)
            if not artifacts.exists():
                artifacts.symlink_to(DRIVE_OUTPUT / "artifacts", target_is_directory=True)
            if artifacts.resolve() != (DRIVE_OUTPUT / "artifacts").resolve():
                raise RuntimeError("Already using local artifacts; keep SAVE_TO_DRIVE=False for this run, or use a fresh runtime.")
        artifacts.mkdir(exist_ok=True)
        # Reuse only raw/download cache from the old wrapper; never reuse its splits,
        # source identity, metrics or checkpoints. Raw files are verified again.
        native_data = ROOT / "data"
        native_data.mkdir(exist_ok=True)
        base = REPO.parent
        candidates = sorted(base.glob("smart-garden-ml-*/ml/data"), key=lambda p: p.stat().st_mtime, reverse=True)
        for directory in ("downloads", "raw"):
            target = native_data / directory
            if not target.exists():
                candidate = next((p / directory for p in candidates if (p / directory).is_dir()), None)
                if candidate:
                    target.symlink_to(candidate.resolve(), target_is_directory=True)
                    print("Dùng lại cache, sẽ kiểm hash:", candidate)
        for name, text in ASSETS.items():
            p = REPO / name
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_text(text, encoding="utf-8")
        os.environ["TORCH_HOME"] = str(native_data / "torch-cache")
        print("Notebook native:", REPO)
    ''').replace("__IDENTITY__", repr(identity)).replace("__ASSETS__", repr(assets)).replace("__SOURCES__", repr(sources))
    add("code", "setup", setup)
    common = sources["common.py"] + dedent('''\
        import contextlib
        import traceback
        import zipfile
        import shutil
        import platform
        import matplotlib
        matplotlib.use("Agg", force=True)
        import matplotlib.pyplot as plt
        import torchvision
        import onnxruntime
        if not torch.cuda.is_available():
            raise RuntimeError("Chọn Runtime → Change runtime type → GPU, rồi Run all.")
        print("GPU:", torch.cuda.get_device_name(0), "| PyTorch:", torch.__version__, "| torchvision:", torchvision.__version__)
        assert tuple(map(int, torch.__version__.split('+')[0].split('.')[:2])) >= (2, 7), "Need PyTorch >=2.7"
        save_json(ROOT / "artifacts/native_identity.json", dict(native_id=NATIVE_ID,
            python=platform.python_version(), torch=torch.__version__, torchvision=torchvision.__version__,
            numpy=np.__version__, matplotlib=matplotlib.__version__, onnxruntime=onnxruntime.__version__,
            worker_count=0, source_sha256={n: hashlib.sha256(s.encode()).hexdigest() for n,s in NATIVE_SOURCES.items()}))
        save_json(ROOT / "artifacts/native_cell_sources.json", NATIVE_SOURCES)
        save_json(ROOT / "artifacts/native_assets.json", ASSETS)
        (ROOT / "artifacts/native_identity.json").read_text()

        class NotebookTee:
            def __init__(self, screen, log): self.screen, self.log = screen, log
            def write(self, text):
                self.screen.write(text)
                self.log.write(text)
                self.log.flush()
                return len(text)
            def flush(self): self.screen.flush(); self.log.flush()

        def download_result(path):
            try:
                from google.colab import files
                files.download(str(path))
            except ImportError:
                print("Output:", path)

        def package_native(status):
            path = REPO / "smart-garden-ml-results.zip"
            with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as archive:
                for folder in (ROOT / "artifacts", ROOT / "data/splits"):
                    for file in folder.rglob('*'):
                        if file.is_file(): archive.write(file, file.relative_to(REPO))
                for name in ASSETS: archive.write(REPO / name, name)
            if SAVE_TO_DRIVE:
                shutil.copy2(path, DRIVE_OUTPUT / path.name)
            print(status, "ZIP:", path, "SHA256:", sha256(path))
            return path

        def notebook_step(name, function):
            logs = ROOT / "artifacts/logs"
            logs.mkdir(exist_ok=True)
            print("BẮT ĐẦU:", name, flush=True)
            try:
                with (logs / (name + '.txt')).open('a', encoding='utf-8') as log:
                    with contextlib.redirect_stdout(NotebookTee(sys.stdout, log)), contextlib.redirect_stderr(NotebookTee(sys.stderr, log)):
                        try:
                            result = function()
                        except BaseException:
                            traceback.print_exc()
                            raise
            except BaseException:
                save_json(ROOT / "artifacts/pipeline_status.json", dict(status="FAILED", step=name))
                path = package_native("FAILED — chưa có model hoàn chỉnh")
                download_result(path)
                raise
            print("XONG:", name, flush=True)
            return result
    ''')
    add("markdown", "common-title", "## Kiểm GPU, định nghĩa model và checkpoint\nKhông train ở cell này. Lỗi sẽ ghi log và đóng gói ZIP để gửi lại.")
    add("code", "common", common)
    add("markdown", "data-title", "## Tải, kiểm hash, dedup rồi chia tập\nPV color và PlantDoc original split; không dùng ảnh test để train.")
    add("code", "download-definitions", sources["download_data.py"])
    add("code", "download", dedent('''\
        def download_notebook():
            with ThreadPoolExecutor(max_workers=2) as pool:
                results = dict(pool.map(download, SOURCES))
            save_json(ROOT / 'artifacts/provenance.json', results)
        notebook_step('download', download_notebook)
    '''))
    add("code", "prepare-definitions", sources["prepare_data.py"])
    add("code", "prepare", "notebook_step('prepare', prepare_notebook)\n")
    add("markdown", "train-title", "## Huấn luyện trực tiếp trong notebook\nA và B: head3epoch → fine-tune tối đa12epoch; A-repeat kiểm seed. Log sau mỗi epoch, tiếp tục từ checkpoint cuối epoch nếu chạy lại cùng notebook/config.")
    add("code", "train-definitions", sources["train.py"])
    for run in ("A", "B", "A-repeat"):
        add("code", "train-"+run.lower(), f"notebook_step('train-{run}', lambda: train_notebook(str(ROOT / 'configs/{run[0]}.yaml'), '{run}', resume=True))\n")
    add("code", "reproducibility", dedent('''\
        def check_repeat():
            a = json.loads((ROOT / 'artifacts/runs/A/training_complete.json').read_text())
            repeat = json.loads((ROOT / 'artifacts/runs/A-repeat/training_complete.json').read_text())
            delta = abs(a['best_val_macro_f1'] - repeat['best_val_macro_f1'])
            save_json(ROOT / 'artifacts/reproducibility.json', dict(run1=a, run2=repeat,
                absolute_delta=delta, within_one_percentage_point=delta <= .01))
            if delta > .01: raise RuntimeError('Repeat differs by >1 percentage point; investigate before release')
            print('Chênh macro-F1 cùng seed:', delta)
        notebook_step('reproducibility', check_repeat)
    '''))
    add("markdown", "eval-title", "## Đánh giá PV/PlantDoc, biểu đồ, CPU100runs\nPlantDoc-test dùng chọn cấu hình/ngưỡng theo prompt, có selection bias. Không có ảnh field thì N/A.")
    add("code", "evaluate-definitions", sources["evaluate.py"])
    add("code", "evaluate", "for run in ('A', 'B'):\n    notebook_step('evaluate-' + run, lambda run=run: evaluate(run))\n")
    add("markdown", "export-title", "## Chọn model, ONNX17, parity200ảnh thật và20sample\nDừng khi parity không đạt, không tự báo model PASS.")
    add("code", "export-definitions", sources["export_onnx.py"])
    add("code", "export", "notebook_step('export', export_notebook)\n")
    add("code", "results", dedent('''\
        evaluations = {name: json.loads((ROOT / 'artifacts/runs' / name / 'evaluation.json').read_text()) for name in ('A','B')}
        text = '# Kết quả thật — notebook native\\n\\n|Config|PV Acc|PV F1|PlantDoc Acc|PlantDoc F1|PT CPU ms|ORT CPU ms|\\n|---|---|---|---|---|---|---|\\n'
        for name, e in evaluations.items():
            text += f"|{name}|{e['pv_test']['accuracy']:.4f}|{e['pv_test']['macro_f1']:.4f}|{e['plantdoc_test']['accuracy']:.4f}|{e['plantdoc_test']['macro_f1']:.4f}|{e['latency_cpu']['pytorch']['median_ms']:.3f}|{e['latency_cpu']['onnxruntime']['median_ms']:.3f}|\\n"
        text += '\\nField chưa có. PlantDoc-test dùng chọn model/ngưỡng nên score có selection bias; không phải đánh giá cuối độc lập sau tune.\\n'
        (ROOT / 'artifacts/results.md').write_text(text, encoding='utf-8')
        print(text)
        save_json(ROOT / 'artifacts/pipeline_status.json', dict(status='COMPLETED_NEEDS_INDEPENDENT_REVIEW', native_id=NATIVE_ID))
        result_zip = package_native('COMPLETED_NEEDS_INDEPENDENT_REVIEW')
        download_result(result_zip)
        print('Gửi smart-garden-ml-results.zip về chat Task05 để kiểm tra và review độc lập.')
    '''))
    return dict(nbformat=4, nbformat_minor=5, metadata=dict(
        kernelspec=dict(display_name="Python 3", language="python", name="python3"),
        language_info=dict(name="python"), accelerator="GPU", native_id=identity,
        colab=dict(name="train_colab_native.ipynb")), cells=cells)


if __name__ == "__main__":
    path = REPO / "ml/notebooks/train_colab_native.ipynb"
    path.write_text(json.dumps(native_notebook(), ensure_ascii=False, indent=1), encoding="utf-8")
    print(path)
