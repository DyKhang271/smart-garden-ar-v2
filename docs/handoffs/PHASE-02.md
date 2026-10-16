# Handoff — Phase 02: Docker, broker, database và simulator

- **Agent/phiên:** Codex desktop, Task 02; không có subagent.
- **Ngày:** 2026-10-16 (Asia/Bangkok).
- **Branch / implementation:** `task/02-infra-simulator` @ `295802654f3f28977bafcb3d31a05c37db59cdf5`.
- **Bản sửa review mới nhất:** R3 tại `d01a3d59442000311c692f013d434a09750b4dfc`; 111 tests, validator/bootstrap và image regression đạt; chờ reviewer nghiệm thu lại. R2 tại `504bf3196191cd7e42dfd8a3343a184b4f4a0a45`. Các số 45/51 tests ở phần trước là lịch sử.
- **Snapshot bàn giao:** các commit sau implementation chỉ thêm/chuẩn hóa handoff và bằng chứng; lấy SHA cuối bằng `git rev-parse HEAD`.
- **Kết quả:** 🟨 Đã triển khai và chạy đủ DoD; **chờ review độc lập**, chưa tự nghiệm thu PASS hoặc mở Task 03.
- **Dependency:** Task 01 PASS snapshot `e2bdcd9b2e179b14b09cd16246876bd37e54af1e`, R1 CLOSED theo kết luận hiện tại đầu file review.

## 1. Đã làm

- Compose project `smart-garden-ar-v2`, network/volume riêng; broker Mosquitto 2.0.22 và TimescaleDB 2.17.2-pg16 có healthcheck. API/model-server chỉ là khung profile app, chưa có runtime.
- `.env.example` đủ biến contract; công cụ init tạo secret ngẫu nhiên trong `.env` được ignore. Script tạo password file idempotent, 3 accounts; runtime copy password vào tmpfs Linux, owner mosquitto/mode 0600, tránh quyền NTFS không đúng trên bind mount Windows.
- SQL schema giữ nguyên contract §6; DB volume v2 mới có 2 seed đúng ID/tên/vị trí và hypertable readings. Chưa bật retention tự xóa dữ liệu.
- Simulator Python 3.12 + aiomqtt: client riêng mỗi device, auth theo device_id, 5 scenarios, chu kỳ sáng theo giờ Việt Nam, telemetry 10s/seq/ts, status/LWT retained, keepalive 15s.
- Pump class thuần làm tham chiếu Phase 03: max 30s, cooldown 60s từ lúc dừng, busy, invalid payload/duration, FIFO 8 UUID (không phân biệt hoa/thường), off cho cả hai correlation, mất MQTT/WiFi dừng và giữ ack trong RAM. Vòng safety 100ms chạy riêng để publish mạng bị chặn không chặn deadline.
- Makefile và công cụ Python tương đương cho Windows; probes Docker/MQTT thật có thể chạy lại, không log secret.

## 2. File chính

| File | Mục đích |
|---|---|
| `infra/docker-compose.yml`, `.env.example` | Service/network/volumes, profiles, biến môi trường |
| `infra/mosquitto/` | Auth, ACL, password generation, quyền runtime |
| `infra/db/init/001_schema.sql`, `002_seed.sql` | Contract DB, seed mới |
| `infra/manage.py`, `Makefile` | Lệnh up/down/sim/psql/mqtt-sub |
| `infra/verify.py`, `audit.py` | Probe thật, kiểm tra cấu hình không in secrets |
| `simulator/{pump,scenarios,device,sim}.py` | Logic safety, kịch bản và adapter MQTT |
| `simulator/tests/`, `requirements*.txt`, `Dockerfile` | 45 tests và môi trường pin version |
| `infra/README.md`, `simulator/README.md` | Cách chạy, giới hạn và điểm nối phase sau |

## 3. Kiểm chứng DoD

Lệnh chạy tại repo v2. GNU Make không có trong PATH nên dùng Python/Docker trực tiếp tương ứng các target; không tuyên bố đã chạy GNU Make.

