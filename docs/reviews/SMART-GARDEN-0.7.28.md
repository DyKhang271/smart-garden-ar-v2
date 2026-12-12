# Kiểm tra Smart Garden AR 0.7.28 (35) · 12/12/2026

[APK Android](../../unity/SmartGardenAR/Builds/SmartGarden-0.7.28-35.apk) · [Kết quả xác minh](../../unity/evidence/recheck-0727/apk-verified.json) · [Ảnh giao diện thử](../../unity/evidence/recheck-0727/check-portrait.jpg)

Gói `com.smartgarden.ar.v2` có cùng chứng thư ký với 0.7.27 (34). Build không có lỗi, cả 768 mục đạt kiểm tra CRC. APK chỉ cập nhật ứng dụng. Đã triển khai luật Firebase và đọc lại để đối chiếu với mã nguồn. Bo vẫn chạy firmware cũ. Các liên kết APK và bằng chứng bên dưới dùng trên máy phát triển.

## Lỗi đã sửa

- Trước đây, lệnh bật có thể được Firebase nhận khi thiếu thời lượng, dùng giây lẻ, sai cây hoặc dùng thời điểm cũ. [Luật mới](../../firebase/database.rules.json) kiểm tra các điều kiện này và ngăn bản sửa cũ khôi phục cây đã xóa. Lệnh dừng vẫn dùng được.
- [Firmware](../../firmware/lib/FirebaseLink/FirebaseLink.cpp) bỏ qua lệnh bật có trước lần khởi động lại, kể cả khi lệnh chưa quá 15 giây và đồng hồ đã đồng bộ.
- [Ứng dụng](../../unity/SmartGardenAR/Assets/_Project/Scripts/Net/Firebase/FirebaseGardenApi.cs) đọc trạng thái mới trước khi xóa cây, chặn thay đổi khi bơm còn chạy hoặc lệnh chưa xác nhận. Ghi có điều kiện bằng ETag để tránh ghi đè bản sửa khác. Phản hồi đến muộn không đưa lệnh đã xong về trạng thái chờ.
- Khi nhập mật khẩu, ứng dụng xác thực mật khẩu đó. Kiểm tra kết nối thử không thay phiên đã lưu. Khi dùng Firebase, cấu hình chỉ lưu email trong trường khóa, kể cả trong chế độ mẫu.
- [Khởi động](../../unity/SmartGardenAR/Assets/_Project/Scripts/Core/AppBootstrap.cs) mở giao diện ngay khi tạo được kho dữ liệu cục bộ. Kiểm thử giữ yêu cầu mạng đầu tiên ở trạng thái chờ vẫn mở được Cài đặt. Chưa xác nhận nguyên nhân màn hình đen trên điện thoại.
- [Cấu hình pytest](../../backend/pyproject.toml) sửa lỗi không tìm thấy mô-đun `app` khi chạy từ gốc dự án.

## Kiểm chứng trên máy

| Thành phần | Kết quả |
| --- | --- |
| [Unity EditMode](../../unity/evidence/recheck-0727/edit-final/results.xml) | 243 đạt, 1 bỏ qua do thiếu ảnh riêng `leaf-user-21oct.jpg`. Đối chiếu chẩn đoán trên bộ ảnh mẫu đạt. |
| [Unity PlayMode](../../unity/evidence/recheck-0727/play-verified.json) | 139 bài khác nhau đạt qua nhiều lượt, gồm chạy thử Firebase và bài khởi động chậm. |
| [Firebase](../../unity/evidence/recheck-0727/rules.log) | 35/35 kiểm tra luật. [Luồng xuyên suốt](../../unity/evidence/recheck-0727/firebase/results.xml) đạt trên giả lập. |
| [Firmware](../../unity/evidence/recheck-0727/firmware-native-final.log) | 39/39 bài. [4 cấu hình](../../unity/evidence/recheck-0727/firmware-build-final.log) biên dịch thành công trong chế độ kiểm tra. |
| [Backend](../../unity/evidence/recheck-0727/backend-postgres.log) | 250 bài đạt, gồm 41 bài chạy trên PostgreSQL 16 riêng. |
| [Tích hợp Docker](../../unity/evidence/recheck-0727/docker-3.log) | 4/4 đạt. Đối chiếu chẩn đoán theo đúng model 4 lớp, kiểm tra lịch sử và giờ nhận dữ liệu. Chỉ dùng thiết bị mô phỏng, cổng nội bộ và cơ sở dữ liệu riêng. |
| [Quyền truy cập và bảo mật](../../unity/evidence/recheck-0727/docker-security.log) | 16/16 đạt trên hệ thống thử riêng. Không thay đổi hạn mức của dịch vụ. |
| [Unity và API](../../unity/evidence/recheck-0727/network/network-playmode.xml) | Đạt thêm 1 bài chuyển sang HTTP khi mất WebSocket và khôi phục kết nối. |
| Dịch vụ mô hình, mô phỏng, công cụ và độ trễ | Lần lượt 36, 111, 30 và 7 bài đạt. Ruff, hợp đồng dữ liệu, cấu hình Compose và 161 tệp Git LFS đều đạt. |

Lượt [PlayMode ban đầu](../../unity/evidence/recheck-0727/play/results.xml) đạt 123/137. Khi chạy lại, 10 bài đạt với [Game View dọc](../../unity/evidence/recheck-0727/portrait/results.xml) bằng `-executeMethod SmartGarden.Editor.InteractivePreview.ConfigurePortrait`, 3 bài đạt ở [nhóm EasyAR](../../unity/evidence/recheck-0727/markers/results.xml) chạy riêng và 1 bài [chụp khung hình](../../unity/evidence/recheck-0727/frame/results.xml) đạt khi bỏ `-batchmode` để Unity chạy `WaitForEndOfFrame`.

## Giới hạn

ESP32 gửi số đo lên Firebase thật, số thứ tự tăng từ 25 lên 37, ánh sáng thô từ 226 lên 309 và bơm tắt. DHT11 báo `dht read fail`, nhiệt độ và độ ẩm không khí trống. Đầu dò đất trả 4095 liên tục. Kiểm tra dây rồi [hiệu chuẩn](../../firmware/CALIBRATION.md) trước khi dùng phần trăm để quyết định tưới.

Firmware thật đã biên dịch nhưng ESP32 báo `Wrong boot mode (0x13)` trước khi ghi. Chưa cài APK hoặc xác minh camera trên điện thoại. Chưa thử bơm thật. Giữ bơm ngắt nguồn khi kiểm tra kết nối.
