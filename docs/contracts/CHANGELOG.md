# Changelog

## 2026-12-11 — ánh sáng ADC

CONTRACT CHANGE: telemetry, summary/latest, WS reading và readings thêm trường tùy chọn `light_raw` (0–4095 hoặc null). `light_lux` giữ nguyên đơn vị. Thiết bị cũ không cần gửi `light_raw`. [ADR-010](../decisions/ADR-010-light-adc.md).

## v1.2 — cảnh báo môi trường cà chua (2026-10-25)

ADR-005: enum `alerts.kind` thêm `night_heat, cold, chill, humid, blight_risk, dry_air, soil_wet, low_light` (shape không đổi); ngưỡng từ `backend/app/kb/tomato_conditions.json`; ngừng tưới tự động khi đất ≥75 % (mặc định bật) và chính sách hoãn tưới tự động. Health index không đổi.

## v1.1 — làm rõ backend (2026-10-16)

ADR-003 định nghĩa online/all-null health, ACK receipt-time/ts0, terminal transition/device correlation, ran_s thực có thể vượt requested trong giới hạn30, OFF bypass và cooldown bảo thủ sau timeout. Không đổi shape payload; mở rộng semantic oracle và fixtures. Thêm schema health-response/alerts cho output trước đây chỉ mô tả bằng văn bản. OpenAPI generated chỉ tham khảo.

## v1 — khởi tạo (2026-10-16)

Hiện thực contract pipeline bằng schema Draft 2020-12, fixtures tổng hợp, 10 nhãn, 8 health vectors và validator semantic. Không đổi contract mạng.
