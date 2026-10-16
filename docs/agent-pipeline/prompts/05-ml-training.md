# Phase 05 — Huấn luyện và đánh giá model nhận diện bệnh lá

> Phụ thuộc: Phase 01 (`labels.json`, `preprocess.json` schema). Lane: ML. Có thể chạy song song với Phase 02–04.
> Đầu vào: `AGENTS.md`, `docs/contracts/` (§8), handoff Phase 01.

## Vai trò
Bạn là kỹ sư ML. Bạn viết pipeline **tái lập được** (cùng seed thì cùng kết quả), đánh giá **trung thực** cả trên dữ liệu thực tế chứ không chỉ trên tập test dễ, và xuất ra model ONNX cùng các file mô tả mà model server sẽ đọc.

## Vấn đề cốt lõi phải giải quyết và báo cáo
Ảnh trong PlantVillage chụp lá trên nền đồng màu trong phòng thí nghiệm. Model đạt gần 99% trên tập test của chính nó nhưng tụt mạnh khi gặp ảnh thật (**domain shift**). Phase này phải đo được mức tụt đó, giảm nó bằng augmentation và/hoặc dữ liệu PlantDoc, và báo cáo cả hai con số. Đây là điểm cộng lớn của đồ án, không phải điểm yếu cần giấu.

## Mục tiêu
1. Script chuẩn bị dữ liệu, train, đánh giá và export, chạy được cả trên máy local lẫn Colab hoặc Kaggle.
2. Bảng kết quả so sánh ít nhất 2 cấu hình, trên ít nhất 2 tập test.
3. Bộ artifact cho model server: `model.onnx`, `labels.json`, `preprocess.json`, `model_card.md`, `sample_predictions.json`.
4. Chọn `CONF_THRESHOLD` dựa trên dữ liệu, có giải thích.

## KHÔNG làm
Không làm YOLO hay object detection. Không chạy model trên điện thoại (ghi vào mục Đề xuất). Không phục vụ model qua HTTP, vì đó là việc của Phase 06.

## Các bước

### Bước 1 — Dữ liệu (cần con người tải về)
Ghi vào mục BLOCKED nếu chưa có dữ liệu:
- **PlantVillage**, bản color, lấy từ Kaggle hoặc mirror chính thức, giải nén vào `ml/data/raw/plantvillage/`.
- **PlantDoc** (repo GitHub `pratikkayal/PlantDoc-Dataset`), giải nén vào `ml/data/raw/plantdoc/`.
- Tùy chọn: **ảnh tự chụp** đặt ở `ml/data/raw/field/<label>/`. Nên có ≥ 30 ảnh lá khỏe từ cây thật của nhóm.
- Ghi nguồn và giấy phép của từng dataset vào `ml/DATASETS.md`.

`ml/prepare_data.py`:
- Lọc 10 lớp cà chua và map tên thư mục gốc sang nhãn chuẩn trong `docs/contracts/labels.json` qua `ml/label_map.json`. **Tự kiểm tra tên thư mục thực tế** trong dataset, không đoán.
- Loại ảnh gần trùng bằng perceptual hash (`imagehash`, ngưỡng Hamming ≤ 4) **trước khi chia tập**, để giảm rò rỉ giữa train và test.
- Chia train/val/test theo tỉ lệ 70/15/15, stratified, seed 42. Ghi danh sách file vào `ml/data/splits/*.csv`.
- Map PlantDoc sang nhãn chuẩn bằng bảng `ml/plantdoc_map.json`. Lớp nào không có tương ứng (ví dụ target spot) thì ghi rõ và loại khỏi đánh giá PlantDoc. Tách PlantDoc thành `plantdoc_train` và `plantdoc_test` theo split gốc của repo nếu có.
- In bảng số ảnh theo từng lớp và từng tập, lưu vào `ml/artifacts/data_stats.md`.

### Bước 2 — Train `ml/train.py`
- Cấu hình bằng YAML trong `ml/configs/*.yaml`. Ghi seed cho `torch`, `numpy`, `random`. Log ra CSV và TensorBoard (tùy chọn).
- Backbone: `torchvision.models.mobilenet_v3_large` với trọng số pretrained ImageNet, thay lớp classifier cuối bằng 10 lớp.
- Lịch train:
  - 3 epoch đầu chỉ train phần head.
  - Sau đó fine-tune toàn bộ với AdamW và cosine schedule, label smoothing 0.1, AMP nếu có GPU.
  - Early stopping theo **macro-F1 trên tập val**.
