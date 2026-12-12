> Nguồn sự thật — đổi phải có ADR.

# Hợp đồng giao tiếp — Smart Garden AR (v1.1)

Chế độ Firebase của Android và ESP32 dùng [hợp đồng RTDB v2.1](firebase-rtdb.md). Mã kênh bổ sung và quy tắc ghép chỉ áp dụng cho chế độ đó. Các mục MQTT và HTTP dưới đây giữ định dạng cũ.

## Làm rõ v1.1 (ADR-003, Task 04)

- Online mà không có thành phần health khả dụng trả `value: null`, `state: unknown`; không đồng nghĩa offline.
- ACK `ts=0` hợp lệ khi chưa NTP. Backend dùng **giờ nhận server** cho `acked_at`/`done_at`, không dùng ACK ts cho timeout/cooldown. Duplicate không thay thời gian. Chỉ nhận ACK đúng device/topic và UUID của command; done có thể tới trước accepted hoặc sau timeout. accepted/rejected muộn không hồi quy timeout/terminal.
- `ran_s` ghi thời lượng thực 0–30, có thể vượt duration yêu cầu nếu firmware xử lý trễ; không clamp. Ngoài0–30 là sai schema và cần điều tra phần cứng; timeout không chứng minh relay đã OFF.
- ON bị chặn khi có sent/accepted. OFF bỏ busy/cooldown/rate limit, vẫn yêu cầu thiết bị online và MQTT connected. OFF idle không tạo cooldown. Rate limit6 ON đã chấp nhận/phút/cây.
- Cooldown sau done tính từ giờ nhận done. Timeout chưa accepted dùng bound requested_at+ack_timeout+30s; đã accepted dùng acked_at+duration+10s; thêm cooldown60s. Late done cập nhật bound theo giờ nhận. Không tự retry ON timeout.
- API health có alias `/health` và `/api/v1/health`; các endpoint dữ liệu cần API key. Alerts GET trả array `{id, plant_id, kind, message, created_at, resolved_at}`; các trường time UTC `Z`.

## Làm rõ v1.2 (ADR-005, 25/10/2026) — cảnh báo môi trường và hành động tự động

- `kind` của alert/WS `alert` ∈ `heat, night_heat, cold, chill, humid, blight_risk, dry_air, soil_dry, soil_wet, low_light, offline`. Ngưỡng/thời gian/lời khuyên: `backend/app/kb/tomato_conditions.json` (nguồn: `docs/knowledge/tomato-growing-conditions.md`). Mỗi loại tối đa một alert mở/cây; bật ở `on`, resolve khi vượt `off`; giá trị null không đổi trạng thái. `soil_dry` giữ đúng quy tắc Phase 04 (3 mẫu <30 %, resolve >40 %).
- **Ngừng tưới tự động** (`AUTO_STOP_ENABLED=true` mặc định): telemetry `pump_on=true` và đất ≥75 % ⇒ backend gửi OFF `source=auto`.
- **Tưới tự động** (`AUTO_WATER_ENABLED=false` mặc định): khi `soil_dry` bật, ON 5 s nguồn `auto`, chặn 10 phút; hoãn nếu không có số đo đất, đất ≥70 %, đang ẩm cao/nguy cơ mốc sương và đất ≥25 %, hoặc 11–15 h >35 °C và đất ≥20 %. Mọi lệnh vẫn qua guard backend (§3, ADR-003) và firmware.

> Phase 01 chép file này thành `docs/contracts/README.md` và sinh JSON Schema cùng fixtures từ đó.
> Kể từ Phase 01, `docs/contracts/` là **nguồn sự thật**. Mọi thay đổi phải đi kèm ADR (xem AGENTS.md §5).

## Bổ sung v1.3 — cây tự phục vụ (ADR-008, 05/11/2026)

Quy định mới ở đây ưu tiên các mô tả MVP hai cây bên dưới. `plant_id` và `marker_id` nhận suffix số từ2chữ số trở lên, cấp bởi sequence không tái dùng. Service key hiện có là một vườn dùng chung, không có tài khoản riêng. `device_id` của PlantSummary được null; trường cộng thêm `device_bound_at` là UTC hoặc null (seed cũ). Thiếu cảm biến: `latest=null`, onlinefalse, healthunknown, bơm503; ảnh/marker/hồ sơ vẫn dùng được. Sau ghép mới chỉ đọc số đo từ `device_bound_at`, không kế thừa số đo cây trước.

