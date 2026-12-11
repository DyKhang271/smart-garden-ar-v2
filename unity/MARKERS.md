# Mã chậu pot-01 và pot-02

Hai mã mặc định dùng hình bất đối xứng đen trắng với nét tròn, đa giác và khoảng trắng, gợi kiểu tương phản của [ảnh pot-03 đã xuất trên Honor](test-fixtures/markers/pot-03-honor-mock.png). Bố cục của từng mã khác nhau. EasyAR nhận đủ bốn mã trong cùng khung hình tổng hợp trên PC, gồm hai lượt khởi động lại trình theo dõi với bộ ảnh của vườn kết nối. Chọn **Mã chậu để in** trong chi tiết cây của phiên bản mới rồi lưu PDF hoặc PNG. Dùng đồng thời ảnh mới và app mới cho cả hai mã mặc định. Mã đã cấp từ pot-03 trở đi không cần in lại.

In PDF ở tỷ lệ **100%** trên giấy mờ. Cạnh hình vuông là **8 cm × 8 cm**. Cắt theo dấu góc và dán phẳng, tránh bóng hay nếp gấp. PNG là ảnh vuông đầy đủ của EasyAR. PNG có 945 × 945 pixel và metadata khoảng 300,04 dpi, tương đương cạnh 80 mm. Khi in PNG, đặt riêng chiều rộng/cao 8 cm vì phần mềm in có thể bỏ qua metadata.

| Mã | PNG | SHA-256 |
| --- | --- | --- |
| pot-01 | [Tải pot-01.png](SmartGardenAR/Assets/_Project/Resources/Markers/pot-01.png) | `d074dd50c6ffab8a9af822e190054feed40ad1931f28c7ee83a93869373c777f` |
| pot-02 | [Tải pot-02.png](SmartGardenAR/Assets/_Project/Resources/Markers/pot-02.png) | `78cb738084fa625b0eb54abb164bb23f09e531e27e26735c8952e5a8f8f6c1ca` |

Kiểm tra bản sao đã cấp bằng `python unity/tools/generate_markers.py --check`. Lệnh so từng pixel theo bộ sinh hai mã mặc định và đối chiếu SHA-256 của các bản sao đã cấp. File `.bytes` giữ nguyên toàn bộ PNG cho app. EasyAR nạp ảnh đã giải mã với kích thước vật lý 0,08 m và tên đích trùng `marker_id`. [Chi tiết cấp lại và triển khai máy chủ](../docs/decisions/ADR-009-default-marker-reissue.md).
