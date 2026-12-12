# Nối ESP32 với 1–3 chậu

Ngắt nguồn trước khi đấu dây. Bộ đang dùng thử đèn LED thay bơm. Mỗi đèn cần điện trở nối tiếp riêng. Không nối trực tiếp bơm vào ESP32.

| Kênh | Đầu đo đất AO | Tín hiệu tưới | Mã trong Firebase |
|---|---|---|---|
| 1 · Cà chua 1 | D34 | D26 | `esp32-01` |
| 2 · lắp thêm | D32 | D25 | `esp32-01-ch2` |
| 3 · lắp thêm | D33 | D27 | `esp32-01-ch3` |

- Các mô-đun đo dùng được 3,3 V nối VCC vào 3V3 và GND chung. Để trống DO. Không đưa tín hiệu 5 V vào GPIO.
- DHT11 ba chân dùng chung có OUT ở D4. Mô-đun ánh sáng dùng chung có AO ở D35. Cắm theo nhãn trên mô-đun vì thứ tự chân tùy mẫu.
- Thử đèn mức cao bằng dây từ chân tưới qua điện trở 220–330 Ω đến chân dài LED, chân ngắn về GND. Không dùng điện trở trần để thay mạch điều khiển bơm.
- Ghi số lên đầu dây và chậu. Chỉ [nạp đúng số kênh đã lắp](README.md). Chân ADC hở vẫn có thể cho số ngẫu nhiên. Đối chiếu từng đầu đo và từng LED trước khi dùng nước.

## Linh kiện thay thế

| Linh kiện | Chân ESP32 | Ghi chú |
|---|---|---|
| Cảm biến đất điện dung v1.2 | GPIO34, VCC3.3V, GND | ADC1 (32–39); ADC2 xung đột WiFi. Không đưa5V vào ADC |
| SHT31 | SDA21/SCL22,0x44,3.3V/GND | Pull-up I2C về3.3V, Wire chung |
| Mô-đun ánh sáng AO/DO hỗ trợ 3,3 V | AO → GPIO35, VCC → 3V3, GND chung. Để trống DO. | Profile `esp32dev_dht11_soil_ldr` gửi `light_raw` qua Serial và Firebase. Với `esp32-01`, app hiển thị mức Yếu, Vừa hoặc Mạnh theo [ngưỡng ADC](../docs/knowledge/khuyen-cao-ca-chua.md). |
| BH1750 | SDA21/SCL22,0x23,3.3V/GND | Không kéo bus lên5V |
| DHT22 dự phòng | GPIO4,VCC3.3V/GND | USE_DHT22=1, pull-up data4.7–10kΩ về3.3V |
| MOSFET logic-level/relay opto | GPIO26 | Nguồn5V riêng cho bơm, chung GND theo driver |

Nếu chỉ có DHT11, dùng `esp32dev_dht11` để bỏ qua chân đất chưa nối.
Nếu có DHT11, đầu đo đất và ánh sáng, dùng `esp32dev_dht11_soil_ldr` cho một chậu.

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
