# Model card — mnv3l-v1-20261016

MobileNetV3-Large ImageNet V1 → 10 nhãn theo contract. Chọn cấu hình **A** theo macro-F1 PlantDoc-test.
Ngày chạy: 2026-10-16T20:21:00.415625+07:00.

## Dữ liệu và tái lập
PlantVillage color CC-BY-SA-3.0; PlantDoc CC-BY-4.0 theo LICENSE.txt upstream, ảnh thu thập từ internet nên cần kiểm quyền ảnh trước phân phối công khai.
Revision, SHA256 archive/blob và ánh xạ tên nguồn trong provenance.json/plantdoc_files.json.
Dedup pHash Hamming≤4 toàn cục trước split; cùng leaf_id PV gộp; nhóm xung đột nhãn loại hết.
PV stratified 70/15/15 seed42; PlantDoc giữ train/test gốc sau dedup, không đưa test vào train.
Nhãn không có support PlantDoc bị loại khỏi mẫu số macro-F1; dự đoán vào lớp không support vẫn bị tính sai.
Infer PIL RGB, bilinear Resize(short edge256) → CenterCrop224 → float32/255 → normalize ImageNet, NCHW.

## Kết quả thật từ lần chạy
PV-test accuracy=0.989518; macro-F1=0.983405; n=1431.
PlantDoc-test accuracy=0.352941; macro-F1=0.240120; n=68.
CONF_THRESHOLD=0.6; đạt mục tiêu85% trên ít nhất10ảnh: False.
Ngưỡng và cấu hình được chọn trên PlantDoc-test theo yêu cầu phase05; đây là kết quả thăm dò có selection bias, không phải đánh giá cuối độc lập.
Parity200ảnh: argmax 200/200; softmax max abs=6.82473183e-06.
CPU batch1, 1thread, 10warmups+100runs: {"pytorch": {"median_ms": 24.008112000046822, "p95_ms": 25.195908199975747, "runs": 100}, "onnxruntime": {"median_ms": 8.830918000057864, "p95_ms": 9.211675700271371, "runs": 100}}.

## Giới hạn
Không có ảnh field từ cây thật của nhóm; chưa đo accuracy trên Honor hoặc nông trại.
Domain shift, ít mẫu PlantDoc, nhãn thiếu và confidence chưa calibration có thể gây đoán sai tự tin.
Không dùng kết quả này để tự động phun thuốc. Unknown/uncertain và lời khuyên do backend phase06 áp dụng.
Model infer ở server, không đổi Unity/EasyAR Android.

## Artifact
ONNX opset17, dynamic batch, input `input` [N,3,224,224], output logits [N,10]. SHA256 `e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2`.
Git LFS local cho ONNX/PNG/JPG; không push/release public. Sample20ảnh được ghi nguồn/hash trong sample_predictions.json.
