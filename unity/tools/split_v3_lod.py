"""Split the supplied 34,604-triangle LOD into attached pivot groups, without remeshing.

The source OBJ writes each connected botanical component as a vertex/face block.
Assign whole components, so no blade is cut across two pivots. Nothing is generated
from primitives and every source face/coordinate is preserved. Run from repo root.
"""
import hashlib
import json
import math
from pathlib import Path

ART = Path(__file__).resolve().parents[1] / "SmartGardenAR/Assets/_Project/Art/TomatoV3Preview"


def main():
    source = ART / "LOD/Tomato_AR_LOD_V3.obj"
    groups = {}
    vertices, faces, material, offset = [], [], "", 0
    anchors = []
    for i in range(11):
        y = .435 + i / 10 * .866
        d = (y - .278) / (1.430 - .278)
        anchors.append((.019 * math.sin(d * 3.1) + .007 * math.sin(d * 9), y, .010 * math.cos(d * 3.5) - .016))

    def flush():
        nonlocal vertices, faces, offset
        if not faces:
            return
        center = [sum(v[j] for v in vertices) / len(vertices) for j in range(3)]
        if material.startswith("Leaf") or material == "SmallStem":
            def score(i):
                anchor = anchors[i]
                angle = i * math.pi * (3 - math.sqrt(5)) + .38
                dx, dz = center[0] - anchor[0], center[2] - anchor[2]
                along = dx * math.cos(angle) + dz * math.sin(angle)
                across = -dx * math.sin(angle) + dz * math.cos(angle)
                return across**2 + (center[1] - anchor[1] + .035)**2 * 2 + min(0, along)**2 * 4
            key = f"Branch_{min(range(11), key=score):02}"
            if material == "SmallStem" and center[1] > 1.32:
                key = "TopFlower"
        elif material == "StemLight":
            key = "Trunk"
        elif material in {"Calyx", "UnripeFruit", "OrangeFruit", "RipeFruit", "RedFruit", "Petal", "Pollen"}:
            key = "TopFlower" if center[1] > 1.32 else "FruitClusters"
        else:
            key = "Base"
        groups.setdefault(key, []).append((material, vertices, [[idx - offset for idx in face] for face in faces]))
        offset += len(vertices)
        vertices, faces = [], []

    for line in source.read_text().splitlines():
        items = line.split()
        if not items:
            continue
        if items[0] == "v":
            if faces:
                flush()
            vertices.append(tuple(map(float, items[1:4])))
        elif items[0] == "f":
            faces.append([int(i.split("/")[0]) for i in items[1:]])
        elif items[0] == "usemtl":
            flush()
            material = items[1]
    flush()
    target = ART / "LOD/Parts"
    target.mkdir(exist_ok=True)
    total = 0
    for key, blocks in groups.items():
        lines = ["mtllib ../Tomato_AR_LOD_V3.mtl"]
        start = 0
        for mat, vs, fs in blocks:
            lines += [f"o {mat}", f"usemtl {mat}"]
            lines += ["v " + " ".join(f"{x:.6f}" for x in v) for v in vs]
            lines += ["f " + " ".join(str(x + start) for x in f) for f in fs]
            start += len(vs)
            total += len(fs)
        (target / (key + ".obj")).write_text("\n".join(lines) + "\n")
    assert total == 34604, total
    manifest = {"source_sha256": hashlib.sha256(source.read_bytes()).hexdigest(), "triangles_preserved": total,
                "method": "Whole vertex/face components assigned to nearest of 11 source LOD branch rays; no vertex/face reduction", "anchors": anchors}
    (target / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
    print(f"Preserved {total} faces in {len(groups)} LOD pivot parts")


if __name__ == "__main__":
    main()
