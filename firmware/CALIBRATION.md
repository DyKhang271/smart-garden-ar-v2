# Hiệu chuẩn cảm biến đất

Chưa đo phần cứng; RAW_DRY=3000 và RAW_WET=1300 chỉ là ví dụ.

1. Khi có ESP32, ngắt nguồn bơm, đấu ADC1/GPIO34 theo WIRING.md. Tạo secrets.h
   cục bộ; bật CALIBRATE=1 trong config.h/build_flags rồi con người nạp firmware.
2. Serial115200 in raw mỗi10s. Để probe khô ngoài không khí30s,
   ghi ít nhất3 mẫu, chọn giá trị ổn định RAW_DRY.
3. Nhúng vùng cảm biến vào cốc nước tới vạch giới hạn, giữ phần điện tử khô;
   chờ30s, ghi ít nhất3 mẫu RAW_WET. Không cắm/rút dây khi cấp nguồn.
4. Điền số đo vào config.h (12bit,0–4095,DRY>WET). Tắt CALIBRATE,
   rebuild/nạp thủ công. Sai thứ tự converter trả NaN → telemetry null.
5. Kiểm khô≈0%, nước≈100%, thêm giá thể thật để biết dải sử dụng;
   phần trăm tương đối này không phải hàm lượng nước thể tích đã chứng nhận.

Mỗi lần lấy16 analogRead raw, loại min/max, trung bình14mẫu;
clamp((dry-raw)/(dry-wet)*100,0,100). soil_raw làm tròn trung bình;
soil_moisture_pct tính từ float. ADC attenuation11dB, nguồn3.3V, không ADC2.
Đầu dây rời có thể cho raw hữu hạn: firmware không xác định probe có cắm chỉ bằng
ADC. Kiểm dây/đo thật. Khi có thiết bị ghi ngày,board,điện áp,3mẫu khô/ướt
vào handoff kỹ thuật. Không điền số ví dụ thành số đo thực.
