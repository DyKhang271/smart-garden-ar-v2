# Review Phase 03 — Firmware ESP32 và an toàn bơm

- Reviewer: Codex, chat quản lý độc lập với implementer; ngày 2026-10-16, khoảng 16:14 +07:00.
- Snapshot được review: `ed6cff6ccbc13e2ad09cdc30d4abfc3fa3b231ef`; implementation `f663e729c6fb3a47e647a60d72e1d9a080934729`; bổ sung matrix tests `1247e846c8b5f0042e16e2a6816caf2ba2b448d8`.
- **Kết luận phần mềm: PASS.** Không phát hiện BLOCKER/MAJOR phần mềm trong phạm vi review và kiểm chứng đã chạy.
- **Phần cứng: DEFERRED / NOT VERIFIED. Toàn bộ Task 03 chưa được nghiệm thu phần cứng.** Người dùng xác nhận chưa có ESP32, cho phép build/kiểm phần mềm trước và tiếp tục Task 04 bằng simulator sau khi phần mềm 03 đạt. Không tự đổi DoD gốc thành đã đạt đầy đủ.

## DoD và bằng chứng độc lập

| Mục DoD | Handoff nói | Reviewer kiểm chứng | Kết quả |
|---|---|---|---|
| Build ESP32; flash/RAM | Hai build validation; production yêu cầu secrets.h | Chạy tuần tự `python firmware/tools/compile_validate.py` và `python firmware/tools/compile_validate.py --dht`: cả hai exit 0. RAM 48.228/327.680 byte; flash SHT31 820.201/1.310.720 byte, DHT22/active-low 820.241/1.310.720 byte | PASS compile/link phần mềm bằng cấu hình giả; không phải firmware production được cấu hình thật |
| Production build khi chưa có secrets | Lỗi rõ ràng, không tự tạo secrets.h | Reviewer chạy `python -m platformio run -d firmware -e esp32dev`: thất bại đúng với `Missing firmware/include/secrets.h`; log ở `evidence/PHASE-03-review-missing-secrets.txt`. secrets.h không tồn tại, không track; header/config validation nằm trong .pio được ignore | PASS kiểm tra thiếu cấu hình; lệnh production chưa thành công do thiếu credential theo thiết kế |
| Native tests; đối chiếu simulator | 22 tests, matrix 40 timing pairs và 36 early-stop cases | Với MinGW trên PATH chạy `python -m platformio test --project-dir firmware -e native -v`: 22 succeeded, 0 failed, gồm 14 pump + 5 payload + 3 soil; đọc matrix và bảng đối chiếu trong handoff | PASS |
| Payload đúng contract | 6 JSON do C++ phát, không phải thiết bị | Chạy lại riêng native test_payload trên source hiện tại, lưu log `evidence/PHASE-03-review-payload-native.txt`; chạy `python firmware/tools/check_native_samples.py --log docs/reviews/evidence/PHASE-03-review-payload-native.txt`: 6 synthetic payloads schema+semantic PASS | PASS phần mềm; không dùng làm telemetry-real |
| Tài liệu đấu nối/hiệu chuẩn/secrets.example | Có, số ADC chỉ ví dụ | Đọc WIRING.md, CALIBRATION.md, secrets.example.h; có GPIO/nguồn riêng/diode/bias OFF/polarity/LED trước bơm, trim 16 mẫu và RAW_DRY/WET chưa đo | PASS tài liệu |
| Checklist boot/relay/timing/watchdog/WiFi/MQTT trên chip | Chưa có ESP32, DEFERRED | Không có thiết bị/bằng chứng thật để tự kiểm; handoff có checklist chi tiết và không tự tick đạt | DEFERRED theo yêu cầu người dùng |
| Payload thu từ ESP32 thật | Chưa có | Không có telemetry-real hoặc số hiệu chuẩn thực; native samples ghi rõ tổng hợp | NOT VERIFIED |

Reviewer cũng chạy lại `python scripts/validate_contracts.py` (18 schemas, 43 valid/15 invalid, 8 vectors PASS), `python -m unittest discover -s scripts/tests -q` (15 tests OK), `python -m pytest simulator/tests -q` (111 passed). Không dùng các bộ này thay kết quả firmware thực.

## Kiểm tra mã và ranh giới an toàn

