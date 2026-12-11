# ADR-009 — Cấp lại hai mã chậu mặc định

Ngày 09/12/2026. Người dùng yêu cầu thay hai ảnh màu mặc định bằng hai ảnh hình học đen trắng độc lập dựa trên mẫu pot-03 thực tế xuất trên Honor. Bản chọn dùng đường viền tròn, đa giác và mảng đen ở nhiều kích cỡ. Các bố cục dạng lưới và bố cục đen trắng dày từng bỏ sót mã trong phép thử khởi động mới của vườn kết nối. Cặp đã chọn đạt hai lượt nhận đủ bốn mã khi khởi động trình theo dõi mới. Kiểm thử dùng khung hình tổng hợp trên PC, chưa xác nhận khả năng quét bản in trên Honor. Giữ liên kết `plant-01` ↔ `pot-01` và `plant-02` ↔ `pot-02`. Mỗi ảnh có mẫu hình riêng, kích thước in 80 × 80 mm. Hai ảnh màu cũ ngừng được đăng ký ở bản app mới. Các mã từ pot-03 và lịch sử cây tiếp tục dùng dữ liệu đã cấp.

Unity chỉ lấy ảnh đóng gói khi danh sách cây hiện tại hoặc snapshot theo đúng vườn có liên kết đang hoạt động. Trường hợp máy chủ đã từ chối quyền truy cập, app trả lỗi quyền. Bản app dùng cùng PNG cho hiển thị, EasyAR và tệp in PDF/PNG ở cả chế độ mẫu và vườn kết nối. Cache mới dùng `pot-01-v2` và `pot-02-v2` trong namespace cũ. Cache v1 của các mã khác, snapshot vườn, ảnh lá, khóa và dữ liệu người dùng được giữ. Hai tệp màu cũ vẫn nằm trong cache v1 nhưng không được đọc cho hai mã này.

Các route ảnh máy chủ giữ nguyên quyền, định danh, tên tệp, và định dạng. Sau khi cập nhật máy chủ, `GET /api/v1/plants/{id}/marker?format=png|pdf` chọn ảnh mới cho hai mã mặc định sau khi xác nhận cây đang hoạt động. Hàng DB có ảnh màu cũ được giữ để có thể quay lại bản cũ. Các hàng khác giữ cách đọc ảnh đã lưu hoặc mẫu fallback ban đầu. Bản này không yêu cầu migration, cập nhật dữ liệu, đổi thiết lập MQTT hay bơm.

## Triển khai máy chủ khi được cho phép

- Cập nhật ứng dụng lên 0.7.21, in lại pot-01 và pot-02 từ ứng dụng mới, rồi thay cả hai nhãn màu cũ trước khi cập nhật API. Ứng dụng 0.7.21 có thể quét và in mã mới ngay cả khi API chưa cập nhật. Sau khi API cập nhật, ứng dụng 0.7.20 có thể vẫn dùng PNG màu v1 đã lưu để xem và quét, trong khi PDF tải từ API mang ảnh mới. Trong giai đoạn chuyển đổi, chỉ in hai mã mặc định từ 0.7.21.
- Xác nhận đúng môi trường và khóa triển khai. Lưu ID ảnh container API đang chạy để có thể quay lại. Chuẩn bị image API có `app/main.py`, `app/markers.py` và hai PNG mới trong `app/marker_assets/`. Với cấu hình Compose chuẩn, dùng đúng project/dịch vụ đang quản lý vườn và lệnh `docker compose --env-file infra/.env -f infra/docker-compose.yml build api`.
- Sau khi kiểm image, thay riêng container API bằng `docker compose --env-file infra/.env -f infra/docker-compose.yml up -d --no-deps api` trong cửa sổ bảo trì được duyệt. Dùng cấu hình override của môi trường nếu có. Kiểm health và danh sách cây qua đường dẫn hiện tại. Kiểm cả PNG và PDF của hai ID bằng tài khoản đã cấp quyền. PDF cần nhúng đúng pixel của PNG, ảnh 80 × 80 mm. Theo dõi bản in ở máy khách cũ và mới trong thời điểm chuyển đổi.

Máy khách lấy tệp trực tiếp từ API cần tải lại hai ảnh sau khi API đã cập nhật. Khi cần quay lại, khởi chạy lại image API trước đó và dùng lại hai nhãn màu với ứng dụng cũ. Hàng dữ liệu cũ vẫn có sẵn.

Kiểm thử route dùng PostgreSQL 16 cô lập. Việc triển khai máy chủ thực tế chưa được thực hiện trong lượt thay mã này.
