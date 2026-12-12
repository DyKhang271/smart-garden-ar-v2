# Hợp đồng Firebase Realtime Database (v2.1, ADR-011 và ADR-013)

Áp dụng cho chế độ Firebase. Giờ máy chủ (`{".sv":"timestamp"}`) là **mili giây** Unix. Các trường ISO giữ dạng UTC `Z` như hợp đồng v1.

## Mạch và kênh

Từ Android 0.7.36 và firmware 1.1.0, `device_id` trong Firebase là **kênh**. Mạch `esp32-01` đăng nhập bằng tài khoản vật lý duy nhất, ghi được kênh 1 `esp32-01` và tùy cấu hình thêm `esp32-01-ch2`, `esp32-01-ch3`. Không có hậu tố `-ch1`. Cùng quy tắc cho mạch khác có ít nhất hai chữ số. Luật giới hạn tài khoản theo mã mạch và hậu tố. Firmware quyết định số kênh đã nối.

Mỗi kênh có đầu đo đất, trạng thái bơm, lệnh, xác nhận và lịch sử riêng. Nhiệt độ, độ ẩm không khí và ánh sáng lấy cùng một lượt đo. Nếu ngừng phát một kênh, bản ghi cũ vẫn còn trên máy chủ và có thể hiện trực tuyến tối đa 30 giây.

Khi tìm kênh, app đọc lại `/devices` và `/bindings`. Trước khi ghép, app kiểm tra lại liên kết, trạng thái trực tuyến, độ mới của `last_seen`, `server_ts` (dưới 30 giây), `soil_raw` nguyên trong 0–4095 và bơm đã dừng. Số 0 là mẫu hợp lệ. Không suy ra chắc chắn đầu đo còn cắm từ ADC. Luật kiểm tra thêm độ mới và giới hạn ADC cho kênh 2, 3 khi ghép mới hoặc bật tưới. Lệnh dừng được phép khi số đo cũ. Mật khẩu Wi-Fi và mã riêng của mạch không thuộc cây Firebase.

## Cây dữ liệu

| Đường dẫn | Ai ghi | Nội dung |
|---|---|---|
| `/owners/{uid}` | quản trị (console) | `true` cho tài khoản chủ vườn |
| `/meta/next_plant` | chủ vườn | số nguyên ≥3: số thứ tự cây/marker tiếp theo. Ghi có điều kiện bằng ETag, không tái dùng |
| `/plants/{plant_id}` | chủ vườn | `name` từ 1 đến 80 ký tự, `species, device_id` (có thể trống), `device_bound_at` (ISO), `marker_id, map{x,y}` từ 0 đến 1, `archived, created_at, revision` |
| `/bindings/{device_id}` | chủ vườn | Mã cây đang dùng kênh. Mỗi kênh chỉ giữ một mã. Khi gỡ hoặc lưu trữ cây, xóa liên kết trong cùng lần ghi. |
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
  - Từ 0.7.33, một lệnh `PATCH` ở gốc ghi đồng thời hồ sơ cây và các liên kết thiết bị liên quan. Cây mới có `revision = 1`. Mỗi lần sửa tăng một đơn vị, hồ sơ cũ chưa có số phiên bản được xem là 1. Nếu hai máy cùng cập nhật, máy lưu sau phải tải lại hồ sơ.
  - Firebase chặn gỡ thiết bị và lưu trữ cây khi số đo báo bơm đang chạy hoặc lệnh gần nhất chưa có xác nhận kết thúc đúng mã. Chỉ `done` hoặc `rejected` của lệnh bật xác nhận lệnh đã kết thúc. Lệnh dừng bị từ chối vẫn cần kiểm tra lại.
  - App chặn bật khi kênh ngoại tuyến. Luật chặn bật khi lệnh trước chưa kết thúc. Firmware giữ 60 giây nghỉ cho từng kênh. Gửi lệnh dừng không đồng nghĩa bơm đã dừng, cần xác nhận từ mạch.
  - Hết hạn ack: chưa có `accepted` sau 5 s, hoặc chưa `done` sau `duration_s + 10 s`, thì UI báo hết hạn chờ. App không tự gửi lại lệnh.
- **Điểm sức khỏe** dùng công thức trong `health_vectors.json`. Nếu có kết quả bệnh đủ tin cậy trong 24 giờ qua, điểm tối đa là 60/100. Kết quả khỏe hoặc chưa chắc chắn sau đó vẫn hiển thị trong lịch sử. Khi cần, app truy vấn thêm ngoài năm kết quả gần nhất để kiểm tra mốc 24 giờ.
- **Biểu đồ và cảnh báo** dùng dữ liệu từ lúc ghép thiết bị. Biểu đồ giữ đúng các khoảng 15 phút trên trục 24 giờ. Khoảng thiếu dữ liệu để trống. Cảnh báo tính trên máy theo `tomato_conditions.json`.
- **Auto-stop:** firmware tắt bơm khi `pump_on` và đất ≥75 %, ack `done` với `stop_reason: off_cmd` (giống lệnh OFF tự động của backend trước đây).
- **`stop_reason` khi mất cloud:** giữ giá trị `mqtt_lost` của enum v1 để tương thích; ở chế độ này nghĩa là mất kết nối Firebase.
