# Bàn giao Smart Garden AR · 0.7.27 (34)

**12/12/2026 · Codex · Android, Unity và ESP32**

**Có thể cài thử.** Đã kiểm tra gói APK và xác nhận ESP32 gửi số đo lên Firebase. Chưa cài bản này lên điện thoại, chưa kiểm tra camera AR trên máy thật và chưa thử bơm. Đầu dò đất cần được kiểm tra trước khi dùng kết quả để tưới.

## 1. Nhận bản cài

Giải nén `SmartGardenAR-BanGiao-0.7.27-34.zip`, mở `00-DOC-TRUOC.txt`. Bản cài và mã chậu mẫu nằm trong `01-Android`. Thư mục `02-Kiem-thu` chứa kết quả kiểm tra và ảnh minh họa trên máy tính. Mã nguồn nằm trong `03-Ma-nguon.zip`.

| Thông tin | Giá trị |
| --- | --- |
| APK | `SmartGarden-0.7.27-34.apk` · 140.492.866 byte |
| Ứng dụng | `com.smartgarden.ar.v2` · 0.7.27 · mã 34 |
| SHA-256 của APK | `829a75b6c72077ee188a59843aeb1637d9d58f501cad4ee420a0c4bccd904219` |
| SHA-256 của chứng thư ký | `f434f3715fb5031df606cfb5abde40b1bbd5f10d841e09a774a8ba2d43f224e0` · khớp 0.7.26 |

Mở APK trên Android. Nếu máy đã có ứng dụng cùng chữ ký, chọn **Cập nhật** để giữ dữ liệu. Nếu Android từ chối cập nhật, giữ nguyên bản đang có và kiểm tra phiên bản cùng chữ ký trước khi xử lý tiếp.

## 2. Kiểm tra nhanh

1. **Thử AR** · Bật **Dữ liệu mẫu**. Mở `pot-01.png` trên màn hình khác, vào **AR**, cấp quyền camera và quét mã. Khi dùng vườn thật, quét đúng mã của cây.
2. **Chụp lá** · Đặt trọn một lá giữa khung, nền trơn, cuống hướng xuống. Bấm **Chụp lá** một lần. Ứng dụng dùng cùng ảnh để chẩn đoán và tự tách nền, lưu rồi cập nhật lá trên cây 3D mẫu. Nếu tách lỗi, lá cũ vẫn còn. Có thể chụp lại hoặc dùng **Chỉnh lá 3D**. Hình dáng toàn cây vẫn dựa trên mô hình cà chua có sẵn.
3. **Xem vườn thật** · Bật điểm phát **2,4 GHz đã cấu hình** có Internet cho ESP32. Điện thoại có thể dùng mạng khác. Vào **Cài đặt** → tắt **Dữ liệu mẫu** → **Chỉnh kết nối**. Nhập địa chỉ bên dưới và tài khoản **chủ vườn** theo dạng `email:mật khẩu` vào **Khóa truy cập**. Chủ vườn tự nhập hoặc cấp quyền riêng.

   `https://smart-garden-ar-default-rtdb.asia-southeast1.firebasedatabase.app`

4. **Xác thực** · Trong hộp thoại Android, **Kiểm tra kết nối** hiện **Lưu để xác thực Firebase**. Bấm **Lưu** để đăng nhập. Mở **Vườn**, chọn cây gắn với bo và xem thời gian đo có cập nhật. ESP32 gửi khoảng 5 giây một lần. Có thể kiểm tra toàn bộ các bước này khi bơm đã ngắt nguồn.

## 3. Thay đổi và tệp chính