| Method | Path | Body / kết quả |
|---|---|---|
| POST | `/plants` | `plant_create.json`: name, device_id nullable, map0–1, request_id UUIDv4;201 PlantSummary. Retry cùng request_id trả cùng cây;409 nếu đã archive. |
| PUT | `/plants/{plant_id}` | `plant_edit.json`: name, device_id nullable, map;200 PlantSummary. Không đổi ID/marker. |
| DELETE | `/plants/{plant_id}` |200 `{id,archived:true}`; soft archive, không xóa lịch sử. Retry DELETE trả200. |
| GET | `/devices/available` |200 array `{id}` cho thiết bị đã biết chưa ghép cây active. Không tự đăng ký thiết bị. |
| GET | `/plants/{plant_id}/marker?format=png\|pdf` | 200 image/png hoặc application/pdf, tên tệp `{marker_id}.png` hoặc `{marker_id}.pdf`. PNG chính xác dùng cho EasyAR. PDF nhúng cùng pixel ở kích thước 80 × 80 mm, có tên/ID và dấu cắt bên ngoài. In 100%. |

Mọi route yêu cầu X-API-Key như cũ, không truyền key qua query. Lỗi422 `VALIDATION`/`DEVICE_UNKNOWN`,409 `DEVICE_ASSIGNED`/`PLANT_CHANGED`/`PLANT_ARCHIVED`/`PUMP_NOT_STOPPED`,404 `PLANT_NOT_FOUND`. Xóa/đổi binding chặn pump pending/running/uncertain, giữ đường STOP bình thường. GET/list bỏ cây archive; seed không chạy lại để hồi sinh cây. Không có WS type mới: client làm mới roster định kỳ, khi reconnect và sau mutation; dữ liệu realtime vẫn theo plantID hiện hữu.

Áp dụng migration 003, 004 và 005 cho DB cũ trước API mới. Xem [ADR-008](../decisions/ADR-008-self-service-plants.md) cho định danh, tệp marker, cache và giới hạn kiểm thiết bị.

Marker tạo mới dùng hai mức pixel đen và trắng. Tệp PNG đã cấp tiếp tục được phục vụ nguyên bytes theo marker ID. Ngoại lệ từ 09/12/2026 theo yêu cầu người dùng: hai mã mặc định `pot-01` và `pot-02` được cấp lại bằng ảnh hình học đen trắng, giữ nguyên cây và định danh. Ứng dụng mới chỉ nạp ảnh mới cho hai mã này. Máy chủ triển khai bản cập nhật sẽ phục vụ cùng ảnh mới ở cả PNG và PDF. Xem [ADR-009](../decisions/ADR-009-default-marker-reissue.md). Thiết bị tự động tưới hoặc dừng bơm chỉ khi `device_id` và `device_bound_at` vẫn trùng binding lúc đánh giá telemetry. Lệnh OFF thủ công tiếp tục dùng binding hiện tại. Khi đổi hoặc bỏ ghép cảm biến, cảnh báo mở được đóng tại thời điểm đổi binding. `GET /plants/{plant_id}/alerts?open=false` giữ lịch sử cảnh báo với `resolved_at`. Cảm biến mới có thể tạo lại cảnh báo cùng loại khi đủ điều kiện.

Backend so giờ nhận telemetry với `device_bound_at` để chọn mẫu cho binding hiện tại. `latest.received_at` là trường UTC bổ sung, có thể null ở dữ liệu trước migration 004. Mẫu mới nhất ưu tiên giờ nhận nếu có. Biểu đồ và `latest.time` vẫn dùng giờ đo theo quy tắc `ts` của telemetry. Cây seed có mốc ghép null tiếp tục đọc lịch sử cũ. Với binding có mốc, mẫu thiếu giờ nhận được giữ trong DB nhưng không xuất hiện trong summary, biểu đồ hay điều kiện cảnh báo của cây.

