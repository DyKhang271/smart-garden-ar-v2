# Checkpoint Task 08 — 18/10/2026

Task 08 đã triển khai mapper/controller V3, hai viewport theo cây, prefab LOD và bài đo development. Xem `docs/handoffs/PHASE-08.md` và `unity/TWIN_MAPPING.md` để chạy lại.

Người dùng chọn **“Để sau, hoàn tất phần PC trước”** khi được đề nghị cắm Honor. Vì vậy chưa cài APK08 lên điện thoại, chưa đo FPS/draw calls/CPU/GPU, chưa đạt toàn bộ DoD08. Không mở09 hoặc dùng số đo07/Editor thay kết quả08.

APK: `unity/SmartGardenAR/Builds/SmartGarden-v2-phase08.apk`; hash/kích thước chính xác ở `unity/evidence/phase08/apk-inspection.json`. Build/report riêng08, giữ bằng chứng07. Nguồn gốc asset ở `Art/TomatoV3Preview/provenance-phase08.json`.

Khi có Honor:

1. Đối chiếu lại SHA APK với inspection và snapshot handoff. Kiểm Honor PTP-AN10, mở khóa, USB debugging; chỉ `adb install -r` package `com.smartgarden.ar.v2`, giữ mọi app/data.
2. Kiểm UI hai cây/detail, kéo/pinch và mock02 khô→tưới→hồi phục. Xác minh chế độ **Dữ liệu mẫu** trước mọi kiểm nút bơm. Không gửi pump thật, hardware03 vẫn deferred.
3. Trong development build, tạo file rỗng `phase08-profile.request` ở `Application.persistentDataPath` (Android: `/sdcard/Android/data/com.smartgarden.ar.v2/files/`). Mở lại Main: coroutine sẽ xóa marker, warmup10s rồi ghi60s mẫu vào `phase08-profile.json`. Lượt Vườn hai cây và lượt Detail một cây đo riêng; giữ app foreground, ghi thao tác/thời gian và SHA APK installed.
4. Lấy file đo về `unity/evidence/phase08/phone/` và chạy `python unity/tools/summarize_twin_profile.py capture.json --output summary.json`. Đọc counter valid và GPUms;0/không hỗ trợ phải ghi không khả dụng. Ghi mean/min1s/slowestframe FPS, CPU main/render, GPU, draw calls. Chỉ kết luận đạt30FPS khi số đo hỗ trợ; xử lý tụt khung hình trước nghiệm thu.
5. Ảnh thô có thông báo/cuộc gọi cá nhân giữ local ignored tại `unity/evidence/phase08/phone/raw/` (đã thêm vào `.git/info/exclude` local); không commit hoặc chỉnh sửa để giả bằng chứng. Máy clone khác cần thêm ignore trước khi chụp. Chỉ giữ evidence tối thiểu đã xem. Cập nhật handoff, dừng để review độc lập; manager giữ TASKS/task-threads.

Không cần rebuild khi artifact vẫn khớp nguồn và hash. Không chạm candidate ML đang làm riêng trong `ml/experiments/upgrade01/`, không đổi model release/contract, không merge/push/deploy.
