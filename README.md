# Smart Garden AR v2

Bản làm lại theo từng task. Task 01 tạo contract và khung monorepo; trạng thái: **chờ review**.
Đọc `AGENTS.md`, `TASKS.md`, `docs/contracts/README.md` trước khi triển khai.
Unity/EasyAR trên Honor và asset cà chua V3 theo ADR-001/002; chưa import trong Task 01.

## Kiểm chứng

Yêu cầu Python 3.12 và Git LFS. Chạy `git lfs install` trên máy phát triển.

```sh
python -m pip install -r scripts/requirements.txt
python scripts/validate_contracts.py
python -m unittest discover -s scripts/tests -v
```

Có GNU Make: `make validate`, `make test`. Trên PowerShell có thể chạy Python trực tiếp.
`up`, `down`, `logs`, `sim`, `lint` hiện in TODO của phase phụ trách.
Schema Draft 2020-12, registry cục bộ không tải mạng, kiểm tra format và semantic.
Chạy validator từ bất kỳ working directory nào; đường dẫn được tính từ script.

`scripts/build_contract_assets.py` tái sinh schema, labels, vectors và fixtures **tổng hợp mới**.
Chỉ chạy khi chủ đích cập nhật tài sản contract; sẽ ghi đè fixtures hiện có.
Fixtures chẩn đoán/tri thức, model version và thời gian là giả lập; `dummy: true`, chưa train hay đo inference.
Nguồn advice `example.org` là placeholder cần Phase 06 thay bằng nguồn đã duyệt.
Không có backend/firmware/Unity/ML runtime, không chạy Docker và không thực hiện Task 02.
Không tạo báo cáo hoặc slide. Handoff: `docs/handoffs/PHASE-01.md`.
