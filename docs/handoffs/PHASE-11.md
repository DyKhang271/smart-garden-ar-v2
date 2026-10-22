# Handoff — Phase 11: Bảo mật và độ tin cậy

- **Agent/phiên:** Claude Code (Claude Opus 5.5), chat với user 22/10/2026 ("build các task tiếp theo 11 12 và check, vừa build vừa check")
- **Ngày:** 2026-10-22
- **Branch:** `task/10-12-esp32-security-deploy` (commit đầu `941df86`)
- **Kết quả:** 🟨 Hoàn thành phần làm được trên máy; quét cổng từ ngoài VPS chờ Phase 12/VPS (DEFERRED theo ADR-004)

## 1. Đã làm

- Threat model `docs/security/threat-model.md`: luồng dữ liệu, 3 ranh giới tin cậy, STRIDE 12 dòng gồm đủ 8 mối đe dọa bắt buộc, rủi ro chấp nhận, hướng phát triển.
- MQTT TLS: `infra/mosquitto/make-certs.sh` (CA riêng 10 năm, server 825 ngày, SAN DNS+IP vì mbedTLS 2.x chỉ so dNSName), `start.sh` bật `listener 8883` (TLS ≥1.2) khi có cert, compose publish 8883; firmware `MQTT_USE_TLS` (`WiFiClientSecure.setCACert`, chờ NTP ≤15 s), backend `MQTT_TLS_CA`, simulator `--tls-ca`.
- Backend: rate limit theo IP (`app/ip_limit.py`: 120 req/phút mọi route, `/diagnose` 10/phút/IP, trước auth, `/health` miễn) bên cạnh giới hạn sẵn có (pump 6 ON/phút/cây + cooldown/busy, diagnose 6/phút/cây). `compare_digest`, upload magic-bytes/PIL/bomb/UUID/EXIF, log không key đã có từ Phase 04 — kiểm lại bằng test tấn công.
- Phụ thuộc: nâng fastapi 0.159.1, starlette 1.3.1, Pillow 13.0.0, python-multipart 0.0.32 (backend + model-server).
- Compose: `restart: unless-stopped`, log json-file 10 MB × 3, `mem_limit` (mosquitto 64m, db 512m, api 256m, model 512m — đỉnh soak ×3–5), api/model-server `read_only` + tmpfs `/tmp`; api/model vẫn uid non-root từ Dockerfile.
- `scripts/security/` 16 bài pytest + `make security-test`; `infra/backup/{backup.sh,restore.sh,verify_restore.sh}` (pg_dump -Fc, giữ 7, TimescaleDB pre/post restore) + `make backup|verify-restore`.
- Firmware: env thử `esp32dev_dht11_wdtest` (treo loop sau 60 s), log `reset_reason` khi boot, log `connect_ms/free_heap` khi MQTT nối.

## 2. Kiểm chứng (DoD)

```
$ make security-test            → 16 passed in 24.12s           (docs/security/security-test-20261022.txt)
$ cd backend && pytest -m "not integration"   → 138 passed  (3 mới: test_ip_limit.py)
$ cd model-server && pytest     → 34 passed
$ pip-audit (backend, model-server, simulator) → before: 83 vulns / after: No known vulnerabilities found
$ bash infra/backup/verify_restore.sh → alerts 73, diagnoses 70, plants 2, pump_commands 117, readings 4536: OK → RESTORE_VERIFY: PASS
$ smoke_test.py MQTT 8883 --tls-ca  → PASS   (Python client, CA riêng)
```

| Mục DoD | Đạt? | Bằng chứng |
|---|---|---|
| `make security-test` PASS (trừ bài chỉ chạy khi deploy) | ✅ 16/16 (bài exposure chạy chế độ local: db chỉ 127.0.0.1, model không publish) | `docs/security/security-test-20261022.txt` |
| ESP32 kết nối TLS 8883 + thời gian/RAM so với không TLS | ✅ TLS **750 ms**, heap trống **198.7 KB** (min 191.0) vs không TLS 19–754 ms, 237.4–238.4 KB. NTP không đồng bộ (hotspot không Internet) — build này tắt `MBEDTLS_HAVE_TIME_DATE` nên không kiểm ngày cert | `docs/security/mqtt-tls-esp32-20261022/serial.log`, `watchdog-test-20261022/serial.log` |
| Threat model đủ mối đe dọa bắt buộc | ✅ | `docs/security/threat-model.md` |
| Đã thử khôi phục DB thành công | ✅ | `docs/security/restore-verify-20261022.txt` |
| pip-audit không High/Critical hoặc có lý do | ✅ 0 lỗ hổng | `docs/security/pip-audit-20261022-{before,after}.txt` |
| Watchdog: treo loop → chip tự reset | ✅ `task_wdt: ... loopTask (CPU 1)` → `Rebooting` → `reset_reason=6` (TASK_WDT); task `pump-safety` vẫn chạy khi loop treo. Thời điểm bắt đầu treo không đóng dấu giờ (kích hoạt ở 86.5 s sau boot) | `docs/security/watchdog-test-20261022/serial.log` |

