# Handoff — Phase 03: Firmware ESP32 và an toàn bơm

- **Agent/phiên:** Codex desktop, Task03; không subagent.
- **Ngày:** 2026-10-16, Asia/Bangkok.
- **Branch:** `task/03-firmware-esp32`.
- **Implementation:** `f663e729c6fb3a47e647a60d72e1d9a080934729`.
- **Test matrix cuối:** `1247e846c8b5f0042e16e2a6816caf2ba2b448d8`; commit tiếp theo chỉ handoff/evidence.
- **Kết quả:** 🟨 Phần mềm đã triển khai/kiểm chứng, **chờ review độc lập**. Chưa tự nghiệm thu PASS. **Phần cứng DEFERRED** theo cập nhật người dùng: hiện chưa có ESP32, người dùng sẽ báo khi có; không nhắc cắm thiết bị lúc này.
- **Dependency:** Task01 review PASS tại e2bdcd9, Task02 review PASS tại 83515996609f05d8f23bd338c7e02cbeff4a27c5; R2/R3 CLOSED theo kết luận hiện tại đầu docs/reviews/PHASE-02-review.md. Không dùng trạng thái lịch sử trong handoff02 để phủ định review mới.

## 1. Đã làm

- PlatformIO esp32dev/native, Arduino2.0.17 (ESP-IDF4.4), ArduinoJson7.4.2, PubSubClient2.8, SHT31 2.2.2, BH1750 1.3.0, DHT1.4.6, Unified Sensor1.1.15, BusIO1.17.4. Platform ESP32 6.10.0/native1.2.1 pin cụ thể; C++14. Đối chiếu header/source đúng phiên bản đã cài, không đoán API.
- PumpController thuần C++, callback relay đồng bộ, không Arduino.h. Max30s, cooldown60s từ stop quan sát, busy, invalid duration/payload, OFF hai correlation, UUIDv4 case-insensitive/recent8, giữ ack khi mất kết nối. millis unsigned subtraction, cooldown được xóa sau60s để không sống qua một vòng49ngày.
- Task safety FreeRTOS riêng priority23/core1, tick1ms theo CONFIG_FREERTOS_HZ=1000 của framework đã cài. Mạng/cảm biến/JSON/Serial không giữ mutex pump. Cả loop và task safety đăng ký watchdog10s. GPIO ghi OFF trước pinMode OUTPUT; cần bias OFF ngoài mạch cho ROM boot/reset.
- Main adapter WiFiMulti2 mạng/backoff1→30s, NTP pool.ntp.org/time.google.com, MQTT buffer512/keepalive15s, subscribeQoS1, publishQoS0, online/LWT retained, telemetry10s/seq0+, phát ack chờ sau reconnect. Mất WiFi/MQTT đã phát hiện thì gọi stop ở lần xử lý đầu, task safety kiểm độc lập.
- ADC1 GPIO34, analogRead12bit/11dB,16mẫu bỏ min/max; SoilConverter clamp0–100 và NaN cho cấu hình/raw sai. I2C timeout25ms; SHT31 readBoth/BH1750 lỗi thành null, retry init60s; DHT22 chọn bằng cờ. RAW_DRY3000/RAW_WET1300 là **ví dụ chưa đo**.
- PayloadCodec kiểm kiểu/action/keys/duration/UUID/length/trailing data, telemetry đủ9 trường kể cả null. Không đổi contracts. Có WIRING.md, CALIBRATION.md và secrets.example.h; không tạo secrets.h.
- Script compile_validate.py chỉ tạo header/config giả trong .pio ignored, compile/link adapter thật. Volatile guard giữ đường setup production trong binary nhưng image validation abort trước radio/safety task/nhận lệnh; không được nạp dùng thật. Không có lệnh upload trong scripts.

## 2. File chính

