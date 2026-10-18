# Checkpoint Task 08 — 18/10/2026

Task 08 đã triển khai mapper/controller V3, hai viewport theo cây, prefab LOD và bài đo development. Xem `docs/handoffs/PHASE-08.md` và `unity/TWIN_MAPPING.md` để chạy lại.

PC đã review PASS ở f1e32f5/09b1277. Chốt bàn giao bằng chứng đã có, không gọi ADB hoặc đề nghị cắm máy trong lượt này. R11 về thẻ cây còn dữ liệu mẫu khi đổi nguồn/API mất kết nối đã được reviewer ghi nhận; manager điều phối sửa UI07, chưa mở09.

Bằng chứng đã có: đã install-r/đối chiếu SHA và đo Garden/Detail trên Honor; kết quả ở handoff và `unity/evidence/phase08/phone/`. Bản đo SHA **7e09edefb110c08633150a436e6ecc05bb307c1853a5fb19e06434f6a5169677** đã được reviewer tự tính lại, chưa nghiệm thu toàn08 khi R11 còn mở. Không tự mở09 hoặc sửa verdict của manager.

APK: `unity/SmartGardenAR/Builds/SmartGarden-v2-phase08.apk`; hash/kích thước chính xác ở `unity/evidence/phase08/apk-inspection.json`. Build/report riêng08, giữ bằng chứng07. Nguồn gốc asset ở `Art/TomatoV3Preview/provenance-phase08.json`.

Khi người dùng cho phép tiếp tục phần Honor:

1. Đối chiếu lại SHA APK với inspection và snapshot handoff. Kiểm Honor PTP-AN10, mở khóa, USB debugging; chỉ `adb install -r` package `com.smartgarden.ar.v2`, giữ mọi app/data.
2. Kiểm UI hai cây/detail, kéo/pinch và mock02 khô→tưới→hồi phục. Xác minh chế độ **Dữ liệu mẫu** trước mọi kiểm nút bơm. Không gửi pump thật, hardware03 vẫn deferred.
3. Trong development build, tạo file rỗng `phase08-profile.request` ở `Application.persistentDataPath` (Android: `/sdcard/Android/data/com.smartgarden.ar.v2/files/`). Mở lại Main: coroutine sẽ xóa marker, warmup10s rồi ghi60s mẫu vào `phase08-profile.json`. Lượt Vườn hai cây và lượt Detail một cây đo riêng; giữ app foreground, ghi thao tác/thời gian và SHA APK installed.
4. Lấy file đo về `unity/evidence/phase08/phone/` và chạy `python unity/tools/summarize_twin_profile.py capture.json --output summary.json`. Tool cũng đọc `.json.gz`. Bản cuối ghi khoảng cách callback bằng đồng hồ monotonic; giữ engineFrameMs riêng. Dùng counter native `Standard Draw Calls Count` và `Null Geometry Draw Calls Count` (các loại draw khác vẫn được giữ), vì counter legacy `Draw Calls Count` trả0 trên Unity6.6 này. Render Thread recorder không khả dụng; dùng FrameTimingManager CPU render time và ghi rõ nguồn. Không suy từ mesh hoặc coi0legacy là không có draw.
5. Ảnh thô có thông báo/cuộc gọi cá nhân giữ local ignored tại `unity/evidence/phase08/phone/raw/` (đã thêm vào `.git/info/exclude` local); không commit hoặc chỉnh sửa để giả bằng chứng. Máy clone khác cần thêm ignore trước khi chụp. Chỉ giữ evidence tối thiểu đã xem. Cập nhật handoff, dừng để review độc lập; manager giữ TASKS/task-threads.

Không cần rebuild khi artifact vẫn khớp nguồn và hash. Không chạm candidate ML đang làm riêng trong `ml/experiments/upgrade01/`, không đổi model release/contract, không merge/push/deploy.

Lượt đầu eba164d2 giữ riêng `initial-eba164d2-*` để ghi nhận lỗi thu thập draw counter. Không dùng lượt đó thay bản cuối. Hai capture cuối dùng warmup10s/capture60s, đều không có frame>33,333ms. Raw JSON được gzip lossless, SHA JSON gốc ở profile-archive-manifest.json. Ảnh máy thật chỉ local ignored. Sau kiểm đã trả mockOFF như trước, URL/key giữ nguyên; app LAN cũ hiện không kết nối, không ghi nhận LAN thành công cho08. Chi tiết UI mode-switch được ghi trong handoff để reviewer đánh giá.