| Phạm vi | Kết quả | Vị trí trong mã nguồn |
| --- | --- | --- |
| 0.7.25 (32) | Tự cập nhật lá 3D sau khi chụp. Chỉnh viền là tùy chọn. | `unity/LEAF-PHOTO-GUIDE.md`, `ArGardenRuntime.LeafPhoto.cs`, `LeafPhotoExtractor.cs` |
| 0.7.26 (33) | Xử lý hướng và lật JPEG trước khi thu nhỏ. Bài đối chiếu chẩn đoán ngoại tuyến đã đạt. Giữ nguyên trọng số mô hình. | `JpegPixelLayout.cs`, `LocalLeafDiagnosis.cs`, `unity/test-fixtures/` |
| 0.7.27 (34) | Nút kiểm tra hiện tiến trình. Kết quả gọn trong một thông báo. Kiểm tra bản nháp giữ nguyên cấu hình đang dùng. | `ConnectionEditor.java`, `GardenAppView.Settings.cs`, `GardenAppView.MobileLayout.cs` |
| ESP32 | Dùng mạng chính, nhận IP qua DHCP và cho phép đặt DNS riêng. Đã nạp bản Firebase có sửa DNS qua COM10, xác minh bốn vùng đã ghi. | `firmware/src/main.cpp`, `firmware/include/secrets.example.h`, `firmware/README.md` |
| Bảo trì | Sửa 14 lỗi Ruff, khôi phục ảnh và mã chậu kiểm thử. Lượt dọn ngày 12/12 chuyển 6.280 tệp tạm, khoảng 1,88 GiB vào Thùng rác. Bộ đệm có thể tạo lại khi build. | `backend/`, `model-server/`, `unity/test-fixtures/` |

Các tệp C# của ứng dụng nằm dưới `unity/SmartGardenAR/Assets/_Project/Scripts/`. Hộp thoại Android nằm dưới `unity/SmartGardenAR/Assets/Plugins/Android/`.

## 4. Kết quả kiểm chứng

| Lượt kiểm | Đã xác nhận |
| --- | --- |
| APK 0.7.27 | Build 0 lỗi. Đã kiểm lại tên gói, phiên bản, chữ ký, SHA-256 và CRC của 768 mục. |
| Kết nối 0.7.27 | 6/6 PlayMode và 13/13 kiểm tra Java đạt. Đã đối chiếu câu chữ trong APK. Ảnh minh họa là giao diện Unity Editor dùng dữ liệu thử. |
| Ứng dụng 0.7.26 | EditMode đạt 241/242, 0 lỗi, 1 bỏ qua vì thiếu ảnh riêng `leaf-user-21oct.jpg`. Nhóm chụp lá đạt 41/41. Cả 19 lỗi PlayMode ở đợt rà soát trước đã đạt khi chạy lại theo nhóm. |
| ESP32 và Firebase thật | Bo đăng nhập thành công. Hai lần đọc cách nhau 15,1 giây cho thấy số thứ tự tăng từ 66 lên 69. Cả hai ghi 33,8 °C, độ ẩm không khí 55%, đồng hồ đã đồng bộ và bơm tắt. Ánh sáng thô thay đổi từ 232 sang 201. |
| Kiểm tra trong ngày | Firmware 38/38, mô phỏng 111/111, dịch vụ mô hình 36/36. Backend đạt 209, bỏ qua 41 do thiếu PostgreSQL thử nghiệm riêng, 4 bài tích hợp ngoài phạm vi lượt chạy. Firebase Emulator đạt 28 kiểm tra quyền và 1 bài xuyên suốt. |

Các số liệu thuộc từng lượt nêu trên. Lần kiểm tra 0.7.27 tập trung vào kết nối và gói cài. Trên máy phát triển, kết quả gốc nằm trong `unity/evidence/` tại các thư mục `project-audit-20261212`, `project-fixes-20261212` và `connection-copy-20261212`.

Lệnh kiểm tra APK đã chạy với Android Build Tools 36.0.0. Dưới đây là cách chạy lại từ thư mục giải nén khi các công cụ đã có trên PATH.

```powershell
$apk = '.\01-Android\SmartGarden-0.7.27-34.apk'
Get-FileHash -Algorithm SHA256 $apk
aapt.exe dump badging $apk | Select-Object -First 1
apksigner.bat verify --verbose --print-certs $apk
python -B -m zipfile -t $apk
```

