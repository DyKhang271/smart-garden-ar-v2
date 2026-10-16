"""Create an isolated runtime without invoking ensurepip on Colab."""
import argparse
import os
import subprocess
import sys
import venv
from pathlib import Path


def create_without_pip(destination):
    destination = Path(destination).resolve()
    # Repair partial creation without clearing files or touching kernel packages.
    venv.EnvBuilder(with_pip=False, system_site_packages=False).create(destination)
    return destination / ("Scripts/python.exe" if os.name == "nt" else "bin/python")


def bootstrap(destination):
    python = create_without_pip(destination)
    subprocess.check_call([sys.executable, "-m", "pip", "--python", str(python),
                           "install", "--disable-pip-version-check", "pip==25.0.1"])
    subprocess.check_call([str(python), "-m", "pip", "--version"])
    return python


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--destination", default=str(Path(__file__).resolve().parent / ".venv"))
    print("Environment:", bootstrap(parser.parse_args().destination), flush=True)