## 3. Cách chạy lại

```bash
MSYS2_ARG_CONV_EXCL="/CN" bash infra/mosquitto/make-certs.sh   # Git Bash; tạo certs + firmware/include/mqtt_ca.h
docker compose --env-file infra/.env -f infra/docker-compose.yml up -d --build --wait mosquitto db api model-server
make security-test
make verify-restore
cd firmware && python -m platformio run -e esp32dev_dht11_tls    # TLS build; nạp bằng giữ BOOT
```

## 4. CONTRACT CHANGE

Không có. `RATE_LIMITED` + `retry_after_s` đã có trong `error.json`; cổng 8883 đã có trong contract §9. `.env.example` thêm biến tùy chọn `MQTT_TLS_PUBLISHED_PORT`, `MQTT_TLS_CA`, `RATE_LIMIT_PER_MIN`, `DIAGNOSE_IP_PER_MIN`.

## 5. BLOCKED / DEFERRED

- Quét cổng VPS từ ngoài (`SG_DEPLOY_HOST=<vps> make security-test`): chờ VPS (ADR-004).
- `trivy image`: chưa cài; ghi hướng phát triển.

## 6. Rủi ro / nợ kỹ thuật

- **I15:** bản TLS đầu bị đệ quy `connect()` → panic; đã sửa (`_timeout` trong constructor). Bản demo hiện nạp là **không TLS** (1884) vì không có NTP/Internet, TLS phải chờ 15 s và trượt E1 ≤15 s; dùng TLS khi hotspot share Ethernet hoặc trên VPS.
- API key dùng chung, nhập ở màn Cài đặt (không hard-code); relay vật lý chưa có nên an toàn bơm mới kiểm ở GPIO không tải.
- Rate limit trong RAM (1 worker) — mất khi restart, đúng mô hình 1 worker hiện tại.

## 7. Phản hồi review `docs/reviews/PROJECT-2026-10-22-review.md` (snapshot e835a9a)

| ID | Sửa | Hồi quy / kiểm chứng |
|---|---|---|
| PR22-01 BLOCKER (OFF bị IP rate-limit) | `backend/app/ip_limit.py`: route `POST /api/v1/plants/{id}/pump` không đi qua limiter IP; auth/validation giữ nguyên trong route. ON vẫn bị giới hạn bởi pump_service (6 ON/phút/cây, busy, cooldown 60 s) và firmware. Không nới giới hạn bơm | `backend/tests/test_ip_limit.py::test_pump_off_is_never_ip_limited_after_bucket_is_full`: bucket 1/phút bị lấp bằng GET không key (401→429), sau đó OFF có key → **202**, OFF không key → 401. Backend **139 passed** |
| PR22-02 MAJOR (restore nuốt lỗi) | `infra/backup/restore.sh`: bỏ `\|\| echo`, `pg_restore --exit-on-error`, `set -e` dừng trước dòng "restored" | Tái hiện reviewer trên DB thật: `restore.sh /dev/null audit_scratch` → **exit 1**, `pg_restore: error: input file is too short`, không in "restored". Khôi phục thật vẫn PASS: alerts 89, diagnoses 70, plants 2, pump_commands 117, readings 4793 (`restore-verify-20261022.txt`) |
| Runbook nhắc video | Bỏ yêu cầu quay video dự phòng (video đã được user miễn 21/10); sự cố chẩn đoán dùng lịch sử chẩn đoán đã lưu | `docs/demo/RUNBOOK.md`, ADR-004 |

Image `api` cần build lại để chạy bản sửa PR22-01 trong stack (làm sau khi đo E1/E3/E12 xong, rồi chạy lại `make security-test`).
