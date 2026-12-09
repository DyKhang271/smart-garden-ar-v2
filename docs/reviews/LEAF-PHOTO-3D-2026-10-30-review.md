# Review tính năng cây 3D từ ảnh lá — 30/10/2026

Kết luận: **PASS WITH NOTES cho mã nguồn, kiểm desktop và APK**. Agent triển khai và reviewer độc lập đều dùng `gpt-6.1-sol/high`. Camera, tracking, crop/orientation và FPS/memory trên Honor của tính năng mới chưa nghiệm thu; người dùng chọn tự cài APK sau.

## Phạm vi được người dùng yêu cầu

Chụp một lá thật trong app, dùng ảnh đó tạo bề mặt lá trên cây 3D, xem trong AR và lưu theo chậu. Một ảnh lá không cung cấp hình dáng, chiều cao, số cành hay mặt khuất của cả cây thật; cây kết quả là hình minh họa dùng ảnh lá, giữ bộ khung V3 đã có. Không gọi kết quả này là bản quét chính xác cây thật.

Tính năng dùng xử lý ảnh cục bộ, không mở lại Task05/ML. Không đổi model chẩn đoán, API, MQTT, marker, quyền bơm hay dữ liệu cảm biến. Không tự chạy lại heartbeat hoặc đẩy Git.

## Các mục phải kiểm

| Mục | Bằng chứng cần có | Kết quả |
|---|---|---|
| Chụp ảnh riêng cho dựng cây | Nút vào luồng mới; chẩn đoán vẫn có luồng riêng | PASS source và UI desktop; không có API object vẫn lưu được |
| Ảnh chụp sạch, đúng hướng/crop | Dùng camera/crop hiện tại, ẩn HUD/model trước lấy ảnh | Luồng nguồn đã kiểm; camera/crop Honor chờ |
| Tách nền có điều kiện | Loại ảnh trống/nhiễu/không tách được; xem trước trước khi lưu | PASS hai ảnh chụp mẫu, nền trống/chạm khung/nền rối và ca màu nâu tổng hợp; không phải bộ nhận diện vật thể là lá |
| Giữ màu và chi tiết ảnh thật | Không tô xanh/xóa đốm bệnh của ảnh; không dùng ảnh thay kết quả chẩn đoán | PASS test và xem render; synthetic spots được ẩn ngay cả khi HoldPose |
| Hình học và shader | Mesh lá cong, hai mặt, không cả hình chữ nhật nền; shader được đưa vào APK | PASS render và kiểm shader trong APK; 55 vị trí LOD/133 dashboard |
| Giữ cây V3 và ánh xạ hiện có | Chậu/thân/pivot/pose giữ hoạt động; không sửa cảm biến/sức khỏe | PASS source, render và Navigation/Twin; không đổi API/model |
| Cách ly từng cây | Lưu một cây không thay cây khác; đổi/đóng cảnh không lẫn ảnh | PASS test hai ID độc lập và dựng lại instance |
| Lưu và xóa | Đọc lại file, bỏ lá chụp trả cây gốc; lỗi I/O không mất ảnh cũ | PASS desktop đọc file/dựng lại scene, save-failure và reset; force-stop/reopen Honor chờ |
| Vòng đời tài nguyên | Thay lá/reset/đổi cảnh hủy texture/material/mesh cũ | PASS 8 lần thay và teardown với bộ đếm tài nguyên sở hữu; không phải phép đo Profiler heap trên phone |
| Hồi quy | EditMode và Navigation/Twin/AR phù hợp; không gửi bơm thật | Reviewer độc lập144/144 EditMode và6/6 feature PlayMode; implementer25/25 Navigation/Twin/feature PASS |
| Hình ảnh thực sự render | Render Unity dùng ảnh lá chụp có nguồn | PASS reviewer tự render và xem cây/dashboard/approval/panel AR; ảnh dataset, không phải camera Honor |
| Android | APK build/signature/package kiểm được; kiểm phone riêng | Build0error; manager kiểm ARM64IL2CPP/min26/target36/CAMERA/signaturev2/shader PASS; cài/phone DEFERRED theo user |

## Mốc đối chiếu

