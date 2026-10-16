# Phase 01 — Khởi tạo repo và hiện thực hóa hợp đồng

> **Chạy đầu tiên, một mình.** Mọi phase khác phụ thuộc vào phase này.
> Đầu vào: `AGENTS.md`, `docs/agent-pipeline/CONTRACTS.md`.

## Vai trò
Bạn là tech lead. Nhiệm vụ là dựng khung monorepo và biến hợp đồng dạng văn bản thành các file **kiểm tra được bằng máy**: JSON Schema, fixtures và script validate. Nhờ đó các nhóm Firmware, Backend, ML và Unity có thể làm song song mà vẫn khớp nhau.

## Mục tiêu
1. Repo có đúng cấu trúc như AGENTS.md §4, kèm `.gitignore`, `.gitattributes` và `Makefile`.
2. `docs/contracts/` có đủ README, schema, fixtures và `labels.json`.
3. `scripts/validate_contracts.py` chạy được và báo PASS.

## KHÔNG làm
Không viết code backend, firmware, Unity hay ML. Chỉ tạo khung thư mục, các file README giữ chỗ và hợp đồng.

## Các bước

### Bước 1 — Khung repo
- Tạo các thư mục theo AGENTS.md §4. Mỗi thư mục thành phần có một `README.md` ngắn (3–5 dòng) nói thư mục chứa gì và phase nào phụ trách.
- `.gitignore` gộp các mẫu cho Python, Node, PlatformIO (`.pio/`) và Unity (`Library/`, `Temp/`, `Obj/`, `Build/`, `Builds/`, `Logs/`, `UserSettings/`, `*.apk`, `*.aab`). Thêm các mục: `infra/.env`, `infra/mosquitto/passwd`, `firmware/include/secrets.h`, `ml/data/`, `ml/artifacts/checkpoints/`, `*.pt`, `*.pth`, `model-server/models/*.onnx`. **Không** ignore cả thư mục `ml/artifacts/`, vì kết quả, hình và `model_card.md` phải được commit để làm báo cáo. `model.onnx` trong `ml/artifacts/release/` đi qua Git LFS.
- `.gitattributes`: dùng Git LFS cho `*.fbx *.png *.jpg *.psd *.wav *.onnx` bên trong `unity/` và `ml/`. Ghi chú trong README rằng nhóm cần chạy `git lfs install`.
- `Makefile` với các target giữ chỗ: `up`, `down`, `logs`, `sim`, `test`, `lint`, `validate`. Target nào chưa có lệnh thật thì in ra "TODO (Phase NN)".
- Chép `docs/agent-pipeline/CONTRACTS.md` thành `docs/contracts/README.md`. Thêm một dòng ở đầu: "Nguồn sự thật — đổi phải có ADR".

### Bước 2 — JSON Schema (draft 2020-12) trong `docs/contracts/schemas/`
Tạo một schema cho mỗi payload, `additionalProperties: false` trừ khi có lý do rõ ràng:
- MQTT: `telemetry.json`, `status.json`, `pump_command.json`, `pump_ack.json`. Dùng `oneOf` hoặc `if/then` để ràng buộc trường theo `status` và `action`.
- REST: `plant_summary.json`, `plant_list.json`, `readings.json`, `pump_request.json`, `pump_accepted.json`, `pump_command_status.json`, `diagnosis.json`, `disease_kb_entry.json`, `error.json`.
- WebSocket: `ws_event.json` dùng `oneOf` theo `type`.
- Model server: `predict_response.json`, `model_info.json`, `preprocess.json`.
- Áp dụng đủ ràng buộc trong hợp đồng: regex định danh, khoảng giá trị, enum (`status`, `reason`, `stop_reason`, `state`, `severity`, `bucket`), `nullable` ở những chỗ hợp đồng cho phép null.
- Dùng `$ref` để tái sử dụng các kiểu chung trong `common.json`: `latest`, `health`, `top_k_item`, `iso_time`.

### Bước 3 — Fixtures trong `docs/contracts/fixtures/`
Đặt tên `<schema>.<tình huống>.json`. Tối thiểu cần có:
- `telemetry.normal`, `telemetry.dry`, `telemetry.sensor_null`, `telemetry.no_ntp`
- `status.online`, `status.lwt`
- `pump_command.on`, `pump_command.off`
- `pump_ack.accepted`, `pump_ack.rejected_cooldown`, `pump_ack.done_completed`, `pump_ack.done_mqtt_lost`
- `plant_list.demo`: 2 cây, một `healthy` và một `warning`. Các số liệu phải **khớp đúng công thức** health index.
- `plant_summary.offline` (`value: null`, `state: "unknown"`), `readings.24h_15m` (96 điểm, có thể sinh bằng script)
- `diagnosis.early_blight`, `diagnosis.uncertain`, `diagnosis.healthy`
- `ws_event.*`: mỗi `type` một file
- `predict_response.ok`, `model_info.v1`, `preprocess.default`
- `error.cooldown`, `error.device_offline`
- **Fixtures sai** đặt trong `fixtures/invalid/`, ít nhất 6 file (thiếu trường, sai enum, vượt khoảng, `duration_s = 31`, sai regex `device_id`…) để chứng minh schema bắt được lỗi.

Fixtures cũng là dữ liệu cho chế độ mock của Unity (Phase 07) và cho test của Backend, nên số liệu phải thực tế và nhất quán giữa các file: cùng `plant_id`, cùng `device_id`, thời gian hợp lý.

### Bước 4 — `docs/contracts/labels.json` và `docs/contracts/health_vectors.json`
- `labels.json` lấy đúng như hợp đồng §8.
- `health_vectors.json` chứa 8 test vector của §7 ở dạng máy đọc được (input, giờ địa phương, chẩn đoán gần nhất, output kỳ vọng). Backend (Phase 04) sẽ đọc file này trong test.

### Bước 5 — `scripts/validate_contracts.py`
- Dùng thư viện `jsonschema` (Draft 2020-12, có resolver cho `$ref` cục bộ).
- Kiểm tra mọi fixture hợp lệ phải PASS và mọi fixture trong `invalid/` phải FAIL.
- Tự xác định schema theo tiền tố tên file.
- In bảng kết quả. Exit code khác 0 nếu có bất kỳ sai lệch nào.
- Thêm `scripts/requirements.txt` và target `make validate`.

### Bước 6 — Tài liệu cho người
- `docs/contracts/CHANGELOG.md`: tạo mục `v1 — khởi tạo`.
- Cập nhật bảng trạng thái trong AGENTS.md §7.

## Định nghĩa hoàn thành (DoD)
- [ ] `python scripts/validate_contracts.py` có exit 0. Mọi fixture hợp lệ PASS, mọi fixture `invalid/` FAIL đúng như kỳ vọng.
- [ ] Health của các cây trong `plant_list.demo` khớp công thức. Ghi phép tính kiểm tra tay vào handoff.
- [ ] `git status` sạch. Không có file bí mật. `git lfs track` hiện đúng các mẫu.
- [ ] Mỗi thư mục thành phần có README giữ chỗ.
- [ ] Có handoff `docs/handoffs/PHASE-01.md`.

## Bàn giao
Viết handoff theo template. Mục 8 cần liệt kê fixtures nào dành cho phase nào: Unity dùng `plant_list.demo`, `readings.*`, `diagnosis.*`, `ws_event.*`; Backend dùng toàn bộ; Simulator dùng `telemetry.*`, `pump_ack.*`.
