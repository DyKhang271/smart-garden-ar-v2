# Phase 02 — Hạ tầng Docker và simulator thiết bị

> Phụ thuộc: Phase 01. Lane: Infra/Backend.
> Đầu vào: `AGENTS.md`, `docs/contracts/` (đặc biệt §2, §3, §6, §9, §10), handoff Phase 01.

## Vai trò
Bạn là kỹ sư DevOps. Bạn dựng môi trường chạy được bằng một lệnh, và viết một **thiết bị giả lập** tuân thủ đúng hợp đồng MQTT. Simulator này giúp Backend và Unity làm việc được khi chưa có phần cứng, đồng thời là **bản tham chiếu** cho firmware ở Phase 03.

## Mục tiêu
1. `make up` dựng được `mosquitto` và `db`, có healthcheck. `api` và `model-server` có khung service sẵn để Phase 04 và Phase 06 cắm vào.
2. Mosquitto có auth và ACL theo hợp đồng ngay từ đầu.
3. Database được khởi tạo bằng schema và seed.
4. Simulator chạy được nhiều thiết bị, mỗi thiết bị có kịch bản riêng, phản hồi lệnh bơm theo đúng quy tắc an toàn.

## KHÔNG làm
Không viết logic của Backend API. Không viết firmware.

## Các bước

### Bước 1 — `infra/docker-compose.yml`
- **mosquitto**: image `eclipse-mosquitto:2` (pin minor version). Mount `mosquitto/config`, `data`, `log`. Mở cổng 1883. Healthcheck bằng `mosquitto_sub` có xác thực, ví dụ `-u "$MQTT_BACKEND_USER" -P "$MQTT_BACKEND_PASSWORD" -t '$SYS/broker/uptime' -C 1 -W 3`. Truyền hai biến này vào `environment` của service. ACL đã cho user `backend` quyền đọc `$SYS/#`.
- **db**: image `timescale/timescaledb:<tag cụ thể>-pg16`. Mount `db/init` vào `/docker-entrypoint-initdb.d`, dùng volume `pgdata`. Healthcheck bằng `pg_isready`. Khi dev, chỉ map cổng `127.0.0.1:5432:5432`.
- **api** và **model-server**: khai báo `build:` trỏ tới `../backend` và `../model-server`, nhưng đặt dưới profile `app` cho tới khi Phase 04 và Phase 06 hoàn thành. Ghi chú TODO rõ ràng.
- **simulator**: build từ `../simulator`, chạy trong profile `sim`.
- Mọi biến lấy từ `infra/.env`. Tạo `infra/.env.example` đúng hợp đồng §9.
- Dùng một network chung `sg-net`. Dùng `depends_on` với `condition: service_healthy`.

### Bước 2 — Mosquitto
- `infra/mosquitto/config/mosquitto.conf`:
  - `listener 1883`
  - `allow_anonymous false`
  - `password_file /mosquitto/config/passwd`
  - `acl_file /mosquitto/config/acl`
  - `persistence true`
  - log ra stdout
- File `acl` lấy đúng hợp đồng §10.
- `infra/mosquitto/make-passwd.sh`: đọc `.env` và tạo `passwd` bằng `mosquitto_passwd` chạy trong container (`docker run --rm … mosquitto_passwd -b`). Tạo user `backend` và mỗi user trong `MQTT_DEVICE_CREDENTIALS`. Script phải idempotent. File `passwd` nằm trong `.gitignore`.
- Lưu ý: Mosquitto 2.x kiểm tra quyền sở hữu và quyền truy cập của file `passwd`. Xử lý cảnh báo này trong script (chown/chmod phù hợp với UID của container).

### Bước 3 — Database
- `infra/db/init/001_schema.sql` lấy đúng hợp đồng §6. Kiểm tra cú pháp `create_hypertable` theo phiên bản TimescaleDB đã pin.
- `002_seed.sql`: 2 thiết bị và 2 cây theo hợp đồng §1. Tên cây là "Cà chua 1" và "Cà chua 2". `map_x`, `map_y` là `(0.25, 0.40)` và `(0.70, 0.55)`.
- Tùy chọn: `003_retention.sql` thêm retention policy 90 ngày cho bảng `readings`.

