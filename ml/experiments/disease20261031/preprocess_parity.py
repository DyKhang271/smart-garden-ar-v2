"""EXIF-first decode contract and deferred API tensor parity. Stdlib-only imports."""
import ast
import hashlib
import io
import warnings
from pathlib import Path
from types import SimpleNamespace

from protocol import PREPROCESS, REPO, atomic_json, file_sha

EXPECTED_API_HELPERS_SHA256 = "a44fa27213789659c87407f9b76837e5ba57521af2f090cda1c38c2229e69ddb"


def oriented_rgb(image, image_ops):
    """The serving decoder applies EXIF orientation before converting color."""
    return image_ops.exif_transpose(image).convert("RGB")


def api_helpers_ast(source):
    """Select actual server helpers without importing Engine, ORT or pydantic."""
    names = {"MAX_BYTES", "MEDIA", "ImageError", "decode", "preprocess"}
    selected = []; found = set()
    for node in ast.parse(source).body:
        name = node.name if isinstance(node, (ast.FunctionDef, ast.ClassDef)) else (
            node.targets[0].id if isinstance(node, ast.Assign) and len(node.targets) == 1 and isinstance(node.targets[0], ast.Name) else None)
        if name in names:
            selected.append(node); found.add(name)
    if found != names:
        raise ValueError("Serving preprocessing helpers changed; independent review required")
    return ast.Module(body=selected, type_ignores=[])


def helpers_digest(tree):
    return hashlib.sha256(ast.dump(tree, include_attributes=False).encode()).hexdigest()


def smoke_api_preprocess_parity(folder, candidate_tensor, Image, ImageOps, np, UnidentifiedImageError):
    """Run only inside granted smoke: synthetic fixtures, actual Dataset vs API helpers.

    Heavy libraries arrive from the already-granted runtime. This function never
    imports the server module or creates its model Engine/session.
    """
    path = REPO / "model-server/app/inference.py"
    tree = api_helpers_ast(path.read_text(encoding="utf-8"))
    if helpers_digest(tree) != EXPECTED_API_HELPERS_SHA256:
        raise ValueError("Serving preprocessing helpers changed since source review")
    namespace = {"io": io, "warnings": warnings, "Image": Image, "ImageOps": ImageOps,
                 "np": np, "UnidentifiedImageError": UnidentifiedImageError}
    exec(compile(tree, str(path), "exec"), namespace)
    spec = SimpleNamespace(**PREPROCESS)
    folder = Path(folder); folder.mkdir(parents=True, exist_ok=True)
    cases = [("square_png", 224, 224, None), ("wide_png", 317, 139, None), ("tall_png", 129, 302, None)]
    cases += [("jpeg_exif_" + str(orientation), 317, 139, orientation) for orientation in range(1, 9)]
    records = []; largest_error = 0.
    for name, width, height, orientation in cases:
        image = Image.new("RGB", (width, height))
        # Asymmetric colors make a missed rotation/reflection observable after crop.
        image.putdata([((3*x + 7*y) % 256, (11*x + y + 17) % 256, (x + 19*y + 43) % 256)
                       for y in range(height) for x in range(width)])
        stream = io.BytesIO()
        if orientation is None:
            image.save(stream, format="PNG"); content_type = "image/png"; extension = ".png"
        else:
            exif = Image.Exif(); exif[274] = orientation
            image.save(stream, format="JPEG", quality=93, exif=exif)
            content_type = "image/jpeg"; extension = ".jpg"
        payload = stream.getvalue(); fixture = folder / (name + extension); fixture.write_bytes(payload)
        decoded = namespace["decode"](payload, content_type)
        expected = namespace["preprocess"](decoded, spec)
        actual = candidate_tensor(fixture, {"path": fixture.name, "sha256": file_sha(fixture)})
        if actual.shape != expected.shape or actual.shape != (1, 3, 224, 224):
            raise ValueError("Candidate/API input tensor shape mismatch: " + name)
        error = float(np.max(np.abs(actual - expected)))
        if not np.isfinite(actual).all() or error > 1e-6:
            raise ValueError("Candidate/API EXIF preprocessing mismatch: " + name + " error=" + str(error))
        if orientation in {5, 6, 7, 8} and decoded.size != (height, width):
            raise ValueError("API did not transpose non-square fixture as expected")
        largest_error = max(largest_error, error)
        records.append({"case": name, "encoded_size": [width, height], "orientation": orientation,
                        "decoded_size": list(decoded.size), "input_sha256": file_sha(fixture), "max_tensor_error": error})
        decoded.close(); image.close()
    result = {"status": "SYNTHETIC_PREPROCESS_PARITY_NOT_ACCURACY", "api_source_sha256": file_sha(path),
              "api_helpers_sha256": helpers_digest(tree), "preprocess": PREPROCESS, "orientation": "exif_transpose_before_RGB",
              "cases": records, "max_tensor_error": largest_error, "case_count": len(records), "real_test_images_used": False}
    atomic_json(folder / "parity.json", result)
    return result