```text
python infra/manage.py init
Tạo .env ngẫu nhiên; sửa host ports MQTT=1884, DB=5433 vì broker cũ đang dùng 1883.
python infra/manage.py passwd
Đã chạy hai lần; đúng 3 accounts, không thêm trùng.
python infra/manage.py up
Tạo volume v2 mới; mosquitto/db healthy. Sau chỉnh health DB dùng TCP, chạy lại up đạt.
python infra/manage.py sim
Build Python 3.12.11 image; simulator esp32-02/drying chạy.
python -m pytest simulator/tests -v
45 passed, 2.26s (host Python 3.12.7).
python scripts/validate_contracts.py
18 schemas; 43 valid; 15 invalid; 8 health vectors; RESULT PASS, exit 0.
python -m unittest discover -s scripts/tests -v
15 tests OK, exit 0.
python infra/verify.py --full --multi
RESULT PASS; broker/DB/simulator thật, không thấy output thiết bị sai schema.
python infra/audit.py
RESULT PASS; SQL/ACL khớp contract, compose profiles/network/ports, secrets ignored,
3 users, versions và DB volume creation timestamp.
```

| DoD | Kết quả thực thi | Bằng chứng |
|---|---|---|
| Stack mới lên healthy | Broker/DB healthy, DB volume tạo `2026-10-16T07:22:18Z`, seed được tạo sau đó. Không lấy test/log stack cũ | `evidence/PHASE-02-audit.txt`, `PHASE-02-db.txt` |
| Anonymous/ACL | Anonymous bị từ chối; esp32-02 ghi status esp32-01 không đến backend trong 2s; positive control ghi topic mình đến được. Đọc chéo lệnh cũng bị chặn | `PHASE-02-live.txt` |
| SQL seed/hypertable | `SELECT * FROM plants ORDER BY id; SELECT * FROM timescaledb_information.hypertables;` qua psql trong container: 2 cây, đúng tomato/device/marker/map; public.readings tồn tại, extension 2.17.2 | `PHASE-02-db.txt`, `PHASE-02-live.txt` |
| Telemetry/status/LWT | CLI mosquitto_sub backend đọc status và telemetry; probe đo interval 10.05s. Pause simulator: LWT sau 21.70s; docker kill: 0.36s vì đóng socket. Subscriber mới nhận offline retained; khởi động lại thấy online | `PHASE-02-mqtt-sub.txt`, `PHASE-02-live.txt` |
| Pump command | Dùng mosquitto_pub backend qua container: accepted→done ran_s=2; UUID hoa/thường khử lặp; busy; invalid_duration=31; cooldown retry_after_s=60; off đang chạy và idle. Ngắt MQTT bằng client-ID takeover: done/mqtt_lost giữ qua reconnect, gửi sau 2.06s | `PHASE-02-live.txt` |
| Nhiều device/scenario | Hot esp32-01 và night esp32-02 đồng thời; nhiệt 25.10→26.16°C, night lux=0. Bơm 25s: đất +19.11 điểm %/10.02s, gần cap 85% (mẫu nhiễu 84.9%), done ran_s=25 | `PHASE-02-live.txt`; `PHASE-02-multi.txt` là lượt thăm dò trước bản cuối |
| Tests/schema | 45 tests: duration 0/31, busy, cooldown ceil/biên, off 2 correlation, 8 IDs, disconnect, outbox retry, publish bị chặn, flaky outage, 2.000 telemetry/schema, CLI, ngày/đêm và tưới | `PHASE-02-simulator-tests.txt` |
| Regression Task 01 | Validator và 15 tests vẫn đạt, không sửa schema/fixtures/validator | `PHASE-02-contracts.txt`, `PHASE-02-bootstrap-tests.txt` |

Lệnh CLI subscriber thực tế (mật khẩu chỉ mở rộng trong container, không ghi giá trị vào log):

```powershell
docker compose --env-file infra/.env -f infra/docker-compose.yml exec -T mosquitto sh -c 'exec mosquitto_sub -h localhost -u "$MQTT_BACKEND_USER" -P "$MQTT_BACKEND_PASSWORD" -t "sg/v1/#" -v -C 4 -W 25'
```

Probe `verify.py` thực thi mosquitto_pub với topic `sg/v1/devices/esp32-02/cmd/pump`, QoS1, payload truyền stdin. Log ghi chính payload/ack và thời gian đo; không in credential.

## 4. Chạy lại

Trên máy này `.env`/password file đã có, không copy đè:

```powershell
python infra/manage.py up
python infra/manage.py sim
python -m pytest simulator/tests -q
python infra/verify.py --full --multi
# Chạy audit SAU khi probe đã khôi phục simulator, không chạy đồng thời với --full/--multi.
python infra/audit.py
```