### Bước 4 — Simulator `simulator/`
- Python 3.12 + `aiomqtt`. Cấu trúc gồm `sim.py`, `device.py`, `scenarios.py`, `pump.py`, `Dockerfile`, `requirements.txt`, `tests/`.
- CLI: `python sim.py --devices esp32-02 --scenario drying --interval 10 --host localhost`.
  - Thông tin xác thực lấy từ `MQTT_DEVICE_CREDENTIALS`.
  - **Mỗi thiết bị là một client MQTT riêng**, username bằng `device_id`, vì ACL dùng `%u`.
- Kịch bản:
  - `normal`: dao động quanh vùng tối ưu.
  - `drying`: độ ẩm đất giảm khoảng 1% mỗi phút.
  - `hot`: nhiệt độ tăng lên khoảng 36°C.
  - `night`: lux bằng 0.
  - `flaky`: thỉnh thoảng một cảm biến trả `null`, thỉnh thoảng mất kết nối 30 giây.
  - Có chu kỳ ngày và đêm cho ánh sáng theo giờ `Asia/Ho_Chi_Minh`.
  - Có thêm nhiễu nhỏ để dữ liệu trông thật.
- Hành vi bắt buộc khớp hợp đồng:
  - Đăng ký LWT `{"online": false}` (retained).
  - Khi connect, publish status online (retained).
  - Telemetry có `seq` tăng dần, `ts` theo giờ hệ thống, `fw: "sim-1.0.0"`.
  - Keepalive 15 giây.
- **Máy trạng thái bơm** viết trong `pump.py` dưới dạng class thuần, không I/O, để test được:
  - Áp dụng đủ mọi quy tắc trong hợp đồng §3: max duration, cooldown tính từ lúc dừng, busy, khử trùng `cmd_id` với 8 lệnh gần nhất, `off` dừng ngay, mất kết nối thì dừng và giữ lại ack `done`.
  - Khi bơm chạy, độ ẩm đất tăng khoảng 2% mỗi giây (giới hạn 85%) và telemetry có `pump_on: true`.
  - **Ghi chú trong code** rằng đây là bản tham chiếu cho `firmware/lib/PumpController`.
- `simulator/tests/test_pump.py` (pytest) phủ đủ: chấp nhận, từ chối `invalid_duration` (0, 31), `cooldown` kèm `retry_after_s` đúng, `busy`, `off` khi đang chạy, `off` khi đang rảnh, trùng `cmd_id`, mất kết nối giữa chừng.
- Test hợp đồng: mọi payload simulator sinh ra phải validate được với `docs/contracts/schemas/`.

### Bước 5 — Makefile và tài liệu
- Cập nhật các target `up`, `down`, `logs`, `sim`, `psql`, `mqtt-sub`. `mqtt-sub` dùng tài khoản `backend` để xem toàn bộ `sg/v1/#`.
- `infra/README.md` mô tả cách chạy lần đầu: copy `.env`, chạy `make-passwd`, `make up`, `make sim`, `make mqtt-sub`.

## Định nghĩa hoàn thành (DoD)
- [ ] `make up` trên máy sạch: `mosquitto` và `db` ở trạng thái `healthy` (`docker compose ps`).
- [ ] Kết nối ẩn danh bị từ chối. Publish với user `esp32-02` vào topic của `esp32-01` bị chặn: subscriber `backend` không nhận được. Ghi lệnh và kết quả vào handoff.
- [ ] `make psql` rồi `SELECT * FROM plants;` trả về 2 dòng seed. `SELECT * FROM timescaledb_information.hypertables;` có `readings`.
- [ ] `make sim` rồi `make mqtt-sub` thấy telemetry mỗi 10 giây và status retained. Dừng simulator bằng `docker kill`, sau khoảng 22 giây thấy LWT `{"online": false}`.
- [ ] Publish tay một lệnh bơm (`mosquitto_pub` bằng user `backend`) và nhận chuỗi ack đúng hợp đồng, bao gồm cả trường hợp bị từ chối vì cooldown.
- [ ] `pytest simulator/tests` pass, gồm cả test validate schema.

## Bàn giao
Trong handoff, ghi rõ cách Phase 04 cắm service `api` vào compose (bỏ profile, biến môi trường cần có) và cách Phase 03 dùng simulator làm đối chiếu khi test firmware.