| File | Mục đích |
|---|---|
| firmware/platformio.ini, include/config.h, include/secrets.example.h | Môi trường pin, hằng số và mẫu credential |
| firmware/lib/PumpController/ | Máy trạng thái, relay callback, bounded outbox |
| firmware/lib/SoilConverter/ | Chuyển raw/trim16 mẫu |
| firmware/lib/PayloadCodec/ | Parse command, JSON telemetry/status/ack |
| firmware/src/main.cpp | Adapter WiFi/MQTT/sensors, task safety, watchdog |
| firmware/test/test_pump/, test_soil/, test_payload/ | 22 native tests,40 timing pairs và36 early-stop cases bên trong |
| firmware/tools/compile_validate.py, check_native_samples.py | Build không credential, kiểm JSON thực sự do native C++ phát ra |
| firmware/README.md, WIRING.md, CALIBRATION.md | Chạy lại, giới hạn và hướng dẫn phần cứng |
| docs/handoffs/evidence/PHASE-03-*.txt | Log mới, tách lỗi trước sửa/kết quả cuối |

## 3. Kiểm chứng đã chạy

Tại repo v2, PowerShell/Python3.12.7, PlatformIO Core6.1.19, native MinGW GCC5.1.0 từ toolchain-gccmingw32@1.50100.0, Xtensa8.4.0+2021r2-patch5. Native Unity2.6.1 được PIO giải quyết/cài. Chạy PlatformIO **tuần tự**.

```text
python -m platformio run -e esp32dev                         [cwd firmware]
FAILED đúng mong đợi: #error Missing firmware/include/secrets.h.
Không tạo credential giả dưới tên secrets.h để làm lệnh production đạt.

python -m platformio test -d firmware -e native -v
22 test cases,22 succeeded,0 failed (12.856s).
14 pump +5 payload +3 soil. Timing matrix40 cặp,early-stop matrix36 cặp.

python firmware/tools/check_native_samples.py --log docs/handoffs/evidence/PHASE-03-native.txt
PASS:6 synthetic native payloads schema+semantic validated (NOT device data).

python tools/compile_validate.py                             [cwd firmware]
compile_validation SUCCESS,23.599s; RAM48228/327680 (14.7%);
flash820201/1310720 (62.6%). SHT31 mặc định,relay active-high.

python tools/compile_validate.py --dht                       [cwd firmware]
compile_validation_dht SUCCESS,26.640s; RAM48228/327680 (14.7%);
flash820241/1310720 (62.6%). USE_DHT22=1,RELAY_ACTIVE_LOW=1.

python -m pytest simulator/tests -q
111 passed,2.80s (hồi quy,không thay mã simulator).
python scripts/validate_contracts.py
18 schemas,43 valid,15 invalid,8 health vectors; RESULT PASS.
python -m unittest discover -s scripts/tests -q
15 tests,OK (1.175s).

git check-ignore firmware/.pio/compile_validation.h firmware/.pio/compile-validation.ini firmware/include/secrets.h
Cả3 đường dẫn ignored; Test-Path secrets.h=False.
git diff --cached --check
Đạt trước commit implementation; staged chỉ17 file firmware.
```

Đã kiểm ELF bằng xtensa-esp32-elf-nm -C: cả2 có setup/safetyTask/WiFiMulti::run/PumpController::handleCommand; bản SHT có Adafruit_SHT31::readBoth, bản DHT có DHT::readTemperature. Image compile validation không chỉ là skeleton bị optimizer loại hết adapter. Kích thước trên là **build validation**, chưa phải firmware production có credential thật, chưa là đo RAM động/stack trên ESP32. Chỉ tests đổi sau build cuối; adapter/libs không đổi. Native test có thể dọn thư mục build khác, nên log là bằng chứng build, không cam kết binary vẫn còn sau lần chạy native tiếp theo.

| DoD | Trạng thái |
|---|---|
| Logic/native test chạy thật | Đạt phần mềm22tests; chờ reviewer |
| Adapter ESP32 compile/link | Đạt2 build validation không credential; production esp32dev thiếu secrets.h như thiết kế |
| WIRING/CALIBRATION/secrets.example | Có; chưa có số hiệu chuẩn thực |
| LED/relay/boot/watchdog/WiFi-loss trên chip | DEFERRED — chưa có ESP32 |
| Payload thiết bị thật validate schema | DEFERRED — không có telemetry-real, không thay bằng sample native |
| Nghiệm thu toàn Phase03 | Chưa, cần review và phần cứng sau; không tự mở04 |