- Nguồn trước tính năng: `.utmp/leaf-photo-feature-20261030/baseline.json` (snapshot cục bộ, không chứa credential).
- Working tree đã có nhiều thay đổi từ các lượt trước; không coi toàn bộ `git diff HEAD` là thay đổi của tính năng này.
- APK cũ `4ad6439a97204652192976a857181f38b7b5928dfb35846a2273254454f9ee53` đã được cài 29/10; các số test/đo cũ không tự áp dụng cho APK mới.
- Điện thoại đã được người dùng rút cáp. Chưa có bằng chứng cài/kiểm vật lý cho tính năng mới.

## Finding

Các finding được gửi agent triển khai ngay trong lúc viết; dòng tham chiếu là bản đầu được review. Không còn finding nguồn mở sau sửa và kiểm lại trong phạm vi desktop.

| ID | Vị trí bản đầu | Đường thực thi / cách kiểm | Trạng thái |
|---|---|---|---|
| LP-1 | `Scripts/Twin/PlantTwinController.cs:120`, `LeafPhotoAppearance.cs:21` | Bật synthetic spots, giữ pose offline rồi lưu/xóa ảnh phải cập nhật ngay, không chờ telemetry. | CLOSED: AppearanceChanged cập nhật spots; reviewer PlayMode kiểm lưu/reset khi HoldPose đạt |
| LP-2 | `Scripts/Twin/LeafPhotoStore.cs:18` | Decode lỗi phải hủy texture; PNG khai báo kích thước cực lớn bị chặn trước cấp phát. | CLOSED: header guard/finally; reviewer kiểm file hỏng và đếm tài nguyên đạt |
| LP-3 | `Scripts/Twin/LeafPhotoAppearance.cs:22` | Layout/parent không hợp lệ không được để cây mất toàn bộ lá. | CLOSED source: validate trước commit, catch khôi phục V3; layout đóng gói được hash-check, render đường hợp lệ đạt. Không fault-inject sửa asset layout |
| LP-4 | `Scripts/Twin/PlantTwinController.cs:102` | Bind trong EditMode có thể trước Awake, từng gây NullReference ở test xóa cây. | CLOSED: lazy init; reviewer144/144 gồm hồi quy này đạt |
| LP-5 | `Scripts/Twin/TwinStage.cs:24` | Ghi chú ảnh tại y526 chạm đáy chậu trong viewport610px. | CLOSED: photo viewport510, reset/đổi cây610; reviewer kiểm test và xem render khoảng cách riêng đạt |

Lượt EditMode đầu (`unity/evidence/leaf-photo-20261030/editmode-r3.xml`) có 140/143 đạt: ngoài LP-4, ảnh lá khỏe bị từ chối bởi yêu cầu nền quá chặt; test preview cần GPU thất bại do lượt này không có thiết bị đồ họa. Đây chưa phải kết quả cuối. Không sửa test hồi quy để che lỗi hoặc coi lượt headless là bằng chứng render.

Implementation cuối: `editmode-r2final.xml`144/144, `playmode-r2final.xml`25/25 và ca dashboard đổi cây/reset bổ sung đạt. Reviewer phiên độc lập đã tự chạy GPU144/144 EditMode và6/6 feature PlayMode, tự render và xem cây, cutout approval, dashboard và panel AR. Xem [evidence độc lập](evidence/leaf-photo-20261030/independent/) và [APK audit](evidence/leaf-photo-20261030/apk-independent-audit.json).

Artifact cuối: `unity/SmartGardenAR/Builds/SmartGarden-v2-leaf-photo-20261030-r2.apk`, 79.126.940 bytes, SHA256 `ec23ec3436c8c0c749b3f6f1d38e7316ab0c8bc35b340f0a459c4ce7f7bdf05d`. Build0error/87,13s. Package và certificate khớp APK4ad6439a đã cài trước đó. APK e537e4e8… là bản trung gian trước sửa LP-5.

Manager tự so776 file so với snapshot trước build:774 khớp byte,2 file font/ProjectSettings chỉ CRLF→LF, không khác nội dung sau chuẩn hóa; không có mismatch khác. So426 file snapshot đầu tính năng:422 không đổi và4 file implementation cũ thay có chủ đích (Phase09Build, ArGardenRuntime, PlantTwinController, TwinStage). Các file dirty từ trước được giữ. Resource license private tạm đã vắng mặt sau build; không in key. Bản model/backend và Task05 không thay.

Người dùng chọn **“Để APK, tôi cài sau”** ngày30/10: không tự cài hoặc thao tác điện thoại trong lượt này. Kiểm camera/marker/FPS trên Honor cho tính năng mới vẫn chờ cài và kiểm riêng.
