# ADR-013 · Nhiều chậu trên một ESP32, cấu hình mạng tại chỗ

Ngày 12/12/2026 · Android 0.7.36, firmware 1.1.0

## Quyết định

Mỗi chậu dùng một kênh độc lập trong [Firebase](../contracts/firebase-rtdb.md). Kênh 1 giữ mã và lịch sử cũ. Kênh 2 và 3 có hậu tố riêng, dùng chung danh tính mạch. Không thay đổi hợp đồng MQTT/HTTP. Chỉ kích hoạt số kênh đã đấu dây, vì chân ADC hở vẫn có thể cho số đo. Không tự ghép theo thứ tự phát hiện.

Đổi Wi-Fi bằng Bluetooth LE tại chỗ để dùng được khi mạng cũ mất. Chế độ này chỉ chạy lúc khởi động sau thao tác EN/BOOT, khi các đầu ra đã tắt. Mạch tạm ngừng truyền dữ liệu và nhận lệnh tưới. Sau khi ghép hoặc hết thời gian, mạch khởi động lại.

## Bảo vệ cấu hình

ESP32 tạo mã ngẫu nhiên riêng 128 bit, hiển thị qua cổng nối tiếp khi chủ mạch bật cài đặt. Android xác minh mạch trước khi gửi mạng. Hai bên dùng HMAC-SHA256 với mã riêng, định danh mạch và hai số ngẫu nhiên mới cho mỗi lần kết nối. AES-256-GCM bảo vệ bằng chứng, thông tin Wi-Fi và kết quả bằng các IV riêng. Mật khẩu không đi qua Unity hoặc Firebase.

Chỉ lưu cấu hình sau khi mạch vào mạng và nhận IP. Cấu hình và khóa lưu trong NVS, vẫn cần mã hóa flash nếu có rủi ro truy cập vật lý. Điện thoại cần ở gần mạch khi cài đặt. Quét kênh khi thêm cây đi qua Firebase, dùng được từ xa.

## Kiểm chứng

Xem [kiểm thử Firebase](../../firebase/README.md) và [cách chọn cấu hình, thử mạng](../../firmware/README.md). Kiểm tra từng đầu đo và đèn riêng trước khi nối bơm thật. Khi dùng ba kênh, theo dõi độ trễ mạng vì mỗi kênh có lượt đọc và ghi riêng.
