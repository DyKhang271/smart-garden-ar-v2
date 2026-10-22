"""Run the reviewed notebook on the local CUDA GPU, as requested by the user.

The notebook, training policy, splits and release are not modified. Local paths,
resource guards and execution provenance are supplied by this adapter.
"""
import contextlib
import ctypes
import hashlib
import json
import os
import subprocess
import sys
import time
import traceback
from datetime import datetime, timezone
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
STATE = HERE / "outputs/local"
SOURCE_ID = "572d6bb9925ed7835670484b39971625ebee9f265b69b07fdfe9be292741e4ec"
NOTEBOOK_SHA = "ce5273eaf8fb863acb9cb9e3f072066daa4e0743d3b0bd375213a2d5e704b2f7"


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def status(stage, **extra):
    value = dict(stage=stage, pid=os.getpid(), source_id=SOURCE_ID,
                 updated_utc=datetime.now(timezone.utc).isoformat(), **extra)
    temporary = STATE / "state.tmp"
    temporary.write_text(json.dumps(value, indent=2), encoding="utf-8")
    temporary.replace(STATE / "state.json")
    print(json.dumps(value), flush=True)


class MemoryStatus(ctypes.Structure):
    _fields_ = [("length", ctypes.c_ulong), ("load", ctypes.c_ulong)] + [
        (name, ctypes.c_ulonglong) for name in (
            "total_phys", "available_phys", "total_page", "available_page",
            "total_virtual", "available_virtual", "available_extended")]


def resource_snapshot():
    memory = MemoryStatus()
    memory.length = ctypes.sizeof(memory)
    if not ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(memory)):
        raise ctypes.WinError()
    # Read process names only; do not stop or modify any other task's process.
    tasks = subprocess.check_output(["tasklist", "/FO", "CSV", "/NH"],
                                    text=True, errors="replace")
    unity_busy = any('"' + name + '"' in tasks for name in (
        "Unity.exe", "UnityShaderCompiler.exe"))
    gpu = subprocess.check_output([
        "nvidia-smi", "--query-gpu=name,memory.free,utilization.gpu",
        "--format=csv,noheader,nounits"], text=True).strip()
    name, free_mb, utilization = gpu.splitlines()[0].rsplit(",", 2)
    return dict(ram_free_gb=round(memory.available_phys / 1024**3, 2),
                unity_busy=unity_busy, gpu=name.strip(),
                gpu_free_mb=int(free_mb), gpu_utilization=int(utilization))


def wait_for_resources():
    while True:
        snapshot = resource_snapshot()
        if (not snapshot["unity_busy"] and snapshot["ram_free_gb"] >= 4
                and snapshot["gpu_free_mb"] >= 3000
                and snapshot["gpu_utilization"] <= 20):
            status("resources_ready", resources=snapshot)
            return snapshot
        status("waiting_for_resources", resources=snapshot,
               reason="Wait for Unity to finish, RAM >=4GiB and GPU >=3000MiB free")
        time.sleep(30)


class Tee:
    def __init__(self, screen, log):
        self.screen, self.log = screen, log

    def write(self, value):
        self.screen.write(value)
        self.log.write(value)
        self.log.flush()
        return len(value)

    def flush(self):
        self.screen.flush()
        self.log.flush()


def main():
    if os.name != "nt":
        raise RuntimeError("This resource guard is for the user's Windows PC")
    STATE.mkdir(parents=True, exist_ok=True)
    notebook_path = HERE / "train_upgrade01_native.ipynb"
    if sha(notebook_path) != NOTEBOOK_SHA:
        raise ValueError("Reviewed notebook changed; local adapter refuses a different source")
    notebook = json.loads(notebook_path.read_text(encoding="utf-8"))
    if notebook["metadata"]["source_id"] != SOURCE_ID:
        raise ValueError("Reviewed source identity mismatch")
    for name, digest in json.loads((HERE / "source_manifest.json").read_text(
            encoding="utf-8"))["source_files_sha256"].items():
        # The manifest hashes decoded UTF-8 source, normalizing CRLF as notebook build does.
        if hashlib.sha256((HERE / name).read_text(encoding="utf-8").encode()).hexdigest() != digest:
            raise ValueError("Runtime source changed: " + name)
    lock = STATE / "process.lock"
    with lock.open("x", encoding="utf-8") as stream:
        json.dump(dict(pid=os.getpid(), notebook_sha256=NOTEBOOK_SHA), stream)
    try:
        # Lower scheduling priority without affecting Unity or other applications.
        ctypes.windll.kernel32.SetPriorityClass(ctypes.windll.kernel32.GetCurrentProcess(), 0x4000)
        os.environ.update(PYTHONUNBUFFERED="1", PYTHONUTF8="1", MPLBACKEND="Agg",
                          OMP_NUM_THREADS="2", MKL_NUM_THREADS="2",
                          CUBLAS_WORKSPACE_CONFIG=":4096:8",
                          SG_UPGRADE_BASE=str(STATE / "runtime"))
        resources = wait_for_resources()
        import torch
        import torchvision
        if not torch.cuda.is_available():
            raise RuntimeError("Installed PyTorch cannot use the local NVIDIA GPU")
        torch.set_num_threads(2)
        torch.set_num_interop_threads(1)
        torch.cuda.set_per_process_memory_fraction(.75, 0)
        environment = dict(
            user_instruction="chay tren may luon di (2026-10-18)",
            authorization="User explicitly replaces the earlier Colab-only training preference",
            execution_target="local Windows CUDA", source_id=SOURCE_ID,
            notebook_sha256=NOTEBOOK_SHA, adapter_sha256=sha(Path(__file__).resolve()),
            python=sys.version, executable=sys.executable, torch=torch.__version__,
            torchvision=torchvision.__version__, gpu=torch.cuda.get_device_name(0),
            cuda_memory_fraction=.75, cpu_threads=2, workers=0, resources=resources,
            policy_changed=False, source_cells_changed=False,
            release_modified=False, auto_promote=False,
            paths_only_overridden_after_setup=True)
        (STATE / "local_execution.json").write_text(json.dumps(environment, indent=2), encoding="utf-8")
        namespace = dict(__name__="upgrade01_reviewed_notebook")
        for cell in notebook["cells"]:
            if cell["cell_type"] != "code":
                continue
            name = cell["id"]
            # No training starts while an existing Unity process owns the GPU.
            if name.startswith("train-"):
                wait_for_resources()
            status("running_cell", cell=name)
            started = time.perf_counter()
            exec(compile("".join(cell["source"]), f"{notebook_path.name}:{name}", "exec"), namespace)
            if name == "setup":
                namespace["EXISTING_DATA_ROOTS"] = [str(REPO / "ml/data")]
                (namespace["OUT"] / "local_execution.json").write_text(
                    json.dumps(environment, indent=2), encoding="utf-8")
            status("completed_cell", cell=name, seconds=round(time.perf_counter()-started, 2))
        status("completed_candidate_needs_review", candidate_zip=str(namespace["candidate_zip"]),
               output=str(namespace["OUT"]), auto_promote=False)
    except BaseException as error:
        traceback.print_exc()
        status("failed_resume_supported", error=repr(error))
        raise
    finally:
        lock.unlink(missing_ok=True)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8", errors="backslashreplace")
    sys.stderr.reconfigure(encoding="utf-8", errors="backslashreplace")
    STATE.mkdir(parents=True, exist_ok=True)
    with (STATE / "console.log").open("a", encoding="utf-8", buffering=1) as log:
        with contextlib.redirect_stdout(Tee(sys.stdout, log)), contextlib.redirect_stderr(Tee(sys.stderr, log)):
            main()
