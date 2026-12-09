# Bàn giao cây và marker tự phục vụ

- Ngày 09/11/2026, Unity implementer `/root/selfserve_resume_1109`, `gpt-6.1-sol` với reasoning `high`.
- Worktree `task/10-12-esp32-security-deploy` tại `1e096dc`, có các thay đổi chưa commit từ các lượt trước. Bàn giao này ghi phạm vi Unity. Backend có review và bằng chứng riêng.

## Unity

- Khi xóa hoặc đổi nguồn làm slot AR được tái sử dụng, ca chẩn đoán cũ bị hủy và chỉ tự dọn request của mình. Ca PlayMode giữ phản hồi A, xóa A, gán đúng slot đó cho B rồi trả phản hồi A khi B đang chụp.
- Ảnh lá, ảnh quả và cache tóm tắt tách theo nguồn kể cả `plant-01/02`. Vì bản cũ chỉ lưu ID cây, ảnh cũ của hai chậu được gắn một lần với nguồn đã chọn khi nâng cấp và tiếp tục dùng đường dẫn cũ. Vườn khác và chế độ mẫu dùng đường dẫn riêng.
- Đổi binding xóa cảnh báo cũ và chặn GET đã khởi chạy trước đó. Event cảnh báo dùng giờ server tạo cảnh báo để loại event cũ. Ca PlayMode đổi A → B → A, giữ GET A và kiểm cả cảnh báo hợp lệ về sau.
- `reading` và `device_status` nhận `device_bound_at` làm mốc nhận diện binding. Token phải khớp hồ sơ, kể cả khi ghép lại cùng cảm biến. Hai phía cùng thiếu token vẫn tương thích với cây seed cũ. `latest.received_at` xác định thứ tự các mẫu cùng binding khi có, còn `latest.time` giữ giờ lấy mẫu.
- Android thử xóa tài liệu đích nếu ghi hoặc đóng stream lỗi. Khi provider không cho xóa, app báo nơi lưu có thể còn tệp dở. Đã compile `MarkerSaveActivity.java` bằng JDK của Unity với `android-36/android.jar` và `classes.jar` IL2CPP. Harness JVM đạt tám ca, gồm ghi dở, lỗi đóng tệp, provider từ chối xóa và provider ném lỗi. [Bằng chứng SAF](../../unity/evidence/selfserve-plants-20261109/saf-java-01/cases.json)

## Marker và preview

- Preview Unity 1080×1920 và 1080×1600 gồm form, vườn 3/40 cây và vườn rỗng, bản đồ, marker Live/Mock và bảng AR với marker thứ ba mô phỏng. [Form](../../unity/evidence/selfserve-plants-20261109/play-04/render/self-service/create-form-1920.png) · [Marker Live](../../unity/evidence/selfserve-plants-20261109/play-04/render/self-service/marker-live-top-1600.png) · [AR mô phỏng](../../unity/evidence/selfserve-plants-20261109/play-04/render/self-service/SIMULATED-ar-third-marker-1600.png)
- Đã thêm ca EasyAR đọc khung RGB tạo sẵn có `pot-03`, `pot-04` và hai khung trống, thông qua native tracker sau khi đăng ký target từ đường dẫn app. Lượt 09/11 trên máy này thất bại ở bước nạp `EasyAR.dll` trước khi chạy thuật toán. Windows Code Integrity ghi event `3077` cho `Unity.exe`, DLL x64 SHA256 `F5EC4D4B676CE80103AF1ADE3DCDDF0608A7B0A1FE1BEFECCE5A8CCB79CD0E74`. [Kết quả PlayMode](../../unity/evidence/selfserve-plants-20261109/play-03/results.xml) · [Sự kiện Code Integrity](../../unity/evidence/selfserve-plants-20261109/play-03/code-integrity.json)
- Phép đối sánh bổ sung bằng ORB và homography nhận đúng `pot-03/04/100` ở chín khung tạo sẵn, gồm ảnh thẳng, nghiêng và nhỏ. Các mã đúng có 661–991 điểm khớp hình học, mã khác có tối đa 11 và khung trống có 0. [Kết quả đối sánh](../../unity/evidence/selfserve-plants-20261109/synthetic-desktop-01/results.json)
- Lượt 07/11 đã có EasyAR nạp/đăng ký/gỡ `pot-03` trắng đen trên Windows. Lượt đó kiểm nạp target, còn lượt nhận diện khung tạo sẵn mới cần môi trường Windows cho phép DLL. [Native load 07/11](../../unity/evidence/selfserve-plants-20261107/play-01/render/self-service/native-monochrome-pot-03-load.json)

