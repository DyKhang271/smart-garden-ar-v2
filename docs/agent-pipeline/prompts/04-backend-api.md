# Phase 04 — Backend API: ingest, REST, WebSocket, điều khiển bơm

> Phụ thuộc: Phase 01, 02. Lane: Infra/Backend.
> Đầu vào: `AGENTS.md`, toàn bộ `docs/contracts/`, handoff Phase 02 và `simulator/` để test.

## Vai trò
Bạn là kỹ sư backend Python. Backend là trung tâm của hệ thống: nhận dữ liệu từ MQTT, lưu vào DB, tính health index, phục vụ app qua REST và WebSocket, và gửi lệnh bơm một cách an toàn.

## Mục tiêu
1. Service `api` chạy trong compose, kết nối được DB và MQTT, có `/health`.
2. Ingest telemetry, status và ack từ MQTT vào DB, đồng thời đẩy sự kiện qua WebSocket.
3. Đủ các route REST trong hợp đồng §4, **trừ** `diagnose` và `diseases`: Phase 06 làm hai route này. Ở phase này chỉ tạo stub trả 501.
4. Health index đúng 8 test vector.
5. Luồng lệnh bơm đầy đủ: `sent → accepted/rejected → done/timeout`.

## KHÔNG làm
- Không gọi model server.
- Không làm hệ thống tài khoản người dùng. API key là đủ cho phạm vi môn học.
- Không làm push notification.

## Kiến trúc trong code
```
backend/
├── pyproject.toml           # fastapi, uvicorn, pydantic-settings, sqlalchemy[asyncio], asyncpg, aiomqtt, ruff, pytest, pytest-asyncio, httpx, jsonschema
├── Dockerfile               # python:3.12-slim, non-root user, CMD uvicorn --workers 1
├── app/
│   ├── main.py              # FastAPI app, lifespan khởi động/dừng MqttService + OfflineWatcher + PumpTimeoutWatcher
│   ├── config.py            # Settings đọc env (hợp đồng §9)
│   ├── db.py                # engine, session
│   ├── models.py            # SQLAlchemy ORM khớp schema §6
│   ├── schemas.py           # Pydantic v2: khớp JSON Schema trong docs/contracts
│   ├── health_index.py      # HÀM THUẦN: compute(latest, local_time, recent_diagnosis, now) → Health
│   ├── mqtt_service.py      # aiomqtt: subscribe, validate, ghi DB, phát sự kiện; publish lệnh bơm
│   ├── pump_service.py      # kiểm tra cooldown/busy/offline, tạo lệnh, cập nhật trạng thái từ ack, timeout
│   ├── ws_hub.py            # quản lý kết nối WS, broadcast, ping 20 giây
│   ├── alerts.py            # quy tắc cảnh báo (SHOULD)
│   ├── auth.py              # dependency kiểm tra X-API-Key (WS dùng query api_key)
│   ├── errors.py            # error envelope theo hợp đồng
│   └── routers/{plants.py, pump.py, diagnose_stub.py, ws.py, health.py}
└── tests/
```

**Vì sao chỉ 1 worker:** MQTT consumer chạy bên trong process API. Nếu chạy nhiều worker, mỗi bản ghi sẽ bị ingest nhiều lần. Ghi chú điều này trong Dockerfile và README.

## Các bước

### Bước 1 — Khung, cấu hình, DB
- Dùng `pydantic-settings` cho config.
- ORM khớp đúng `001_schema.sql`. **Không** tự tạo bảng bằng `create_all`, vì schema do `infra/db/init` quản lý.
- Lỗi luôn trả theo error envelope. Message bằng tiếng Việt cho người dùng cuối.

### Bước 2 — `health_index.py` (làm trước, theo TDD)
- Đọc `docs/contracts/health_vectors.json` và tham số hóa test với `pytest.mark.parametrize`. **Cả 8 vector phải pass.**
- Hồ sơ loài đặt trong dict `SPECIES_PROFILES["tomato"]` để sau này mở rộng.
- Xử lý cảm biến `null` bằng cách chuẩn hóa lại trọng số, có test riêng cho trường hợp này.

### Bước 3 — `mqtt_service.py`
- Subscribe ba topic `sg/v1/devices/+/telemetry`, `…/status`, `…/cmd/pump/ack`.
- Xử lý **telemetry**:
  1. Validate bằng Pydantic. Payload sai thì log WARN kèm `device_id`, tăng bộ đếm, rồi bỏ qua.
  2. Áp quy tắc `ts`: dùng giờ nhận nếu `ts` là null hoặc lệch quá 300 giây.
  3. Upsert `devices` (cập nhật `last_seen`, `online=true`).
  4. Insert `readings`.
  5. Tính health.
  6. Broadcast WS `reading`.
- Xử lý **status**: cập nhật `devices`. Khi online đổi trạng thái thì broadcast `device_status`.
- Xử lý **ack**: chuyển cho `pump_service.on_ack()`.
- Kết nối lại MQTT có backoff. `/health` báo `mqtt: "connected"` hoặc `"disconnected"`.
- Thiết bị lạ, chưa có trong bảng `plants`: vẫn lưu readings nhưng log INFO "unmapped device".

