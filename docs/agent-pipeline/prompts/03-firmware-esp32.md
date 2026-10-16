# Phase 03 — Firmware ESP32

> Phụ thuộc: Phase 01 (hợp đồng). Cần Phase 02 để test với broker thật. Lane: Phần cứng.
> Đầu vào: `AGENTS.md`, `docs/contracts/` (§2, §3), `simulator/pump.py` (bản tham chiếu logic bơm), handoff Phase 01 và 02.

## Vai trò
Bạn là kỹ sư nhúng. Bạn viết firmware ổn định, không chặn vòng lặp, an toàn với máy bơm, và có test cho phần logic thuần.
**Bạn không thể tự cắm dây hay nạp chip.** Phần đó viết hướng dẫn cho con người làm và xác nhận lại.

## Mục tiêu
1. Project PlatformIO build được. Logic bơm và logic chuyển đổi cảm biến có unit test chạy bằng `pio test -e native`.
2. Thiết bị gửi telemetry, status và LWT đúng hợp đồng; nhận lệnh bơm và áp dụng đủ quy tắc an toàn.
3. Có `WIRING.md` và hướng dẫn hiệu chuẩn cảm biến đất.

## KHÔNG làm
Không OTA, không BLE provisioning, không deep sleep. Ghi các ý này vào mục "Đề xuất" nếu muốn.

## Phần cứng chuẩn (ghi vào `firmware/WIRING.md` dưới dạng bảng)

| Linh kiện | Chân ESP32 | Ghi chú |
|---|---|---|
| Cảm biến độ ẩm đất **điện dung** v1.2 | GPIO34 (ADC1), VCC 3.3V | **Bắt buộc dùng ADC1 (GPIO32–39)** vì ADC2 không đọc được khi WiFi bật |
| SHT31 (hoặc DHT22 ở GPIO4) | SDA 21, SCL 22, địa chỉ 0x44 | DHT22 là phương án dự phòng, chọn bằng cờ biên dịch |
| BH1750 | SDA 21, SCL 22, địa chỉ 0x23 | Dùng chung bus I2C với SHT31 |
| Bơm 5V qua MOSFET logic-level (hoặc relay có opto) | GPIO26 | Bơm dùng **nguồn riêng**, **chung GND** với ESP32, có **diode flyback** |

Ghi trong WIRING.md:
- Nhiều module relay rẻ kích ở mức thấp (active-low) và cần tín hiệu 5V. Tín hiệu 3.3V của ESP32 có thể kích không ổn định, nên ưu tiên MOSFET hoặc relay có optocoupler với jumper JD-VCC.
- Cờ cấu hình `RELAY_ACTIVE_LOW` dùng cho loại relay kích mức thấp.
- Cảnh báo an toàn khi có nước và điện: để mạch xa chậu, đặt trong hộp.

## Các bước

### Bước 1 — Cấu trúc project
```
firmware/
├── platformio.ini          # env: esp32dev (arduino) + native (test)
├── include/config.h        # hằng số, phải khớp hợp đồng §3: PUMP_MAX_S=30, PUMP_COOLDOWN_S=60, …
├── include/secrets.example.h   # WIFI_SSID_1/PASS_1, WIFI_SSID_2/PASS_2, MQTT_HOST/PORT/USER/PASS, DEVICE_ID
├── lib/PumpController/     # logic thuần C++, KHÔNG include Arduino.h
├── lib/SoilConverter/      # raw ADC → %, thuần C++
├── lib/PayloadCodec/       # build/parse JSON bằng ArduinoJson (ArduinoJson biên dịch được trên native)
├── src/main.cpp            # chỉ là phần nối: WiFi, MQTT, cảm biến, gọi các lib ở trên
└── test/                   # test_pump/, test_soil/, test_payload/ (Unity test framework của PIO)
```
- Pin phiên bản thư viện trong `lib_deps`: PubSubClient, ArduinoJson@^7, thư viện SHT31, BH1750, DHT (tùy chọn).
- `secrets.h` nằm trong gitignore. Nếu thiếu file này, build phải báo lỗi rõ ràng (`#error`).

### Bước 2 — `PumpController` (chuyển 1:1 logic từ `simulator/pump.py`)
- API gợi ý: `handleCommand(cmd, nowMs) → Ack`, `tick(nowMs) → optional<Ack>`, `onConnectionLost(nowMs)`, `isOn()`, `pendingAcks()`.
- Thời gian là tham số đầu vào (không gọi `millis()` bên trong), nhờ vậy test được trên native.
- Cài đủ quy tắc §3: max duration, cooldown tính từ lúc dừng, `busy`, `off`, khử trùng 8 `cmd_id` gần nhất, dừng ngay khi mất kết nối, giữ ack `done` chờ gửi lại.
- Chú ý tràn `millis()` sau khoảng 49 ngày: dùng phép trừ unsigned.
- Test phủ cùng các tình huống như `simulator/tests/test_pump.py`. Ghi bảng đối chiếu từng test giữa hai bên vào handoff.

