# Train model trên Colab — Task05

**Bản được dùng từ sau lỗi Matplotlib: `ml/notebooks/train_colab_native.ipynb`.** Mở bằng **Colab → File → Upload notebook**, chọn **GPU → Runtime → Run all**. Các cell chứa trực tiếp mã dữ liệu/trainA/trainB/A-repeat/evaluate/export; không tạo venv, không gọi shell/script `.py`, không chạy pytest trong đường train. Không cần upload repo/dataset hoặc token. Đây là thay đổi theo yêu cầu trực tiếp của người dùng, ưu tiên hơn template notebook chỉ làm wrapper.

Notebook native đặt `MPLBACKEND=Agg` trước import, dùng PyTorch/torchvision/NumPy/Pillow sẵn có của Colab và chỉ cài package còn thiếu; không ép hạ cấp kernel. Phiên bản thực được lưu trong `native_identity.json`, code cell definitions/asset trong ZIP kết quả. Native dùng `num_workers=0` để tránh lỗi pickle/multiprocessing với class định nghĩa trong notebook. Train vẫn ImageNetMobileNetV3-Large, head3epoch rồifine12, AdamW/cosine/smoothing.1/AMP/seed42/earlystop; giữ contracts và kiểm resume.

Có thể upload native notebook và Run all trong phiên đang mở sau lỗi, không cần xóa phiên/dữ liệu cũ. Native nhận cache raw/download ở thư mục notebook cũ trong VM và kiểm lại hash; tạo splits/artifacts/checkpoint riêng theo native-id. Không tự lấy metrics hoặc checkpoint của source khác. Mặc định ZIP tải về máy, SAVE_TO_DRIVE=True là tùy chọn cần cấp quyền, đường `MyDrive/SmartGardenAR/phase05-native/<native-id>/`. Khi chạy lại cùng native notebook, checkpoint cuối epoch được dùng tiếp. Gửi `smart-garden-ml-results.zip` về chat05; còn chờ train/eval thật và review.

Tái tạo bản native: `python ml/build_native_colab.py`. Các cell logic hiển thị được sinh từ cùng nguồn canonical bằng AST, bỏ CLI/import nội bộ và đổi main thành hàm nhận tham số trực tiếp. Các phép đổi ghi rõ trong generator; không chạy nguồn bằng `exec` hoặc subprocess ở notebook. Cài dependency chỉ dùng pip của kernel với các gói chưa có.

## Bản shell cũ (giữ để tham khảo và regression)

`ml/notebooks/train_colab.ipynb` là bản wrapper cũ, đã sửa ensurepip/PROJECT/backend nhưng người dùng đã yêu cầu chuyển sang bản native bên trên. Các ghi chú môi trường riêng bên dưới chỉ áp dụng cho wrapper.

Notebook tự cài môi trường Python riêng, tải dữ liệu pinned, kiểm hash, dedup/split, chạy A/B và A-repeat cùng seed, evaluate PV/PlantDoc, export ONNX17, parity200ảnh, đoCPU100runs và đóng gói `smart-garden-ml-results.zip` để tải về. Log epoch hiện trực tiếp; nếu lỗi thì dừng và vẫn cố đóng gói log/checkpoint có sẵn. Trình duyệt có thể yêu cầu cho phép download.

**Sửa lỗi Colab `ensurepip` (R7):** dùng notebook mới được tạo sau bản sửa này. Script tạo venv không kèm pip (`with_pip=False`, tương đương `--without-pip`), rồi pip của runtime dùng `--python <venv-python>` cài pip25.0.1 vào đúng venv; không sửa package của kernel, không gọi ensurepip và không cần apt/sudo/restart. Runtime cần pip>=22.3. Nếu notebook cũ dừng ngay bước tạo môi trường: giữ phiên GPU hiện tại, upload notebook mới rồi Run all. Source mới được giải nén vào thư mục theo hash mới, không vá script cũ hoặc sửa manifest để che thay đổi. Lỗi này xảy ra trước train nên chưa có checkpoint train để mất. Có thể chọn SAVE_TO_DRIVE=True trước Run all nếu cần giữ kết quả qua Drive.