## 1. Định danh

| Thực thể | Định dạng | Ví dụ | Ghi chú |
|---|---|---|---|
| `device_id` | `^[a-z0-9-]{3,32}$` | `esp32-01` | **Bằng đúng username MQTT** của thiết bị (ACL dựa vào điều này) |
| `plant_id` | `^plant-[0-9]{2,}$` | `plant-01` | Cây có thể chưa ghép cảm biến. Một cảm biến chỉ ghép với tối đa một cây hoạt động. |
| `marker_id` | `^pot-[0-9]{2,}$` | `pot-01` | ID ảnh đích mà Unity đăng ký vào EasyAR lúc chạy. |
| `cmd_id` | UUID v4 | | Do Backend sinh |
| `species` | `tomato` | | MVP chỉ có một loài |

Dữ liệu seed: `plant-01` ↔ `esp32-01` ↔ `pot-01` (thiết bị thật), `plant-02` ↔ `esp32-02` ↔ `pot-02` (simulator).

## 2. MQTT

Broker là Mosquitto 2.x, `allow_anonymous false`. Username thiết bị bằng `device_id`. Tiền tố topic: `sg/v1`.

| Topic | Chiều | QoS | Retain | Payload |
|---|---|---|---|---|
| `sg/v1/devices/{device_id}/telemetry` | thiết bị → | 0 | không | Telemetry |
| `sg/v1/devices/{device_id}/status` | thiết bị → (cũng là LWT) | 0 | **có** | Status |
| `sg/v1/devices/{device_id}/cmd/pump` | backend → thiết bị | 1 | không | PumpCommand |
| `sg/v1/devices/{device_id}/cmd/pump/ack` | thiết bị → | 0 | không | PumpAck |

Thiết bị publish ở QoS 0 vì PubSubClient chỉ hỗ trợ QoS 0 khi publish. Thiết bị subscribe lệnh ở QoS 1. Keepalive MQTT là **15 giây**, nên LWT được phát sau khoảng 22 giây kể từ khi thiết bị mất kết nối.

**Telemetry** được gửi mỗi `TELEMETRY_INTERVAL_S` = 10 giây:
```json
{"ts": 1761900000, "seq": 1234, "soil_moisture_pct": 41.2, "soil_raw": 2310,
 "temp_c": 29.4, "humidity_pct": 71.0, "light_lux": 5300, "pump_on": false, "fw": "1.0.0"}
```
- `ts` là unix giây lấy từ NTP. Khi chưa đồng bộ NTP thì gửi `null`. Backend dùng giờ nhận nếu `ts` là `null` hoặc lệch quá 300 giây so với giờ server.
- Một cảm biến lỗi thì trường tương ứng là `null`, các trường còn lại vẫn gửi bình thường.
- `light_raw`: ADC 12 bit tùy chọn, nguyên 0–4095 hoặc `null`; module AO chưa hiệu chuẩn gửi giá trị này và `light_lux: null`. Latest/WS và lịch sử có cùng trường (bucket làm tròn trung bình ADC). Không dùng ADC thay lux trong sức khỏe/cảnh báo. Xem [ADR-010](../decisions/ADR-010-light-adc.md).
- Giới hạn hợp lệ: `soil_moisture_pct` 0–100, `temp_c` -20–80, `humidity_pct` 0–100, `light_lux` 0–200000. Giá trị ngoài khoảng bị coi là `null`.

**Status** (retained):
```json
{"online": true, "ip": "192.168.1.50", "rssi": -61, "fw": "1.0.0"}
```
LWT, được đăng ký khi connect: `{"online": false}`.

**PumpCommand**:
```json
{"cmd_id": "7b0c…", "action": "on", "duration_s": 10}
{"cmd_id": "9e1a…", "action": "off"}
```

