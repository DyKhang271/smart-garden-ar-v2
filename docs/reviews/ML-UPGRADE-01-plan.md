# ML upgrade01 — ứng viên riêng, không đổi model đang phục vụ

Ngày18/10/2026. User yêu cầu cải thiện độ đúng của model trong khi08 tiếp tục build, xác nhận trước mắt dùng dữ liệu công khai, chưa có ảnh thực địa có nhãn riêng. Đây là mở rộng ML05 được user cho phép riêng; không chuyển manager.current_phase khỏi08 và không bỏ cổng review08.

## Baseline và nguyên nhân cần kiểm

Release mnv3l-v1-20261016 SHA e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2 giữ nguyên. PV-test1431ảnh accuracy98,95%/macroF1.9834; PlantDoc-test68ảnh24đúng35,29%/macroF1.2401. Cả configsA/B có plantdoc_train:false; train.py earlystop theo pv_val. Đây là giả thuyết về lệch miền, không chứng minh chỉ bật thêm dữ liệu là tăng chất lượng.

## Phạm vi ứng viên

- Implementer05 chuẩn bị notebook native Colab và source/config/provenance trong ml/experiments/upgrade01/, không sửa release/configA-B/notebook đã nghiệm thu hoặc backend/Unity/infra.
- Ưu tiên MobileNetV3-Large/10labels/input224/ONNXlogitsN10 tương thích để tập trung dữ liệu và fine-tuning; nếu đề xuất kiến trúc khác cần lý do/chi phí/ADR trước khi tích hợp.
- Dùng nguồn công khai có provenance/license. Tận dụng PlantDoc-train hợp lệ; kiểm nhãn, trùng SHA/pHash/nhóm lá và xung đột trước split. Group-disjoint train/validation trên miền ảnh thực tế; bảo vệ PlantDoc-test gốc và PV-test, không train trên test. Có thể giữ thêm blind holdout từ nguồn chưa dùng nếu đủ mẫu, ghi support từng lớp. Không giả đủ10nhãn khi nguồn thiếu target_spot.
- So sánh baseline và một số ít ứng viên đã định trước: data-mix/domain/class sampling, augmentation phù hợp, fine-tune LR/stages. Chọn hyperparameter/checkpoint/temperature/ngưỡng bằng validation, khóa trước test; không tiếp tục tune theo test. PlantDoc-test cũ đã dùng chọn model/ngưỡng05 nên kết quả trên đó vẫn có selection bias, không gọi là đánh giá độc lập mới.
- Notebook codecell trực tiếp, không wrapper .py/venv; num_workers0, checkpoint/resume/sourceID/Drive tùy chọn, ZIP candidate riêng. Tái dùng raw read-only; outputs/checkpoints riêng. Không fulltrain GPU/CPU local cạnh Unity hoặc chạy inference/service/probe chung.

## Cổng bằng chứng

Trước tiên chỉ nghiệm thu code/notebook và smoke nhỏ có nhãn SMOKE_NOT_RELEASE. Người dùng chạy Colab GPU thật rồi gửi ZIP; số đo mới phải có source/env/splits/checkpoint hashes, accuracy/macroF1/perclass/confusion/misclassified examples, support, coverage-vs-accuracy/ngưỡng-calibration validation, PV regression, latency CPU và parityONNX. Đối chiếu baseline trên đúng ảnh/preprocess. Không hứa85–90% thực địa, không làm đẹp số bằng lọc test hoặc chỉ tăng ngưỡng để giảm coverage.

Ứng viên chỉ được xem xét thay release khi cải thiện miền thực tế có bằng chứng, không hồi quy không chấp nhận ở lớp quan trọng/PV, uncertain và API/labels/preprocess đúng; review độc lập và kiểm model-server/backend tương thích khi08 đã trả quyền shared probes. Trước đó không thay model/config threshold/service/mount đang chạy. Giữ baseline làm rollback. N1/N2 vẫn áp dụng đến khi có chứng cứ mới.

## Phối hợp và vệ sinh

08 sở hữu Unity/build/ADB/network/profiler.05 chỉ sửa ml/experiments/upgrade01/ và tài liệu trong đó; không chỉnh quản lý, không commit/stage trong lúc08 đang thao tácGit, không package/cache/dataset bản sao thừa. Giữ nguồn/license/raw/splits/models/credentials/volume, không khôi phục bản cũ đã xóa. Manager review bằng đọc source/notebook/pure checks; không tự sửa ứng viên để PASS. Không mở chat mới/merge/push/deploy/report/PPT.
