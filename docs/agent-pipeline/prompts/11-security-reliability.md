# Phase 11 — Bảo mật và độ tin cậy

> Phụ thuộc: Phase 10. Lane: Infra/Backend, có phối hợp với Firmware.
> Đầu vào: `AGENTS.md`, `docs/contracts/`, handoff Phase 02, 03, 04, 10.

## Vai trò
Bạn là kỹ sư bảo mật. Hệ thống điều khiển **thiết bị vật lý (máy bơm)** từ xa qua Internet, nên một lỗ hổng có thể gây hậu quả thật như ngập nước hay chập điện. Bạn rà soát, vá lỗi, và viết phần "Bảo mật & An toàn" cho báo cáo, kèm bằng chứng kiểm thử.

## Mục tiêu
1. Có mô hình mối đe dọa (threat model) ngắn, đúng trọng tâm.
2. MQTT có TLS, auth và ACL đã kiểm chứng. API có HTTPS (khi deploy), API key, rate limit.
3. Có bộ kiểm thử tấn công đơn giản, tự động chạy được, và mọi bài đều PASS.
4. Có sao lưu và khôi phục DB, đã thử khôi phục thật.

## KHÔNG làm
Không xây hệ thống người dùng, OAuth hay phân quyền nhiều vai trò. Ghi vào mục "Hướng phát triển".

## Các bước

### Bước 1 — Threat model `docs/report/security/threat-model.md`
- Sơ đồ luồng dữ liệu, đánh dấu các **ranh giới tin cậy**: Internet ↔ VPS, WiFi ↔ ESP32, app ↔ API.
- Bảng STRIDE rút gọn, 8–12 mối đe dọa đáng kể nhất. Mỗi dòng gồm: mối đe dọa, tài sản bị ảnh hưởng, khả năng xảy ra, tác động, biện pháp, trạng thái.
- Các mối đe dọa bắt buộc phải có:
  - Kẻ lạ publish lệnh bơm.
  - Thiết bị bị chiếm quyền rồi publish vào topic của thiết bị khác.
  - Nghe lén mật khẩu MQTT trên đường truyền.
  - Lộ API key vì nằm trong APK.
  - Dò quét Postgres hoặc model-server từ Internet.
  - Upload file độc hại vào `/diagnose`.
  - DoS bằng spam lệnh bơm.
  - Bơm chạy mãi khi mất mạng.

### Bước 2 — MQTT TLS
- Thêm `listener 8883` có `cafile`, `certfile`, `keyfile`. Khi deploy thì **chỉ mở cổng 8883**; cổng 1883 chỉ dùng trong mạng nội bộ docker.
- Chứng chỉ:
  - Có domain: dùng Let's Encrypt. Chứng chỉ có thể lấy từ Caddy ở Phase 12, hoặc dùng certbot.
  - Không có domain: tạo CA riêng bằng `infra/mosquitto/make-certs.sh` (OpenSSL), nhúng CA vào firmware.
- Firmware:
  - Dùng `WiFiClientSecure` với `setCACert`.
  - **Phải đồng bộ NTP trước khi kết nối TLS**, vì cần giờ đúng để kiểm tra hạn chứng chỉ.
  - Thêm cờ `MQTT_USE_TLS` trong `config.h`.
  - Ghi lại ảnh hưởng tới RAM và thời gian kết nối.
- Simulator và backend có tùy chọn TLS tương ứng.

### Bước 3 — Rà soát và vá Backend
- So sánh API key bằng `secrets.compare_digest`. Log **không** in API key hay mật khẩu.
- Rate limit: pump 6 lần mỗi phút cho mỗi cây (đã có từ Phase 04, kiểm tra lại), diagnose 10 lần mỗi phút cho mỗi IP, các route khác 120 lần mỗi phút cho mỗi IP.
- Upload:
  - Kiểm tra **magic bytes** (không tin `Content-Type`).
  - Mở ảnh bằng PIL có giới hạn `Image.MAX_IMAGE_PIXELS` để chặn decompression bomb.
  - Lưu bằng tên UUID, không bao giờ dùng tên file do người dùng gửi.