## Hợp đồng và giới hạn kiểm chứng

- CONTRACT CHANGE — ADR 008 bổ sung hồ sơ tự phục vụ, marker bất biến, binding và thứ tự telemetry theo giờ nhận. [Hợp đồng](../contracts/README.md)
- Cần kiểm bản in 8×8 cm bằng camera thực và mở trình chọn lưu của Android trên Honor. Các ca hiện tại kiểm preview, luồng phần mềm và mô phỏng lỗi provider. Chưa build APK trong lượt triển khai Unity này.

## Kết quả hồi quy Unity

- PlayMode `play-04` đạt 48/50. Hai ca bổ sung phát hiện fixture dashboard vẫn giả định camera riêng cho từng cây và khung TMP số đo thấp hơn dòng chữ. `play-05` đạt 3/3 sau khi sửa cả hai, gồm kiểm ảnh đúng cây và bảng AR ở ba khoảng cách mô phỏng. [Lượt mở rộng](../../unity/evidence/selfserve-plants-20261109/play-04/results.xml) · [Lượt chạy lại](../../unity/evidence/selfserve-plants-20261109/play-05/results.xml) · [Preview bảng số đo](../../unity/evidence/selfserve-plants-20261109/play-05/render/fruit-photo/large-panel-50cm.png)
- Các lượt chạy dùng vùng dữ liệu test riêng. Hash của 52 tệp ảnh/cache cũ và năm asset hoặc cấu hình có thể bị Unity ghi lại vẫn khớp. [Bảo toàn dữ liệu](../../unity/evidence/selfserve-plants-20261109/play-05/preservation.json) · [19 hash nguồn Unity](../../unity/evidence/selfserve-plants-20261109/SHA256SUMS-unity-source.txt)
- `edit-03` hoàn tất 9/9 ca self-service trên snapshot ngày 09/11. Manifest 19 tệp khớp khi tiếp tục ngày 11/11. [JUnit](../../unity/evidence/selfserve-plants-20261109/edit-03/results.xml)

## Tiếp tục Unity ngày 11/11/2026

- Sơ đồ dùng lưới 4 × 2 theo trang. Mỗi cây chiếm một ô chạm riêng và được xếp vào ô còn trống gần tọa độ hồ sơ nhất trên trang. Tạo cây mới ưu tiên tọa độ mặc định đang trống trong snapshot. Tọa độ đã lưu vẫn được giữ nguyên. Ca PlayMode dùng raycast và sự kiện bấm thật để mở đúng cây khi hai vị trí gần nhau, sau tạo–xóa–tạo và trên đủ 40 nút qua năm trang.
- Xác nhận tưới Main và tưới thử AR giữ mã cảm biến và mốc ghép tại lúc mở hộp thoại. Khi hồ sơ đổi binding, app đóng xác nhận và kiểm lại ngay trước khi gửi. ON gửi `expected_binding` với giờ UTC hậu tố `Z` hoặc `null` tường minh cho hồ sơ seed. OFF tiếp tục dùng binding hiện tại theo máy chủ và đi qua cả khi lệnh ON chưa chắc chắn.
- Unity dùng `binding` đã xác nhận trong kết quả lệnh, kết quả tra trạng thái và sự kiện tương quan. Khi đổi binding, app dọn các lệnh, cooldown và trạng thái chờ cũ. Để đổi hiển thị bơm hoặc gỡ cảnh báo chưa chắc chắn, DONE cần giờ máy chủ và phải theo sau giờ nhận telemetry mới nhất. Lệnh STOP đã biết từ trước không thể gỡ cảnh báo của lần gửi ON mới bị mất phản hồi. [Ba payload lấy từ Unity và kiểm bằng backend](../../unity/evidence/selfserve-plants-20261111/edit-01/pump-requests-backend-validation.txt)
- Vườn mẫu ghi bản sao hồ sơ vào tệp tạm cùng thư mục rồi đổi tệp đích nguyên tử. RAM, ID tiếp theo, marker và ID yêu cầu chỉ được cập nhật sau khi ghi thành công. Các ca kiểm chặn ghi thư mục, chặn rename và khóa tệp đích, sau đó mở lại hồ sơ và thử lại cùng yêu cầu.
- Đã đối chiếu SHA-256 của tám APK cũ với snapshot và đối chiếu PNG `pot-01/02` giữa Unity và backend. [Kết quả bảo toàn](../../unity/evidence/selfserve-plants-20261111/protected-apks-and-seed-markers.json)