### Bước 4 — `pump_service.py`
- `request(plant_id, action, duration_s, source)`:
  1. Kiểm tra thiết bị online. Nếu không, trả 503 `DEVICE_OFFLINE`.
  2. Validate `duration_s` (1–30). Sai thì 422.
  3. Nếu có lệnh `on` đang ở trạng thái `accepted` thì 409 `PUMP_BUSY`.
  4. Nếu lần chạy gần nhất kết thúc chưa đủ `PUMP_COOLDOWN_S` thì 409 `PUMP_COOLDOWN` kèm `retry_after_s`.
  5. Insert vào `pump_commands` với `status=sent`, publish QoS 1, trả 202.
- `on_ack()`: cập nhật `status`, `reason`, `stop_reason`, `ran_s`, `acked_at`, `done_at`, rồi broadcast WS `pump`. Ack có `cmd_id` lạ thì log và bỏ qua.
- `PumpTimeoutWatcher` chạy mỗi 1 giây, áp hai quy tắc timeout trong hợp đồng §3.
- Rate limit đơn giản trong bộ nhớ: tối đa 6 lệnh mỗi phút cho mỗi cây. Vượt thì 429 `RATE_LIMITED`.
- Tưới tự động (**chỉ khi** `AUTO_WATER_ENABLED=true`):
  - Điều kiện: soil < 30% trong 3 bản ghi liên tiếp **và** không có lần bơm nào trong 10 phút gần nhất.
  - Hành động: bơm 5 giây với `source=auto`.
  - Mặc định tắt. Có test riêng.

### Bước 5 — Route REST
Làm đúng hợp đồng §4, response khớp schema:
- `GET /plants` và `/plants/{id}`: ghép `latest`, `health`, `device_online`, `last_diagnosis`. Query `latest` hiệu quả (`DISTINCT ON` hoặc `ORDER BY time DESC LIMIT 1` dùng index).
- `GET /plants/{id}/readings`: dùng `time_bucket()` của TimescaleDB. Validate `bucket`. Giới hạn 2000 điểm.
- `GET /pump-commands/{id}`, `GET /plants/{id}/alerts`.
- `POST /plants/{id}/diagnose`, `GET /plants/{id}/diagnoses`, `GET /diseases/{label}`: chỉ là stub trả 501 `NOT_IMPLEMENTED`, kèm TODO ghi rõ Phase 06.
- Bật CORS cho mọi origin khi dev (cờ trong config).

### Bước 6 — WebSocket `/ws`
- Xác thực bằng query `api_key`. Sai thì đóng kết nối với code 4401.
- Hub broadcast các sự kiện theo hợp đồng §5 và gửi ping mỗi 20 giây.
- Một client chậm không được làm nghẽn client khác: dùng queue cho mỗi kết nối, đầy thì bỏ kết nối đó.

### Bước 7 — Watcher và cảnh báo
- `OfflineWatcher` chạy mỗi 10 giây: thiết bị có `last_seen` quá `DEVICE_OFFLINE_AFTER_S` thì đặt `online=false` và broadcast `device_status`.
- Cảnh báo (SHOULD):
  - `soil_dry`: soil < 30% trong 3 bản ghi liên tiếp. Tự resolve khi soil > 40%.
  - `heat`: temp > 35°C.
  - `offline`: thiết bị mất kết nối.
  - Mỗi cây chỉ có tối đa một cảnh báo đang mở cho mỗi loại.
  - Khi tạo cảnh báo thì broadcast `alert`.

### Bước 8 — Compose
- Bỏ profile `app` khỏi service `api`. Thêm biến môi trường, `depends_on` (db, mosquitto đều healthy), healthcheck `GET /health`, volume `images:/data/images` cho Phase 06.

## Test (pytest, bắt buộc)
- **Unit**: health index (8 vector và trường hợp null), quy tắc của `pump_service` (dùng giờ giả, không I/O), parse payload, quy tắc `ts`, quy tắc cảnh báo.
- **Contract**: mọi response của REST và mọi sự kiện WS trong test được validate bằng JSON Schema trong `docs/contracts/schemas/`.
- **Integration** (đánh dấu `@pytest.mark.integration`, chạy khi compose đang up):
  1. Chạy simulator `esp32-02`, chờ 25 giây, kiểm tra `GET /plants/plant-02` có `latest` và health không null.
  2. Gửi `POST /pump` 3 giây, theo dõi WS cho tới khi nhận `accepted` rồi `done`.
  3. Gửi `POST /pump` lần nữa thì nhận 409 cooldown.
  4. Dừng simulator, trong vòng 50 giây nhận `device_status` offline và health chuyển `unknown`.
- `ruff check` sạch.

## Định nghĩa hoàn thành (DoD)
- [ ] `make up` (không cần profile) có 3 service `healthy`. `curl /health` trả db và mqtt đều ok.
- [ ] `pytest -m "not integration"` pass. `pytest -m integration` pass khi compose và simulator đang chạy.
- [ ] Health của `plant-02` thay đổi hợp lý khi chạy kịch bản `drying`: từ `healthy` sang `warning` rồi `critical`. Ghi lại mốc thời gian vào handoff.
- [ ] OpenAPI tự sinh (`/docs`) có đủ route. Xuất ra `docs/contracts/openapi.generated.json` để tham khảo, **không** phải nguồn sự thật.
- [ ] Có `backend/README.md` với ví dụ `curl` cho từng route.

## Bàn giao
Phase 06 cần biết chỗ để gắn route diagnose và nơi đặt KB. Phase 07 và 09 cần URL, API key, và **ghi chú về Android chặn HTTP cleartext** (xem Phase 07).
