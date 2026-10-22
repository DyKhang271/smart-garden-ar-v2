# Review Phase 04 — Backend API

- **Kết luận cuối: PASS**, snapshot `3db47fbf5b213ef7fd35716cce3c0e06870d3706`, kiểm lại ngày 16/10/2026. R4/R5 CLOSED; không còn finding mở. Đủ điều kiện mở Task05 theo quyền điều phối của người dùng.
- Reviewer độc lập đọc diff hai bản sửa và handoff cuối, tự chạy lại 107 backend tests (3 integration deselected), Ruff và validator 20 schemas/50 valid/15 invalid/8 vectors: PASS. Các deprecation warning AnyIO/Starlette/Uvicorn test đã được ghi nhận.
- Trên image cuối: hash toàn bộ app khớp workspace, uid10001; health DB/MQTT connected, API/DB/broker đều healthy. Reviewer chạy lại 7 ca Uvicorn thật với credential dummy trong image: auth/4401 đúng, không lộ query hoặc key. R4 đóng tại `47ec81b`.
- Reviewer gửi telemetry synthetic `ts=10**309` (480 byte) qua MQTT thật, xác minh DB/REST/schema nhận bản ghi, fallback `2026-10-16T10:01:18.582750Z`, tuổi 0,093s, health1.0. R5 đóng tại `c8c1726`. Không gửi lệnh bơm thật hoặc dùng credential thật trong URL WebSocket.
- `/docs` HTTP200; OpenAPI runtime khớp file tham khảo, 11 paths/15 models. Quét 305 blob Git của snapshot cuối với giá trị bí mật hiện tại: không có match; không in giá trị bí mật.
- Evidence kiểm lại riêng: `docs/reviews/evidence/PHASE-04-recheck/{runtime,image-dummy,live-timestamp,infra-audit}.txt` và `schema-secret-check.json`.

## Phạm vi bằng chứng và giới hạn cuối

Ba integration đầy đủ reviewer tự chạy đạt trên snapshot trước sửa `2b01c9e` (151,36s). Chúng kiểm luồng simulator MQTT→DB→REST/WS, accepted/done/cooldown/offline; synthetic all-null/out-of-range/out-of-order; ACK sai device, duplicate/late/done sau timeout và OFF khi busy. Không tuyên bố đã lặp cả ba trên image cuối: diff cuối chỉ sửa logging và kiểm timestamp; các phần này đã được kiểm lại bằng 107 tests và smoke image/live riêng ở trên. Không thay state machine/adapter khác.

Health 8 vectors/null/offline/disease cap, cooldown/timeout/rate limit, auto-water mặc định tắt và guard, WS client chậm/queue/send timeout có kiểm chứng unit và đọc nguồn trong lượt review ban đầu. Contract v1.1/ADR003 được đổi cùng commit, không có thay đổi contract trong lượt sửa R4/R5. API một worker, backend là nơi ghi DB, các route chẩn đoán còn stub501 đúng phạm vi Phase06; README có curl và lưu ý Android cleartext.

Mâu thuẫn DoD drying: công thức contract cho drying đơn thuần ban ngày xuống warning, không thể ép critical khi temp/light vẫn tối ưu. Reviewer quan sát healthy→warning, và critical với ca dry+hot riêng; chấp nhận theo quy tắc **contract thắng prompt**, không đổi công thức hoặc gộp hai ca thành một bằng chứng.

Hardware03 vẫn DEFERRED/NOT VERIFIED; dữ liệu synthetic không nghiệm thu relay, WiFi-loss, watchdog hoặc payload ESP32 thật. TLS/deploy public thuộc phase sau. Giữ stack v2 healthy, các thay đổi quản lý/review chưa commit. Những phần FAIL và chờ bàn giao dưới đây là **lịch sử review ban đầu**, đã được kết luận cuối này thay thế.

## Lịch sử phát hiện và sửa

- Reviewer: Codex, chat quản lý độc lập; ngày 2026-10-16.
- Snapshot: `2b01c9e` (handoff), implementation `0844054`; baseline `ed6cff6`.
- **Kết luận hiện tại: FAIL — R4 BLOCKER.** Chưa nghiệm thu Task04 và chưa mở Task05. Đây là review ban đầu; cả3 integration reviewer đã kết thúc PASS nhưng findings R4/R5 vẫn phải sửa.
- Task03 vẫn software PASS/hardware DEFERRED theo yêu cầu người dùng; kiểm tra dưới đây không điều khiển ESP32/relay thật.

## DoD đã chạy lại

| Mục | Reviewer kiểm chứng | Kết quả |
|---|---|---|
| Backend unit/contract | `backend/.venv/Scripts/python -m pytest -c backend/pyproject.toml backend/tests -m 'not integration' -q` | 87 passed,3 deselected;1 warning AnyIO/Starlette giống handoff |
| Lint | `backend/.venv/Scripts/python -m ruff check backend` | All checks passed |
| Contract v1.1 | Validator và15 bootstrap tests | 20 schemas,50 valid,15 invalid,8 vectors PASS;15 tests OK |
| Integration thật | Đã chạy cả3 tests khi implementer dừng; chuyển EVIDENCE của hai module test sang docs/reviews/evidence/PHASE-04-initial để không ghi đè log bàn giao | 3 passed,87 deselected,151.36s; log ở docs/reviews/evidence/PHASE-04-initial/integration.txt |
| Diff/ADR | Đọc nguồn backend/DTO/ORM/runtime/MQTT/pump/WS/alerts/auth/errors/logging/tests, diff contract/compose/oracle và ADR003 | ADR có cùng commit contract; còn findings dưới đây |

