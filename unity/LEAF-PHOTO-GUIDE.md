# Chụp lá và cập nhật lá 3D

## Tự cập nhật lá 3D từ bản 0.7.25 (32)

Mở [APK 0.7.27 (34)](SmartGardenAR/Builds/SmartGarden-0.7.27-34.apk) trên điện thoại và chọn **Cập nhật** để giữ dữ liệu hiện có. Ứng dụng tự đọc thông tin xoay và lật của ảnh JPEG trước khi chẩn đoán ngoại tuyến.

1. Vào AR, quét mã chậu và chọn **Chụp lá** ở đúng cây.
2. Đặt trọn một lá chét giữa khung, cuống xuống, chừa khoảng trống ở cả bốn cạnh. Nền trơn và ánh sáng đều cho kết quả tốt nhất.
3. Bấm **Chụp lá** trên camera. Ứng dụng tự tách nền, lưu lá vào đúng cây và cập nhật mô hình. Bạn không cần chấm viền hay bấm xác nhận. **Hủy** trước khi chụp sẽ giữ nguyên ảnh cũ.
4. Xem kết quả chẩn đoán và trạng thái lá 3D. Nếu camera đã lệch khỏi chậu, quét lại mã ban đầu để thấy cây. Khi không tách hoặc lưu được lá, ảnh cũ vẫn còn. Bạn có thể đổi nền và chụp lại.

Cùng một ảnh gốc được dùng để chẩn đoán ngay khi chụp. Ở chế độ Firebase, mô hình chẩn đoán chạy trên điện thoại. Ở chế độ HTTP, ứng dụng gửi ảnh đến máy chủ đã cấu hình. Lưu lá 3D trên máy vẫn hoạt động khi yêu cầu chẩn đoán thất bại.

Nếu muốn xoay ảnh hoặc khôi phục một vùng nhạt, chọn **Chỉnh lá 3D** trên bảng của cây vừa chụp. Công cụ này chỉ áp dụng cho ảnh vừa chụp trong phiên hiện tại. Lưu chỉnh sửa không gửi lại yêu cầu chẩn đoán. Nút **Xóa ảnh lá** vẫn yêu cầu xác nhận.

Ảnh lá cung cấp màu sắc và vân lá cho khung cây cà chua 3D có sẵn. Từ một ảnh lá, ứng dụng không suy ra chính xác hình dáng cả cây. Nền cùng màu, bóng đổ và các lá chồng nhau có thể làm sai vùng tách.

## Luồng cũ từ 0.7.20 (27) — 09/12/2026

Một lần **Chụp lá**, một ảnh và một lần **Xác nhận** phục vụ cả chẩn đoán và cập nhật lá 3D. Hướng dẫn cũ bên dưới được giữ để đối chiếu lịch sử; thao tác chụp riêng **Ảnh lá** đã được bỏ khỏi luồng hiện hành. Xem [bàn giao 0.7.20 và phạm vi đã kiểm](evidence/marker-leaf-20261209/README.md).

1. Chọn đúng vườn/chế độ, vào AR và nhận đúng mã của cây. Nếu chưa nhận, mở **Mã chậu trong vườn**, đối chiếu tên/mã/chế độ và lưu PNG của chính cây đó. Một ảnh pot-04 của vườn khác không thay cho mã được đăng ký trong Dữ liệu mẫu.
2. Bấm **Chụp lá**. Đặt một lá chét rõ mép, cuống xuống, nền sáng trơn; chụp một ảnh. Màn xem lại giữ tên/mã cây đã chụp. Có thể **Chụp lại**, **Hủy**, hoặc mở **Chỉnh lá 3D** để sửa ngay trên ảnh này.
3. Bấm **Xác nhận** một lần. JPEG gốc đã xác nhận được gửi chẩn đoán; chính ảnh đó được tách lá cục bộ và lưu cho cùng cây. Luồng thành công không mở camera hay yêu cầu xác nhận lần hai.
4. Đọc riêng hai kết quả: cập nhật lá 3D và chẩn đoán. Tách/ghi ảnh thất bại giữ nguyên ảnh lá cũ; chẩn đoán vẫn có thể trả kết quả. Mạng lỗi vẫn cho phép lưu lá 3D nếu ảnh đạt. Câu “Chưa có kết quả chẩn đoán. Kiểm tra kết nối.” không có nghĩa là lá 3D vừa lưu bị mất.
5. **Hủy trước Xác nhận** không gửi ảnh và không thay ảnh cũ. Khi đang xử lý, không dùng phản hồi của cây/vườn trước cho cây/vườn mới. Ảnh cục bộ đã được xác nhận và lưu thành công vẫn thuộc cây ban đầu; rời màn sau đó không phải thao tác hoàn tác.
6. Mở lại app và quét đúng mã để kiểm ảnh đã lưu. Cập nhật APK giữ nguyên package và chỗ lưu ảnh; không gỡ app hoặc xóa dữ liệu để thử cập nhật.