- CORS: tắt `*` khi deploy.
- Header bảo mật do Caddy thêm ở Phase 12: HSTS, `X-Content-Type-Options`.
- Container chạy bằng user non-root, đặt `read_only: true` ở những chỗ được, giới hạn `mem_limit`.
- Quét lỗ hổng dependency bằng `pip-audit` cho backend và model-server, `trivy image` cho image nếu có. Ghi kết quả và cách xử lý.

### Bước 4 — API key trong APK
- Thừa nhận trong báo cáo rằng key nằm trong APK có thể bị trích xuất, nên đây chỉ là rào cản cơ bản.
- Biện pháp vừa sức đồ án:
  - Key không hard-code trong source. Key được nhập ở màn Cài đặt hoặc bằng QR khi cài app.
  - Có thể đổi key bằng cách cập nhật `.env` rồi restart.
  - Giới hạn tác hại nhờ rate limit và quy tắc an toàn của firmware.
- Hướng phát triển: tài khoản người dùng với JWT, gắn thiết bị theo người dùng.

### Bước 5 — Kiểm thử tấn công tự động `scripts/security/`
Mỗi bài là một script pytest, chạy được bằng `make security-test`:
- `test_mqtt_anonymous_denied`
- `test_mqtt_wrong_password_denied`
- `test_mqtt_cross_device_publish_blocked`: `esp32-02` publish vào telemetry của `esp32-01`, backend không nhận.
- `test_mqtt_device_cannot_send_pump_cmd`: user thiết bị không publish được vào `cmd/pump` của thiết bị khác, hoặc của chính nó.
- `test_api_requires_key`, `test_ws_requires_key`
- `test_pump_rate_limited`, `test_pump_duration_over_max_rejected`
- `test_upload_not_image_rejected`, `test_upload_oversize_rejected`, `test_upload_decompression_bomb_rejected`
- `test_db_and_model_server_not_exposed`: chỉ chạy khi deploy, quét cổng 5432 và 8001 của VPS từ bên ngoài.
- Bài an toàn bơm khi mất mạng của firmware đã được kiểm ở E6 (Phase 10). Tham chiếu kết quả đó trong báo cáo.

### Bước 6 — Sao lưu và khôi phục
- `infra/backup/backup.sh`: chạy `pg_dump` dạng custom format, nén, xoay vòng giữ 7 bản, chạy bằng cron hằng ngày trên VPS.
- `infra/backup/restore.sh`.
- **Thử khôi phục thật** vào một DB tạm và so sánh số dòng của các bảng. Ghi kết quả vào handoff.

### Bước 7 — Độ tin cậy
- Đặt `restart: unless-stopped` cho mọi service. Healthcheck đã có.
- Log dạng JSON có xoay vòng (`logging: driver json-file, max-size, max-file`).
- Watchdog firmware (đã có): kiểm tra bằng cách cố tình treo vòng lặp trong một build thử, xác nhận chip tự reset. Ghi kết quả.

## Định nghĩa hoàn thành (DoD)
- [ ] `make security-test` PASS hết (trừ bài chỉ chạy khi deploy, sẽ chạy ở Phase 12).
- [ ] ESP32 kết nối được qua TLS 8883. Ghi lại thời gian kết nối và RAM còn trống, so với khi không dùng TLS.
- [ ] Có threat model với đủ các mối đe dọa bắt buộc.
- [ ] Đã thử khôi phục DB thành công.
- [ ] `pip-audit` không còn lỗ hổng mức High hoặc Critical, hoặc mỗi lỗ hổng còn lại có lý do được chấp nhận.

## Bàn giao
Tóm tắt các biện pháp đã áp dụng thành bảng ngắn cho báo cáo, và liệt kê những rủi ro còn lại được chấp nhận.
