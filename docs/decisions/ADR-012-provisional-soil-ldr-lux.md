# ADR-012: Mốc đất tạm và lux ước lượng từ quang trở

> **Thay đổi từ 0.7.30, 12/12/2026** · Phần 2 dưới đây mô tả bản cũ. Trên `esp32-01`, D35 khi tối cho khoảng 3.790 ADC, lúc chiếu đèn lần lượt 1.638, 2.021, 1.861, 1.826, 1.821 và 1.918 ADC. App chuyển sang [mức sáng tương đối và khuyến cáo tại chỗ](../knowledge/khuyen-cao-ca-chua.md). Các mốc là lựa chọn kỹ thuật cho bộ thử này. Không dùng chúng để suy ra lux, số giờ nắng hoặc kích hoạt tưới.

Ngày 12/12/2026. Bổ sung [ADR-010](ADR-010-light-adc.md) và [firmware/CALIBRATION.md](../../firmware/CALIBRATION.md). Hợp đồng dữ liệu không đổi: vẫn các trường `soil_moisture_pct`, `soil_raw`, `light_lux`, `light_raw`.

## Bối cảnh

Trước đây app hiện độ ẩm đất là `—` và ánh sáng là `558 ADC`. Lý do là chưa có mốc đất nào được đo và module quang trở không trả ra lux. Ngày 12/12/2026, chủ vườn quyết định:
- đất hiện % ngay bằng mốc tạm, miễn là số nhảy rõ khi tưới
- ánh sáng hiện lux ước lượng, kèm công thức được ghi lại

## 1. Độ ẩm đất: mốc tạm

```
% đất = clamp( 100 × (KHÔ − raw) / (KHÔ − ƯỚT), 0, 100 )
KHÔ = 4095   ƯỚT = 1500        (platformio.ini, env esp32dev_dht11_soil)
```

| raw (ADC) | 4095 | 3655 | 3500 | 2800 | 2150 | 1500 |
|---|---:|---:|---:|---:|---:|---:|
| % đất | 0 | 17 | 23 | 50 | 75 (bơm tự ngắt) | 100 |

**Cách chọn hai mốc:**
- **KHÔ = 4095:** biên trên của ADC 12 bit. Ngày 10/12/2026, đầu dò cắm trong đất cho raw 3655–4095.
- **ƯỚT = 1500:** chọn để khoảng 1500–4095 đủ rộng, số % đổi rõ khi tưới.

