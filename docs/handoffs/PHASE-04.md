# Handoff — Phase 04: Backend API, ingest, health và điều khiển bơm

- Agent/phiên: Codex desktop, Task04; không có subagent.
- Ngày: 2026-10-16, Asia/Bangkok (+07:00); dữ liệu DB/API lưu UTC.
- Branch: `task/04-backend-api`. Implementation SHA: `084405432822bf6402655515b5e7c342446fa074`.
- Dependency: 01/02 đã review PASS; software03 PASS snapshot `ed6cff6ccbc13e2ad09cdc30d4abfc3fa3b231ef`. Hardware03 **DEFERRED / NOT VERIFIED** theo người dùng.
- Kết quả: đã triển khai phần mềm04, chờ review độc lập; **không tự gán PASS**, không mở05. DoD drying có giới hạn toán học được ghi riêng bên dưới.

## 1. Đã làm

- FastAPI/Pydantic2, SQLAlchemy2 async+asyncpg, aiomqtt; lifespan quản lý MQTT/offline watcher/pump timeout/ping. Docker Python3.12.11, user10001, đúng1worker. Không create_all; giữ schema DB/volume v2.
- MQTT validate strict, range cảm biến→null, timestamp null/lệch>300s→giờ nhận; upsert thiết bị, lưu readings, tính health, phát WS sau commit. Thiết bị chưa mapping vẫn lưu readings. Payload sai tăng counter/log device, không ghi credential/payload.
- REST plants/summary, readings raw/1m/5m/15m/1h bằng Timescale time_bucket, tối đa2000 điểm; pump/status/alerts; API key; error envelope tiếng Việt; CORS dev tùy chọn. Chẩn đoán/lịch sử/tri thức bệnh là **501 stub Phase06**, không gọi model server.
- Health đúng8vectors, ngày/đêm Việt Nam, chuẩn hóa null, làm tròn trước phân loại, cap bệnh trong24h. Online/all-null trả unknown theo ADR-003.
- Pump: serial hóa theo device, sent cũng busy, cooldown từ terminal ON/timeout bound, OFF không bị busy/cooldown/rate chặn, ON6/phút, correlation UUID+device, chống duplicate/regression, late done sau timeout, ACK ts0 dùng giờ nhận. Timeout không được coi là xác nhận relay OFF.
- Alerts soil_dry/heat/offline, dedup từng loại/cây, resolve; autowater mặc địnhfalse, chỉ ON5s sau3mẫu khô và không có ON10phút, qua cùng guard.
- WS auth4401, queue64/client/send timeout5s/overflow đóng1013, ping20s. Access log tắt; filter riêng che query api_key trong log handshake của Uvicorn.
- Compose API bỏ profile app, healthcheck/depends_on/images volume; manage.py up/Makefile test/lint và audit phù hợp API runtime. Không chạm Unity/EasyAR/Honor/assetV3, firmware, model hay bản cũ.

## 2. File chính

| Phạm vi | Mục đích |
|---|---|
| `backend/app/` | DTO/ORM, repository, MQTT, health, pump, alerts, WS, auth/errors/lifespan |
| `backend/tests/` | Unit/contract và3ca integration thật |
| `backend/tools/` | Xuất OpenAPI từ API đang chạy; kiểm source hash/runtime không đọc container env |
| `backend/{Dockerfile,pyproject.toml,README.md}` | Runtime pin, chạy1worker/non-root, curl từng route và điểm nối Phase06/07 |
| `infra/{docker-compose.yml,manage.py,audit.py,.env.example}`, `Makefile` | API mặc định/health và lệnh kiểm tra |
| `docs/decisions/ADR-003-backend-safety-semantics.md` | Quyết định contract v1.1 |
| `docs/contracts/`, `scripts/{validate_contracts.py,tests/test_contracts.py}` | Fixtures/schema bổ sung, semantic oracle v1.1 và OpenAPI tham khảo |
| `backend/evidence/` | Log kiểm chứng và dữ liệu đo tổng hợp thực chạy qua network/DB |

## 3. Kiểm chứng thực thi

Lệnh chạy từ root repo v2. Python host3.12.7/venv; container3.12.11. Không có GNU Make trong PATH nên chạy lệnh Python tương đương target; không tuyên bố đã chạy GNU Make.

```powershell
python infra/manage.py up
backend/.venv/Scripts/python -m pytest -c backend/pyproject.toml backend/tests -m 'not integration' -q
backend/.venv/Scripts/python -m pytest -c backend/pyproject.toml backend/tests -m integration -q -s
backend/.venv/Scripts/python -m ruff check backend
backend/.venv/Scripts/python scripts/validate_contracts.py
backend/.venv/Scripts/python -m unittest discover -s scripts/tests -v
python -m pytest simulator/tests -q
backend/.venv/Scripts/python backend/tools/export_openapi.py --base-url http://127.0.0.1:8002
backend/.venv/Scripts/python backend/tools/verify_runtime.py
python infra/audit.py
```

