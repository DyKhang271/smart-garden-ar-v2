# ADR-011 — Thay máy chủ riêng bằng Firebase Realtime Database

Ngày 11/12/2026.

## Bối cảnh

Phương án VPS (ADR-004, `infra/docker-compose.prod.yml`) cần một máy Linux chạy liên tục. Người dùng không có VPS miễn phí phù hợp và chọn Firebase. Chẩn đoán lá đã chạy trên điện thoại (`LocalLeafDiagnosis`), còn an toàn bơm vốn nằm trong firmware (`PumpController`). Vì vậy bỏ được backend mà không bỏ lớp an toàn nào.

## Quyết định

- ESP32 và ứng dụng cùng đọc/ghi Firebase Realtime Database qua REST HTTPS. Hai bên không cần chung mạng Wi-Fi.
- Xác thực bằng Firebase Auth email/mật khẩu: mỗi thiết bị một tài khoản `<device_id>@devices.smartgarden`, chủ vườn một tài khoản có UID trong `/owners`.
- Schema dữ liệu và luật truy cập: [`docs/contracts/firebase-rtdb.md`](../contracts/firebase-rtdb.md), [`firebase/database.rules.json`](../../firebase/database.rules.json).
- Payload telemetry, ack và lệnh bơm **giữ nguyên shape** của hợp đồng v1.x. Chỉ đổi đường truyền và thêm dấu giờ máy chủ.
- Chuyển trách nhiệm của backend:
  - Ngừng tưới khi đất ≥75 % (ADR-005): chuyển xuống firmware.
  - Chỉ số sức khỏe và cảnh báo môi trường: tính trên điện thoại bằng cùng công thức và ngưỡng (`tomato_conditions.json`).
  - Guard lệnh bơm: kiểm phía app như một lớp tiện dụng, firmware vẫn là nơi quyết định cuối cùng.
  - Tưới tự động (mặc định tắt): **không** chuyển. Muốn bật lại cần ADR riêng.
  - Marker cho cây mới: lấy từ bộ PNG sinh sẵn đóng gói trong app.
- Không lưu ảnh lá lên cloud. Chỉ lưu kết quả chẩn đoán, để dùng được gói Spark miễn phí (Cloud Storage cần gói Blaze).
- Backend, Compose và chế độ HTTP trong app được giữ lại để chạy LAN/so sánh, không xóa.

## Hệ quả

- Cảnh báo chỉ được đánh giá khi ứng dụng mở, không có thông báo đẩy khi app tắt.
- Lịch sử thưa hơn (5 phút/mẫu) để nằm trong hạn mức 1 GB / 10 GB tải mỗi tháng của gói Spark.
- Mất Internet quá ~6 s thì firmware coi như mất kết nối và tắt bơm, giống mất MQTT trước đây.
