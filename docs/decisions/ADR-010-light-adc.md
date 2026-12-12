# ADR-010 — Ánh sáng thực đo: phân biệt ADC với lux

> Cập nhật 12/12/2026: app hiện lux **ước lượng** từ `light_raw`, chỉ để xem. Công thức và giới hạn nằm trong [ADR-012](ADR-012-provisional-soil-ldr-lux.md). Health và cảnh báo vẫn không dùng ADC.

Ngày 11/12/2026 · phiên bản Android 0.7.23 (30).

## Dữ liệu của Cà chua 1

ESP32 đọc chân AO của mô-đun ánh sáng bốn chân trên GPIO35, ADC 12 bit. Lúc 14:18:20, 14:18:30 và 14:18:40 (UTC+7), Serial ghi lần lượt **558, 4016, 4016 ADC**. [Bản ghi của bo](../../unity/evidence/light-0723-20261211-143032/sensor-serial.txt). Không có nhãn che/chiếu sáng hay máy lux chuẩn ở các thời điểm này; không kết luận số lớn nghĩa là sáng và không dùng hai điểm này làm mốc tối/sáng.

## Đối chiếu tài liệu khoa học

- **Annas và cộng sự (2022)**, *Karakterisasi Sensor Cahaya Light Dependent Resistor (LDR)*, Bảng 1, trang 7 của PDF. Trong bố trí của tác giả, ở khoảng cách đèn **6 cm**, điện trở đo được **2,76 kΩ**; ở **30 cm**, **15,15 kΩ**. Đây là số thực nghiệm minh họa phản ứng của LDR, không phải ADC hoặc lux của chậu. Điện áp AO còn phụ thuộc cách mắc cầu phân áp. [DOI](https://doi.org/10.58578/masaliq.v2i4.516) · [PDF gốc, Bảng 1](https://ejournal.yasin-alsys.org/masaliq/article/download/516/405/516.pdf#page=7).
- **Coramik (2021)**, *Calibration of an LDR-Lux meter using a smartphone*, Physics Education. Tác giả thay đổi độ sáng/khoảng cách và thu **32 phép thử** để hiệu chuẩn bộ đo của mình; tài liệu không xác lập một hệ số lux dùng chung cho module bốn chân. [DOI](https://doi.org/10.1088/1361-6552/abe1d5).
- **Espressif**, [Arduino-ESP32 ADC API, `analogRead`](https://docs.espressif.com/projects/arduino-esp32/en/latest/api/adc.html): giá trị ADC thô, ở độ phân giải 12 bit dải 0–4095. Đây là đơn vị số hóa, không phải độ rọi.

## Quyết định và cách kiểm

- Firmware profile `esp32dev_dht11_soil_ldr` lấy **một lần đọc D35** cho cả Serial và MQTT `light_raw`. BH1750 tiếp tục dùng `light_lux`; với LDR chưa hiệu chuẩn, `light_lux` là null. Không đổi cài đặt độ ẩm đất hoặc ngưỡng tưới.
- `light_raw` là trường tùy chọn, nullable. Không có trên thiết bị cũ. API trả bản mới nhất riêng từng chậu; WebSocket dùng cùng bản ghi và lịch sử trả trung bình ADC theo bucket, làm tròn. Cache cũ không có trường mới hiện `—` nếu cả lux và ADC đều thiếu. Khi có lux hợp lệ, màn Chi tiết và AR ưu tiên lux. Không đưa ADC vào chỉ số sức khỏe hoặc cảnh báo thiếu sáng theo lux.
- Muốn đo lux với LDR này: đặt lux kế tham chiếu cạnh đầu dò, cùng mặt phẳng/hướng chiếu. Ghi ADC và lux theo cặp ở nhiều mức từ tối tới sáng, tránh bão hòa 0/4095; lặp lại và dành một số mức riêng để kiểm sai số. Chỉ sau khi kiểm trên chính module và loại nguồn sáng mới thêm chuyển đổi. Không dùng điện thoại, giá trị mô phỏng hay số từ bài báo để tự nhận hiệu chuẩn cho chậu.
- Thứ tự cập nhật: **backend trước** (migration cộng thêm `readings.light_raw`), sau đó firmware ESP32 và APK. API cũ từ chối trường MQTT không khai báo; tránh nạp firmware mới trước API. Không cần đổi marker hoặc kết nối lại cảm biến đất. Để lên VPS, chuyển cả `006_light_raw.sql` và bản API mới. Đây không phải lệnh triển khai VPS.
