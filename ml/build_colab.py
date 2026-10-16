"""Generate a self-contained notebook from the allowlisted source (stdlib only)."""
import base64
import hashlib
import json
from textwrap import dedent

from bundle import REPO, source_zip


def notebook():
    payload = source_zip()
    digest = hashlib.sha256(payload).hexdigest()
    bootstrap = dedent('''\
        # Tùy chọn: True để lưu checkpoint qua Drive; cần cấp quyền khi Colab hỏi.
        import base64
        import hashlib
        import io
        import os
        import zipfile
        from pathlib import Path
        SAVE_TO_DRIVE = globals().get("SAVE_TO_DRIVE", False)
        PAYLOAD = "__PAYLOAD__"
        SOURCE_SHA256 = "__SHA256__"
        data = base64.b64decode(PAYLOAD)
        assert hashlib.sha256(data).hexdigest() == SOURCE_SHA256
        PROJECT = Path(os.environ.get("SG_NOTEBOOK_BASE", "/content")) / ("smart-garden-ml-" + SOURCE_SHA256[:16])
        PROJECT.mkdir(parents=True, exist_ok=True)
        with zipfile.ZipFile(io.BytesIO(data)) as archive:
            for member in archive.namelist():
                assert (PROJECT / member).resolve().is_relative_to(PROJECT.resolve())
            archive.extractall(PROJECT)
        artifacts = PROJECT / "ml/artifacts"
        if SAVE_TO_DRIVE:
            from google.colab import drive
            drive.mount("/content/drive")
            DRIVE_OUTPUT = Path("/content/drive/MyDrive/SmartGardenAR/phase05") / SOURCE_SHA256[:16]
            (DRIVE_OUTPUT / "artifacts").mkdir(parents=True, exist_ok=True)
            if not artifacts.exists():
                artifacts.symlink_to(DRIVE_OUTPUT / "artifacts", target_is_directory=True)
            if artifacts.resolve() != (DRIVE_OUTPUT / "artifacts").resolve():
                raise RuntimeError("Runtime already has local artifacts. Start a fresh runtime to enable Drive safely.")
        artifacts.mkdir(parents=True, exist_ok=True)
        print("Source:", SOURCE_SHA256, "\\nProject:", PROJECT, "\\nArtifacts:", artifacts.resolve())
        print("Bước tiếp theo tự chạy shell cài đặt → dữ liệu → A/B/repeat → evaluate → ONNX → ZIP.")
    ''').replace("__PAYLOAD__", base64.b64encode(payload).decode()).replace("__SHA256__", digest)
    execute = dedent('''\
        import json
        import os
        import signal
        import subprocess
        import shutil
        import zipfile
        from IPython.display import FileLink, display
        console = PROJECT / "ml/artifacts/colab-console.log"
        proc = None
        result = PROJECT / "smart-garden-ml-results.zip"
        if result.exists():
            result.replace(PROJECT / "smart-garden-ml-results.previous.zip")
        try:
            with console.open("a", encoding="utf-8") as log:
                proc = subprocess.Popen(["bash", "ml/run_all.sh"], cwd=PROJECT,
                    stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                    encoding="utf-8", errors="replace", start_new_session=True)
                for line in proc.stdout:
                    print(line, end="", flush=True)
                    log.write(line)
                    log.flush()
                code = proc.wait()
            if code:
                raise RuntimeError(f"Pipeline dừng với mã {code}. Xem log bên trên; chưa có nghiệm thu model.")
            status = json.loads((PROJECT / "ml/artifacts/pipeline_status.json").read_text())
            print("Trạng thái:", status)
        except KeyboardInterrupt:
            if proc and proc.poll() is None:
                os.killpg(proc.pid, signal.SIGTERM)
            print("Đã yêu cầu dừng. Run all lại để tiếp tục từ checkpoint cuối epoch.")
            raise
        finally:
            if SAVE_TO_DRIVE and result.exists():
                shutil.copy2(result, DRIVE_OUTPUT / result.name)
                print("Đã lưu ZIP trên Drive:", DRIVE_OUTPUT / result.name)
            if result.exists():
                from google.colab import files
                files.download(str(result))
                print("Gửi smart-garden-ml-results.zip về chat Task05 để kiểm tra kết quả và review.")
            else:
                diagnostics = PROJECT / "smart-garden-ml-setup-error.zip"
                with zipfile.ZipFile(diagnostics, "w", zipfile.ZIP_DEFLATED) as archive:
                    for path in (console, PROJECT / "source_manifest.json"):
                        if path.exists():
                            archive.write(path, path.relative_to(PROJECT))
                print("Chưa train xong. ZIP chẩn đoán cài đặt:", diagnostics)
                try:
                    from google.colab import files
                    files.download(str(diagnostics))
                except Exception as download_error:
                    print("Không tự tải ZIP được:", download_error)
                    display(FileLink(str(console)))
    ''')
    # The run cell is independently runnable after a kernel reset. Keep the exact
    # embedded source/manifest rather than guessing a folder from older notebooks.
    guard = (
        f'if (globals().get("SOURCE_SHA256") != {digest!r} or "PROJECT" not in globals() '
        'or "SAVE_TO_DRIVE" not in globals() '
        'or not (PROJECT / "ml/run_all.sh").is_file()):\n'
        f'    exec({bootstrap!r}, globals())\n'
        '# PIPELINE_EXECUTION\n'
    )
    execute = guard + execute
    def cell(kind, source, ident):
        item = dict(cell_type=kind, id=ident, metadata={}, source=source.splitlines(keepends=True))
        if kind == "code":
            item.update(execution_count=None, outputs=[])
        return item
    text = """# Smart Garden AR — Train A/B trên GPU, một lần Run all

1. **Runtime → Change runtime type → GPU** (T4 hoặc GPU đang có).
2. **Runtime → Run all**. Không upload repo/dataset, không cần token.
3. Chạy xong nhận **smart-garden-ml-results.zip**, gửi về chat Task05.

Mặc định không dùng Drive. Muốn giữ checkpoint khi VM bị xóa: đổi `SAVE_TO_DRIVE=True` ở cell đầu và cấp quyền khi Colab hỏi. Dữ liệu/weights tải public; có thể mất vài phút lúc cài đặt và tải2.2GB. Shell chạy A/B + A-repeat cùng seed, tối đa15epoch/lần, đánh giá2test, biểu đồ, ONNX/parity200ảnh/CPU100runs. Không giữ máy sống bằng thủ thuật.

Notebook tự chứa source và contract pinned, SHA256 kiểm trước giải nén; logic ML nằm trong script, notebook chỉ giải nén/gọi shell. Chạy lại cùng source tiếp tục checkpoint cuối epoch; mặc định không thay lịch/batch khi đổi GPU. Thời gian Colab phụ thuộc GPU/CPU được cấp, chưa được đo thực trong bản này.

**Chưa có kết quả train thật đi kèm.** Test tensor/smoke local không thay accuracy/release parity. Chạy xong vẫn cần review độc lập; không tự mở Task06. Không publish model/dataset ra public.
"""
    return dict(nbformat=4, nbformat_minor=5, metadata={"colab": {"name": "train_colab.ipynb"},
        "kernelspec": {"display_name": "Python 3", "language": "python", "name": "python3"},
        "language_info": {"name": "python"}, "accelerator": "GPU", "source_sha256": digest},
        cells=[cell("markdown", text, "intro"), cell("code", bootstrap, "bootstrap"), cell("code", execute, "run-all")])


if __name__ == "__main__":
    path = REPO / "ml/notebooks/train_colab.ipynb"
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(notebook(), ensure_ascii=False, indent=1), encoding="utf-8")
    print(path)
