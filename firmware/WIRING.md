# Đấu nối — khi có ESP32 và được người dùng cho phép

Hiện chưa có ESP32. Không cần điện thoại để kiểm firmware qua USB.
Ban đầu tháo nguồn bơm, dùng LED + điện trở330–1000Ω ở GPIO26 để đo tín hiệu.

| Linh kiện | Chân ESP32 | Ghi chú |
|---|---|---|
| Cảm biến đất điện dung v1.2 | GPIO34, VCC3.3V, GND | ADC1 (32–39); ADC2 xung đột WiFi. Không đưa5V vào ADC |
| SHT31 | SDA21/SCL22,0x44,3.3V/GND | Pull-up I2C về3.3V, Wire chung |
| Mô-đun ánh sáng AO/DO hỗ trợ 3,3 V | AO → GPIO35, VCC → 3V3, GND chung; để trống DO | Profile `esp32dev_dht11_soil_ldr`, `light_raw` ở Serial/Firebase; app đổi ra lux ước lượng ([ADR-012](../docs/decisions/ADR-012-provisional-soil-ldr-lux.md)). [Căn cứ và cách kiểm](../docs/decisions/ADR-010-light-adc.md) |
| BH1750 | SDA21/SCL22,0x23,3.3V/GND | Không kéo bus lên5V |
| DHT22 dự phòng | GPIO4,VCC3.3V/GND | USE_DHT22=1, pull-up data4.7–10kΩ về3.3V |
| MOSFET logic-level/relay opto | GPIO26 | Nguồn5V riêng cho bơm, chung GND theo driver |

Bộ thử hiện tại 22/10/2026 (ESP32 CH340/COM9): chỉ có DHT11 ở GPIO4, chưa có cảm biến đất,
BH1750, relay/bơm. Build `pio run -e esp32dev_dht11` (DHT_MODEL=DHT11, HAS_SOIL=0 → soil null,
light null do BH1750 không có). DHT11 chỉ đo 0–50°C/20–90%RH, sai số lớn hơn DHT22.

Ưu tiên MOSFET logic-level có Rds(on) bảo đảm ở gate3.3V, gate resistor100–220Ω,
pulldown10kΩ. Không nối bơm trực tiếp GPIO/3V3/USB ESP32.

```text
GPIO26 --100R-- gate MOSFET
                 |10k
GND -------------+------ source MOSFET
nguồn +5V -------- bơm+ -----|<|----- bơm-/drain MOSFET
nguồn GND ------- ESP32 GND
```

Diode flyback song song bơm: cathode(vạch) về+5V, anode về drain/bơm−.
Giữ vùng điện tử probe trên vạch nước, để mạch xa chậu trong hộp và cách điện mối nối.

Nhiều relay kích mức thấp và cần logic5V; ESP32 3.3V có thể không kích ổn định.
Dùng module opto/JD-VCC theo tài liệu đúng module, kiểm tra tương thích3.3V,
không đưa5V về GPIO. RELAY_ACTIVE_LOW=1 cho relay active-low, mặc định0 cho MOSFET.
Chọn tiếp điểm NO. GPIO có thể high-impedance trong ROM boot trước setup:
**cần bias OFF bên ngoài** (pull-down MOSFET; pull-up3.3V cho driver active-low
tương thích). Firmware OFF trước pinMode chỉ bảo vệ từ setup, không chứng minh
toàn bộ boot. Cần đo LED/oscilloscope cả cấp nguồn/reset/watchdog.

Khi người dùng báo có thiết bị: kiểm wiring không bơm, kiểm timer/mất mạng/watchdog,
lưu payload thực. Chỉ nối bơm sau các bước LED đạt và được phép thao tác cụ thể.
