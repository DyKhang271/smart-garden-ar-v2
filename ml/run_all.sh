#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
export PYTHONUTF8=1
export CUBLAS_WORKSPACE_CONFIG=:4096:8
python3 -m venv --system-site-packages ml/.venv
PY=ml/.venv/bin/python
"$PY" -m pip install --disable-pip-version-check torch==2.7.1 torchvision==0.22.1 --index-url https://download.pytorch.org/whl/cu126
"$PY" -m pip install --disable-pip-version-check -r ml/requirements.txt
"$PY" -c 'import torch; print("GPU:", torch.cuda.get_device_name(0) if torch.cuda.is_available() else "NONE"); assert torch.cuda.is_available(), "Select a GPU runtime in Colab"'
"$PY" -m pip freeze > ml/artifacts/pip-freeze.txt
"$PY" -u ml/run_pipeline.py