| Mục | Kết quả / evidence |
|---|---|
| Unit/contract backend |87passed; `backend/evidence/unit-tests.txt`.8vectors, null/day boundaries/disease age, pump guard/receipt deadlines/idempotency/spoof/OFF/overrun, parse/ts, alerts, auto default/10m, HTTP401/422/501, WS4401 và client chậm |
| Integration thật |3passed,87deselected trong146,01s: simulator10s/25s→REST/WS→ON3s accepted/done→409cooldown→OFF→LWT offline; drying+ACK boundaries trên plant02; synthetic plant01 all-null/range/out-of-order/2correlation OFF và offline watcher. `backend/evidence/integration-final.txt` |
| REST/WS contract |Mọi response/sự kiện được nhận trong tests đều qua JSON Schema; semantic oracle khi có đủ ngữ cảnh. Readings kiểm cả5bucket và thứ tự thời gian; lỗi401/404/409/422/503/501 theo envelope |
| Regression |111simulator tests,15bootstrap tests;20schemas,50valid/15invalid/8vectors. Logs `simulator-tests.txt`, `bootstrap-tests.txt`, `contracts.txt` |
| Lint |Ruff sạch, `ruff.txt` |
| Compose/identity |Broker+DB+API healthy, `/health` connected/connected; runtime uid10001, versions và SHA256 từng app file trùng workspace: `runtime-identity.json`, `compose-state.txt`, `infra-audit.txt` |
| OpenAPI |11HTTPpaths/15models, `/docs` và `/openapi.json`; snapshot `docs/contracts/openapi.generated.json`, không thay nguồn hợp đồng |

### Drying — ghi đúng giới hạn DoD

`backend/evidence/live-boundaries-drying.json` ghi các mốc UTC, soil và health trên **plant-02**. Dữ liệu dùng đúng `simulator.Scenario('drying')`, tăng120giây mô phỏng/mẫu và gửi mỗi1,1giây thật, qua broker/DB/API thật; không phải cảm biến ESP32, không phải35phút wall-clock.

Lượt cuối ngày16/10 (+07:00): **16:42:13,619 healthy1,000** (soil54,92); **16:42:32,434 warning0,674** (soil26,97). Ca riêng dry+hot tại **16:42:52 critical0,277** (soil0/temp35,96°C). Bơm3s có accepted16:42:01,296/done16:42:04,308; LWT offline sau3,656s kể từ dừng simulator. Probe ngừng telemetry nhưng giữ MQTT kết nối được watcher đánh offline lúc16:43:59,565, sau46,125s. Các timestamp API/evidence gốc vẫn là UTC, không sửa để trình diễn.

Ban ngày, khi temp/light đều đạt1, soil giảm tới0 chỉ cho health `0*.5 + 1*.3 + 1*.2 = .5` (**warning**). Vì vậy drying đơn thuần không thể thực hiện lời mô tả healthy→warning→critical trong prompt04 vào buổi chiều này. Contract thắng prompt: giữ nguyên8vectors/công thức; evidence ghi **healthy→warning** của drying, sau đó **ca riêng dry+hot→critical** (soil0, khoảng36°C, health≈.277). Không đổi công thức hay giả thời gian để tạo critical. Ban đêm temp đạt1 có đáy.375, drying mới có thể tới critical. Reviewer cần chấp nhận giới hạn/diễn giải DoD này; không đánh dấu pure daytime drying→critical đạt.

### Các lần lỗi trước đã xử lý

- Cổng8000 Windows trả dịch vụ khác ở127.0.0.1 nhưng v2 ởlocalhost; lượt đầu không có integration PASS. Chuyển **chỉ API v2** sang8002 trong file.env ignored; MQTT1884/DB5433 giữ nguyên. Tests kiểm OpenAPI version0.4.0 trước gửi lệnh. Không dừng dịch vụ cũ.
- Lượt DB thật phát hiện asyncpg không nhận chuỗi làm interval; đổi tham số sang timedelta, kiểm lại đủ5bucket.
- Assertion drying critical ban ngày mâu thuẫn công thức, đã sửa kiểm thử để mô tả đúng hai ca như trên.
- Khi chuyển probe sang plant02, seq0 có thể trùng bản ghi simulator cũ; test từng đọc nhầm trạng thái offline cũ. Dùng seqbase ngẫu nhiên và yêu cầu online+đúngseq trước ghi nhận. Log trước sửa: `integration-before-seq-correlation-fix.txt`; targeted rerun `integration-drying.txt`, rồi chạy lại toàn bộ3ca ở log cuối. Không dùng log lỗi làm bằng chứng PASS.
- Unit dùng Starlette TestClient còn1DeprecationWarning về alias BlockingPortal từ AnyIO; không che warning, runtime/integration không báo lỗi đó.