**PumpAck**:
```json
{"cmd_id": "7b0c…", "status": "accepted", "ts": 1761900005}
{"cmd_id": "7b0c…", "status": "rejected", "reason": "cooldown", "retry_after_s": 42, "ts": 1761900005}
{"cmd_id": "7b0c…", "status": "done", "ran_s": 10, "stop_reason": "completed", "ts": 1761900015}
```
- `reason` thuộc `cooldown | busy | invalid_duration | invalid_payload`.
- `stop_reason` thuộc `completed | off_cmd | mqtt_lost | wifi_lost | max_duration`.
- Lệnh `on` nhận `accepted` rồi tới `done`, hoặc nhận `rejected`. Lệnh `off` nhận `done` ngay với `ran_s: 0`, đồng thời lệnh `on` đang chạy (nếu có) nhận `done` với `stop_reason: off_cmd`.
- Nếu ack `done` không gửi được vì mất kết nối, thiết bị giữ lại và gửi ngay khi kết nối lại.

## 3. Quy tắc an toàn bơm (firmware là nơi quyết định cuối cùng)

| Quy tắc | Giá trị | Ai kiểm tra |
|---|---|---|
| Thời lượng tối đa mỗi lần | `PUMP_MAX_S` = 30 giây | Firmware (từ chối) + Backend (422) |
| Nghỉ giữa hai lần chạy (tính từ lúc dừng) | `PUMP_COOLDOWN_S` = 60 giây | Firmware (từ chối) + Backend (409) |
| Đang chạy mà nhận thêm `on` | Từ chối với `busy` | Firmware |
| Mất MQTT hoặc WiFi trong lúc chạy | **Tắt ngay** | Firmware |
| Khởi động hoặc reset | Relay ở trạng thái TẮT trước khi `pinMode(OUTPUT)` | Firmware |
| Lệnh trùng `cmd_id` (QoS 1 có thể gửi lặp) | Bỏ qua, nhớ 8 `cmd_id` gần nhất | Firmware |
| Watchdog | `esp_task_wdt`, 10 giây | Firmware |
| Không có ack `accepted`/`rejected` trong 5 giây | Lệnh chuyển sang `timeout` | Backend |
| Có `accepted` nhưng không có `done` trong `duration_s + 10` giây | Lệnh chuyển sang `timeout` | Backend |

Giá trị trong `firmware/include/config.h` và `.env` phải bằng nhau. Nếu lệch, giá trị của firmware có hiệu lực.

## 4. REST API

- Base URL: `{API_BASE}/api/v1`. Mọi route trừ `/health` đều yêu cầu header `X-API-Key: <API_KEY>`.
- Thời gian dạng ISO 8601 UTC, ví dụ `2026-11-01T03:00:00Z`.
- Lỗi luôn theo dạng `{"error": {"code": "STRING", "message": "tiếng Việt", ...}}`.

| Method | Path | Mô tả | Thành công | Lỗi |
|---|---|---|---|---|
| GET | `/health` | Liveness, kèm trạng thái kết nối db và mqtt | 200 | 503 |
| GET | `/plants` | Danh sách PlantSummary | 200 | |
| GET | `/plants/{plant_id}` | Một PlantSummary | 200 | 404 `PLANT_NOT_FOUND` |
| GET | `/plants/{plant_id}/readings?from&to&bucket` | Chuỗi thời gian | 200 | 422 |
| POST | `/plants/{plant_id}/pump` | Gửi lệnh bơm | 202 | 409 `PLANT_CHANGED`/`PUMP_COOLDOWN`/`PUMP_BUSY`, 422 `VALIDATION`, 429 `RATE_LIMITED`, 503 `DEVICE_OFFLINE` |
| GET | `/pump-commands/{cmd_id}` | Trạng thái lệnh | 200 | 404 |
| POST | `/plants/{plant_id}/diagnose` | multipart, field `image` (jpeg/png, ≤ 5 MB) | 201 Diagnosis | 413 `FILE_TOO_LARGE`, 415 `UNSUPPORTED_MEDIA`, 429 `RATE_LIMITED`, 502 `MODEL_UNAVAILABLE` |
| GET | `/plants/{plant_id}/diagnoses?limit=10` | Lịch sử chẩn đoán | 200 | |
| GET | `/diseases/{label}` | Mục tri thức về bệnh | 200 | 404 |
| GET | `/plants/{plant_id}/alerts?open=true` | Cảnh báo | 200 | |