- Tiền xử lý khi suy luận phải **đúng** hợp đồng §8 (resize 256 → center crop 224 → normalize ImageNet).
- Các cấu hình cần so sánh:
  - **A — baseline**: augmentation nhẹ (flip, RandomResizedCrop với scale 0.8–1).
  - **B — robust**: augmentation mạnh (RandomResizedCrop với scale 0.4–1, xoay ±25°, ColorJitter, GaussianBlur, RandomErasing). Thêm tùy chọn **thay nền**: tách lá bằng ngưỡng màu đơn giản rồi dán lên ảnh nền ngẫu nhiên như đất, gạch, tay người.
  - **C — tùy chọn**: B cộng thêm `plantdoc_train` vào tập train.
- Notebook `ml/notebooks/train_colab.ipynb` chỉ là lớp vỏ mỏng: mount Drive, `pip install`, gọi các script. **Không** viết logic train trong notebook.

### Bước 3 — Đánh giá `ml/evaluate.py`
Với **mỗi** cấu hình, đánh giá trên mỗi tập `pv_test`, `plantdoc_test` và `field` (nếu có), xuất:
- Accuracy, macro-F1, F1 theo từng lớp.
- Confusion matrix dạng PNG.
- Đường cong **coverage–accuracy** theo ngưỡng confidence: tỉ lệ ảnh được chấp nhận so với độ chính xác trên phần được chấp nhận.
- Độ trễ suy luận CPU (batch 1, trung vị của 100 lần chạy) cho cả PyTorch và ONNX Runtime.

Tổng hợp vào `ml/artifacts/results.md` với một bảng chính:

| Cấu hình | PV-test Acc | PV-test F1 | PlantDoc Acc | PlantDoc F1 | Field Acc | CPU ms |
|---|---|---|---|---|---|---|

Chọn `CONF_THRESHOLD` từ đường coverage–accuracy trên `plantdoc_test`, ví dụ ngưỡng thấp nhất cho accuracy ≥ 85% trên phần được chấp nhận. Ghi lý do chọn.

Tùy chọn cho báo cáo:
- Grad-CAM cho 6 ảnh (3 đúng, 3 sai) lưu ở `ml/artifacts/gradcam/`.
- Lượng tử hóa INT8 động bằng ONNX Runtime, so sánh kích thước, độ trễ và accuracy.

### Bước 4 — Export `ml/export_onnx.py`
- Export cấu hình tốt nhất trên **PlantDoc** (không phải trên PV) ra ONNX opset 17, batch động, tên input `input`, output `logits`.
- **Kiểm tra parity:** chạy 200 ảnh qua cả PyTorch và ONNX Runtime. Yêu cầu argmax khớp 100% và sai lệch tuyệt đối tối đa của softmax nhỏ hơn 1e-4.
- Xuất các file sau vào `ml/artifacts/release/`:
  - `model.onnx` kèm SHA256.
  - `labels.json`: thứ tự đúng output của model. Nếu khác `docs/contracts/labels.json` thì phải đi theo quy trình đổi hợp đồng.
  - `preprocess.json`: validate được với schema.
  - `model_card.md`: dữ liệu, cấu hình, kết quả, giới hạn, ngưỡng đã chọn, `model_version` dạng `mnv3l-v1-YYYYMMDD`.
  - `sample_predictions.json`: 20 ảnh mẫu kèm top-3 xác suất. Phase 06 dùng file này làm test parity. Copy 20 ảnh này vào `ml/artifacts/release/samples/`.
- Không commit `model.onnx` vào git thường. Dùng LFS hoặc đính kèm GitHub Release, ghi rõ chọn cách nào.

## Định nghĩa hoàn thành (DoD)
- [ ] Bảng kết quả có ít nhất cấu hình A và B, trên `pv_test` và `plantdoc_test`, với số thật lấy từ lần chạy thật.
- [ ] Có confusion matrix và đường coverage–accuracy dạng PNG.
- [ ] Parity giữa ONNX và PyTorch đạt yêu cầu. In kết quả vào handoff.
- [ ] Đủ bộ artifact release. `preprocess.json` validate được với schema.
- [ ] Chạy lại `train.py` với cùng seed cho metric lệch không quá 1 điểm phần trăm, **hoặc** giải thích được nguồn gây sai khác (thuật toán nondeterministic của cuDNN).
- [ ] **Không có con số nào trong báo cáo hay handoff được bịa ra.** Nếu chưa train được (ví dụ chưa có GPU), phase ở trạng thái 🟥 với hướng dẫn chạy trên Colab từng bước.

## Bàn giao
Ghi `model_version`, ngưỡng đã chọn, đường dẫn artifact, và 3 nhận xét chính về domain shift. Phase 13 sẽ dùng những nhận xét này cho phần "Thực nghiệm" của báo cáo.