## 4. Chạy lại và điểm nối

README backend có lệnh đầy đủ/curl từng route. API máy hiện tại `http://127.0.0.1:8002`; điện thoại dùng `http://<PC-LAN-IP>:8002`. API_KEY lấy từ `.env` local, không đính kèm handoff. WS `/ws?api_key=...` phải tránh ghi URL chứa key vào log. Android chặn HTTP cleartext: Phase07 cấu hình dev network security hoặc Phase12 dùng HTTPS/WSS; không đổi app sang web.

Phase06 thay stub trong main.py, thêm `app/kb/diseases.vi.json` và model client nội bộ. Repository đã đọc diagnosis/cap; mapping label_vi hiện là10nhãn tiếng Việt tối thiểu để Phase06 chuyển sang KB. Broadcast luôn sau commit. Config autowater=false mặc định. Sau tests giữ broker/DB/API và simulator v2 chạy để review.

## 5. CONTRACT CHANGE

**CONTRACT CHANGE: ADR-003 / v1.1.** Làm rõ online/no-components→unknown; ACK server receipt-time/ts0; UUID+device/terminal transitions/late done; ran_s thực có thể vượt requested nhưng vẫn0–30; OFF bypass và cooldown bảo thủ sau timeout. Cập nhật README/changelog, oracle, bootstrap tests và7fixtures; thêm2schema output health/alerts trước đây mô tả bằng chữ. Không đổi shape MQTT/REST cũ, nhãn, DB schema hoặc protocol prefix sg/v1. ADR/contract/tests nằm cùng commit implementation.

## 6. BLOCKED / DEFERRED

- Không có blocker môi trường còn mở cho phần mềm04. Chờ review độc lập; quản lý giữ TASKS.md/task-threads.json/AGENTS.md/reviews, Task04 không cập nhật các file đó.
- Hardware03 vẫn DEFERRED: chưa có ESP32/relay/cảm biến, không flash/điều khiển thiết bị. Người dùng sẽ báo khi có; checklist trong handoff03 giữ nguyên. Không lấy integration simulator để nhận hardware PASS.
- DoD pure daytime drying→critical không đạt vì công thức như mục3; không che bằng test ghép dry+hot.

## 7. Giới hạn kỹ thuật

- Timeout/loss/reset/outbox RAM không chứng minh trạng thái relay; firmware vẫn là lớp an toàn cuối cùng. Backend không tự retry ON. Thời gian done/cooldown dùng giờ xử lý ACK server nên queued ACK chậm kéo dài nghỉ bảo thủ; ts0 không tạo epoch1970.
- ACK actual ran_s>30 sai contract bị loại và command có thể timeout; không clamp để nhận an toàn phần cứng. Broker ACL xác thực publisher; backend chỉ kiểm topic-device-command, không chống được credential backend bị lộ.
- Rate limiter và WS queues trong RAM, yêu cầu1worker; restart mất cửa sổ rate nhưng cooldown/command trong DB. Hiện là API key chung cho MVP, bảo mật triển khai/TLS thuộc11/12.
- Tests tích hợp thêm dữ liệu **synthetic** vào DB v2 qua backend; không xóa để làm sạch test và không coi plant01 synthetic là thiết bị thật. Không sửa/xóa volume hoặc service ngoài v2.
- Đối chiếu API với tài liệu chính thức [FastAPI lifespan](https://fastapi.tiangolo.com/advanced/events/), [SQLAlchemy async](https://docs.sqlalchemy.org/en/20/orm/extensions/asyncio.html), [aiomqtt reconnect](https://aiomqtt.bo3hm.com/reconnection) và source/signature các bản đang cài; versions thực ở runtime-identity.json.

## 8. Đề xuất cho phase khác

- Phase06 nối chẩn đoán/KB đúng contract; Phase07/09 dùng unknown khi cảm biến thiếu và xử lý 409/503/timeout, không tự retry ON không rõ trạng thái.
- Phase10/11 kiểm nhiều giờ, lỗi mạng/TLS, tải và thiết bị thật khi có; các test phần mềm hiện tại không thay kiểm timing/relay/watchdog03.
- Không mở05, merge/push hoặc tự nghiệm thu. Dừng chờ reviewer04.
