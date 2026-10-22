"""Encrypted local-state handoff; never put the generated key in Git.

Python 3.12+, cryptography. Does not start project services, train, or infer.
"""
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import subprocess
import tarfile
import tempfile

from cryptography.hazmat.primitives.ciphers import Cipher, algorithms, modes

MAGIC = b"SGAR-GCM-1\n"
CHUNK = 1024 * 1024
VOLUMES = ("pgdata", "images", "mqtt-data", "mqtt-log")
HELPER = "eclipse-mosquitto:2.0.22"


def sha(path):
    h = hashlib.sha256()
    with Path(path).open("rb") as stream:
        for block in iter(lambda: stream.read(CHUNK), b""):
            h.update(block)
    return h.hexdigest()


def run(*args):
    return subprocess.check_output(args, text=True).strip()


def export_volumes(folder):
    running = run("docker", "ps", "-q", "--filter",
                  "label=com.docker.compose.project=smart-garden-ar-v2")
    if running:
        raise RuntimeError("Stop the project's containers before a consistent volume backup.")
    existing = set(run("docker", "volume", "ls", "-q").splitlines())
    folder.mkdir()
    for short in VOLUMES:
        name = "smart-garden-ar-v2_" + short
        if name not in existing:
            raise RuntimeError("Expected project volume is missing: " + name)
        subprocess.run([
            "docker", "run", "--rm", "--network", "none", "--entrypoint", "/bin/sh",
            "--mount", f"type=volume,source={name},target=/source,readonly",
            "--mount", f"type=bind,source={folder.resolve()},target=/backup",
            HELPER, "-c", f"cd /source && tar czf /backup/{short}.tar.gz .",
        ], check=True)


class EncryptedWriter:
    def __init__(self, stream, key):
        nonce = os.urandom(12)
        stream.write(MAGIC + nonce)
        self.stream = stream
        self.encryptor = Cipher(algorithms.AES(key), modes.GCM(nonce)).encryptor()
        self.encryptor.authenticate_additional_data(MAGIC)

    def write(self, data):
        self.stream.write(self.encryptor.update(data))
        return len(data)

    def flush(self):
        self.stream.flush()

    def finish(self):
        self.stream.write(self.encryptor.finalize())
        self.stream.write(self.encryptor.tag)


def decrypt_to(bundle, key_file, output):
    key = base64.urlsafe_b64decode(Path(key_file).read_bytes().strip())
    if len(key) != 32:
        raise ValueError("Expected a 32-byte base64 AES key.")
    with Path(bundle).open("rb") as source:
        if source.read(len(MAGIC)) != MAGIC:
            raise ValueError("Unknown backup format.")
        nonce = source.read(12)
        remaining = Path(bundle).stat().st_size - len(MAGIC) - 12 - 16
        if remaining < 0:
            raise ValueError("Truncated backup.")
        source.seek(-16, 2)
        tag = source.read(16)
        source.seek(len(MAGIC) + 12)
        decryptor = Cipher(algorithms.AES(key), modes.GCM(nonce, tag)).decryptor()
        decryptor.authenticate_additional_data(MAGIC)
        while remaining:
            block = source.read(min(CHUNK, remaining))
            if not block:
                raise ValueError("Truncated ciphertext.")
            remaining -= len(block)
            output.write(decryptor.update(block))
        output.write(decryptor.finalize())


