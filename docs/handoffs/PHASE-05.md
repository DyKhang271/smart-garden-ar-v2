# Handoff — Phase05: điểm dừng theo yêu cầu người dùng

- Ngày: 16/10/2026. Người dùng chuẩn bị tắt máy và yêu cầu tìm điểm dừng.
- Trạng thái: TẠM DỪNG, CHƯA HOÀN THÀNH, CHƯA NGHIỆM THU. Không mở06.
- Snapshot: xem commit chứa file handoff này bằng git log -1. Không cập nhật AGENTS/TASKS/task-threads hoặc review do quản lý giữ.

## Đã lưu
- Pipeline Python mới: download/prepare/train/evaluate/export/run_pipeline, configs A/B, run_all.sh và14 regression tests.
- Đã tải18160ảnh PV color và746ảnh PlantDoc. PV SHA256 kiểm với archive pinned; PlantDoc đối chiếu từng git blob. Nguồn/license/revision/hash và ánh xạ tên gốc trong provenance.json/plantdoc_files.json.
- Dedup toàn cục pHash≤4, gộp cùng PV leaf_id; quarantine nhóm xung đột nhãn; PV stratified70/15/15seed42; giữ membership PlantDoc gốc. Xem data_stats.md/data_audit.json.
- Benchmark laptop RTX3050Laptop4GB, torch2.7.1+cu118: A81.56s/epoch, B140.84s/epoch ước tính theo12712ảnh trước dedup, batch24, workers0. 40steps đo end-to-end mỗi cấu hình sau warmup, ảnh PV thật nhưng random weights; KHÔNG phải accuracy/train/eval05.
- Ước tính gửi người dùng: cả A/B15epoch và A-repeat +eval/export khoảng1.5–2.5giờ, chưa tính download; phép đo ngắn, không bảo đảm nhiệt/điện khi chạy dài.
- 14tests PASS, 1deprecation warning ONNX exporter. Test ONNX dùng random weights/tensor synthetic trong tmp, KHÔNG thay parity200ảnh model release.
- Logs thật: ml/artifacts/logs/local-*.txt. Không train đầy đủ, không có release model/accuracy thật, không số liệu giả.

## R6 — sửa trong lượt triển khai, chờ review
- Tái hiện thật luồng tải thô đầu tiên: OSError22 tên chứa query trên Windows (local-plantdoc-download.txt).
- Download hiện tại dùng SHA256 toàn bộ upstream path làm basename an toàn, giữ train/test và folder class; manifest nguồn→local+git blobSHA1+SHA256. Không xóa query để tránh collision, không skip ảnh lỗi.
- Test query/ký tự cấm/reserved/collision/membership PASS trong14tests; đã download lại đủ746ảnh và kiểm hash. Reviewer chưa đóngR6. Không tự sửa review.

## Việc tiếp tục đầu tiên
1. Đọc lại hướng dẫn/contract và handoff này; không chạy full train laptop vì người dùng muốn mang lên Colab.
2. Hoàn thiện notebook ml/notebooks/train_colab.ipynb TỰ CHỨA source (embedded ZIP), upload một file rồi Run all. Hiện CHƯA tạo notebook. run_all.sh/run_pipeline.py là bản nháp đã lưu, CHƯA chạy end-to-end trên Colab.
3. Soát lint ở local-lint.txt và sửa; kiểm training/resume với fixture nhỏ tách khỏi artifact thật; soát source export/modelcard/packaging. Không coi14tests là chứng minh toàn pipeline.
4. Cần sửa rõ trước phát hành: train.py resume-completed hiện chỉ đối chiếu config, cần kiểm cả identity split; package output cần bao gồm configs/requirements/contracts/provenance và README; download cần phục hồi cache corrupt; đảm bảo notebook có checkpoint Drive tùy chọn, không tự dùng tài khoản.
5. Chạy lại download/prepare sau bản cuối để tất cả manifest/splits khớp. Dữ liệu raw/cache/splits ở ml/data (gitignored), còn trên máy này.
6. Tạo notebook hoàn chỉnh + hướng dẫn ngắn, kiểm static/bootstrap/smoke rồi giao người dùng. Không claim đã kiểm Colab khi chưa chạy thực.
7. Khi người dùng mang kết quả Colab về mới kiểm trainA/B+rerun, eval2test, threshold,CPU100runs,ONNX17/parity200ảnh argmax100%/softmax<1e-4,release20samples+SHA; cập nhật handoff và dừng chờ reviewer05.

## DoD05
Tất cả DoD train/eval/reproducibility/parity/release: CHƯA ĐẠT, CHỜ CHẠY THẬT. Các PNG confusion/coverage và results.md chưa sinh vì chưa train. Field chưa có. Không coi thiếuGPU là blocker (máy cóGPU); đây là điểm dừng do người dùng yêu cầu.

## CONTRACT CHANGE
Không có. Không sửa bản cũ, firmware/Unity/06, không thao tác Docker/phần cứng, không push/public release hoặc làm báo cáo/PPT.