### Đối chiếu simulator/tests/test_pump.py với native

Native: firmware/test/test_pump/test_main.cpp; kiểm shape/type ở test_payload/test_main.cpp.

| Test simulator | Test C++/khác biệt có chủ đích |
|---|---|
| test_accept_complete_and_cooldown_from_stop | accepted_completion_and_cooldown; biên0/59.999/60s,ceil retry |
| test_late_tick_uses_logical_finish_for_ack_and_cooldown | delayed_tick_reports_actual_physical_stop_and_latches_fault; **không port timeline ảo**: tick11s sau on tại1s/3s báo ran10,ts110,overrun7000ms,cooldown từ11s |
| test_event_observed_after_deadline_preserves_completed_run | late_disconnect_is_real_loss_not_virtual_completion: relay vẫn ON lúc phát hiện thì stop_reason là loss,ran10; không giả đã tắt trước. OFF qua handle tick trước rồi trả2correlation,thời gian vẫn stop thực |
| test_fractional_scheduled_completion_keeps_exact_integer_duration | rollover_deadline_cooldown_and_early_stop:40 cặp8start×5duration,bao gồm1100/1048575900ms và rollover; số nguyên ms không có sai số float |
| test_fractional_early_stop_keeps_floor_seconds | early_stop_floor_matrix:36 trường hợp3start×4elapsed×3event;floor0/1/2/3s |
| test_stop_one_clock_step_before_deadline_is_still_early | tick tại deadline−1ms vẫn ON; disconnect2999ms của run3s báo2; native phân giải1ms,không dùng nextafter float |
| test_invalid_duration | invalid_duration_busy_off và invalid_duration_types_and_bounds:âm/0/31/lớn,bool,null,string,float |
| test_busy_and_off_both_correlations_then_cooldown | invalid_duration_busy_off; ID on/off khác nhau,ran2 và0 |
| test_idle_off_does_not_start_cooldown | idle_off_no_cooldown |
| test_duplicate_and_exact_eight_id_window | dedup_eight_and_case; thêm active ID protection khi flood |
| test_duplicate_on_never_restarts_timer_or_emits_second_ack | duplicate_never_restarts_and_active_id_survives_flood |
| test_uppercase_uuid_is_valid_and_dedup_is_case_insensitive | dedup_eight_and_case |
| test_disconnect_queues_done_until_reconnected | disconnect_and_pending_ack; maximum_duration_and_pending_publish_retry. Adapter reconnect thực DEFERRED |
| test_hard_limit | maximum_duration_and_pending_publish_retry:30s đúng hạn; late >30 không được clamp/serialize sai schema qua ack_status_export_and_no_overrun_clamp |
| test_uncorrelatable_payload_ignored | invalid_and_uncorrelatable_and_boot; invalid_shape_and_correlation |
| test_invalid_payload_with_valid_id_rejected | invalid_shape_and_correlation; invalid_off_cannot_stop_and_long_idle_clears_old_cooldown |
| test_restart_starts_off_and_contract_constants_cannot_drift | invalid_and_uncorrelatable_and_boot; config không có runtime override,max30/cooldown60 test; GPIO/reset cần đo thật |

Không tuyên bố port111 tests1:1: simulator có async/network/scenario riêng; native kiểm logic bằng callback giả. Chỉ hardware mới chứng minh task safety/driver/relay dưới tải thực.

## 4. Chạy lại

```powershell
Set-Location D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2
python -m pip install platformio==6.1.19
# Windows nếu chưa có GCC native; package này đã dùng thật ở lượt hiện tại:
python -m platformio pkg install --global --tool platformio/toolchain-gccmingw32@1.50100.0
$env:PATH = 'C:\Users\DyK\.platformio\packages\toolchain-gccmingw32\bin;' + $env:PATH
python -m platformio test -d firmware -e native -v
# Để tạo log dùng Tee-Object như evidence hiện tại hoặc chạy riêng target payload:
python -m platformio test -d firmware -e native -f test_payload
python firmware/tools/check_native_samples.py
# Hoàn tất native rồi mới chạy build; script không upload:
python firmware/tools/compile_validate.py
python firmware/tools/compile_validate.py --dht
```