### Bước 3 — `SoilConverter` và đọc cảm biến
- `pct = clamp((RAW_DRY − raw) / (RAW_DRY − RAW_WET) × 100, 0, 100)`. `RAW_DRY` và `RAW_WET` đặt trong `config.h`.
- Đọc ADC: lấy 16 mẫu, bỏ min và max, lấy trung bình. Dùng `analogReadMilliVolts` hoặc `analogRead` với attenuation 11 dB, ghi rõ chọn cách nào.
- Cảm biến I2C lỗi thì trường tương ứng là `null`, không làm treo vòng lặp. Thử khởi tạo lại sau mỗi 60 giây.
- Viết `firmware/CALIBRATION.md`:
  1. Bật chế độ `CALIBRATE` trong `config.h`.
  2. In giá trị raw để khô ngoài không khí 30 giây, ghi lại.
  3. Nhúng vào cốc nước tới vạch giới hạn của cảm biến, ghi lại.
  4. Điền hai số vào `config.h`.

### Bước 4 — `main.cpp`
- Vòng lặp **không chặn**, dùng `millis()`, **không dùng `delay()` dài**.
- WiFi dùng `WiFiMulti` với 2 mạng (WiFi nhà và hotspot điện thoại khi demo). Kết nối lại có backoff.
- Đồng bộ NTP bằng `configTime` với server `pool.ntp.org` và `time.google.com`. Chưa đồng bộ thì `ts: null`.
- MQTT:
  - `client.setBufferSize(512)` vì mặc định 256 byte là quá nhỏ cho payload.
  - Keepalive 15 giây.
  - LWT `{"online":false}` retained.
  - Khi connect: publish status retained gồm `ip`, `rssi`, `fw`; subscribe topic lệnh bơm với QoS 1; gửi các ack đang chờ.
- Telemetry mỗi 10 giây với `seq` tăng dần (bắt đầu lại từ 0 sau reboot, được phép).
- **Thứ tự lúc khởi động:** ghi mức TẮT ra chân relay **trước** `pinMode(OUTPUT)`. Bật watchdog 10 giây.
- Khi mất WiFi hoặc MQTT: gọi `pump.onConnectionLost()` **ngay trong lần lặp đầu tiên phát hiện được**.
- Log Serial 115200 theo định dạng `[I] mqtt connected`, `[W] sht31 read fail`, `[E] …`.

### Bước 5 — Kiểm tra với broker thật (cần con người)
Viết checklist trong handoff, mục BLOCKED:
1. Nối dây theo WIRING.md, **chưa cắm bơm**, dùng LED thay bơm.
2. Copy `secrets.example.h` thành `secrets.h`, điền thông tin. Chạy `pio run -t upload && pio device monitor`.
3. Chạy `make mqtt-sub` và đối chiếu payload với fixtures.
4. Gửi lệnh bơm `on` 3 giây (lệnh mẫu có sẵn trong handoff Phase 02): LED sáng 3 giây, nhận ack `accepted` rồi `done`.
5. Gửi `on` 10 giây rồi **rút WiFi router hoặc tắt hotspot**: LED phải tắt trong vòng 1 giây. Có mạng lại thì nhận ack `done` với `stop_reason: wifi_lost` hoặc `mqtt_lost`.
6. Gửi `duration_s: 31` thì bị từ chối. Gửi `on` hai lần liên tiếp thì lần sau bị từ chối với `busy` hoặc `cooldown`.
7. Sau khi mọi bước trên đều đạt mới cắm bơm thật.

## Định nghĩa hoàn thành (DoD)
- [ ] `pio run -e esp32dev` build thành công. Ghi dung lượng flash và RAM vào handoff.
- [ ] `pio test -e native` pass hết, có bảng đối chiếu với test của simulator.
- [ ] Có đủ `WIRING.md` (kèm sơ đồ ASCII hoặc Fritzing tùy chọn), `CALIBRATION.md`, `secrets.example.h`.
- [ ] Checklist bước 5 đã được con người chạy và đánh dấu. Nếu chưa, phase ở trạng thái 🟥 và liệt kê rõ việc cần làm.
- [ ] Payload thật thu từ thiết bị (copy từ `mqtt-sub`) validate được với schema. Lưu mẫu vào `docs/report/samples/telemetry-real.json`.

## Bàn giao
Ghi giá trị hiệu chuẩn thực tế, ảnh mạch (nếu có) đặt ở `docs/report/img/`, và các vấn đề phần cứng gặp phải. Những thông tin này đi vào báo cáo.
