# Dọn bản cũ và tách phụ thuộc — 17/10/2026

Theo yêu cầu trực tiếp của người dùng: xóa bản cũ, dọn rác dự án, giữ bản mới hoạt động; **chưa chạy Task08 cho tới khi người dùng cho phép**.

## Đã dọn

- Hai cây thư mục cũ `../smart-garden-ar` và `../project` được đưa vào Windows Recycle Bin. Đã gỡ 645 junction của node_modules bằng thao tác không đệ quy, giữ nguyên đích dùng chung của Codex.
- Gỡ đúng bốn container Docker thuộc Compose `smartgarden`, bốn volume riêng của bản cũ (gồm volume log vô danh), network riêng và hai image backend/simulator cũ. Container và volume v2 giữ nguyên định danh.
- Dọn cache Unity cũ (Library/Logs/.utmp), 18 thư mục tải/thử ML tạm (~5,88GB), 17 cache Python nguồn và 84 log/ảnh chụp thô không được version control. Không xóa ảnh/XML/JSON bằng chứng đã theo dõi trong Git.
- Các thư mục/tệp được dọn qua Recycle Bin có thể khôi phục; không dọn Thùng rác chung của người dùng. Docker cũ đã được gỡ.

## Phụ thuộc được giữ

- Copy nguyên 1.370 tệp EasyAR4003.2 từ SDK cũ vào `unity/SmartGardenAR/Packages/com.easyar.sense`, kiểm SHA256 toàn bộ; Unity đã resolve `source=embedded`. Manifest và lock không còn đường dẫn tới bản cũ.
- SDK local được gitignore, phục hồi từ archive người dùng tại `../resources/archives/`. Xem [SETUP](../../unity/SETUP.md). Hash nguồn lưu ở [easyar-source-sha256.json](easyar-source-sha256.json).
- Giữ model ONNX release, cấu hình/credentials v2, raw dataset và split manifests. Kiểm hash 10.246 ảnh được các split tham chiếu và 11 tệp cấu hình/model quan trọng, không thay nội dung.
- Gom bốn archive gốc vào `../resources/archives/`, license vào `../resources/private/`, hướng dẫn gốc vào `../resources/guides/`. SHA256 năm tệp trước/sau khi gom trùng nhau. Asset V3 giải nén vẫn tại `../asset-sources/`.

## Kiểm lại khi đường dẫn bản cũ không còn

| Kiểm tra | Kết quả |
|---|---|
| Backend unit |135 PASS; không chạy4 integration có mutation|
| Model server |34 PASS|
| Unity cold import + EditMode |79/79 PASS|
| Unity PlayMode UI/GPU/navigation/pump mock, gồm R9/R10 |6/6 PASS|
| Unity REST/WS thật, fallback/polling/phục hồi/dispose |1/1 PASS; proxy chỉ GET/WS|
| API/DB/MQTT đang chạy |health200, db/mqtt connected,2cây và readings đọc được|
| SDK/ảnh/model/config gốc |hash trùng; không cần bản cũ|
| Scene recreation + ARM64 IL2CPP APK |PASS: build397,83s/0errors; APK59.153.131byte, ARM64/IL2CPP, chữ kýv2/manifest đạt|

XML kiểm tra nằm trong thư mục này. APK mới sẽ giữ tại `unity/SmartGardenAR/Builds/SmartGarden-v2-phase07.apk`; không xóa bản build đang dùng.

Task07 handoff `3c2caff` và hai bản sửa R9/R10 đã có trước lượt dọn. Việc dọn không thay code nghiệp vụ/API/model hoặc triển khai Task08. Nghiệm thu phase được quản lý riêng trong `docs/reviews/PHASE-07-review.md`.

APK sau dọn SHA256: `d8186bb8dabb5e1a68753491e0a02dce4a429a2d84e1426ca95949f6fe941921`. APK này được build sau khi đường dẫn bản cũ đã không còn. Không dùng APK cũ để kết luận lần kiểm này.

Sau kiểm chứng, dọn thêm Bee/Burst/Logs/Temp/recovery vừa sinh; giữ cache import mới cần cho Editor và APK cuối. Không còn Unity/proxy kiểm thử chạy. Honor đã ngắt USB nên APK sau chuyển SDK chưa cài lại máy; bằng chứng Honor trước dọn gắn đúng SHA50ade915, không gán sang APK mới. App đã cài dùng backend v2 còn healthy. Xem [cleanup-summary.json](cleanup-summary.json) cho định danh/bằng chứng tổng hợp.