## 5. Tiếp tục phát triển

**Mốc Git** · Nhánh `task/10-12-esp32-security-deploy`, commit nền `2a6afd9cc37873b2ce5acde3db97f965993516cd`. Mã nguồn bàn giao bao gồm thay đổi cục bộ chưa commit, kể cả bài kiểm tra `OfflineDiseaseParityTests.cs` có sẵn trong thư mục làm việc. Chỉ lấy commit nền sẽ thiếu các thay đổi này.

1. Giải nén `03-Ma-nguon.zip` vào thư mục mới có đường dẫn ngắn. Đọc `README.md` và danh sách SHA-256 trong gói. Mã nguồn gồm ứng dụng, mô hình phát hành, firmware, Firebase, dịch vụ HTTP, bộ mô phỏng, công cụ và dữ liệu kiểm thử được chọn. Lịch sử Git, dữ liệu vườn, bộ nhớ đệm, môi trường Python, thử nghiệm huấn luyện và tài nguyên riêng được giữ ngoài gói.
2. Cài Unity **6000.6.0f1** cùng Android Build Support, SDK, NDK và OpenJDK. Khôi phục EasyAR **4003.2.0+5332.a9f798278** vào `unity/SmartGardenAR/Packages/com.easyar.sense/` và license hợp lệ vào `../resources/private/easyar-license-v2.txt` tính từ gốc mã nguồn. Cần chứng thư và khóa ký tương ứng để build bản cập nhật cho máy đã cài.
3. Trong **bản mã nguồn đã giải nén**, điền Web API key của dự án Firebase vào trường `apiKey` đang để trống trong `unity/SmartGardenAR/Assets/_Project/Resources/Firebase/config.json`. Bản APK đi kèm đã có cấu hình chạy. Giữ nguyên dữ liệu và luật trên Firebase thật.
4. Mở `unity/SmartGardenAR`. Trong Test Runner, chạy hai nhóm EditMode `JpegPixelLayoutTests` và `OfflineDiseaseParityTests`. Ở PlayMode, tìm trong `SelfServicePlantsRuntimeTests` bài `SettingsChecksDraftCredentialsWithoutSavingOrReplacingGarden` để kiểm tra kết nối. Để tạo APK, dùng **SmartGarden → Build Current Android Release**.
5. Để kiểm tra firmware trên máy tính, từ thư mục `firmware` chạy `python -m platformio test -e native`. Nếu cần biên dịch cho bo khác, cấu hình riêng `include/secrets.h` theo tệp mẫu, đặt `WIFI_PRIMARY_ONLY` bằng 1 và dùng môi trường `esp32dev_dht11_soil_ldr`. Bo đã bàn giao không cần nạp lại.

**CONTRACT CHANGE** · Giữ hợp đồng Firebase trong `docs/contracts/firebase-rtdb.md` cùng ADR-011 và ADR-012. Các thay đổi từ 0.7.25 đến 0.7.27 không đổi cấu trúc dữ liệu.

## 6. Việc cần kiểm tra trực tiếp

- [ ] Trên điện thoại, kiểm tra đăng nhập sau khi bấm **Lưu**, bố cục khi mở bàn phím và dùng cỡ chữ lớn, quét mã chậu, chụp lá dọc và ngang, mở lại cây sau khi khởi động lại ứng dụng.
- [ ] Kiểm tra đầu ra AO của đầu dò đất tại GPIO34. Hai lần đọc đều ở mức **4095**. Đo lại hai mốc theo `firmware/CALIBRATION.md`. Mốc 4095/1500 hiện chỉ là tạm. Chưa thể kết luận đất khô dựa trên 0% hiển thị.
- [ ] Giữ bơm ngắt nguồn trong khi kiểm tra kết nối và cảm biến. Thử bơm thật là bước riêng, cần người phụ trách phần cứng giám sát.