Mọi route có `X-API-Key` sai hoặc thiếu đều trả 401 `UNAUTHORIZED`. Lỗi 429 có thêm `retry_after_s` trong `error`.

**PlantSummary**:
```json
{
  "id": "plant-01", "name": "Cà chua 1", "species": "tomato",
  "device_id": "esp32-01", "marker_id": "pot-01", "map": {"x": 0.25, "y": 0.40},
  "device_online": true,
  "latest": {"time": "2026-11-01T03:00:00Z", "seq": 1234, "soil_moisture_pct": 41.2, "temp_c": 29.4,
             "humidity_pct": 71.0, "light_lux": 5300, "pump_on": false},
  "health": {"value": 1.0, "state": "healthy",
             "components": {"soil": 1.0, "temp": 1.0, "light": 1.0}, "disease_capped": false},
  "last_diagnosis": {"label": "tomato_healthy", "label_vi": "Lá khỏe", "confidence": 0.88,
                     "uncertain": false, "created_at": "2026-11-01T02:55:00Z"}
}
```
- `map.x` và `map.y` được chuẩn hóa về khoảng 0–1, gốc tọa độ ở góc trên trái của bản đồ vườn.
- `latest.seq` là `seq` của telemetry gốc (có thể null). Dùng để đo độ trễ và phát hiện mất gói.
- `latest` là `null` khi chưa có dữ liệu. `last_diagnosis` là `null` khi chưa chẩn đoán lần nào.
- Khi thiết bị offline: `health.value` là `null`, `health.state` là `"unknown"`.

**Readings**: `bucket` thuộc `raw | 1m | 5m | 15m | 1h`, mặc định `15m`. Khoảng thời gian mặc định là 24 giờ gần nhất, tối đa 2000 điểm. Mỗi điểm là giá trị trung bình trong bucket.
```json
{"plant_id": "plant-01", "bucket": "15m",
 "points": [{"time": "…Z", "soil_moisture_pct": 40.8, "temp_c": 29.1, "humidity_pct": 70.2, "light_lux": 5100}]}
```

**Pump**

```json
{"action":"on","duration_s":10,"expected_binding":{"device_id":"esp32-01","device_bound_at":null}}
```

- Khi mở xác nhận ON, client lưu `plant_id`, `duration_s` và cả hai trường binding từ `PlantSummary`. Khi gửi, chép nguyên chuỗi `device_bound_at` UTC hoặc gửi `null` rõ ràng cho binding seed. `duration_s` là số nguyên từ 1 đến 30.
- Backend kiểm lại hai trường binding dưới khóa thiết bị và trả 409 `PLANT_CHANGED` nếu khác. Client làm mới cây và yêu cầu người dùng xác nhận lại. Client cũ chỉ được bỏ `expected_binding` nếu cây vẫn ghép thiết bị với `device_bound_at = NULL` trong DB. Mỗi lần đổi hoặc bỏ ghép tạo mốc mới nên yêu cầu cũ thiếu binding bị chặn sau khi ghép lại.
- OFF thủ công gửi `{"action":"off"}` và dùng binding hiện hành. OFF tiếp tục bỏ qua busy, cooldown và rate limit khi thiết bị online và MQTT đã kết nối.
- Thành công trả 202 với `cmd_id`, `status: "sent"` và `binding`. Lỗi `PUMP_COOLDOWN`/`PUMP_BUSY` có `retry_after_s`. Client không tự gửi lại ON.

**PumpCommandStatus**:
```json
{"cmd_id": "…", "plant_id": "plant-01", "action": "on", "duration_s": 10, "source": "app",
 "binding": {"device_id": "esp32-01", "device_bound_at": null},
 "status": "done", "reason": null, "stop_reason": "completed", "ran_s": 10,
 "requested_at": "…Z", "acked_at": "…Z", "done_at": "…Z"}
```
- `status` thuộc `sent | accepted | rejected | done | timeout`.
- `source` thuộc `app | auto`.
- `binding` trong 202, GET trạng thái và WS `pump` là binding được lưu lúc gửi lệnh. GET và WS trả `binding: null` cho hàng trước migration 005 chưa rõ mốc gốc. Client đọc cả payload cũ thiếu trường này. Chỉ cập nhật trạng thái bơm của cây đang xem khi cả hai trường binding của lệnh khớp với cây.
- WS `pump` gửi `acked_at` và `done_at` UTC theo giờ nhận ACK của server. Trường chưa có giá trị trả null. Client so sánh với giờ nhận telemetry của cùng binding để ACK cũ không ghi đè số đo mới. Payload WS cũ có thể thiếu cả hai trường này.