Máy mới: `python infra/manage.py init`, chọn cổng trống trong infra/.env, `passwd`, `up`, `sim`.
Chi tiết và SQL tương tác ở infra/README.md. Cuối phiên để broker/DB/simulator v2 đang chạy phục vụ review; không tắt hay xóa container/volume stack cũ, không merge/push.

## 5. CONTRACT CHANGE

Không có. SQL/ACL lấy từ contract; host port 1884/5433 là cấu hình môi trường tránh xung đột. Giữ EasyAR/Honor và asset V3; không chạm Unity, firmware, backend runtime, bản cũ hoặc ZIP.

## 6. BLOCKED — cần con người

Không có blocker môi trường cho DoD Task 02. GNU Make chưa có nhưng các lệnh tương đương đã chạy thật. Chờ reviewer độc lập; quản lý cập nhật bảng phase và điều kiện mở Task 03.

## 7. Giới hạn và lỗi quan sát

- Sau khi commit, Docker daemon không còn chạy tại lần kiểm tra cuối (không rõ tác nhân). Đã khởi động lại Docker Desktop, chạy `manage.py up`/`sim` và audit lần cuối đạt: broker/DB healthy, simulator chạy, giữ nguyên volume tạo lúc 07:22:18Z. Bằng chứng mới: `PHASE-02-final-state.txt`; không dùng việc restart này để thay cho các probe chức năng đã chạy trước đó.
- Trong stress probe pause→hết keepalive→unpause, aiomqtt 2.4.0 có callback asyncio `add_writer` báo `OSError: Bad file descriptor`. Simulator vẫn bắt mất MQTT và tự reconnect sau 2s; probe hoàn tất. Giữ nguyên log tại `PHASE-02-simulator-runtime.txt`, không che lỗi. Đây là rủi ro adapter/dependency để reviewer đánh giá, không phải lỗi SQL/ACL hay bằng chứng phần cứng. Đã đối chiếu source callback đang cài và release notes; không đổi thư viện chỉ vì có bản mới nếu chưa có bằng chứng sửa lỗi này.
- Lượt audit đầu được gọi trùng lúc live probe tạm dừng simulator nên exec thất bại. Đã chạy lại audit sau khi probe kết thúc và đạt; tài liệu yêu cầu chạy tuần tự. Không lấy lần thất bại làm bằng chứng đạt.
- Outbox/dedup chỉ trong RAM: reconnect giữ được, process kill/reset thì mất. QoS0 theo contract không bảo đảm broker đã nhận nếu mạng mất đúng lúc publish hoàn thành. Callback/drop phát hiện theo socket/keepalive, không thể biết ngay network blackhole.
- IP/RSSI là giả lập; outage flaky là publish offline rồi disconnect 30s. Test unit dùng clock kiểm soát nhánh này; LWT thật kiểm bằng pause/kill riêng. Chưa có test phần cứng relay, WiFi, watchdog; thuộc Task 03.
- Mỗi simulator process bắt đầu relay logic off; loop 100ms không phải real-time hardware. Không dùng simulator để tuyên bố safety firmware đã đạt.
- Git còn dirty các file quản lý đã có trước: AGENTS.md, TASKS.md, task-threads.json, docs/reviews/PHASE-01-review.md. Không sửa/reset/stage/commit chúng; không tuyên bố toàn repo sạch. Commit implementation chỉ 29 file thuộc Task 02; đã kiểm tra staged scope, secret ngẫu nhiên không có trong blob và shell scripts LF.

## 8. Điểm nối phase sau

- Phase 03 đối chiếu pump.py/tests: monotonic thời lượng, cooldown từ stop, dedup 8, off 2 correlation, done sau reconnect; tự đo boot relay/watchdog 10s/MQTT/WiFi trên ESP32. Simulator không thay firmware.
- Phase 04 thêm backend/Dockerfile/app.main:app, bỏ profile app của api, giữ uvicorn 1 worker; DB/MQTT health dependencies đã có. `.env` truyền DATABASE_URL, MQTT_HOST/PORT, MQTT_BACKEND_USER/PASSWORD, API_KEY, MODEL_SERVER_URL, CONF_THRESHOLD, các hằng safety/offline, APP_TZ, IMAGE_STORE_DIR, AUTO_WATER_ENABLED. Dùng địa chỉ nội bộ db:5432, mosquitto:1883; chỉ backend ghi DB/tính health. Thêm healthcheck khi có runtime.
- Phase 06 thêm model-server Dockerfile/start/healthcheck/model volume, bỏ profile khi sẵn sàng, không mở cổng 8001 ra host mặc định. Chưa bật cả profile app lúc Dockerfile chưa tồn tại.
- Chưa bắt đầu Task 03 hoặc bất kỳ phase sau nào; review độc lập là bước tiếp theo.

