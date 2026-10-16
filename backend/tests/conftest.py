import asyncio
import importlib.util
import sys
from pathlib import Path

import pytest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))
spec = importlib.util.spec_from_file_location("contract_oracle", ROOT / "scripts/validate_contracts.py")
oracle = importlib.util.module_from_spec(spec)
spec.loader.exec_module(oracle)


@pytest.fixture(scope="session")
def event_loop_policy():
    if sys.platform == "win32":
        return asyncio.WindowsSelectorEventLoopPolicy()
    return asyncio.DefaultEventLoopPolicy()


@pytest.fixture(scope="session")
def contracts():
    return oracle.validators()


@pytest.fixture
def validate(contracts):
    def check(name, value, semantic=True):
        contracts[name].validate(value)
        if semantic:
            oracle.semantic(name, value)
        return value

    return check
