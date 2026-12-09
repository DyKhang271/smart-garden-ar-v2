# Threat model — Smart Garden AR v2 (Phase 11)

Ngày 22/10/2026. Hệ thống điều khiển **máy bơm thật** qua mạng, nên mục tiêu là: không ai ngoài backend ra lệnh bơm được, bơm không chạy mãi khi mất mạng, và API không bị dùng làm điểm vào hạ tầng. Không có tài khoản người dùng/OAuth (ngoài phạm vi, xem "Hướng phát triển").

## Luồng dữ liệu và ranh giới tin cậy

```text
 [ESP32] ==WiFi(2.4GHz WPA2 hotspot)==> | TB1 | ==MQTT 1883 (LAN) / 8883 TLS==> [Mosquitto] <==1883 nội bộ docker==> [API]
                                                                                                       |  SQL  -> [TimescaleDB] (không publish / 127.0.0.1)
 [App Unity Android] ==HTTP(S)+WS, X-API-Key==> | TB2 | ==> [Caddy :443 (prod)] ==> [API :8000]       |  HTTP  -> [model-server] (expose nội bộ)
 Internet ==> | TB3 VPS/firewall: chỉ 22, 80, 443, 8883 |
```

- **TB1 WiFi ↔ ESP32/broker:** thiết bị vật lý ở chỗ người lạ chạm được; mạng hotspot có thể có máy khác.
- **TB2 app ↔ API:** app nằm trên điện thoại người dùng; APK có thể bị dịch ngược.
- **TB3 Internet ↔ VPS:** khi deploy (Phase 12), mọi cổng ngoài 22/80/443/8883 phải đóng.

## STRIDE rút gọn

