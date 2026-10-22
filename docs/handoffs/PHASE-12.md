# Handoff — Phase 12: Triển khai và runbook demo

- **Agent/phiên:** Claude Code (Claude Opus 5.5), 22/10/2026
- **Branch:** `task/10-12-esp32-security-deploy`
- **Kết quả:** 🟨 Phương án B (laptop + hotspot) chạy được và đã smoke test; phương án A (VPS) chuẩn bị đủ file, **chưa deploy** (ADR-004, user chọn B)

## 1. Đã làm

- `docs/decisions/ADR-004-deploy-lan-hotspot.md`: chọn B cho demo, ghi rõ không phải cloud thật; A chuẩn bị sẵn.
- Phương án B: `infra/deploy/demo-lan.sh` (kiểm `.env` → `compose up --build --wait` → smoke 1884 + TLS 8883 nếu có cert), `check_env.py` (thiếu biến / còn `change-me`, chỉ in tên).
- `infra/deploy/smoke_test.py`: `/health`, `/api/v1/plants` có key, WS nhận frame, MQTT backend pub/sub trên topic `sg/v1/smoke/*` (thường/TLS CA riêng/TLS hệ thống). Không in key.
- Phương án A: `infra/docker-compose.prod.yml` (Caddy 80/443, Mosquitto `ports: !override` chỉ 8883, api/db `!reset []`, uvicorn `--proxy-headers`, simulator restart), `infra/caddy/Caddyfile` (gzip, HSTS, nosniff, Referrer-Policy, bỏ `Server`), `bootstrap-vps.sh` (user deploy SSH key-only, ufw 22/80/443/8883, Docker apt chính thức, fail2ban), `deploy.sh` (pull → check env → up → sim → smoke `--tls-system`), `push-model.sh`.
- `docs/demo/RUNBOOK.md`: khởi động 5 bước, kịch bản 7 phút có mốc, checklist T−1 ngày/T−1 giờ/T−10 phút (gồm Power saving hotspot, dây DHT11 — 2 sự cố thật 22/10), bảng xử lý sự cố, câu hỏi hội đồng.

## 2. Kiểm chứng (DoD)

```
$ python infra/deploy/smoke_test.py --api http://192.168.137.1:8002 --mqtt-host 192.168.137.1 --mqtt-port 1884
PASS GET /health · PASS /api/v1/plants (API key) · PASS WebSocket · PASS MQTT 1884 → SMOKE: PASS
$ ... --mqtt-port 8883 --tls-ca infra/mosquitto/certs/ca.crt   → PASS MQTT 8883 TLS → SMOKE: PASS
$ docker compose ... -f docker-compose.prod.yml config   → published: caddy 80,443; mosquitto 8883; api/db/model-server: none
$ python infra/deploy/check_env.py → ENV OK (28 keys);  bash -n infra/deploy/*.sh → OK
```

| Mục DoD | Đạt? | Ghi chú |
|---|---|---|
| `smoke-test` PASS từ máy bên ngoài | 🟨 PASS qua IP hotspot `192.168.137.1` từ chính laptop; chưa có máy ngoài/VPS | phương án B |
| Quét cổng VPS chỉ thấy 22/80/443/8883 | ⏸ DEFERRED | chờ VPS; compose.prod đã chỉ publish 80/443/8883 |
| ESP32 lên cloud qua TLS ≥1 giờ | ⏸ DEFERRED (cloud). ESP32 đã nối TLS 8883 tới laptop (Phase 11); LAN soak 82 phút không TLS | |
| App release profile Cloud chạy E1/E4/E8/E9 | ⏸ DEFERRED | không có cloud; app dùng URL nhập tay ở Cài đặt (chưa thêm nút profile Cloud/LAN) |
| Runbook + diễn tập có bấm giờ | 🟨 Runbook xong; **chưa diễn tập** (cần người trình bày + điện thoại + marker) | `docs/demo/RUNBOOK.md` §6 |

## 3. Cách chạy lại

```bash
bash infra/deploy/demo-lan.sh --sim          # phương án B (Git Bash, repo root)
# phương án A trên VPS (root): DEPLOY_PUBKEY="ssh-ed25519 ..." bash infra/deploy/bootstrap-vps.sh
#   rồi user deploy: thêm API_DOMAIN, ACME_EMAIL vào infra/.env; bash infra/deploy/deploy.sh
```

## 4. CONTRACT CHANGE

Không có. Bảng cổng §9 được giữ (prod: chỉ 8883 + Caddy 443).

## 5. BLOCKED — cần con người

- [ ] Nếu cần cloud thật: thuê VPS + domain, gửi IP/domain → chạy `bootstrap-vps.sh`, `deploy.sh`, `SG_DEPLOY_HOST=<vps> make security-test` từ laptop.
- [ ] Diễn tập demo trọn vẹn có bấm giờ, ghi vào RUNBOOK §6.
- [ ] Điện thoại: vào hotspot `DyK`, Cài đặt URL `http://192.168.137.1:8002` + API key; APK hiện cài chưa có thẻ nhiệt độ mới ở màn Vườn (cần build APK mới nếu muốn).

## 6. Rủi ro

- Laptop là điểm lỗi duy nhất (B); hotspot Windows phải tắt Power saving; WiFi lab WPA3-only không dùng được với ESP32 Arduino 2.0.17.
- `caddy:2.10.2` chưa pull thử (chỉ dùng ở A); MQTT cert Let's Encrypt cho A chưa chọn cơ chế (certbot hay mount Caddy) — quyết khi có domain.
