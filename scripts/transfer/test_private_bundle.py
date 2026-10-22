"""Exercise transfer authentication and safe extraction using synthetic files only."""
import base64
import hashlib
import io
import json
import os
from pathlib import Path
import tarfile
import tempfile
import unittest

from cryptography.exceptions import InvalidTag
import private_bundle as bundle


class TransferTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.key = os.urandom(32)
        self.key_path = self.root / "key"
        self.key_path.write_bytes(base64.urlsafe_b64encode(self.key))
        self.archive = self.root / "state.sgbackup"
        data = b"synthetic portable file\n"
        manifest = {"files": [{"path": "workspace/project/file.txt", "bytes": len(data),
                              "sha256": hashlib.sha256(data).hexdigest()}]}
        with self.archive.open("wb") as stream:
            writer = bundle.EncryptedWriter(stream, self.key)
            with tarfile.open(fileobj=writer, mode="w|gz") as archive:
                for name, content in [("manifest.json", json.dumps(manifest).encode()),
                                      ("workspace/project/file.txt", data)]:
                    info = tarfile.TarInfo(name)
                    info.size = len(content)
                    archive.addfile(info, io.BytesIO(content))
            writer.finish()

    def test_verify_and_restore(self):
        bundle.verify(self.archive, self.key_path)
        destination = self.root / "restored"
        bundle.restore(self.archive, self.key_path, destination)
        self.assertEqual((destination / "workspace/project/file.txt").read_bytes(),
                         b"synthetic portable file\n")

    def test_tamper_rejected_before_extraction(self):
        data = bytearray(self.archive.read_bytes())
        data[-20] ^= 1
        self.archive.write_bytes(data)
        destination = self.root / "restored"
        with self.assertRaises(InvalidTag):
            bundle.restore(self.archive, self.key_path, destination)
        self.assertFalse(destination.exists())

    def test_wrong_key_rejected(self):
        self.key_path.write_bytes(base64.urlsafe_b64encode(os.urandom(32)))
        with self.assertRaises(InvalidTag):
            bundle.decrypt_to(self.archive, self.key_path, io.BytesIO())

    def test_existing_destination_preserved(self):
        destination = self.root / "existing"
        destination.mkdir()
        sentinel = destination / "keep.txt"
        sentinel.write_text("keep")
        with self.assertRaises(FileExistsError):
            bundle.restore(self.archive, self.key_path, destination)
        self.assertEqual(sentinel.read_text(), "keep")


if __name__ == "__main__":
    unittest.main()