## Findings

| ID | Mức | File:dòng | Mô tả | Yêu cầu sửa |
|---|---|---|---|---|
| R4 | BLOCKER | `backend/app/logging_config.py:11`; đường xác thực tại `backend/app/main.py` websocket | Bộ lọc chỉ bắt chuỗi `api_key=` nguyên văn. Query `api%5Fkey=<key>` được Starlette giải mã thành api_key nên xác thực thành công, nhưng Uvicorn log nguyên URL mã hóa và filter không xóa giá trị. Reviewer chạy server Uvicorn localhost độc lập với credential DUMMY, không DB/MQTT: WebSocket được accepted và chính dummy key xuất hiện trong log. Đây là đường có thể lộ API key thật qua handshake log dù `--no-access-log`; không phải chỉ giả định regex. | Không log giá trị query credential với mọi cách mã hóa tên/value và tham số lặp. Ưu tiên bỏ query khỏi handshake log hoặc xử lý URL/percent-encoding đầy đủ, không làm lộ input khi parse lỗi. Thêm test chạy Uvicorn thật với dummy credential cho literal/encoded key name, encoded value, repeated params và vẫn xác thực/đóng4401 đúng; kiểm lại unit/lint/contracts và runtime sau build |
| R5 | MINOR | `backend/app/mqtt_service.py:24` (`reading_time`) | Contract nhận unix integer không giới hạn số chữ số và yêu cầu dùng giờ nhận khi lệch>300s. `reading_time(10**309, now)` ném OverflowError khi trừ với received.timestamp() dạng float, thay vì trả now. Payload JSON có ts 310 chữ số vẫn dưới giới hạn4096 byte và hợp kiểu int; ingest sẽ log processing failed/bỏ bản ghi hợp lệ thay vì fallback. | Tránh chuyển integer quá lớn sang float trước kiểm lệch; fallback an toàn cho toàn miền ts được DTO chấp nhận, giữ chính xác biên±300s. Thêm test timestamp cực lớn,0/null và biên300/301; không đổi schema để né phép kiểm |

R4 là BLOCKER do rủi ro lộ bí mật theo quy tắc 90-review. Chỉ dummy key được dùng để tái hiện, không gửi credential infra thật và không ghi nó vào evidence.

## Tái hiện độc lập

R4: chạy Uvicorn thật trên một cổng localhost tạm, app tạo bằng `create_app(settings_dummy, runtime_dummy)`; runtime chỉ có WsHub, start/close giả, không kết nối DB/MQTT. Gắn handler ghi vào bộ nhớ cho uvicorn.error sau khi app cài bộ lọc. Kết nối bằng websockets tới `/ws?api%5Fkey=review-dummy-key-12345`. Kết quả:

```text
encoded_name_parsed_as_api_key: true
authorized_websocket_accepted: true
dummy_key_visible_in_uvicorn_log: true
WebSocket /ws?api%5Fkey=[DUMMY_KEY_VISIBLE] [accepted]
```

Evidence không có credential thật: `docs/reviews/evidence/PHASE-04-initial/encoded-key-log.json`. `starlette.datastructures.QueryParams` xác nhận tên được giải mã thành api_key, nên filter phải xử lý cùng semantics hoặc bỏ toàn bộ query.

R5: import app.mqtt_service.reading_time với datetime UTC hiện tại; `10**20` và `10**308` fallback đúng; `10**309` ném OverflowError. Kiểm thử này không ghi DB hay gửi MQTT.

## Ghi chú điều phối

Task04 sửa đúng R4/R5 theo99-bugfix, tái hiện trước sửa, commit chọn lọc và bàn giao SHA mới. Không sửa review/3 file quản lý của reviewer. Trong khi reviewer giữ phiên integration trên snapshot này, implementer chỉ được sửa/chạy unit độc lập, chưa rebuild/restart/probe Docker; reviewer sẽ báo giải phóng. Không mở05 trước review lại. Giữ heartbeat ACTIVE xuyên suốt các lần chuyển task theo quyền người dùng.

Reviewer full integration trên snapshot2b01c9e đã xong:3PASS/151.36s; các JSON evidence riêng nằm dưới docs/reviews/evidence/PHASE-04-initial,không ghi đè log implementer. Không lấy kết quả này làm bằng chứng R4 đã sửa. Sau lượt review đã giải phóng Docker để Task04 rebuild/kiểm bản sửa.

## Kiểm tra bản sửa đang bàn giao

Reviewer đã đọc diff47ec81b(R4)/c8c1726(R5): bỏ toàn bộ query sau dấu? trong log,giữ nguyên auth; timestamp so sánh integer microseconds. Đã chạy lại107backend tests(bao gồm9Uvicornreal auth/logging cases vàrecord lỗiformat),Ruff vàvalidator50/15/8 đềuPASS. Còn chờ handoff/image smoke ổn định và reviewer kiểm trực tiếp để đóngfindings.

Đã đọc README/curl toàn bộ route,OpenAPI exporter,ORM/DB/runtime,auth/errors,WS vàalert/autowater tests. Quét giá trị secret hiện tại từinfra.env trên toàn bộ blob snapshot2b01c9e không cómatch; lọc từ khóa lịch sử diff đã kiểm file liên quan. Không in secret hoặc ghi chúng vào review.
