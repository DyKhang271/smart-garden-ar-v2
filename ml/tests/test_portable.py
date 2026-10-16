import base64
import hashlib
import io
import json
import zipfile

import pytest

from build_colab import notebook
from bundle import REPO, source_zip, verify_source


def test_source_archive_allowlist_no_data_or_secret(tmp_path):
    payload = source_zip()
    assert payload == source_zip()
    with zipfile.ZipFile(io.BytesIO(payload)) as z:
        names = z.namelist()
        assert "ml/run_all.sh" in names
        assert "ml/configs/A.yaml" in names
        assert "docs/contracts/labels.json" in names
        assert "ml/requirements.txt" in names
        assert "ml/label_map.json" in names and "ml/plantdoc_map.json" in names
        assert not any(".env" in n or "/data/" in n or "/artifacts/" in n for n in names)
        assert b"\r" not in z.read("ml/run_all.sh")
        z.extractall(tmp_path)
    assert verify_source(tmp_path)
    (tmp_path / "ml/train.py").write_text("modified")
    with pytest.raises(ValueError, match="source changed"):
        verify_source(tmp_path)


def test_notebook_bootstrap_unpack(tmp_path, monkeypatch):
    monkeypatch.setenv("SG_NOTEBOOK_BASE", str(tmp_path))
    nb = notebook()
    for cell in nb["cells"]:
        if cell["cell_type"] == "code":
            compile("".join(cell["source"]), "notebook-cell", "exec")
    ns = {}
    exec("".join(nb["cells"][1]["source"]), ns)
    assert verify_source(ns["PROJECT"])
    assert (ns["PROJECT"] / "ml/artifacts").is_dir()
    assert hashlib.sha256(base64.b64decode(ns["PAYLOAD"])).hexdigest() == ns["SOURCE_SHA256"]


def test_shipped_notebook_matches_current_sources():
    path = REPO / "ml/notebooks/train_colab.ipynb"
    if not path.exists():
        pytest.skip("Portable runtime contains source, not the original container notebook")
    shipped = json.loads(path.read_text(encoding="utf-8"))
    assert shipped["metadata"]["source_sha256"] == notebook()["metadata"]["source_sha256"]


def test_run_cell_initializes_project_without_prior_cell(tmp_path, monkeypatch):
    monkeypatch.setenv("SG_NOTEBOOK_BASE", str(tmp_path))
    nb = notebook()
    code = "".join(nb["cells"][2]["source"])
    prefix = code.split("# PIPELINE_EXECUTION\n")[0]
    ns = {}
    exec(prefix, ns)
    assert verify_source(ns["PROJECT"])
    assert ns["SOURCE_SHA256"] == nb["metadata"]["source_sha256"]
    assert ns["SAVE_TO_DRIVE"] is False
    project = ns["PROJECT"]
    # A stale notebook's PROJECT must not be silently reused.
    ns["SOURCE_SHA256"] = "old-source"
    exec(prefix, ns)
    assert ns["PROJECT"] == project
    assert ns["SOURCE_SHA256"] == nb["metadata"]["source_sha256"]