**Diagnosis**:
```json
{
  "id": "uuid", "plant_id": "plant-01", "created_at": "…Z",
  "label": "tomato_early_blight", "label_vi": "Bệnh đốm vòng", "confidence": 0.91, "uncertain": false,
  "top_k": [{"label": "tomato_early_blight", "p": 0.91}, {"label": "tomato_target_spot", "p": 0.05},
            {"label": "tomato_septoria_leaf_spot", "p": 0.02}],
  "model_version": "mnv3l-v1-20261101", "inference_ms": 14.2,
  "advice": {"summary": "…", "actions": ["…"], "prevention": ["…"], "severity": "medium",
             "sources": [{"title": "…", "url": "…"}]}
}
```
- Bản A dùng xác suất đã hiệu chỉnh và ngưỡng riêng model-server trả về. Bản 10 nhãn dùng CONF_THRESHOLD (mặc định 0,6). Khi uncertain là true, advice là null và app yêu cầu chụp lại.
- `severity` thuộc `none | low | medium | high`.

## 5. WebSocket

Endpoint: `{API_BASE}/ws`. Ưu tiên header `X-API-Key`; chỉ dùng `?api_key=…` khi không có header để tương thích APK 0.7.9. Header sai không được fallback. Tối đa 32 kết nối đã xác thực mỗi worker; khi đầy từ chối handshake. Key sai thì server đóng kết nối với close code `4401`. Server đẩy sự kiện của **mọi** cây, client tự lọc theo `plant_id`. Server gửi `{"type": "ping"}` mỗi 20 giây. Client tự kết nối lại với backoff 1, 2, 4… tối đa 30 giây. Khi WebSocket lỗi, client chuyển sang polling `GET /plants` mỗi 5 giây.

```json
{"type": "reading", "plant_id": "plant-01", "device_bound_at": null, "latest": {…}, "health": {…}, "device_online": true}
{"type": "device_status", "device_id": "esp32-01", "plant_id": "plant-01", "device_bound_at": null, "online": false, "time": "…Z"}
{"type": "pump", "cmd_id": "…", "plant_id": "plant-01", "status": "accepted", "reason": null, "stop_reason": null}
{"type": "diagnosis", "plant_id": "plant-01", "diagnosis": {…Diagnosis…}}
{"type": "alert", "plant_id": "plant-01", "kind": "soil_dry", "message": "Đất khô (28%)", "time": "…Z"}
{"type": "ping"}
```

Với `reading` và `device_status`, client chỉ áp dụng sự kiện có `device_bound_at` trùng mốc ghép trên hồ sơ hiện tại. Client chỉ chấp nhận sự kiện từ phiên bản cũ thiếu trường này khi hồ sơ có mốc ghép null.

## 6. Cơ sở dữ liệu (`infra/db/init/001_schema.sql`)

