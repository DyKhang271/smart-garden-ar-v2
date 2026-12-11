# Hợp đồng Firebase Realtime Database (v2.0, ADR-011)

Áp dụng cho chế độ Firebase. Giờ máy chủ (`{".sv":"timestamp"}`) là **mili giây** Unix. Các trường ISO giữ dạng UTC `Z` như hợp đồng v1.

## Cây dữ liệu

| Đường dẫn | Ai ghi | Nội dung |
|---|---|---|
| `/owners/{uid}` | quản trị (console) | `true` cho tài khoản chủ vườn |
| `/meta/next_plant` | chủ vườn | số nguyên ≥3: số thứ tự cây/marker tiếp theo. Ghi có điều kiện bằng ETag, không tái dùng |
| `/plants/{plant_id}` | chủ vườn | `name, species, device_id (null được), device_bound_at (ISO hoặc null), marker_id, map{x,y} 0–1, archived (bool), created_at (ISO)` |
| `/devices/{device_id}/latest` | thiết bị | telemetry v1 (`ts` giây hoặc null, `seq`, `soil_moisture_pct`, `soil_raw`, `temp_c`, `humidity_pct`, `light_lux`, `light_raw`?, `pump_on`, `fw`) + `server_ts` (ms) |
| `/devices/{device_id}/status` | thiết bị | `online, ip, rssi, fw` + `last_seen` (ms). Online khi `now − last_seen < 30 s` |
| `/history/{device_id}/{push_id}` | thiết bị (chỉ thêm), chủ vườn (chỉ xóa) | telemetry v1, `ts` = giờ máy chủ (ms). Mỗi 5 phút một mẫu. Tách khỏi `/devices` để luồng sự kiện của app không phải tải lịch sử |
| `/devices/{device_id}/cmd` | chủ vườn | `cmd_id` (UUIDv4), `action` `on`/`off`, `duration_s` 1–30 (chỉ khi `on`), `plant_id`, `requested_at` (ms) |
| `/devices/{device_id}/acks/{cmd_id}` | thiết bị | ack v1: `cmd_id, status, ts`, tùy chọn `reason, retry_after_s, ran_s, stop_reason`. Ghi đè theo tiến trình accepted → done |
| `/diagnoses/{plant_id}/{push_id}` | chủ vườn | `Diagnosis` v1 (không có ảnh), `created_at` ISO |

## Hành vi

- **Thiết bị:**
  - Mỗi 5 s ghi `latest` + `status`, mỗi 5 phút thêm một mẫu `history`.
  - Mỗi 2 s đọc `cmd` và bỏ qua `cmd_id` đã xử lý.
  - 3 lần đọc lỗi liên tiếp được coi là mất kết nối: tắt bơm theo `PumpController`.
- **Ứng dụng:**
  - Nghe `/devices` bằng luồng sự kiện (SSE) và đọc lại `/plants` khi mở/làm mới.
  - Một lệnh ON bị chặn khi thiết bị offline, khi lệnh trước chưa có ack cuối, hoặc trong 60 s nghỉ sau lần chạy trước. OFF luôn được gửi nếu thiết bị online.
  - Hết hạn ack: chưa có `accepted` sau 5 s, hoặc chưa `done` sau `duration_s + 10 s`, thì UI báo hết hạn chờ. App không tự gửi lại lệnh.
- **Health index và cảnh báo:** cùng công thức `health_vectors.json` và ngưỡng `tomato_conditions.json`, tính trên máy từ `latest` + `/history` từ `device_bound_at`. Cảnh báo không lưu trên cloud.
- **Auto-stop:** firmware tắt bơm khi `pump_on` và đất ≥75 %, ack `done` với `stop_reason: off_cmd` (giống lệnh OFF tự động của backend trước đây).
- **`stop_reason` khi mất cloud:** giữ giá trị `mqtt_lost` của enum v1 để tương thích; ở chế độ này nghĩa là mất kết nối Firebase.