Trên Linux/macOS dùng GCC/G++ hệ thống trên PATH, bỏ bước MinGW. Native source yêu cầu C++14. PIO hiện có cảnh báo metadata core trước là6.2.0 trong khi CLI lượt này6.1.19; build/tests trên version đã ghi vẫn đạt. Đã cài CLI/dependencies vào Python user site và MinGW vào ~/.platformio,không sửa PATH hệ thống; các thư viện cảm biến/Arduino ở .pio ignored. Không đổi service đang chạy của dự án khác.

## 5. CONTRACT CHANGE

Không có. Giữschema/API/constants/fixtures. Không chạm backend/Unity/ML/EasyAR/Honor/assetV3/bản cũ/ZIP; không báo cáo/PPT/Phase13. Không lưu sample giả thành telemetry-real.

## 6. BLOCKED — cần con người (DEFERRED theo yêu cầu mới)

Hiện **chưa có ESP32**. Hoàn tất phần mềm trước; không cần cung cấp/cắm thiết bị ngay. Khi người dùng báo có board, cần ESP32 DevKit qua cáp USB dữ liệu,LED+điện trở,probe đất,SHT31 hoặc DHT22,BH1750 và driver đúng WIRING. Điện thoại không thay ESP32; chỉ có thể làm hotspot khi kiểm hai mạng sau này. Chưa được phép tự upload hoặc kích relay/bơm.

- [ ] Người dùng kiểm wiring khi tắt nguồn, **không cắm bơm**, LED thay tín hiệu GPIO26; kiểm bias OFF/polarity và mức3.3V.
- [ ] Người dùng tạo firmware/include/secrets.h cục bộ,DEVICE_ID=MQTT_USER=esp32-01,LAN broker/port1884 theo infra/.env hiện hành; không dùng localhost/mosquitto trong ESP32. Không sao chép credential vào chat/log/Git.
- [ ] Khi được phép cụ thể, người dùng build production `python -m platformio run -e esp32dev`,nạp `python -m platformio run -e esp32dev -t upload` và monitor115200. Không nạp image compile_validation vì có khóa abort.
- [ ] Đo boot/cấp nguồn/reset/watchdog: LED phải OFF trước setup và sau reset; thử watchdog có kiểm soát với LED,không bơm. Native không chứng minh việc này.
- [ ] `python infra/manage.py mqtt-sub` từ repo v2; NTP chưa có ts:null,seq tăng mỗi10s,status retained đúng,LWT offline. Lưu raw payload mới vào thư mục evidence kỹ thuật,có nhãn thiết bị/ngày; validate bằng schema thật. Chưa có file này hiện tại.
- [ ] Backend/MQTT test gửi topic sg/v1/devices/esp32-01/cmd/pump,QoS1,không retain: `{"cmd_id":"11111111-2222-4333-8444-555555555555","action":"on","duration_s":3}`. Đo LED thực3s dưới tải telemetry/MQTT/I2C; accepted→done ran3. Dùng UUID mới mỗi lệnh; chờ cooldown60s từ stop.
- [ ] Kiểm on30s và biên deadline bằng oscilloscope/logic analyzer hoặc phép đo phù hợp; so sánh ran_ms/overrun_ms với output thực. Bất kỳ overrun đáng kể là lỗi safety cần sửa,không clamp số liệu để đạt schema.
- [ ] Gửi on10s rồi tắt AP/hotspot: đo LED tắt≤1s từ mất WiFi (khả năng driver phát hiện cần đo). Kiểm thêm broker kill/TCP disconnect/blackhole riêng; sau reconnect nhận done wifi_lost/mqtt_lost đã giữ. MQTT blackhole có giới hạn phát hiện keepalive,không gộp với WiFi AP-loss.
- [ ] Gửi duration31/busy/cooldown/duplicateUUID/OFF đang chạy và idle; đối chiếu schema/2correlation. Rút sensor I2C để kiểm null/retry60s không làm pump quá hạn.
- [ ] Làm CALIBRATION.md,ghi raw khô/ướt thực,board/nguồn/ngày/3mẫu; thay giá trị ví dụ.
- [ ] Chỉ sau checklist LED đạt và có phép cụ thể mới nối nguồn bơm thật; ghi kiểm chứng riêng. Reviewer cập nhật nghiệm thu phần cứng sau,không tự đánh dấu PASS.

