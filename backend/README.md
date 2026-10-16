# Backend FastAPI — Phase 04

API nhận MQTT, chỉ backend ghi TimescaleDB và tính health; app Android Unity chỉ gọi REST/WebSocket. Chạy **1 worker** vì consumer MQTT nằm trong process, nhiều worker sẽ ghi trùng. Diagnose/diagnoses/diseases trả501, dành Phase06.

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

GNU Make nếu có: `make up`, `make sim`, `make test`, `make lint` với PYTHON là interpreter có dependency backend. Không chạy integration song song: tests chỉ dừng/khởi động simulator v2, thêm dữ liệu tổng hợp qua MQTT/API, không xóa DB. Drying dùng `simulator.Scenario('drying')`, tăng120 giây mô phỏng/mẫu gửi sau1,1 giây thật; evidence ghi rõ accelerated. Ban ngày đất khô với temp/light tốt chỉ xuống health0,5; test riêng ghép dry+hot để kiểm critical, không sửa công thức. Không phải ESP32 thật.

Compose mặc định API8000/MQTT1883/DB5432; máy hiện tại chọn API**8002**, MQTT1884, DB5433 để tránh stack cũ. `/health` phải status=ok/db=mqtt=connected và `/openapi.json` version0.4.0 trước khi gửi lệnh. Windows có thể bind IPv4/IPv6 tới process khác nhau trên cùng cổng; kiểm tra đúng host/port. Không dừng service cũ để giải phóng cổng.

API non-root uid10001, volume images dànhPhase06. Schema tạo bởi `infra/db/init`, không có `create_all`. DB lỗi trả503, MQTT reconnect backoff1→30s. MQTT invalid bị bỏ, log device/count, không payload/secret. WS queue64/client, send timeout5s, đầy đóng1013; ping20s; key sai đóng4401. Access log tắt và Uvicorn WS query key được redact.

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
'{"action":"on","duration_s":3}' | curl.exe -H $apiHeader -H 'Content-Type: application/json' --data-binary '@-' "$apiBase/api/v1/plants/plant-02/pump"
'{"action":"off"}' | curl.exe -H $apiHeader -H 'Content-Type: application/json' --data-binary '@-' "$apiBase/api/v1/plants/plant-02/pump"
curl.exe -H $apiHeader "$apiBase/api/v1/pump-commands/<cmd_id-từ-202>"
curl.exe -H $apiHeader "$apiBase/api/v1/plants/plant-02/alerts?open=true"
curl.exe -H $apiHeader "$apiBase/api/v1/plants/plant-02/alerts?open=false"
curl.exe -X POST -H $apiHeader "$apiBase/api/v1/plants/plant-02/diagnose"
curl.exe -H $apiHeader "$apiBase/api/v1/plants/plant-02/diagnoses?limit=10"
curl.exe -H $apiHeader "$apiBase/api/v1/diseases/tomato_healthy"
```

OpenAPI ở `/docs`, JSON `/openapi.json`; bản xuất `docs/contracts/openapi.generated.json` chỉ tham khảo. Schema/fixtures và README contracts là nguồn sự thật. WS: `ws://<PC-LAN-IP>:8002/ws?api_key=<key-local>`, mọi cây được broadcast; client tự lọc plant_id. Không log URL chứa key. Android cần cùng mạng và URL LAN củaPC, không dùng127.0.0.1 trên điện thoại. Android chặn HTTP cleartext theo mặc định: Phase07 cấu hình dev network security hoặc Phase12 HTTPS/WSS qua Caddy; Task04 chưa tạo manifest Unity.

## An toàn và điểm nối Phase06

`AUTO_WATER_ENABLED=false` mặc định. Bật rõ trong env khi cần: soil<30 ba mẫu liên tiếp, không có ON trong10phút, ON5s vẫn qua guard chung. `DEV_CORS=false` mặc định, có thể bật true ở dev. Max30/cooldown60/ack5/offline45 phải khớp firmware.

ADR-003/contracts v1.1 chốt online/all-null→unknown, ACK ts0→giờ nhận server, ACK đúng device+UUID, terminal idempotent, late done sau timeout, ran_s thực không clamp. OFF bỏ busy/cooldown/rate; ON pending sent cũng busy. Timeout không chứng minh relay đã dừng, không tự retry ON. Credential broker bảo vệ publisher qua ACL; ai có credential backend có quyền publish toàn sg/v1, backend không thay broker authentication.

Phase06 thay `plant_stub`/`disease_stub` trong `app/main.py`, thêm `app/kb/diseases.vi.json`, model client nội bộ và ghi diagnoses bằng session; `repository.summary()` đã đọc diagnosis gần nhất và mọi bệnh xác nhận trong24h để cap health. Mapping label_vi tạm theo10nhãn trong repository; Phase06 chuyển sang KB có nguồn. Hub `broadcast(event)` gọi sau commit. `readings` dùng Core Table vì hypertable không cóPK; các bảng khác ORM SQLAlchemy2 async.
