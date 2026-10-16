#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
export PYTHONUTF8=1
export MPLBACKEND=Agg
export CUBLAS_WORKSPACE_CONFIG=:4096:8
export TORCH_HOME="$PWD/ml/data/torch-cache"
mkdir -p ml/artifacts
python3 -c 'import sys; assert (3, 10) <= sys.version_info[:2] <= (3, 13), "Use a Colab Python 3.10-3.13 runtime for pinned PyTorch 2.7.1"'
python3 ml/bootstrap_env.py
PY=ml/.venv/bin/python
"$PY" -m pip install --disable-pip-version-check torch==2.7.1 torchvision==0.22.1 --index-url https://download.pytorch.org/whl/cu126
"$PY" -m pip install --disable-pip-version-check -r ml/requirements.txt
"$PY" -c 'import torch; print("GPU:", torch.cuda.get_device_name(0) if torch.cuda.is_available() else "NONE"); assert torch.cuda.is_available(), "Select a GPU runtime in Colab"'
"$PY" -m pip freeze > ml/artifacts/pip-freeze.txt
"$PY" -u ml/run_pipeline.py
