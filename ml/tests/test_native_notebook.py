import ast
import json
import os
import subprocess
import sys

import pytest

from build_native_colab import REPO, native_notebook, native_source


def test_all_native_cells_compile_and_shipped_matches():
    nb = native_notebook()
    for cell in nb["cells"]:
        if cell["cell_type"] != "code":
            continue
        code = "".join(cell["source"])
        compile(code, cell["id"], "exec")
        assert "__file__" not in code
        assert "subprocess.Popen" not in code
        assert '"-m", "venv"' not in code
        assert "run_pipeline.py" not in code
    path = REPO / "ml/notebooks/train_colab_native.ipynb"
    if path.exists():
        assert json.loads(path.read_text(encoding="utf-8")) == nb


def test_native_functions_have_direct_arguments_and_no_cli():
    for file, name, args in (("train.py", "train_notebook", ["config", "run", "resume"]),
                             ("export_onnx.py", "export_notebook", ["runs"])):
        tree = ast.parse(native_source(file))
        function = next(n for n in tree.body if isinstance(n, ast.FunctionDef) and n.name == name)
        assert [a.arg for a in function.args.args] == args
        assert "parse_args" not in ast.unparse(tree)
        assert "from common import" not in ast.unparse(tree)
        for node in ast.walk(tree):
            if isinstance(node, ast.keyword) and node.arg == "num_workers":
                assert ast.literal_eval(node.value) == 0


@pytest.mark.parametrize("backend", ["module://matplotlib_inline.backend_inline", "BROKEN_COLAB_BACKEND"])
def test_matplotlib_import_with_inherited_backend(tmp_path, backend):
    # Exact user environment string is tested in a fresh interpreter. Local 3.10
    # may accept module:// lazily; invalid sentinel additionally exercises failure
    # during import, which occurred in the user's actual Colab runtime.
    env = {**os.environ, "MPLBACKEND": backend}
    root = str(REPO / "ml")
    code = f"import sys;sys.path.insert(0,{root!r});import evaluate;print(evaluate.matplotlib.get_backend())"
    result = subprocess.run([sys.executable, "-c", code], env=env,
                             capture_output=True, text=True)
    assert result.returncode == 0, result.stderr
    assert "agg" in result.stdout.lower()
    if backend == "BROKEN_COLAB_BACKEND":
        old = subprocess.run([sys.executable, "-c", 'import matplotlib;matplotlib.use("Agg")'],
                             env=env, capture_output=True, text=True)
        assert old.returncode != 0


def test_native_plot_code_runs_under_user_backend(tmp_path, monkeypatch):
    monkeypatch.setenv("MPLBACKEND", "module://matplotlib_inline.backend_inline")
    ns = {"ROOT": tmp_path}
    exec(native_source("evaluate.py"), ns)
    import numpy as np
    ns["LABELS"] = [f"label-{i}" for i in range(10)]
    truth = np.array([0, 1])
    probabilities = np.eye(10)[truth]
    metrics = ns["compute_metrics"](truth, probabilities)
    curve = ns["coverage_curve"](truth, probabilities)
    ns["plot_metrics"](metrics, curve, tmp_path, "native")
    assert (tmp_path / "native_confusion.png").is_file()
    assert (tmp_path / "native_coverage_accuracy.png").is_file()
