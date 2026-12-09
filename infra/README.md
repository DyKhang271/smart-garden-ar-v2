> **Checkpoint22/10:** Tài liệu bên dưới giữ bối cảnh lúc viết. Trạng thái hiện hành và cách chuyển máy: [START-HERE](../docs/transfer/START-HERE.md). Tất cả feature work PAUSED;05/ML dừng riêng. Backend/model-server đã hiện thực; dùng Compose hiện tại, các câu “chưa triển khai” bên dưới là lịch sử.

## Đưa Smart Garden lên VPS

Cấu hình online dùng một VPS Linux, một tên miền trỏ về VPS và một email đăng ký chứng chỉ. Caddy phục vụ HTTPS cho app, Mosquitto nhận dữ liệu ESP32 qua TLS trên cổng 8883. PostgreSQL và model-server chạy trong mạng Docker. Bản A bốn nhãn nằm tại `ml/artifacts/disease-mobile-a` và là mặc định của Compose.

1. Chuyển mã nguồn hiện tại và model đã tải đủ bằng Git LFS lên VPS. Chuẩn bị `infra/.env` riêng cho VPS với `API_DOMAIN`, `ACME_EMAIL` và thông tin đăng nhập mới. Tạo tệp mật khẩu MQTT bằng `python3 infra/manage.py passwd`.
2. Chuẩn bị chứng chỉ MQTT từ CA công cộng cho hostname mà ESP32 sẽ kết nối. Đặt chứng chỉ cùng chuỗi trung gian vào `infra/mosquitto/certs/server.crt`, khóa vào `server.key` và CA vào `ca.crt`. Dùng CA phù hợp với chứng chỉ đã cấp. Sau khi gia hạn, cập nhật các tệp rồi khởi động lại broker để nạp chứng chỉ.
3. Dùng `bash infra/deploy/deploy.sh` để nạp cấu hình và chạy kiểm tra HTTPS, WebSocket và MQTT TLS. Đổi địa chỉ Live trên Honor sang HTTPS và cấu hình lại hostname MQTT trên ESP32. Thử bằng một kết nối ngoài Wi-Fi của chậu cây.
4. Khi cần dữ liệu mẫu, bật simulator riêng. Các phép thử online cơ bản kiểm tra API và broker mà không yêu cầu hai chậu mặc định hoặc gửi lệnh tưới.

Cấu hình sẽ tạo dữ liệu mới nếu dùng bộ nhớ Docker mới. Nếu cần giữ vườn và lịch sử hiện có, hãy chuyển dữ liệu theo hướng dẫn sao lưu trước khi dùng VPS làm máy chủ chính.

# Hạ tầng phát triển — Phase 02

Compose project mặc định `smart-garden-ar-v2`, network `sg-net` và volumes có prefix project riêng.
Chỉ broker/DB chạy mặc định; profile `app` là khung chưa có Dockerfile/runtime cho Phase 04/06.

## Chạy lần đầu

Yêu cầu Docker Desktop Linux đang chạy, Python 3.12; GNU Make tùy chọn. Chạy từ root repo v2:

```powershell
python infra/manage.py init
# Hoặc copy infra/.env.example -> infra/.env rồi thay TOÀN BỘ change-me.
# Kiểm tra cổng: Get-NetTCPConnection -State Listen -LocalPort 1883,5432
# Nếu bận, sửa MQTT_PUBLISHED_PORT / DB_PUBLISHED_PORT trong infra/.env.
python infra/manage.py passwd
python infra/manage.py up
python infra/manage.py sim
python infra/manage.py mqtt-sub
```

Tương đương GNU Make: `make init`, `make make-passwd`, `make up`, `make sim`,
`make mqtt-sub`, `make psql`, `make ps`, `make logs`, `make down`.
Hoặc `sh infra/mosquitto/make-passwd.sh` sinh password file qua Compose, đọc `.env`.
`init` sinh secret ngẫu nhiên, không ghi đè file có sẵn và không in secret.
Password script dựng lại danh sách account mỗi lần, không thêm trùng user. Sau rotation chạy
`passwd` rồi `docker compose --env-file infra/.env -f infra/docker-compose.yml restart mosquitto`.
Username backend phải là `backend` theo ACL; credentials thiết bị dùng `device_id:password`,
phân cách dấu phẩy (password không chứa dấu phẩy/newline). Không commit `.env`/`passwd`.