## 9. Sửa sau review — R2 (2026-10-16)

| ID | Trạng thái implementer | Commit | Regression |
|---|---|---|---|
| R2 MAJOR | FIXED — chờ reviewer xác nhận, chưa tự đóng finding | `504bf3196191cd7e42dfd8a3343a184b4f4a0a45` | Pump tick trễ 110/135/163; Device lượng tưới/ack/timestamp/cooldown; downstream PumpCommandStatus schema+semantic; off/MQTT/WiFi đến sau deadline |

Đã đọc `99-bugfix.md`, tái hiện trước khi sửa: on 3s tại monotonic100/UTC1000, tick110/UTC1010 phát ran_s10/ts1010 và stopped110; Device chỉ tăng đất 55→61. Ba test Pump và test Device mới đều thất bại trên code cũ; semantic downstream từ chối `ran_s exceeds requested duration`.

Sửa mô hình thời gian logic của simulator, không chỉ clamp metadata: Pump và Device dùng chung `deadline`. Actuator ảo hoàn thành ở monotonic103, chỉ tưới [100,103], done ran_s3/UTC1003, stopped103, cooldown tính từ103 (on tại110 bị từ chối retry53; tại163 được nhận). Tick trễ tới135 hoặc163 không đổi thời điểm hoàn thành đó. Stop/off/disconnect quan sát sau deadline xử lý completion đã xảy ra trước, không gán mất MQTT hoặc off_cmd cho khoảng đã kết thúc. Với duration30 và tick35, completion logic là30, không dùng độ trễ quan sát làm thời gian chạy.

Đây là cách simulator đã mô phỏng lượng nước; nay ack và cooldown khớp cùng timeline đó. Không tuyên bố relay phần cứng tự tắt trong lúc CPU bị treo. Đã ghi cảnh báo cụ thể trong README/code: firmware phải đo thời điểm relay thực sự tắt, watchdog/timer thực phải bảo đảm deadline; overrun thật là lỗi safety, không được clamp số liệu hoặc ghi lùi thời gian để che lỗi. Không đổi schema, contract, validator hoặc firmware.

Lượt đầu chỉ sửa code/chạy unit tests khi reviewer còn giữ Docker. Chỉ sau tín hiệu reviewer giải phóng Docker mới rebuild, chạy up và toàn bộ live probes; không dùng lượt reviewer trên image cũ làm bằng chứng cho bản sửa.

```text
python -m pytest simulator/tests -v
51 passed in 2.58s; regression Pump và Device đều qua schema + semantic downstream.
python scripts/validate_contracts.py
18 schemas, 43 valid, 15 invalid, 8 vectors, RESULT PASS, exit0.
python -m unittest discover -s scripts/tests -v
15 tests OK, exit0.
python infra/manage.py sim
Rebuild/recreate simulator với source R2, thành công.
python infra/manage.py up
mosquitto/db healthy.
python infra/verify.py --full --multi
RESULT PASS, exit0: auth/ACL, telemetry10.05s, retained, DB/seed, pump,
dedup, busy, cooldown retry60, off 2 correlation, invalid duration,
queued done sau reconnect2.09s, LWT pause21.69s/kill0.36s,
multi hot/night, đất tăng19.61%/10.02s và cap85%, done25s.
python infra/audit.py
RESULT PASS; DB/broker healthy và simulator chạy sau probe, volume cũ được giữ.
docker compose ... exec -T simulator python -c <Pump delayed-tick regression>
IMAGE R2: ran_s3, ts1003, logical_stop103; assert thành công trong image đang chạy.
```

Bằng chứng mới tách khỏi log lịch sử tại `docs/handoffs/evidence/PHASE-02-R2-*.txt`: `before`, `device-before`, `downstream-before`, `after`, `tests`, `contracts`, `bootstrap-tests`, `live`, `audit`, `image`. Chỉ chuẩn hóa khoảng trắng cuối dòng khi lưu Git; không xóa output lỗi tái hiện. Toàn bộ bản sửa chỉ 5 file simulator và tài liệu/bằng chứng handoff; giữ nguyên file quản lý/review đang dirty.

