import importlib.util
import sys
from pathlib import Path

import pytest
from fastapi.testclient import TestClient

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "model-server"))
spec = importlib.util.spec_from_file_location("oracle", ROOT / "scripts/validate_contracts.py")
oracle = importlib.util.module_from_spec(spec)
spec.loader.exec_module(oracle)

from app.config import Settings  # noqa: E402
from app.main import create_app  # noqa: E402


@pytest.fixture(scope="session")
def client():
    with TestClient(create_app(Settings(model_dir=ROOT / "ml/artifacts/release"))) as value:
        yield value


@pytest.fixture(scope="session")
def validators():
    return oracle.validators()