Mặc định MQTT 1883 mở cho LAN; DB chỉ bind loopback 5432. Lần kiểm chứng trên máy này dùng
MQTT **1884**, DB **5433** vì stack cũ giữ 1883; không thay cổng nội bộ hay contract.
Có thể đặt `MQTT_BIND_ADDRESS=127.0.0.1` nếu chỉ dùng simulator.
`down` chỉ tác động v2 và giữ volumes; seed chỉ chạy lúc DB volume mới. Không dùng
`down -v` với dữ liệu cần giữ.

## Kiểm chứng

```powershell
python -m pip install -r simulator/requirements-dev.txt
python -m pytest simulator/tests -q
python scripts/validate_contracts.py
python infra/verify.py
python infra/verify.py --full --multi
```

Probe mặc định kiểm tra auth/ACL có positive control, telemetry 10 giây, retained online,
seed, hypertable và quyền password file. `--full` restart/pause/kill simulator v2,
gửi lệnh bằng mosquitto_pub backend, kiểm tra dedup/busy/cooldown/off, ack sau reconnect
và LWT. `--multi` tạm thay simulator v2 bằng 2 client hot/night, kiểm tra bơm tăng đất
~2%/s và cap 85%, rồi khôi phục simulator mặc định.
Không chạy probe gián đoạn trong buổi demo đang dùng simulator đó; các probe không dùng broker cũ.

Qua `python infra/manage.py psql`:

```sql
SELECT * FROM plants;
SELECT * FROM timescaledb_information.hypertables;
```

Pin tag Mosquitto `2.0.22`, TimescaleDB `2.17.2-pg16`, Python image `3.12.11-slim`.
SQL giữ nguyên contract §6, API `create_hypertable('readings', 'time')` đã chạy với 2.17.2.
Chưa bật retention để không tự xóa dữ liệu.
Password bind từ Windows được copy vào tmpfs Linux, owner mosquitto, mode 0600, dir 0700;
không phụ thuộc chmod giả lập trên NTFS. Log stdout; volumes riêng cho data/log.
Broker health dùng backend auth đọc $SYS/broker/uptime; DB chờ TCP pg_isready để tránh
ready trong server Unix-socket tạm của entrypoint lúc init.

Nguồn đã đối chiếu: [Mosquitto auth](https://mosquitto.org/documentation/authentication-methods/),
[create_hypertable](https://docs.timescale.com/api/latest/hypertable/create_hypertable/),
[aiomqtt kết nối](https://aiomqtt.bo3hm.com/connecting-to-the-broker),
[aiomqtt reconnect](https://aiomqtt.bo3hm.com/reconnection).

## Điểm nối các phase

Phase 04 thêm backend/Dockerfile và app.main:app, bỏ profile app riêng api, giữ uvicorn
**1 worker**. Compose truyền .env: DATABASE_URL, MQTT_HOST/PORT, MQTT_BACKEND_USER/PASSWORD,
API_KEY, MODEL_SERVER_URL, CONF_THRESHOLD, các hằng pump/offline, APP_TZ, IMAGE_STORE_DIR,
AUTO_WATER_ENABLED. API dùng db:5432, mosquitto:1883, model-server:8001, không dùng host port.
Chỉ backend ghi DB; simulator không ghi DB. Thêm API healthcheck khi có runtime.
Phase 06 thêm model-server Dockerfile, start command, healthcheck/model volume rồi bỏ profile;
giữ port 8001 nội bộ, chỉ thêm debug override nếu cần.

Phase 03 dùng simulator/pump.py và tests làm đối chiếu hành vi; không copy Python vào firmware.
Phần cứng tự kiểm chứng relay off khi boot, watchdog 10s, WiFi/MQTT mất kết nối thật.
Simulator không chứng minh an toàn phần cứng.
