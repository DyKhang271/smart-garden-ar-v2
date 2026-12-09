# Cây và marker tự phục vụ

Trong **Vườn**, chạm **Thêm cây**, nhập tên và chọn cảm biến đã đăng ký nếu có. Có thể để **Chưa ghép cảm biến**: cây vẫn có hồ sơ, ảnh lá/quả và marker AR, nhưng không có số đo hay lệnh tưới. Sau khi lưu thành công, app mở marker của cây. Nếu mạng mất phản hồi, bấm **Lưu lại** dùng cùng yêu cầu, tránh tạo trùng cây.

Trong chi tiết cây, cuộn xuống cuối để mở **Marker để in**, **Sửa cây** hoặc **Xóa cây**. Đổi tên hoặc ghép cảm biến giữ nguyên marker. Xóa cần xác nhận tên; máy chủ lưu lịch sử và không cấp lại ID/marker cũ. Nếu chưa chắc bơm đã dừng, dùng **Dừng bơm**, chờ xác nhận rồi thử xóa. App không tự gửi lệnh bơm để xóa cây.

Chọn **Lưu PDF để in** trên Android để mở trình chọn nơi lưu của hệ thống. App báo đã lưu sau khi ghi và đóng tệp thành công. Nếu ghi lỗi, app thử dọn tệp dở và báo nếu nơi lưu cần người dùng xóa thủ công. In PDF ở **100%**, cắt theo dấu góc thành hình **8 × 8 cm**, dán phẳng, tránh bóng và nếp gấp. Marker cấp mới có ảnh đích đen trắng. PNG là toàn bộ vùng ảnh đích và cần in rộng đúng **8 cm**. Có thể tải lại từ chi tiết cây. Marker đã cấp giữ nguyên hình để dùng với nhãn đã in.

AR đăng ký mọi marker của cây đã đồng bộ, không cần developer thêm từng chậu hay rebuild app. EasyAR theo dõi tối đa2marker cùng lúc; app chỉ tạo tối đa2bảng/cây3D theo dõi. Sau khi đồng bộ, hồ sơ và PNG đã cache có thể dùng ngoại tuyến. Vườn rỗng vẫn rỗng; app không thay dữ liệu Live lỗi bằng cây mẫu. Cần kết nối máy chủ để thêm/sửa/xóa.

**Dữ liệu mẫu** lưu thành vườn mô phỏng riêng trên máy, không tạo cây thật trên máy chủ. Marker luôn có nhãn **MẪU**, kể cả khi mất kết nối; chế độ này chỉ xuất PNG. Chuyển sang máy chủ thật để nhận PDF và marker của hồ sơ Live.

Cache hồ sơ, marker và ảnh lá/quả lưu riêng theo vườn mô phỏng hoặc cặp máy chủ và khóa truy cập. Ảnh cũ của hai chậu có sẵn được giữ tại chỗ và gắn với nguồn đã chọn khi mở app lần đầu sau nâng cấp. Bản cũ chỉ lưu ID cây nên app dùng nguồn đã chọn để gán ảnh cũ. Hợp đồng và migration có trong [ADR 008](../docs/decisions/ADR-008-self-service-plants.md) và [hợp đồng API](../docs/contracts/README.md).

Kiểm phần mềm Windows/Unity và Java không thay cho kiểm trên Honor. Chất lượng tracking bản in, camera ngoài trời và trình lưu tệp Android/provider thật còn cần lượt kiểm trên điện thoại được cấp quyền. Thay đổi này giữ model nhận diện và thao tác sửa ảnh lá/quả05Nov.
