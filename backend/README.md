# Backend FastAPI — Phase 04/06

API nhận MQTT, chỉ backend ghi TimescaleDB và tính health; app Android Unity chỉ gọi REST/WebSocket. Chạy **1 worker** vì consumer MQTT nằm trong process, nhiều worker sẽ ghi trùng. Phase06 đã nối chẩn đoán, lịch sử và kho tri thức10nhãn với model ONNX thật qua HTTP nội bộ.

## Chạy trên Windows

Tại root repo v2, giữ `infra/.env` hiện có:

```powershell
python infra/manage.py up
python infra/manage.py sim
python -m venv backend/.venv
backend/.venv/Scripts/python -m pip install -e 'backend[test]'
backend/.venv/Scripts/python -m pytest -c backend/pyproject.toml backend/tests -m 'not integration' -q
backend/.venv/Scripts/python -m pytest -c backend/pyproject.toml backend/tests -m integration -q
backend/.venv/Scripts/python -m ruff check backend
python scripts/validate_contracts.py
```

GNU Make nếu có: `make up`, `make sim`, `make test`, `make lint` với PYTHON là interpreter có dependency backend/model-server. Không chạy integration song song: tests dừng/khởi động simulator/model-server v2, thêm dữ liệu tổng hợp qua MQTT/API, không xóa DB. Drying dùng `simulator.Scenario('drying')`, tăng120 giây mô phỏng/mẫu gửi sau1,1 giây thật; evidence ghi rõ accelerated. Ban ngày đất khô với temp/light tốt chỉ xuống health0,5; test riêng ghép dry+hot để kiểm critical, không sửa công thức. Không phải ESP32 thật.

Compose mặc định API8000/MQTT1883/DB5432; máy hiện tại chọn API**8002**, MQTT1884, DB5433 để tránh stack cũ. `/health` phải status=ok/db=mqtt=connected và `/openapi.json` version0.4.0 trước khi gửi lệnh. Windows có thể bind IPv4/IPv6 tới process khác nhau trên cùng cổng; kiểm tra đúng host/port. Không dừng service cũ để giải phóng cổng.

API non-root uid10001, volume images lưu JPEG của chẩn đoán thành công. Schema tạo bởi `infra/db/init`, không có `create_all`. DB lỗi trả503, MQTT reconnect backoff1→30s. MQTT invalid bị bỏ, log device/count, không payload/secret. WS queue64/client, send timeout5s, đầy đóng1013; ping20s; key sai đóng4401. Access log tắt và Uvicorn WS query key được redact.

## REST và WebSocket

Đặt biến `SG_API_KEY` bằng API_KEY trong file local được ignore; không đưa key vào source/log. Ví dụ PowerShell:

```powershell
$apiBase = 'http://127.0.0.1:8002'
$apiHeader = "X-API-Key: $env:SG_API_KEY"
curl.exe "$apiBase/health"
curl.exe -H $apiHeader "$apiBase/api/v1/plants"
curl.exe -H $apiHeader "$apiBase/api/v1/plants/plant-02"
curl.exe -H $apiHeader "$apiBase/api/v1/plants/plant-02/readings?bucket=15m"
curl.exe -H $apiHeader "$apiBase/api/v1/plants/plant-02/readings?from=2026-10-16T00:00:00Z&to=2026-10-17T00:00:00Z&bucket=raw"
'{"action":"on","duration_s":3,"expected_binding":{"device_id":"esp32-02","device_bound_at":null}}' | curl.exe -H $apiHeader -H 'Content-Type: application/json' --data-binary '@-' "$apiBase/api/v1/plants/plant-02/pump"
'{"action":"off"}' | curl.exe -H $apiHeader -H 'Content-Type: application/json' --data-binary '@-' "$apiBase/api/v1/plants/plant-02/pump"
curl.exe -H $apiHeader "$apiBase/api/v1/pump-commands/<cmd_id-từ-202>"
curl.exe -H $apiHeader "$apiBase/api/v1/plants/plant-02/alerts?open=true"
curl.exe -H $apiHeader "$apiBase/api/v1/plants/plant-02/alerts?open=false"
curl.exe -F image=@ml/artifacts/release/samples/00_tomato_bacterial_spot.jpg -H $apiHeader "$apiBase/api/v1/plants/plant-02/diagnose"
curl.exe -H $apiHeader "$apiBase/api/v1/plants/plant-02/diagnoses?limit=10"
curl.exe -H $apiHeader "$apiBase/api/v1/diseases/tomato_healthy"
```

