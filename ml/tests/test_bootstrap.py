import json
import subprocess
import venv

import pytest

from bootstrap_env import create_without_pip


def test_bootstrap_when_ensurepip_is_broken(tmp_path, monkeypatch):
    def broken_ensurepip(*args):
        raise RuntimeError("SIMULATED_COLAB_ENSUREPIP_FAILURE")
    monkeypatch.setattr(venv.EnvBuilder, "_setup_pip", broken_ensurepip)
    with pytest.raises(RuntimeError, match="ENSUREPIP_FAILURE"):
        venv.EnvBuilder(with_pip=True).create(tmp_path / "old")
    python = create_without_pip(tmp_path / "new")
    output = subprocess.check_output([str(python), "-c",
        "import sys,json; print(json.dumps([sys.prefix,sys.base_prefix]))"], text=True)
    prefix, base = json.loads(output)
    assert prefix != base


def test_repair_partial_environment_preserves_existing_files(tmp_path):
    folder = tmp_path / "partial"
    create_without_pip(folder)
    marker = folder / "existing-marker.txt"
    marker.write_text("preserve")
    python = create_without_pip(folder)
    assert marker.read_text() == "preserve"
    assert python.is_file()
    assert "include-system-site-packages = false" in (folder / "pyvenv.cfg").read_text()
