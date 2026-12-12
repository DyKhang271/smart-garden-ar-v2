# Changelog

## 2026-12-12: mốc đất tạm, lux ước lượng

Shape không đổi. Firmware env `esp32dev_dht11_soil` gửi `soil_moisture_pct` theo mốc tạm (KHÔ 4095, ƯỚT 1500). App hiện `light_raw` dưới dạng lux ước lượng (`≈ 190 lux`), không dùng cho health hay cảnh báo. [ADR-012](../decisions/ADR-012-provisional-soil-ldr-lux.md).

## v2.0 — Firebase Realtime Database (2026-12-11)

CONTRACT CHANGE: thêm chế độ Firebase thay MQTT/REST/WebSocket ([ADR-011](../decisions/ADR-011-firebase-rtdb.md), [firebase-rtdb.md](firebase-rtdb.md)). Shape telemetry/ack/lệnh bơm giữ nguyên; thêm `server_ts`, `last_seen`, `requested_at` (ms giờ máy chủ). Auto-stop chuyển xuống firmware; health và cảnh báo tính trên điện thoại; tưới tự động không hỗ trợ ở chế độ này.

## 2026-12-11 — ánh sáng ADC

CONTRACT CHANGE: telemetry, summary/latest, WS reading và readings thêm trường tùy chọn `light_raw` (0–4095 hoặc null). `light_lux` giữ nguyên đơn vị. Thiết bị cũ không cần gửi `light_raw`. [ADR-010](../decisions/ADR-010-light-adc.md).

## v1.2 — cảnh báo môi trường cà chua (2026-10-25)

ADR-005: enum `alerts.kind` thêm `night_heat, cold, chill, humid, blight_risk, dry_air, soil_wet, low_light` (shape không đổi); ngưỡng từ `backend/app/kb/tomato_conditions.json`; ngừng tưới tự động khi đất ≥75 % (mặc định bật) và chính sách hoãn tưới tự động. Health index không đổi.

## v1.1 — làm rõ backend (2026-10-16)

ADR-003 định nghĩa online/all-null health, ACK receipt-time/ts0, terminal transition/device correlation, ran_s thực có thể vượt requested trong giới hạn30, OFF bypass và cooldown bảo thủ sau timeout. Không đổi shape payload; mở rộng semantic oracle và fixtures. Thêm schema health-response/alerts cho output trước đây chỉ mô tả bằng văn bản. OpenAPI generated chỉ tham khảo.

## v1 — khởi tạo (2026-10-16)

Hiện thực contract pipeline bằng schema Draft 2020-12, fixtures tổng hợp, 10 nhãn, 8 health vectors và validator semantic. Không đổi contract mạng.