```sql
CREATE EXTENSION IF NOT EXISTS timescaledb;
CREATE TABLE devices (
  id TEXT PRIMARY KEY, fw TEXT, online BOOLEAN NOT NULL DEFAULT false,
  last_seen TIMESTAMPTZ, ip TEXT, rssi INT);
CREATE TABLE plants (
  id TEXT PRIMARY KEY, name TEXT NOT NULL, species TEXT NOT NULL,
  device_id TEXT UNIQUE REFERENCES devices(id), marker_id TEXT UNIQUE,
  map_x REAL NOT NULL DEFAULT 0.5, map_y REAL NOT NULL DEFAULT 0.5,
  created_at TIMESTAMPTZ NOT NULL DEFAULT now());
CREATE TABLE readings (
  time TIMESTAMPTZ NOT NULL, device_id TEXT NOT NULL, seq INT,
  soil_moisture_pct REAL, soil_raw INT, temp_c REAL, humidity_pct REAL, light_lux REAL, pump_on BOOLEAN);
SELECT create_hypertable('readings', 'time');
CREATE INDEX ON readings (device_id, time DESC);
CREATE TABLE pump_commands (
  id UUID PRIMARY KEY, plant_id TEXT NOT NULL REFERENCES plants(id), device_id TEXT NOT NULL,
  action TEXT NOT NULL, duration_s INT, source TEXT NOT NULL DEFAULT 'app',
  status TEXT NOT NULL, reason TEXT, stop_reason TEXT, ran_s INT,
  requested_at TIMESTAMPTZ NOT NULL DEFAULT now(), acked_at TIMESTAMPTZ, done_at TIMESTAMPTZ);
CREATE TABLE diagnoses (
  id UUID PRIMARY KEY, plant_id TEXT NOT NULL REFERENCES plants(id),
  created_at TIMESTAMPTZ NOT NULL DEFAULT now(), label TEXT NOT NULL, confidence REAL NOT NULL,
  uncertain BOOLEAN NOT NULL, top_k JSONB NOT NULL, model_version TEXT NOT NULL,
  inference_ms REAL, image_path TEXT);
CREATE TABLE alerts (
  id BIGSERIAL PRIMARY KEY, plant_id TEXT NOT NULL REFERENCES plants(id), kind TEXT NOT NULL,
  message TEXT NOT NULL, created_at TIMESTAMPTZ NOT NULL DEFAULT now(), resolved_at TIMESTAMPTZ);
```
Seed dữ liệu ở `002_seed.sql`. Kiểm tra lại cú pháp `create_hypertable` theo đúng phiên bản TimescaleDB được pin.

## 7. Health index (chỉ Backend tính)

Hàm điểm theo khoảng:
```
score(x, lo, hi, m) = 1                          nếu lo ≤ x ≤ hi
                    = max(0, 1 − (lo − x)/m)     nếu x < lo
                    = max(0, 1 − (x − hi)/m)     nếu x > hi
```

Hồ sơ `tomato`:

| Thành phần | lo | hi | m | Trọng số ban ngày | Trọng số ban đêm |
|---|---|---|---|---|---|
| soil (`soil_moisture_pct`) | 40 | 70 | 20 | 0.5 | 0.625 |
| temp (`temp_c`) | 18 | 30 | 8 | 0.3 | 0.375 |
| light (`light_lux`) | 5000 | 50000 | 4000 | 0.2 | không tính |

Cách tính:
1. **Ban ngày** là 06:00–18:00 theo giờ `Asia/Ho_Chi_Minh` của bản ghi.
2. Lấy tổng có trọng số, rồi **làm tròn 3 chữ số thập phân** trước khi phân loại.
3. Nếu có chẩn đoán trong 24 giờ gần nhất mà nhãn không phải `*_healthy` và `uncertain = false`, thì `value = min(value, 0.6)` và `disease_capped = true`.
4. Phân loại `state`: `value ≥ 0.7` là `healthy`, `≥ 0.4` là `warning`, còn lại là `critical`.
5. Nếu thiết bị offline (`last_seen` cũ hơn `DEVICE_OFFLINE_AFTER_S` = 45 giây, hoặc nhận LWT) thì `value = null` và `state = "unknown"`.
6. Nếu một cảm biến là `null`, bỏ thành phần đó ra và chuẩn hóa lại trọng số của các thành phần còn lại.

**Test vector** (bắt buộc có trong test của Backend):

