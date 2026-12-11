# Hiệu chuẩn độ ẩm đất – Cà chua 1 (`esp32-01`)

## Cập nhật ngày 12/12/2026: mốc tạm

Chủ vườn chọn hiện % ngay bằng **mốc tạm KHÔ = 4095, ƯỚT = 1500**, đặt trong `platformio.ini`, env `esp32dev_dht11_soil`. Mục đích là để số % nhảy rõ khi tưới. Hai số này **chưa đo**, nên % chỉ dùng để thấy xu hướng. Bảng quy đổi và cách chỉnh nằm trong [ADR-012](../docs/decisions/ADR-012-provisional-soil-ldr-lux.md). Khi đo được mốc thật theo các bước bên dưới, thay hai số này.

## Quyết định ngày 11/12/2026

Đầu dò hai càng điện trở, module AO cấp 3,3 V nối GPIO34. **Chưa có cặp mốc đã đo trên đất của chậu.** Không lấy mặc định cũ `3000/1300`, số đo ngoài không khí, hoặc số của bài báo làm mốc. `4095` là biên trên của ADC 12 bit, không phải bằng chứng đất khô [1].

**Bằng chứng tại chỗ:** từ 23:41:00 đến trước 23:47:00 ngày 10/12/2026 (UTC+7), cơ sở dữ liệu có 36 mẫu của `esp32-01`, sáu mẫu mỗi phút. Năm phút đầu toàn bộ raw = 4095; phút cuối raw = 3655–4095. Cả 36 mẫu có phần trăm bằng 0 theo firmware cũ. [36 mẫu gốc (CSV)](soil-observations-20261210.csv) gồm thời điểm, số thứ tự, ADC và % firmware cũ. Không có nhãn đất khô/ẩm cho những mẫu này; không dùng chúng làm dữ liệu hiệu chuẩn. Công thức cũ chặn mọi raw ≥ 3000 thành 0%.

**Sau thay đổi nguồn:** với profile `esp32dev_dht11_soil`, ESP32 gửi `soil_raw` và `soil_moisture_pct: null` cho tới khi có hai mốc. Phân biệt chưa biết với đất khô 0%. Không tự đổi ngưỡng cảnh báo/tưới. Giữ lọc hiện tại: lấy 16 lần ADC, bỏ một min và một max rồi lấy trung bình 14 lần; lọc không thay thế hiệu chuẩn. Khi `HAS_SOIL=0`, cả hai trường vẫn null. Không hồi tố dữ liệu lịch sử.

## Đo trên đúng đầu dò và giá thể

1. Giữ nguyên module, điện áp 3,3 V, độ sâu, vị trí và loại đất. Không dùng LED/bơm để tự tưới trong khi lấy mốc. Dùng cùng giá thể trong hai cốc thử nếu không muốn làm khô cây thật. Không chạm tay vào càng kim loại, không làm ướt bo xanh.
2. Mốc khô vận hành: cắm vào **đất khô**, không đo trong không khí. Mốc ướt vận hành: cùng loại đất được làm ướt đều, đã để nước dư thoát và số đọc ổn định; không nhúng riêng càng vào nước để thay thế đất. Ghi ngày, loại đất, độ sâu, lần tưới/thoát nước và mã đầu dò. Đây là hai mốc sử dụng của dự án, không phải phép xác định độ ẩm thể tích.
3. Với mỗi trạng thái, chờ ổn định rồi ghi 9 giá trị `soil raw` liên tiếp (mỗi 10 s). Dùng trung vị mỗi nhóm làm mốc, làm tròn đến số nguyên. 9 là quy ước lấy mẫu của dự án, không phải chuẩn từ bài báo. Với mạch này kỳ vọng raw khô > raw ướt. Nếu hai dải chồng lấn hoặc cả hai đều kẹt 4095, kiểm dây AO/GND, tiếp xúc với đất và đo lại; đừng ép dải thành 0–100%.
4. Thêm `-DSOIL_RAW_DRY=<trung vị khô>` và `-DSOIL_RAW_WET=<trung vị ướt>` vào `build_flags` của `[env:esp32dev_dht11_soil]` trong `platformio.ini` (thay phần trong ngoặc bằng số thật). Build từ `firmware` bằng `pio run -e esp32dev_dht11_soil`. Build không tự nạp. Log Serial 115200 mặc định in raw và trạng thái chưa hiệu chuẩn. Sau khi cấu hình, phép quy đổi là `clamp(100 × (dry − raw)/(dry − wet), 0, 100)`. Hai mốc không hợp lệ sẽ bị chặn khi build.
5. Đo lại với mẫu khô, mẫu ẩm trung gian và mẫu ướt, kiểm xu hướng và khả năng lặp lại trước khi dùng cảnh báo. Thay đầu dò, nguồn cấp hoặc giá thể thì đo lại. Nếu cần báo **% nước thể tích** chứ không phải chỉ số tương đối, cần nhiều điểm đối chứng bằng phương pháp tham chiếu; phép nội suy hai điểm ở đây không đủ [2].

| Mốc | 9 số ADC gốc | Trung vị | Trạng thái |
|---|---|---:|---|
| Khô trong đất | Chưa đo | — | Chờ mẫu |
| Ướt trong đất sau thoát nước | Chưa đo | — | Chờ mẫu |

## Nguồn dẫn chứng đã đối chiếu (11/12/2026)

1. **Espressif, Arduino-ESP32 ADC API**, mục `analogRead` và `analogReadResolution`: kết quả raw chưa hiệu chuẩn; độ phân giải mặc định 12 bit cho ESP32 cho dải 0–4095. Đây là thông số ADC, không phải bảng chuyển thành độ ẩm. [Tài liệu chính thức](https://docs.espressif.com/projects/arduino-esp32/en/latest/api/adc.html).
2. **Adla, Rai, Karumanchi, Tripathi, Disse & Pande (2020)**. *Laboratory Calibration and Performance Evaluation of Low-Cost Capacitive and Very Low-Cost Resistive Soil Moisture Sensors*. Sensors, 20(2), 363. Thí nghiệm có cảm biến điện trở YL69 và YL100; tác giả báo cáo sai số RMSE của YL69 là 5,54% trong điều kiện nghiên cứu. Con số này không phải sai số bảo đảm hay hệ số ADC cho Cà chua 1. [DOI](https://doi.org/10.3390/s20020363) · [PDF của nhà xuất bản](https://mdpi-res.com/d_attachment/sensors/sensors-20-00363/article_deploy/sensors-20-00363-v2.pdf).
3. **SparkFun, Soil Moisture Sensor Hookup Guide**, mục *System Calibration*: nhà sản xuất khuyến nghị hiệu chuẩn trong chính loại đất cần theo dõi vì thành phần đất ảnh hưởng kết quả. Chiều điện áp của board SparkFun không mặc nhiên giống module của dự án; chỉ áp dụng nguyên tắc hiệu chuẩn, không sao chép giá trị ADC. [Hướng dẫn kỹ thuật](https://learn.sparkfun.com/tutorials/soil-moisture-sensor-hookup-guide/all#system-calibration).