| Hạng mục | Đối chiếu nguồn/test | Nhận định phần mềm |
|---|---|---|
| Boot OFF và polarity | `firmware/src/main.cpp:151` ghi OFF trước pinMode tại dòng 152; mapping active-low trong writeRelay; WIRING yêu cầu bias ngoài mạch trong ROM boot | Đúng thứ tự trong setup; reset/ROM boot thực vẫn phải đo |
| Deadline/mutex | Safety task riêng, tick 1 FreeRTOS tick, priority configMAX_PRIORITIES−2/core1; mutex chỉ quanh state/GPIO, không qua MQTT publish/JSON/I2C/Serial. sdkconfig framework cài đặt có CONFIG_FREERTOS_HZ=1000 | Tách công việc chặn khỏi kiểm deadline; chưa chứng minh hard real-time trên chip |
| Max/cooldown/rollover | Hằng max30/cooldown60; uint32 subtraction; tests deadline−1/exact, 60s, tràn UINT32, xóa cooldown cũ và ma trận early stop | Logic native đạt; không có clamp/backdate để giả output đã tắt trước |
| Late tick và overrun | finish gọi callback OFF rồi ghi elapsed/timestamp quan sát; overrun>100ms latch fault, chặn ON; ack ran_s>30 không serialize sai schema và giữ evidence RAM | Có đường phát hiện/báo lỗi, không che overrun. Ngưỡng chẩn đoán không phải phép cho bơm chạy quá hạn; kiểm timing thật còn nợ |
| Dedup/OFF/outbox | UUIDv4 case-insensitive, cửa sổ 8 ID và bảo vệ active ID; OFF dừng cả correlation; outbox32 và reserve terminal; front chỉ xóa sau publish true | Tests flood/dedup/queued ack đạt; giới hạn RAM và QoS0 đã công khai |
| Loss/reconnect | stopIfLost trong task safety và loop; mqttReady atomic; stop ngay khi driver/library đã báo mất mạng; reconnect khi output off | Native loss đạt, adapter compile được; thời gian phát hiện AP loss/blackhole và queued ack qua mạng thật trên ESP32 chưa đo |
| Watchdog | init10s, add/reset cho loop và task safety; fail allocation/init abort sau relay OFF | Có cấu hình và kiểm lỗi; reset/relay thực chưa kiểm |
| MQTT/telemetry | buffer512, keepalive15s, subscribeQoS1, publishQoS0, LWT/status retained, NTP và seq/10s | Khớp contract trong phạm vi code và mẫu C++ |
| Sensors | ADC1 GPIO34, 12bit/11dB/trim16; range/NaN thành null; SHT31 readBoth, BH1750, retry60s, Wire timeout25ms, DHT compile flag | Tests converter/payload đạt; đối chiếu source SHT31 cài đặt xác nhận readBoth lỗi trả cả hai NaN |

Đã dùng `xtensa-esp32-elf-nm -C` đọc cả hai ELF reviewer vừa build: có setup, safetyTask, WiFiMulti::run, PumpController::handleCommand và readBoth/readTemperature theo biến thể. Vì guard validation dùng volatile, adapter vẫn được compile/link; không chỉ kiểm một binary skeleton. Guard abort trước WiFi/nhận lệnh, không tạo secret production và không upload.

## Vấn đề và ghi chú còn lại

Không có finding phần mềm cần sửa trước khi triển khai Task 04. Các mục dưới là giới hạn/việc cần đối chiếu khi tích hợp, không phải bằng chứng đã nghiệm thu phần cứng:

| ID | Loại | File:dòng | Nội dung và xử lý tiếp |
|---|---|---|---|
| H1 | HARDWARE DEFERRED | `docs/handoffs/PHASE-03.md` mục 6 | Giữ toàn bộ checklist ESP32/LED/driver/boot/watchdog/loss/timing và payload thật; không liên tục yêu cầu cắm thiết bị khi người dùng đã xác nhận chưa có |
| N1 | Giới hạn thời gian/safety chưa đo | `firmware/src/main.cpp:60`, `firmware/lib/PumpController/PumpController.cpp:38` | Scheduler/interrupt/driver có thể trễ; watchdog10s không thay bộ bảo vệ deadline. Native tests và 1ms tick không chứng minh output thật tắt đúng hạn. Chỉ được nghiệm thu phần cứng sau đo checklist và xử lý lỗi nếu có |
| N2 | Điểm nối Backend | `firmware/src/main.cpp:38`, `firmware/lib/PayloadCodec/PayloadCodec.cpp:54` | Telemetry chưa NTP là null; PumpAck bắt buộc integer nên firmware dùng ts0 khi chưa NTP. Contract chưa chốt fallback timestamp ack0. Task04 phải ghi rõ lựa chọn thời gian nhận/validation, không để epoch1970 phá cooldown/timeout, không lặng lẽ đổi contract |
| N3 | Evidence/overflow | `firmware/src/main.cpp:94`, `firmware/lib/PumpController/PumpController.cpp:68` | Overrun ngoài schema giữ evidence/head ack; flood vượt bounded outbox có thể dẫn backend timeout. Đây là giới hạn công khai, cần backend xử lý timeout và không coi missing ack là đã tắt relay thật |

## Phạm vi và tính trung thực

- Đọc prompt03/90-review, contracts, handoff03, toàn bộ diff `8351599..ed6cff6`, firmware source/tests/scripts/docs và bảng đối chiếu simulator. Không sửa implementation để làm PASS.
- Diff triển khai chỉ firmware và docs/handoffs; schema, fixtures, simulator, backend/Unity/model chưa đổi. EasyAR/Honor/asset V3 và bản cũ giữ nguyên.
- Lọc `git log -p 8351599..ed6cff6 -- firmware` theo password/api_key/secret/ssid, đọc các vị trí khớp: placeholder replace-/compile-only, macro và đường dẫn; không phát hiện credential thật trong phạm vi kiểm tra. Đây là kiểm từ khóa/đọc nguồn, không phải máy quét bí mật chuyên dụng.
- PlatformIO cảnh báo metadata core6.2.0 so với CLI6.1.19; reviewer chạy trên6.1.19 vẫn thành công. Không đổi version/toolchain để che lỗi.
- Các lỗi build/native/payload trước sửa được giữ riêng trong handoff; lần reviewer chạy lại kết quả cuối khớp số liệu. Hai build validation của reviewer có RAM/flash khớp handoff.
- Working tree chỉ dirty tài liệu quản lý/review; implementation đã commit, `git diff --check` đạt. Không reset/stage các cập nhật quản lý, không merge/push, không flash/kích bơm hoặc đụng service dự án khác.

## Điều phối

Nghiệm thu phần mềm 03 đủ để mở Backend Task04 theo override mới nhất của người dùng. Task03 vẫn hardware pending, không được gán review_pass toàn phase. Task04 dùng broker/simulator v2 đã nghiệm thu và phải ghi rõ dữ liệu giả; Task05 chưa được mở. Khi Task04 được xác nhận active, kết thúc lịch theo dõi03→04 hiện tại.
