"""Read-only checks for V3 provenance, LOD face preservation and Unity asset metadata."""
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "unity/SmartGardenAR/Assets"
ART = ASSETS / "_Project/Art/TomatoV3Preview"
EVIDENCE = ROOT / "unity/evidence/phase08"


def faces(path):
    vertices, result = [], []
    for line in path.read_text().splitlines():
        fields = line.split()
        if fields and fields[0] == "v":
            vertices.append(tuple(map(float, fields[1:4])))
        elif fields and fields[0] == "f":
            result.append(tuple(vertices[int(i.split("/")[0]) - 1] for i in fields[1:]))
    return result


def main():
    provenance = json.loads((ART / "provenance-phase08.json").read_text())
    source_root = ROOT / provenance["source"]
    assert hashlib.sha256((ROOT / provenance["archive"]).read_bytes()).hexdigest() == provenance["archive_sha256"]
    for entry in provenance["files"]:
        assert hashlib.sha256((source_root / entry["source"]).read_bytes()).hexdigest() == entry["sha256"]
        assert hashlib.sha256((ROOT / entry["imported"]).read_bytes()).hexdigest() == entry["sha256"]
    original = faces(ART / "LOD/Tomato_AR_LOD_V3.obj")
    derived = [face for part in (ART / "LOD/Parts").glob("*.obj") for face in faces(part)]
    assert len(original) == 34604 and sorted(original) == sorted(derived)
    geometry = dict(result="passed", source_triangles=len(original), derived_triangles=len(derived),
                    every_oriented_face_and_vertex_coordinate_equal=True,
                    source_sha256=hashlib.sha256((ART / "LOD/Tomato_AR_LOD_V3.obj").read_bytes()).hexdigest(),
                    original_source_files_verified=len(provenance["files"]))
    EVIDENCE.mkdir(exist_ok=True)
    (EVIDENCE / "lod-geometry-audit.json").write_text(json.dumps(geometry, indent=2) + "\n")
    missing, orphan, duplicate, guids = [], [], [], {}
    files = [path for path in ASSETS.rglob("*") if path.is_file()]
    for path in files:
        if path.suffix != ".meta":
            if not Path(str(path) + ".meta").exists():
                missing.append(str(path.relative_to(ASSETS)))
            continue
        if not Path(str(path)[:-5]).exists():
            orphan.append(str(path.relative_to(ASSETS)))
        for line in path.read_text(errors="replace").splitlines():
            if line.startswith("guid: "):
                guid = line[6:]
                if guid in guids:
                    duplicate.append([guids[guid], str(path.relative_to(ASSETS))])
                guids[guid] = str(path.relative_to(ASSETS))
                break
    fixtures = list((ROOT / "docs/contracts/fixtures").glob("*.json"))
    for fixture in fixtures:
        assert fixture.read_bytes() == (ASSETS / "_Project/Resources/Fixtures" / fixture.name).read_bytes()
    audit = dict(asset_files=sum(path.suffix != ".meta" for path in files), meta_files=len(guids), missing=missing,
                 orphan=orphan, duplicates=duplicate, fixture_copies_byte_identical=len(fixtures))
    (EVIDENCE / "asset-audit.json").write_text(json.dumps(audit, indent=2) + "\n")
    assert not (missing or orphan or duplicate), audit
    print(f"PASS: {len(provenance['files'])} original imports, {len(original)} identical LOD faces, "
          f"{len(fixtures)} identical fixtures, {len(guids)} unique metadata GUIDs")


if __name__ == "__main__":
    main()
