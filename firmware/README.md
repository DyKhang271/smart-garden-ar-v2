# Firmware ESP32 — Task 03

PlatformIO ESP32 DevKit/Arduino 2.0.17; logic thuần C++14, native Unity tests.
Hợp đồng: `../docs/contracts/README.md` §2–3. Chưa có ESP32; chỉ kiểm phần mềm.

```powershell
python -m pip install platformio==6.1.19
# Native cần GCC/G++ trên PATH, không dùng Xtensa compiler.
python -m platformio test -e native
# Cấu hình GIẢ trong .pio ignored; nếu lỡ nạp, abort trước WiFi/bơm.
python tools/compile_validate.py
python tools/compile_validate.py --dht
# Build dùng thật: con người tạo include/secrets.h từ secrets.example.h trước.
python -m platformio run -e esp32dev
```

Chạy các lệnh PlatformIO tuần tự: native test có thể dọn các thư mục build khác.

Thiếu secrets.h có #error, không tự lấy credential infra/simulator. Scripts không upload.
Xem WIRING.md/CALIBRATION.md trước khi nạp. Task an toàn FreeRTOS priority23/core1,
ngủ1tick (core hiện tại1ms), kiểm WiFi/MQTT và tick độc lập với loop mạng/cảm biến.
Mutex chỉ giữ qua logic/ghi GPIO, không giữ qua JSON/socket/Serial/I2C. Cả task và loop
tham gia watchdog10s. PubSubClient có socket đồng bộ (đọc1s, TCP connect1s);
WiFiMulti scan có thể lâu hơn timeout connect100ms. Chỉ reconnect khi output đã off.
Chưa đo relay nên không tuyên bố hard real-time hoặc đúng hạn trên phần cứng.

OFF callback chạy tại thời điểm stop quan sát, không backdate deadline actuator ảo.
Unsigned subtraction xử lý millis rollover; tick xóa cooldown sau60s tránh mốc cũ
sống qua vòng49ngày. ran_s=floor(elapsed_ms/1000), ts tại stop, cooldown từ stop thật.
Độ trễ>100ms latch fault, chặn ON tới reset, log ran_ms/overrun_ms. Đây là ngưỡng
chẩn đoán, không cho phép chạy quá thời lượng. ran_s>30 không serialize ack sai schema:
giữ evidence RAM, Serial báo lỗi, backend timeout. Không clamp để che overrun.

Outbox32 ack; recent8 UUID không phân biệt hoa/thường, ID active được bảo vệ thêm
khi flood đẩy khỏi cửa sổ8. Admission giữ chỗ terminal/OFF. Khi đầy, lệnh mới bị bỏ
(backend timeout), OFF hợp lệ vẫn tắt. RAM không thể giữ vô hạn; reset mất outbox/dedup.
Chỉ xóa front khi publish trả true; QoS0 không bảo đảm broker đã nhận.

Telemetry chưa NTP ts:null; schema PumpAck bắt buộc integer nên ack chưa NTP dùng ts:0.
Đề xuất backend dùng giờ nhận cho ack0 trong handoff; không đổi schema âm thầm.
LWT retained offline/keepalive15s; MQTT blackhole có thể chỉ phát hiện sau keepalive/
socket timeout. Tắt trong lần phát hiện đầu không bảo đảm phát hiện mọi mất mạng trong1s.

ADC1 analogRead12bit/11dB,16mẫu bỏ min/max; dry3000/wet1300 chưa đo. I2C timeout25ms,
lỗi trường nào thành null trường đó; sensor lỗi thử khởi tạo lại60s. SHT31 mặc định;
USE_DHT22=1 chọn DHT22, RELAY_ACTIVE_LOW=1 chọn relay mức thấp. CALIBRATE=1 in raw10s.
Samples native là tổng hợp, không phải dữ liệu thiết bị. Không OTA/BLE/deep sleep;
chưa làm backend/Unity/ML, không dùng simulator để nghiệm thu ESP32.