## 7. Giới hạn và lỗi đã sửa trong lượt triển khai

- Relay phải tắt khi callback thực thi; scheduling1ms không phải bảo đảm hard real-time khi toàn CPU/interrupt treo. Watchdog10s chỉ là fallback reset,không thay timer/đo phần cứng hay bảo vệ điện bên ngoài. Độ trễ>100ms latch fault và chặn ON; không backdate stop/ts/cooldown. ran_s>30 giữ ack RAM và báo Serial thay vì gửi schema sai; cần kiểm tra/reset,backend có thể timeout. Không coi đây là tình huống đã đạt safety.
- Outbox32 có admission reserve terminal/OFF; khi đầy drop lệnh mới và backend timeout. Dedup/outbox chỉ RAM. QoS0 success không đảm bảo broker nhận. Front ack chỉ xóa sau publish true. Native không mô phỏng socket thực/partial write/driver timing.
- WiFiMulti scan và một số thư viện sensor có call đồng bộ ngắn; task safety riêng không giữ lock qua chúng. Mất mạng vật lý chỉ biết khi driver/keepalive báo: không tuyên bố mọi blackhole tắt trong1s. Cần hardware checklist để chứng minh khả năng thực tế.
- PumpAck bắt buộc ts integer trong schema nên chưa NTP dùng0 (telemetry vẫnnull). Contract chưa chỉ định fallback ack0; Phase04 cần xử lý giờ nhận hợp lý và ghi quyết định nếu thay semantics. Không giả UTC bằng millis hoặc sửa schema trong Task03.
- Giá trị ADC hữu hạn không chứng minh dây/probe đã cắm. Tất cả số hiệu chuẩn/payload hiện là ví dụ/tổng hợp.
- Lượt đầu thiếu include path config.h và GCC5 coi NAN/INFINITY khác kiểu; đã sửa build_flags-Iinclude/cast float. Chạy2PIO đồng thời làm native dọn thư mục ESP32 đang build; đã dừng,giữ log before,chạy tuần tự lại đạt2build. Không dùng log lỗi làm bằng chứng đạt.
- Một lượt native21tests ban đầu xanh nhưng telemetry thiếu4sensor fields vì truyền MemberProxy sang JsonVariant không tạo slot. Schema checker độc lập đã tái hiện lỗi required; sửa helper gán qua JsonDocument,key,thêm assert đủ9fields và giá trị thật; native22/schema6 hiện đạt. Log incomplete-payload/payload-before giữ nguyên để phân biệt.
- Evidence chỉ bỏ whitespace cuối dòng khi lưu Git,không xóa lỗi; log build trước/sau có tên riêng. Regression111/15/43-15-8 chạy mới trong turn này,không dùng log Task02 làm kết quả firmware.
- Git giữ dirty quản lý có sẵn: AGENTS.md,TASKS.md,task-threads.json,docs/reviews/PHASE-01-review.md và PHASE-02-review.md. Không reset/sửa/stage/commit chúng; quản lý cập nhật bảngphase. Không tuyên bố toàn repo sạch,không merge/push.