Kiểm PC dùng Unity Windows, camera tổng hợp và HTTP loopback; chưa kiểm camera/IME/tracker Android hoặc khả năng nhận ảnh thật trên Honor. Mô hình lá là minh họa dùng khung 3D sẵn có; bộ tách cũ và mô hình/ngưỡng chẩn đoán không đổi trong lượt này. Cảnh báo về nền, lỗ/vết nhạt và kiểm mép lá vẫn áp dụng.

## Tài liệu lịch sử — luồng trước 0.7.20

### Tạo cây 3D minh họa bằng ảnh lá

## Cài bản cập nhật

[APK sửa ảnh lá / nhãn quả ngày05/11/2026](SmartGardenAR/Builds/SmartGarden-v2-leaf-fruit-repair-20261105.apk) — **123.331.598 bytes**, SHA256 `8c230fd25a7586add59e0728784ed15190e33b6a08845fdf99d287bc736d5930`. Đã build và inspect, chưa cài hoặc kiểm camera/tracking/FPS trên Honor. [APK Field Lens04/11](SmartGardenAR/Builds/SmartGarden-v2-field-lens-20261104.apk) vẫn được giữ nguyên; bản đó chưa có xoay/khôi phục vùng nhạt và sửa marker mới.

Chuyển file APK sang Honor, mở file bằng ứng dụng quản lý tệp rồi chọn **Cập nhật** để giữ dữ liệu ứng dụng hiện có. Nếu Android hỏi quyền cài từ ứng dụng quản lý tệp, cấp quyền đó và mở lại APK. Package vẫn là `com.smartgarden.ar.v2`; giữ nguyên ứng dụng/data hiện tại khi cài đè. Đây là bản development dùng cấu hình kết nối LAN đang có.

## Chụp và tạo cây

Trong bản Unity dùng mô hình GLB mới, **Ảnh lá** lấy ảnh của một **lá chét** cà chua. Chọn một lá chét đơn lẻ có mép nhìn rõ, đặt cuống xuống dưới và hướng mặt trên về máy. App căn ảnh từ cuống tới chóp, đưa màu, vân và các vết nhìn thấy lên bề mặt cong của từng lá chét trong mô hình. Bề ngang và hình răng cưa theo mô hình, còn màu và các lỗ đủ lớn đến từ ảnh đã duyệt. Mặt dưới được minh họa bằng cùng ảnh với ánh sáng khác.

