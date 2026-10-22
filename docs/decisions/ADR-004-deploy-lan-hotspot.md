# ADR-004 — Triển khai demo: laptop + hotspot (phương án B), chuẩn bị sẵn VPS (phương án A)

- Ngày: 22/10/2026
- Trạng thái: Chấp nhận (người dùng chọn phương án B trong chat Task 12)

## Bối cảnh

Prompt Phase 12 khuyến nghị VPS (phương án A) để phần "IoT Cloud" là cloud thật. Nhóm chưa có VPS/domain; ESP32 Arduino 2.0.17 không vào được WiFi lab WPA3-only nên phần cứng đã chạy ổn định qua Windows Mobile hotspot 2.4 GHz WPA2 (`192.168.137.1`).

## Quyết định

1. **Demo chạy phương án B:** toàn bộ compose trên laptop, ESP32 + điện thoại vào hotspot `DyK` của laptop. Ghi rõ **không phải cloud thật**. Lệnh một bước: `bash infra/deploy/demo-lan.sh`.
2. **Phương án A được chuẩn bị đủ file nhưng chưa chạy:** `infra/docker-compose.prod.yml` (Caddy 80/443, Mosquitto chỉ 8883, api/db/model-server không publish), `infra/caddy/Caddyfile`, `infra/deploy/{bootstrap-vps.sh,deploy.sh,push-model.sh}`, `smoke_test.py --tls-system`.
3. MQTT TLS 8883 dùng **CA riêng** (`infra/mosquitto/make-certs.sh`) cho phương án B; phương án A dùng Let's Encrypt (khuyến nghị certbot standalone hoặc chứng chỉ Caddy mount read-only, chọn khi có domain).
4. MQTT TCP không đi qua tunnel HTTP, nên ESP32 luôn phải cùng mạng với broker ở phương án B.

## Hệ quả

- Không đạt DoD Phase 12 về "smoke test từ máy bên ngoài", "quét cổng VPS", "ESP32 lên cloud qua TLS ≥1 giờ": ghi **DEFERRED (chờ VPS)**, không giả PASS.
- Laptop là điểm lỗi duy nhất; runbook có phương án Mock dự phòng (video toàn luồng đã được user miễn 21/10).
- Windows hotspot phải tắt *Power saving* (sự cố thật 22/10 12:52: hotspot tự tắt, ESP32 offline).
- Chuyển sang A chỉ cần VPS + domain + `infra/.env` (thêm `API_DOMAIN`, `ACME_EMAIL`); code và contract không đổi.