**Lưu qua Google Drive (tùy chọn):** đổi `SAVE_TO_DRIVE = True` trong cell đầu trước Run all. Colab sẽ hỏi quyền truy cập Drive một lần. Artifact/checkpoint lưu trong `MyDrive/SmartGardenAR/phase05/<source-id>/artifacts`; dữ liệu raw và môi trường ở đĩa local runtime để giảm I/O. Run all lại trên cùng source-id sẽ tiếp tục từ cuối epoch đã lưu. Giữ mặc định False thì checkpoint chỉ tồn tại trong VM hiện tại; VM bị xóa sẽ mất checkpoint nếu chưa tải ZIP. Khác phiên bản source dùng thư mục khác để tránh nối nhầm model.

Nếu chạy lại: không thay configs/splits của run đã có. Resume kiểm cả config, hash splits và hash best-checkpoint; nếu không khớp phải dùng run mới. Chỉ load checkpoint do pipeline này tạo, không load file `.pt` không rõ nguồn.

Gửi `smart-garden-ml-results.zip` về chat Task05 để kiểm kết quả thật và review; notebook chạy xong không tự nghiệm thu Phase05 hoặc mở06. Kiểm runtime trạng thái `COMPLETED_NEEDS_INDEPENDENT_REVIEW` trong `pipeline_status.json`. Chưa có kết quả train thật đi kèm bản notebook này.

## Chạy local khi cần

```powershell
$env:PYTHONUTF8='1'
$env:TORCH_HOME=(Join-Path (Get-Location) 'ml/data/torch-cache')
python -m venv --system-site-packages ml/.venv
ml/.venv/Scripts/python -m pip install -r ml/requirements.txt
ml/.venv/Scripts/python -m pytest ml/tests -q
ml/.venv/Scripts/python ml/run_pipeline.py
```

Lệnh cuối train đầy đủ; không chạy khi chỉ muốn kiểm notebook. Shell Linux tương đương: `bash ml/run_all.sh`. Python3.10–3.13; PyTorch2.7.1/torchvision0.22.1, CUDA12.6 wheel trong shell (local đã có cu118 tương thích cùng API). Không đổi môi trường notebook kernel để tránh bắt restart. File source trong ZIP có manifest SHA256, newlineLF cho shell Linux.

Cấu hình A: crop0.8–1+flip. B: crop0.4–1, rotation25°, jitter, blur, erasing. Cả hai dùng ImageNetV1, head3epoch rồi fine-tune tối đa12epoch, AdamW, cosine, label smoothing0.1, AMP GPU, earlystop macro-F1val patience4. Batch24 để dùng được cả laptop4GB; không tự tăng theo tên GPU. Background replacement tùy chọn chỉ bật khi có ảnh nền thật và `background_dir`.

Chọn best A/B theo PlantDoc-test macro-F1; threshold thấp nhất đạt85% accepted accuracy trên ít nhất10ảnh, nếu không có giữ fallback0.6 và ghi rõ chưa đạt. Vì test được dùng chọn cấu hình/ngưỡng theo prompt, score PlantDoc có selection bias, chưa phải đánh giá độc lập sau tune. Không có field giữ N/A. CPU inference không gồm decode/transform/network.

Laptop RTX3050 4GB đo ngắn trước dedup khoảng81.6s/epoch A,140.8s/epoch B, workers0; toàn quy trình ước tính1.5–2.5giờ chưa tính tải. Không suy từ phép đo này thành thời gian bảo đảm trên Colab; GPU/CPU/runtime và số ảnh sau dedup khác nhau.

Tái tạo notebook sau khi sửa source: `python ml/build_colab.py`. Notebook là wrapper mỏng; logic train/eval/export nằm trong các script nhúng nguyên bản. Nguồn/license: [DATASETS.md](DATASETS.md). Chỉ commit ONNX/PNG/JPG bằng GitLFS, không push/release public.