Ví dụ ON dùng binding seed. Khi xác nhận trên hồ sơ thực tế, lấy cả `device_id` và `device_bound_at` từ summary của cây đã chọn.

OpenAPI ở `/docs`, JSON `/openapi.json`; bản xuất `docs/contracts/openapi.generated.json` chỉ tham khảo. Schema/fixtures và README contracts là nguồn sự thật. WS: `/ws` với header `X-API-Key` (APK 0.7.9 còn dùng query); tối đa 32 kết nối mỗi worker, mọi cây được broadcast; client tự lọc plant_id. Không log URL chứa key. Android cần cùng mạng và URL LAN củaPC, không dùng127.0.0.1 trên điện thoại. Android chặn HTTP cleartext theo mặc định: Phase07 cấu hình dev network security hoặc Phase12 HTTPS/WSS qua Caddy; Task04 chưa tạo manifest Unity.

## An toàn và chẩn đoán Phase06

`AUTO_WATER_ENABLED=false` mặc định. Bật rõ trong env khi cần: soil<30 ba mẫu liên tiếp, không có ON trong10phút, ON5s vẫn qua guard chung. `DEV_CORS=false` mặc định, có thể bật true ở dev. Max30/cooldown60/ack5/offline45 phải khớp firmware.

ADR-003/contracts v1.1 chốt online/all-null→unknown, ACK ts0→giờ nhận server, ACK đúng device+UUID, terminal idempotent, late done sau timeout, ran_s thực không clamp. OFF bỏ busy/cooldown/rate; ON pending sent cũng busy. Timeout không chứng minh relay đã dừng, không tự retry ON. Credential broker bảo vệ publisher qua ACL; ai có credential backend có quyền publish toàn sg/v1, backend không thay broker authentication.

Phase06 dùng `DiagnosisService` với HTTPX10s (cả thời hạn tổng), validate response/nhãn/top3 trước insert. Request ảnh cần field `image`, JPEG/PNG≤5MiB; rỗng/hỏng/kích thước không hỗ trợ→400, quá lớn→413, sai loại→415. Kích thước tối đa8192/cạnh,20triệu pixel,tỉ lệ≤32:1. Giới hạn6ảnh hợp lệ/phút/cây trong RAM (tính cả lỗi model), vượt→429/retry_after_s. PNG/RGB/EXIF được xử lý; gửi byte gốc sang model, lưu JPEG chất lượng95 đã bỏ EXIF tạiIMAGE_STORE_DIR/YYYY/MM/UUID.jpg. Lỗi model/timeout/JSON không hợp lệ→502MODEL_UNAVAILABLE, dọn ảnh lỗi; DB lỗi→503. Backend vẫn có thể phục vụ khi model down; health giữ shape contract db/mqtt, trạng thái model kiểm qua health của service nội bộ.

`repository.summary()` đọc mọi bệnh xác nhận trong24h để cap health, kể cả lần gần nhất là uncertain hoặc khỏe. `label_vi`/advice lấy từ KB tiếng Việt có nguồn, không dùng LLM lúc chạy. `confidence<CONF_THRESHOLD` (mặc định0.6)→uncertain/advice=null; không đồng nghĩa confidence cao là đúng. History limit1–100, mới nhất trước; WS diagnosis sau commit. API version0.4.0 được giữ để tương thích probe04.

ModelA: PV98.95% nhưng PlantDoc24/68=35.29%; confidence≥0.6 chỉ10/21đúng, threshold.target_met=false. Chưa calibration/field/Honoraccuracy; PlantDoctest đã dùng chọn model/ngưỡng nên cóselectionbias. Không dùng chẩn đoán để tự động dùng thuốc. Chi tiết release/modelcard và handoff06; không train lại trong06. Kho tri thức chỉ là hướng dẫn tĩnh theo nhãn, cần đối chiếu cây thật.

Evidence06 ở`model-server/evidence/`. Có thể đặt INTEGRATION_EVIDENCE_DIR=model-server/evidence/regression04 để giữ bằng chứng regression tách khỏi04. Kiểm thử06 dùngplant01 với telemetrysynthetic, không phảiESP32; chỉbơm simulatorplant02 trong regression04. Giữ hardware03DEFERRED.