def create(repo, output, key_file):
    repo, output, key_file = map(lambda p: Path(p).resolve(), (repo, output, key_file))
    if output.is_relative_to(repo) or key_file.is_relative_to(repo):
        raise ValueError("Store private backup and key outside the repository.")
    if output.exists() or key_file.exists():
        raise FileExistsError("Refusing to overwrite an existing backup/key.")
    output.parent.mkdir(parents=True, exist_ok=True)
    key_file.parent.mkdir(parents=True, exist_ok=True)
    key = os.urandom(32)
    key_file.write_bytes(base64.urlsafe_b64encode(key) + b"\n")
    parent = repo.parent
    relative = [
        "resources", "asset-sources", f"{repo.name}/infra/.env",
        f"{repo.name}/infra/mosquitto/passwd",
        f"{repo.name}/unity/SmartGardenAR/Packages/com.easyar.sense",
        f"{repo.name}/unity/SmartGardenAR/Builds/SmartGarden-v2-phase09.apk",
        f"{repo.name}/ml/data", f"{repo.name}/ml/artifacts/checkpoints",
        f"{repo.name}/ml/experiments/upgrade01/outputs",
        f"{repo.name}/unity/evidence/phase08/phone/raw",
        f"{repo.name}/unity/evidence/phase09/phone/raw",
        f"{repo.name}/unity/evidence/review-r11/phone/raw",
    ]
    sources = {}
    for rel in relative:
        p = parent / rel
        if not p.exists():
            continue
        for file in ([p] if p.is_file() else p.rglob("*")):
            if file.is_symlink() or file.is_junction():
                raise ValueError("Refusing links in backup: " + str(file))
            if file.is_file():
                sources["workspace/" + file.relative_to(parent).as_posix()] = file
    with tempfile.TemporaryDirectory(prefix="sg-transfer-") as temporary:
        temp = Path(temporary)
        export_volumes(temp / "volumes")
        sources.update({"volumes/" + p.name: p for p in (temp / "volumes").iterdir()})
        records = [{"path": name, "bytes": path.stat().st_size, "sha256": sha(path)}
                   for name, path in sorted(sources.items())]
        manifest = {"format": 1, "project": repo.name, "volumes_stopped_snapshot": True,
                    "files": records, "omitted": [".git", "Unity Library/Temp", "venvs", "build caches"]}
        m = temp / "manifest.json"
        m.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
        with output.open("xb") as target:
            writer = EncryptedWriter(target, key)
            with tarfile.open(fileobj=writer, mode="w|gz", compresslevel=3) as archive:
                archive.add(m, arcname="manifest.json")
                for name, path in sorted(sources.items()):
                    archive.add(path, arcname=name, recursive=False)
            writer.finish()
    result = {"file": output.name, "bytes": output.stat().st_size, "sha256": sha(output),
              "source_files": len(records), "source_bytes": sum(f["bytes"] for f in records),
              "key_is_separate": True}
    output.with_suffix(output.suffix + ".json").write_text(json.dumps(result, indent=2) + "\n")
    print(json.dumps(result))


def verify(bundle, key_file):
    # Authentication plus every member hash, without extracting private files.
    with tempfile.TemporaryFile() as stream:
        decrypt_to(bundle, key_file, stream)
        stream.seek(0)
        with tarfile.open(fileobj=stream, mode="r:gz") as archive:
            manifest = json.load(archive.extractfile("manifest.json"))
            for record in manifest["files"]:
                member = archive.getmember(record["path"])
                if not member.isfile() or member.size != record["bytes"]:
                    raise ValueError("Invalid member: " + record["path"])
                h = hashlib.sha256()
                with archive.extractfile(member) as source:
                    for block in iter(lambda: source.read(CHUNK), b""):
                        h.update(block)
                if h.hexdigest() != record["sha256"]:
                    raise ValueError("Hash mismatch: " + record["path"])
    print(json.dumps({"authenticated": True, "verified_files": len(manifest["files"])}))


def restore(bundle, key_file, destination):
    destination = Path(destination).resolve()
    if destination.exists():
        raise FileExistsError("Choose a NEW empty destination; existing paths are never overwritten.")
    with tempfile.TemporaryFile() as stream:
        decrypt_to(bundle, key_file, stream)  # Verify GCM before any extraction.
        stream.seek(0)
        with tarfile.open(fileobj=stream, mode="r:gz") as archive:
            manifest = json.load(archive.extractfile("manifest.json"))
            archive.extractall(destination, filter="data")
    for record in manifest["files"]:
        p = destination / record["path"]
        if p.stat().st_size != record["bytes"] or sha(p) != record["sha256"]:
            raise ValueError("Restored file hash mismatch: " + record["path"])
    print(json.dumps({"restored_files": len(manifest["files"]), "destination": str(destination)}))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="action", required=True)
    p = sub.add_parser("create")
    p.add_argument("--repo", required=True)
    p.add_argument("--output", required=True)
    p.add_argument("--key-file", required=True)
    for action in ("verify", "restore"):
        p = sub.add_parser(action)
        p.add_argument("--bundle", required=True)
        p.add_argument("--key-file", required=True)
        if action == "restore":
            p.add_argument("--destination", required=True)
    args = vars(parser.parse_args())
    action = args.pop("action")
    {"create": create, "verify": verify, "restore": restore}[action](**args)


if __name__ == "__main__":
    main()