1. Mở **AR**, hướng camera vào marker **pot-01** hoặc **pot-02**.
2. Chọn **Ảnh lá** trên chậu cần dùng. **Chụp lá** là chức năng chẩn đoán riêng.
3. Đặt một lá thật nguyên vẹn lên giấy sáng, trơn, không bóng. Để cuống hướng xuống, lá nằm trong khung và chừa khoảng trống xung quanh; tránh bóng tay, vật khác và nền cùng màu lá. Chụp đủ sáng, giữ yên.
4. Chọn **Chụp ảnh**. Kiểm tra viền, lỗ/vết nhạt, màu và hướng cuống trong ảnh đã tách nền. Bản sửa05/11 cho **Xoay 180°** nếu ảnh dọc bị ngược; ảnh ngang cần chụp lại cuống xuống. Nếu còn nền hoặc mất phần lá, chọn **Chụp lại**; **Hủy** giữ ảnh cũ.
5. Nếu có cảnh báo vùng tối/gần màu nền, kiểm kỹ bóng đổ và vùng lá bị mất; đổi nền/ánh sáng rồi **Chụp lại** nếu chưa rõ. Nếu bạn nhận ra một vết nhạt bị tách nhầm thành vùng trong suốt kín, bật **Khôi phục vùng nhạt** rồi chạm vùng đó trong ảnh. Ứng dụng chỉ khôi phục màu gốc của vùng bạn chọn, không tự xác minh đó là lá. Không khôi phục lỗ thủng thật hoặc nền; vùng nối ra ngoài viền bị từ chối. Bấm lại nút để tắt chế độ chọn.
6. **Hoàn tác** bỏ lần sửa vùng gần nhất, tối đa8 vùng gần nhất. Xoay180° giữ đúng lịch sử hoàn tác. Cảnh báo và giải thích cây minh họa vẫn giữ sau khi sửa, xoay hoặc lỗi lưu. **Hủy** / **Chụp lại** bỏ sửa tay và giữ ảnh đã lưu trước đó. Cuộn màn hình để xem phần lá và các nút dưới ảnh.
7. Chọn **Dùng lá này**, rồi hướng lại camera vào marker. Cây minh họa dùng ảnh lá đã kiểm và sửa tay; dashboard áp dụng cho đúng cây. Muốn bỏ ảnh: chọn **Xóa ảnh lá** trên chậu, xác nhận. Chậu khác không đổi; cây trở về mẫu cà chua ban đầu.

Ảnh chỉ lưu trên điện thoại, dùng lại sau khi mở app; không cần máy chủ để tạo minh họa. Khi không tải được dữ liệu, hai marker mẫu vẫn mở bản minh họa cục bộ và ghi rõ chưa có dữ liệu cây. Để xem số đo hoặc chẩn đoán cần kết nối máy chủ như trước.

Đây là cây minh họa trên khung cây cà chua có sẵn. Một ảnh lá không tái dựng chính xác cả cây, không xác định loài/bệnh, không đo kích thước, không tạo ảnh thật của mặt sau. Màu/vết trên lá là ảnh tại lúc chụp, không tự cập nhật theo sức khỏe. Chỉ dáng cây/đất/hiệu ứng tưới tiếp tục theo dữ liệu hiện có. Gỡ ứng dụng hoặc xóa data Android sẽ mất ảnh đã lưu. Nếu đổi cây/chậu hoặc đổi mapping ở máy chủ, xóa ảnh local cũ rồi chụp lại.

Tách nền chỉ dựa màu, không có bộ phân đoạn AI xác minh lá. Bản05/11 giữ RGB của pixel được nhận và chỉ vá lỗ kín rất nhỏ để giảm mất các đốm nhạt li ti; lỗ thật nhỏ cũng có thể bị vá. Lỗ lớn cùng màu nền giữ trong suốt, nhưng vết nhạt lớn giống nền cũng có thể bị mất. Bóng gần trung tính lớn có thể khiến ảnh bị từ chối; bóng có màu vẫn có thể lọt vào cutout và chỉ có cảnh báo. Lá thật tối/xám ở mép cũng có thể bị từ chối. Đây là giới hạn cần kiểm ảnh, không phải độ đúng thực địa đã chứng minh.

Khôi phục vùng chỉ áp dụng cho ảnh vừa chụp và tách trong phiên này, vì màu gốc dưới vùng trong suốt được giữ cho thao tác đó. Ảnh lưu bằng bản cũ có thể đã mất màu ở những pixel này; cần chụp lại, không tự tô chúng thành đen hoặc đoán phiên bản ảnh. Không có luồng sửa mask ảnh lá cũ. Sửa tay thành công không chứng minh thuật toán tự tách đúng.

APK và preview desktop không thay kiểm tra camera/tracking/FPS trên điện thoại thật. Hãy kiểm riêng: hai chậu, lưu/thoát/mở lại, mất mạng, chụp lại, xóa ảnh, lá có vết nâu và nền khó trước khi dùng demo.
