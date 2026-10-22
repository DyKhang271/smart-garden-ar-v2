"""Restore transferred volumes ONLY into empty targets, with project containers stopped."""
import argparse
from pathlib import Path
import subprocess

VOLUMES = ("pgdata", "images", "mqtt-data", "mqtt-log")
IMAGE = "eclipse-mosquitto:2.0.22"


def run(*args):
    return subprocess.check_output(args, text=True).strip()


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--backup-dir", type=Path, required=True)
    args = p.parse_args()
    folder = args.backup_dir.resolve()
    if run("docker", "ps", "-q", "--filter", "label=com.docker.compose.project=smart-garden-ar-v2"):
        raise SystemExit("Stop project containers first; do NOT use down -v.")
    for short in VOLUMES:
        if not (folder / (short + ".tar.gz")).is_file():
            raise SystemExit("Missing volume archive: " + short)
    # Preflight ALL targets before writing any data.
    for short in VOLUMES:
        name = "smart-garden-ar-v2_" + short
        run("docker", "volume", "create", "--label", "com.docker.compose.project=smart-garden-ar-v2",
            "--label", "com.docker.compose.volume=" + short, name)
        contents = run("docker", "run", "--rm", "--network", "none", "--entrypoint", "/bin/sh",
                       "--mount", f"type=volume,source={name},target=/target,readonly",
                       IMAGE, "-c", "ls -A /target")
        if contents:
            raise SystemExit("Target is NOT empty; no data overwritten: " + name)
    for short in VOLUMES:
        name = "smart-garden-ar-v2_" + short
        subprocess.run([
            "docker", "run", "--rm", "--network", "none", "--entrypoint", "/bin/sh",
            "--mount", f"type=volume,source={name},target=/target",
            "--mount", f"type=bind,source={folder},target=/backup,readonly", IMAGE,
            "-c", f"cd /target && tar xzf /backup/{short}.tar.gz",
        ], check=True)
        print("Restored " + name)


if __name__ == "__main__":
    main()