Đây **không phải** số đo hiệu chuẩn và **không có nguồn nào cho số chung**:
- [Adla và cộng sự, 2020, *Sensors* 20(2):363](https://pmc.ncbi.nlm.nih.gov/articles/PMC7014303) thử đầu dò điện trở YL-69. Phương trình quy đổi phải lập riêng cho từng loại đất. Ngay cả sau khi hiệu chuẩn, RMSE trung bình vẫn là 5,54 % độ ẩm thể tích. Tác giả không khuyên dùng riêng loại này để điều khiển tưới.
- [SparkFun](https://learn.sparkfun.com/tutorials/soil-moisture-sensor-hookup-guide/all#system-calibration) cũng khuyên hiệu chuẩn trong chính đất cần đo.

**Hệ quả:**
- Cảnh báo `soil_dry` (< 30 %) và `soil_wet` (> 85 %) chạy theo số tạm, nên có thể báo sớm hoặc muộn.
- Bơm tự ngắt ở 75 % (raw ≤ 2150). Mốc tạm chỉ làm bơm dừng sớm hơn hoặc muộn hơn. Giới hạn cứng 30 giây và thời gian nghỉ 60 giây trong firmware không đổi.

**Chỉnh mốc:**
- Nếu % đứng yên gần 0 khi đất đã ướt, tăng `SOIL_RAW_WET`, ví dụ lên 2500.
- Nếu % lên 100 quá sớm, giảm `SOIL_RAW_WET`.
- Muốn số thật thì đo hai mốc theo [CALIBRATION.md](../../firmware/CALIBRATION.md).

Sau khi đổi mốc phải build và nạp lại firmware.

## 2. Ánh sáng: lux ước lượng từ quang trở

App tính lux từ `light_raw` (`unity/.../Util/LightEstimate.cs`). Firmware vẫn gửi `light_lux: null`.

### Công thức

**Bước 1. Điện trở quang trở, từ mạch phân áp của module.**

Quang trở nối về GND, điện trở cố định 10 kΩ nối lên VCC. Sáng hơn thì ADC thấp hơn.

```
V_AO / V_CC = R_LDR / (R_LDR + R_FIX)    ⇒    R_LDR = R_FIX × raw / (4095 − raw)
```

**Bước 2. Định luật quang trở (datasheet GL5528), giải ra lux.**

```
R = R10 × (lux / 10)^(−γ)    ⇒    lux = 10 × (R10 / R_LDR)^(1/γ)
```

**Gộp lại:**

```
lux ≈ 10 × ( R10 × (4095 − raw) / (R_FIX × raw) )^(1/γ)
```

| Hằng số | Giá trị | Nguồn |
|---|---|---|
| `R_FIX` | 10 kΩ | Điện trở trên module (thường in "103"). Cần kiểm trên bo |
| `R10` | 12,6 kΩ | Trung bình nhân của dải 8–20 kΩ ở 10 lux, [datasheet GL5528](https://www.digikey.sg/htmldatasheets/production/2014143/0/0/1/gl5528.html), [Senba GL55](https://cdn.shopify.com/s/files/1/0699/1344/4452/files/GL55_Series_Photoresistor.pdf) |
| `γ` | 0,7 | Datasheet GL5528: γ = log(R10/R100) / log(100/10) |
| Vùng ADC tin cậy | raw 186–3040 | Khoảng 150–2450 mV ở mức suy hao 11 dB, [Espressif ESP-IDF ADC](https://docs.espressif.com/projects/esp-idf/en/v3.2.2/api-reference/peripherals/adc.html), quy về 3,3 V |

Cách tính công thức này cũng có ở [All About Circuits](https://www.allaboutcircuits.com/projects/design-a-luxmeter-using-a-light-dependent-resistor/) và [Wokwi](https://docs.wokwi.com/parts/wokwi-photoresistor-sensor).

### Ví dụ

| raw | R_LDR | lux tính | App hiện |
|---:|---:|---:|---|
| < 186 | < 476 Ω | > 1 078 | `> 1,100 lux` (quá sáng so với khả năng đo của module) |
| 186 | 476 Ω | 1 078 | `≈ 1,100 lux` |
| 558 (đo 11/12) | 1,58 kΩ | 195 | `≈ 190 lux` |
| 1000 | 3,23 kΩ | 70 | `≈ 70 lux` |
| 2000 | 9,55 kΩ | 15 | `≈ 15 lux` |
| 3040 | 28,8 kΩ | 3 | `≈ 3 lux` |
| > 3040 (ví dụ 4016) | | | `< 3 lux` (tối) |

App làm tròn số hiện ra còn 2 chữ số có nghĩa, vì ước lượng không chính xác hơn mức đó.

### Giới hạn

1. **Sai số khoảng 3 lần mỗi chiều.** Riêng dải R10 từ 8 đến 20 kΩ đã cho (20/8)^(1/0,7) ≈ 3,7 lần. Ngoài ra còn sai số của ADC ESP32 (chưa dùng hiệu chuẩn eFuse) và ảnh hưởng của loại nguồn sáng.
2. **Bão hòa ở khoảng 1 100 lux.** Bóng râm, trời âm u và nắng gắt (5 000–100 000 lux) đều cho cùng kết quả `> 1,100 lux`. Vì vậy lux ước lượng **không** được đưa vào chỉ số sức khỏe hay cảnh báo `low_light` (< 5 000 lux): nếu đưa vào, ngoài trời sẽ luôn báo thiếu sáng sai.
3. **Chiều đo cần kiểm.** Lấy tay che cảm biến thì `light_raw` phải **tăng**, chiếu đèn pin thì phải **giảm**. Nếu ngược lại, quang trở nằm phía VCC; khi đó đổi công thức bước 1 thành `R_LDR = R_FIX × (4095 − raw) / raw`.

### Muốn số chính xác hơn

- **BH1750** (khuyên dùng): đo trực tiếp 1–65 535 lux, đã hiệu chuẩn tại nhà máy. Firmware đã hỗ trợ: build bản không có `LIGHT_ADC_PIN`, nối SDA vào GPIO21, SCL vào GPIO22, nguồn 3,3 V. Khi đó `light_lux` có số thật, app hiện lux thật và luật thiếu sáng chạy được.
- **Giữ quang trở:** thay `R_FIX` bằng khoảng 470 Ω để đọc được ngoài trời, sửa `FixedOhms`, rồi hiệu chuẩn `R10` bằng máy đo lux. Có thể dùng ứng dụng đo lux trên điện thoại như [Coramik, 2021](https://doi.org/10.1088/1361-6552/abe1d5).