| # | Mối đe dọa (STRIDE) | Tài sản | Khả năng | Tác động | Biện pháp | Trạng thái / bằng chứng |
|---|---|---|---|---|---|---|
| T1 | **Kẻ lạ publish lệnh bơm** (S/E) | Bơm, nước, điện | TB | Cao | Mosquitto `allow_anonymous false` + password file; ACL: chỉ `backend` ghi `cmd/pump`; firmware chỉ nhận UUID hợp lệ, max 30 s, cooldown 60 s | ĐÃ ÁP DỤNG — `test_mqtt_anonymous_denied`, `test_mqtt_wrong_password_denied` |
| T2 | **Thiết bị bị chiếm quyền publish vào topic thiết bị khác** (S/T) | Dữ liệu, lệnh bơm | TB | Cao | ACL `pattern ... %u` theo username = device_id; firmware buộc `MQTT_USER == DEVICE_ID`; device không được ghi `cmd/pump` của ai | ĐÃ ÁP DỤNG — `test_mqtt_cross_device_publish_blocked`, `test_mqtt_device_cannot_send_pump_cmd[esp32-01/02]` |
| T3 | **Nghe lén mật khẩu MQTT trên đường truyền** (I) | Credential thiết bị | Cao trên WiFi chung | Cao | Listener 8883 TLS 1.2+ với CA riêng (`make-certs.sh`), firmware `MQTT_USE_TLS=1` + `setCACert`; prod chỉ mở 8883 | ĐÃ ÁP DỤNG — `test_mqtt_tls_8883_requires_trusted_ca_and_auth`; ESP32 thật nối 8883 TLS (750 ms, heap 199 KB, `mqtt-tls-esp32-20261022/`). Demo LAN hiện dùng bản không TLS (xem rủi ro chấp nhận) |
| T4 | **Lộ API key vì nằm trong APK** (I/E) | API | Cao (key trích được) | TB | Key KHÔNG hard-code trong source/APK: nhập ở màn Cài đặt (PlayerPrefs); đổi key = sửa `.env` + restart api; tác hại giới hạn bởi rate limit + quy tắc an toàn firmware | CHẤP NHẬN RỦI RO có kiểm soát; hướng phát triển: tài khoản + JWT |
| T5 | **Dò quét Postgres / model-server từ Internet** (I/E) | DB, model | Cao trên VPS | Cao | DB chỉ bind `127.0.0.1` (dev) / không publish (prod); model-server chỉ `expose` nội bộ; ufw chỉ 22/80/443/8883 | ĐÃ ÁP DỤNG local — `test_db_and_model_server_not_exposed`; bản quét từ ngoài VPS chờ Phase 12 |
| T6 | **Upload file độc hại vào `/diagnose`** (T/D/E) | API, đĩa | TB | TB | ≤5 MB, PIL nhận dạng magic bytes và phải khớp Content-Type, giới hạn kích thước/tỉ lệ + DecompressionBomb→lỗi, lưu tên UUID (không dùng tên người gửi), bỏ EXIF; api `read_only` + tmpfs `/tmp` | ĐÃ ÁP DỤNG — `test_upload_not_image_rejected`, `test_upload_oversize_rejected`, `test_upload_decompression_bomb_rejected` |
| T7 | **DoS bằng spam lệnh bơm / request** (D) | Bơm, API | TB | TB | Cooldown 60 s + busy guard + 6 ON/phút/cây (backend) và cooldown/max trong firmware; giới hạn IP 120 req/phút, `/diagnose` 10/phút/IP + 6/phút/cây | ĐÃ ÁP DỤNG — `test_pump_rate_limited`, unit `backend/tests/test_ip_limit.py` |
| T8 | **Bơm chạy mãi khi mất mạng** (D, an toàn) | Bơm, nước | TB | Rất cao | Firmware tắt bơm khi mất WiFi/MQTT (task an toàn ưu tiên cao), max 30 s cứng, watchdog 10 s; backend không retry ON khi timeout | E6 PASS trên ESP32 thật (`mqtt_lost`, `ran_s=5`); watchdog treo loop → reset `reason=6`, `pump-safety` vẫn chạy (`watchdog-test-20261022/`); relay vật lý chưa nối |
| T9 | **Đọc trộm/thay đổi lệnh trên đường app→API** (T/I) | API key, lệnh | TB trên WiFi | TB | Prod: HTTPS qua Caddy (HSTS, nosniff); LAN demo là HTTP + hotspot riêng (hạn chế đã biết) | ĐÃ CHUẨN BỊ (Phase 12) |
| T10 | **Lộ secret qua log/repo** (I) | Credential | TB | Cao | `secrets.h`, `.env`, `certs/` gitignored; uvicorn không access-log, redact `api_key` trong WS query (R4); script đo không in URL có key | ĐÃ ÁP DỤNG — `backend/tests/test_uvicorn_logging.py` |
| T11 | **Thư viện có lỗ hổng đã biết** (E) | API, model | TB | TB–Cao | pip-audit: nâng fastapi 0.159.1 / starlette 1.3.1 / Pillow 13.0.0 / python-multipart 0.0.32 | ĐÃ VÁ — `pip-audit-20261022-after.txt`: 0 lỗ hổng |
| T12 | **Mất dữ liệu DB** (D) | Lịch sử cảm biến | Thấp | TB | `infra/backup/backup.sh` (pg_dump -Fc, giữ 7 bản, cron), `restore.sh` có pre/post restore TimescaleDB, `verify_restore.sh` so số dòng | ĐÃ KIỂM — khôi phục thật 5 bảng khớp (`restore-verify-20261022.txt`) |

## Rủi ro được chấp nhận

- API key dùng chung, không có người dùng/role (T4). Phù hợp đồ án; rate limit + firmware giới hạn tác hại.
- Demo LAN dùng HTTP và MQTT 1883 trong hotspot riêng (T3/T9) khi chưa có domain/VPS; TLS 8883 đã sẵn.
- mbedTLS của Arduino 2.0.17 trên ESP32 không kiểm ngày hết hạn chứng chỉ (`MBEDTLS_HAVE_TIME_DATE` tắt); chứng chỉ server 825 ngày, CA riêng 10 năm.
- Chưa có relay/bơm vật lý: an toàn bơm mới kiểm ở mức firmware/GPIO không tải.

## Hướng phát triển

Tài khoản người dùng + JWT, gắn thiết bị theo người dùng; key/credential riêng cho từng điện thoại và thu hồi được; MQTT client certificate cho thiết bị; quét `trivy image` trong CI.