| # | soil | temp | light | Giờ | Bệnh 24 giờ | components (soil, temp, light) | value | state |
|---|---|---|---|---|---|---|---|---|
| 1 | 55 | 25 | 20000 | ngày | không | 1.0, 1.0, 1.0 | 1.0 | healthy |
| 2 | 30 | 25 | 20000 | ngày | không | 0.5, 1.0, 1.0 | 0.75 | healthy |
| 3 | 20 | 34 | 20000 | ngày | không | 0.0, 0.5, 1.0 | 0.35 | critical |
| 4 | 35 | 32 | 3000 | ngày | không | 0.75, 0.75, 0.5 | 0.7 | healthy |
| 5 | 55 | 15 | 0 | đêm (22:00) | không | 1.0, 0.625, — | 0.859 | healthy |
| 6 | 55 | 25 | 20000 | ngày | early_blight, conf 0.9 | 1.0, 1.0, 1.0 | 0.6 | warning |
| 7 | 25 | 25 | 20000 | ngày | không | 0.25, 1.0, 1.0 | 0.625 | warning |
| 8 | (bản ghi cũ 120 giây) | | | | | — | null | unknown |

## 8. Model và nhãn

`docs/contracts/labels.json` liệt kê nhãn theo thứ tự chỉ số đầu ra của model. Phase 05 có thể sắp xếp lại thứ tự, nhưng khi đó phải cập nhật file này.
```json
["tomato_bacterial_spot", "tomato_early_blight", "tomato_late_blight", "tomato_leaf_mold",
 "tomato_septoria_leaf_spot", "tomato_spider_mites", "tomato_target_spot",
 "tomato_yellow_leaf_curl_virus", "tomato_mosaic_virus", "tomato_healthy"]
```

**Model server** (nội bộ, cổng 8001, không mở ra ngoài khi deploy):
- `POST /predict`, multipart field `file`, trả về:
  `{"label", "confidence", "top_k": [{"label", "p"}×3], "model_version", "inference_ms"}`
- `GET /model/info` trả về `{"model_version", "labels", "input_size": 224, "preprocess": {...}, "dummy": false}`. `dummy` là `true` khi đang dùng model giả của Phase 06.
- `GET /health`.

**Tiền xử lý** (đọc từ `preprocess.json` do Phase 05 xuất ra, server không hard-code):
```json
{"resize": 256, "center_crop": 224, "color": "RGB",
 "mean": [0.485, 0.456, 0.406], "std": [0.229, 0.224, 0.225], "layout": "NCHW"}
```

`model_version` có dạng `mnv3l-v{N}-{yyyymmdd}`. Tri thức về bệnh nằm ở `backend/app/kb/diseases.vi.json`, khóa theo nhãn, mỗi mục gồm: `label_vi`, `summary`, `symptoms[]`, `actions[]`, `prevention[]`, `severity`, `sources[]`.

## 9. Biến môi trường và cổng (`infra/.env.example`)

```
POSTGRES_USER=sg
POSTGRES_PASSWORD=change-me
POSTGRES_DB=smartgarden
DATABASE_URL=postgresql+asyncpg://sg:change-me@db:5432/smartgarden
MQTT_HOST=mosquitto
MQTT_PORT=1883
MQTT_BACKEND_USER=backend
MQTT_BACKEND_PASSWORD=change-me
MQTT_DEVICE_CREDENTIALS=esp32-01:change-me,esp32-02:change-me
API_KEY=change-me
MODEL_SERVER_URL=http://model-server:8001
CONF_THRESHOLD=0.6
PUMP_MAX_S=30
PUMP_COOLDOWN_S=60
PUMP_ACK_TIMEOUT_S=5
DEVICE_OFFLINE_AFTER_S=45
APP_TZ=Asia/Ho_Chi_Minh
IMAGE_STORE_DIR=/data/images
AUTO_WATER_ENABLED=false
AUTO_STOP_ENABLED=true
```

| Dịch vụ | Cổng | Mở ra ngoài khi dev | Mở ra ngoài khi deploy |
|---|---|---|---|
| mosquitto | 1883 (8883 TLS) | có | chỉ 8883 |
| api | 8000 | có | không, đi qua Caddy 443 |
| model-server | 8001 | chỉ khi bật profile `debug` | **không** |
| db | 5432 | có (localhost) | **không** |

## 10. ACL Mosquitto (`infra/mosquitto/acl`)

```
user backend
topic readwrite sg/v1/#
topic read $SYS/#

pattern write sg/v1/devices/%u/telemetry
pattern write sg/v1/devices/%u/status
pattern read  sg/v1/devices/%u/cmd/pump
pattern write sg/v1/devices/%u/cmd/pump/ack
```