Cần chạy lại `docs/agent-pipeline/prompts/90-review.md` độc lập cho snapshot mới. Đã dừng thao tác Docker sau audit/image probe; để stack v2 chạy cho reviewer. Chưa mở Task03, chưa merge/push. Cảnh báo aiomqtt đã ghi ở §7 không thuộc finding R2 và không được âm thầm sửa trong lượt bugfix này.

## 10. Sửa sau review — R3 (2026-10-16)

| ID | Trạng thái implementer | Commit | Regression |
|---|---|---|---|
| R3 MINOR | FIXED — chờ reviewer xác nhận | `d01a3d59442000311c692f013d434a09750b4dfc` | 40 cặp fractional clock/duration; 12 early stops; 6 stops ngay trước deadline; 2 Device fractional; giữ toàn bộ R2 regressions |

Tái hiện trước khi sửa: nhánh completion tính int(deadline-started) bị sai số nhị phân (1.1/3s thành ran_s2, 1048575.9/30s thành ran_s29). Bộ 40 cặp clock/thời lượng ban đầu có 12 tests thất bại/28 đạt; bộ này còn phát hiện cùng lớp sai số tại biên cooldown: tính now-stopped có thể thành 59.999999... dù now đúng stopped+60.

Bản sửa tối thiểu chỉ thay Pump và tests:

- Completion theo lịch truyền số giây nguyên đã hẹn (min duration/max) vào `_finish`; không suy lại số nguyên bằng phép trừ hai mốc float.
- Off/MQTT/WiFi dừng sớm vẫn dùng floor(int) của thời gian thực đã trôi, không làm tròn lên. Tests dùng cả `math.nextafter(deadline, -inf)` để bảo đảm một clock step trước deadline vẫn là early stop, ran_s2 với duration3.
- Cooldown so sánh trực tiếp với mốc stopped+60 và tính retry từ mốc đó; đúng biên60 được nhận, trước biên0.5s nhận retry1. Giữ timeline/cooldown/lượng tưới của R2.
- Không đổi contract, validator, adapter MQTT, thư viện, network hoặc firmware. Không dùng cách này để ghi giảm thời gian relay thật chạy quá hạn; giới hạn simulator/hardware ở §9 vẫn giữ nguyên.

```text
python -m pytest simulator/tests -q
111 passed in 2.88s, gồm 51 tests R2 và 60 cases precision/early-stop/Device mới.
python scripts/validate_contracts.py
18 schemas, 43 valid, 15 invalid, 8 vectors, RESULT PASS, exit0.
python -m unittest discover -s scripts/tests -v
15 tests OK, exit0.
python infra/manage.py sim
Rebuild/recreate image R3 sau tín hiệu reviewer giải phóng Docker; thành công.
docker compose ... exec -T simulator python - <precision matrix script>
40 scheduled clock pairs: exact ran_s/timestamp/cooldown PASS.
12 early-stop floor cases PASS.
Device start1.1/duration3: ran_s3, soil61; start1048575.9/duration30: ran_s30, soil85.
RESULT PASS: R3 image regression.
python infra/audit.py
RESULT PASS; broker/DB healthy, simulator mới chạy, volume DB cũ giữ nguyên.
```

Lúc đầu chỉ sửa/unit tests, không đụng Docker khi reviewer còn chạy full/multi trên image R2. Sau tín hiệu giải phóng mới rebuild và chạy image regression/audit. Theo chỉ dẫn reviewer, không lặp full live trên R3 vì adapter/network không thay đổi và không có regression mới; không tuyên bố lượt full live R2 là một lượt full live R3.

Bằng chứng mới: `evidence/PHASE-02-R3-{before,tests,contracts,bootstrap-tests,image,audit}.txt`. Test matrix có thể chạy lại bằng `python -m pytest simulator/tests/test_pump.py -k fractional -v`; full suite bao gồm cả nextafter và Device precision. Image smoke 2 case gốc có thể chạy qua `docker compose ... exec -T simulator python -` với:

```python
from pump import Pump
for start, duration in [(1.1, 3), (1048575.9, 30)]:
    p = Pump()
    p.handle({'cmd_id': '11111111-2222-4333-8444-555555555555',
              'action': 'on', 'duration_s': duration}, start, 1000.25)
    p.pending.clear()
    p.tick(start + duration + 10, 1000.25 + duration + 10)
    assert p.pending[0]['ran_s'] == duration
```

Cần reviewer chạy lại `90-review.md` trước nghiệm thu. Đã dừng thao tác Docker, giữ stack chạy cho reviewer; không mở Task03, không sửa/stage/commit tài liệu quản lý/review, không merge/push.