API đã đối chiếu nguồn cài cùng [ArduinoJson7](https://arduinojson.org/v7/api/jsonvariant/),[PubSubClient](https://pubsubclient.knolleary.net/api) và [ESP-IDF4.4 watchdog](https://docs.espressif.com/projects/esp-idf/en/v4.4.1/esp32/api-reference/system/wdts.html). Header SHT31 chỉ nhận begin(address),readBoth(out,out); WiFiClient pinned nhận timeout theo giây và connect overload timeout_ms,đã dùng đúng API.

## 8. Điểm nối phase sau và review

- Reviewer độc lập chạy prompt90-review.md trên snapshot cuối; kiểm22native/schema6,2buildvalidation,scope và đối chiếu absence secrets. Phân biệt nghiệm thu **phần mềm** với nợ kiểm chứng **ESP32**. Không yêu cầu phần cứng chưa có để ngăn review phần mềm theo cập nhật mới của người dùng.
- Quản lý quyết định lộ trình phần mềm03→04 sau review; Task03 không tự mở04. Phần cứng tiếp tục DEFERRED cho tới người dùng báo có ESP32 và checklist đạt.
- Phase04: giữ max30/cooldown60/timeout5s và duration+10s,correlation choOFF/ON,nhận queued done sau reconnect; xét ackts0,reset mất outbox,command flood timeout và network blackhole. Không dùng successful native/build để gán device_online hoặc tạo telemetry thật.
- OTA/BLE/deep sleep ngoài phạm vi,không triển khai. Không có số liệu báo cáo/PPT; chỉ tài liệu kỹ thuật phục vụ chuyển task.

## 9. Bench ESP32 thật — 22/10/2026 (một phần, chưa nghiệm thu phần cứng)

- Board ESP32-D0WD-V3 rev3.1, MAC d8:13:2a:c2:42:84, USB CH340 COM9, flash 4MB. Auto-reset không kéo IO0 nên nạp bằng tay giữ BOOT; cổng USB chập chờn nên nạp từng mảnh128KB, mỗi mảnh `Hash of data verified`.
- Bộ thử chỉ có DHT11 ở GPIO4. Thêm env `esp32dev_dht11` (`DHT_MODEL=DHT11`, `HAS_SOIL=0` → soil null thay vì ADC trôi); không có BH1750 nên light null, log `bh1750 init fail` là đúng. Thêm Serial log mỗi telemetry. Native vẫn **22/22 PASS** (MinGW của PlatformIO trên PATH).
- WiFi lab H3.2LAB là WPA3-Personal: Arduino2.0.17 bị `WL_CONNECT_FAILED`. Dùng Windows Mobile hotspot 2.4GHz WPA2, broker `192.168.137.1:1884`. Credential chỉ ở `firmware/include/secrets.h` (gitignored).
- Kết quả thật: boot `relay off, safety task active`; MQTT kết nối, `GET /api/v1/plants/plant-01` trả `device_online:true`, `seq` tăng, temp_c≈23.4, humidity_pct≈59, soil/light null, pump_on false. Stack chạy `mosquitto/db/api/model-server`, không chạy simulator.
- **Chưa làm:** relay/LED GPIO26, lệnh bơm thật, mất WiFi giữa lúc bơm, watchdog/reset bias, cảm biến đất/hiệu chuẩn, SHT31/BH1750. Health `warning` do cap bệnh từ chẩn đoán cũ 21/10, không phải do ESP32. Phần cứng03 vẫn **DEFERRED một phần**.

## 10. Bench ESP32 thật — 22/10/2026 tối (sau review PROJECT-2026-10-22)

- Board nay ở **COM10** sau khởi động lại máy. Nạp 4 lần (giữ BOOT): `esp32dev_dht11_wdtest` → `esp32dev_dht11_tls` (crash I15) → `esp32dev_dht11_tls` đã sửa → **`esp32dev_dht11` (đang chạy, bản demo)**.
- **Watchdog thật:** loop treo sau 60 s → `task_wdt: ... loopTask (CPU 1)` → `Rebooting` → `reset_reason=6` (TASK_WDT); task `pump-safety` vẫn chạy. `docs/security/watchdog-test-20261022/serial.log`.
- **TLS thật:** ESP32 nối MQTT 8883 bằng CA riêng, `connect_ms=750`, heap 198.7 KB (không TLS: 19–754 ms, 237–238 KB); NTP không có (hotspot không Internet). `docs/security/mqtt-tls-esp32-20261022/`.
- **Sửa I14 (retry WiFi):** E1 từ 26–43 s xuống median 8.0 s/max 9.2 s (n=10); E3 median 22.7 s. Sửa I15 (đệ quy `WiFiClientSecure::connect`).
- Vẫn chưa: relay/LED GPIO26, cảm biến đất/hiệu chuẩn, BH1750/SHT31. Hardware 03: **một phần**, không full PASS.
