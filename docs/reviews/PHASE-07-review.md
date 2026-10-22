# Review Phase 07 — Unity nền tảng và dashboard

- Reviewer: Codex, chốt18/10/2026. Base `82b974d8c4bb992c4be846408b58aa44829a651d`; bàn giao cuối `414833c` (source nghiệp vụ `3c2caff`); sửa R9 `b2f8112`, R10 `823e3fb`.
- **Kết luận: PASS WITH NOTES tại414833c cho APKd8186bb8.** R9/R10 CLOSED; không còn finding chặn. Đủ DoD07 qua reviewer desktop runtime/build và đánh giá bằng chứng Honor đúng artifact theo90-review. Notes: giới hạn ML N1/N2, PlayerPrefs MVP và kiểm IME chưa đầy đủ; mapping/LOD/FPS thuộc08, tracking/camera09.
- User xác nhận18/10/2026 cho phép tiếp tục08 sau07 đạt; hold08 đã gỡ, cổng Honor/LAN APK hiện tại vẫn bắt buộc. Giữ cùng lịch theo dõi.

## Phương pháp

Đã đọc AGENTS/TASKS, prompt07/90/99, contract, ADR001/002/003, diff phase và hai bản sửa. Reviewer không sửa code nghiệp vụ để tự PASS. Cleanup được user cho phép riêng: chuyển SDK nguyên byte thành embedded package, tái tạo scene/build để chứng minh v2 độc lập thư mục cũ. Implementer đã trả quyền Unity/build/probe trước khi reviewer chạy lại. Mạng chỉ GET/WS, mọi kiểm bơm dùng mock/fake transport.

## DoD hiện tại

| Mục | Reviewer kiểm chứng | Kết quả |
|---|---|---|
| DTO/null/unknown/mọi fixture |50fixture copy nguyên byte; đọc DTO/converter/tests; contract validator20schemas/50valid/15invalid/8vectors,0failures; cold EditMode79/79|Đạt|
| Mock2cây/dashboard/map/bơm/navigation |Tự chạy PlayMode6/6 gồm4regression R9/R10 và2ca mock/navigation/GPU; xác nhận ON/max30/cooldown60/noONretry/OFFbypass khi online|Đạt|
| REST/WS/main thread/polling/phục hồi/dispose |Tự chạy network PlayMode1/1 với backend v2/proxy chỉ đọc:2lỗi→poll5s, recovery ngừng poll, cancel/dispose; đọc transport/store/dispatcher|Đạt desktop|
| Preview Unity/duyệt UI |User duyệt growth revision02 + health revision03, message `01a149cd-77f3-74f1-a6dd-62beb17722a1`: “oke đẹp rồi á”; đối chiếu hình thực|Đạt, không hỏi lại|
| SceneBuilder tái tạo từ đầu |Reviewer xóa/tái tạo Bootstrap/Main/AR và build sau cold import,0errors|Đạt|
| Development APK hiện tại |Build397,83s;59.153.131byte; SHA `d8186bb8dabb5e1a68753491e0a02dce4a429a2d84e1426ca95949f6fe941921`; chữ kýv2/ARM64/IL2CPP/min26/target36/debuggable/devcleartext/INTERNET, không phoneState/legacyStorage/ARCoreRequired|Đạt build/inspection|
| Honor PTP-AN10/LAN/live/offline/phục hồi/mock |APK d8186bb8 đã install-r; runtime installed SHA khớp;16ảnh hash khớp, reviewer xem4ảnh cùng summary/proxy7WSframes/fallback5,281s/outage/recovery/mockFX-OFF-cooldown. Không tự thao tác lại phone; đánh giá evidence theo90-review|Đạt cho artifact hiện tại|
| Độc lập bản cũ |EasyAR1370SHA nguyên byte, lock source=embedded, đường dẫn cũ không còn;135backend/34model/79EditMode/6PlayMode/1network PASS; v2IDs/protected hashes giữ nguyên|Đạt cleanup|

XML reviewer: `docs/maintenance/unity-clean-editmode.xml`, `unity-clean-playmode.xml`, `network-playmode.xml`. Tổng hợp: `docs/maintenance/cleanup-summary.json` và `legacy-cleanup-2026-10-17.md`. APK hiện tại: `unity/evidence/android-build.json`, `apk-inspection.json`.

## Vấn đề đã sửa

| ID | Mức trước sửa | Vị trí tại c7367e3 | Tái hiện và kiểm lại | Trạng thái |
|---|---|---|---|---|
|R9|BLOCKER|`unity/SmartGardenAR/Assets/_Project/Scripts/UI/GardenAppView.cs:282`; `Core/AppBootstrap.cs:90`|Mock accepted→timeout hoặc HTTP NETWORK/INVALID_RESPONSE bị Render đổi cảnh báo thành “Bơm đang nghỉ” khi refresh/navigation. b2f8112 lưu uncertainty theo cây, ưu tiên trên cooldown đến done xác nhận, chặn ON/OFF vẫn có khi online. Reviewer regression thật đạt|CLOSED|
|R10|MAJOR|`unity/SmartGardenAR/Assets/_Project/Scripts/UI/GardenAppView.cs:277`|Plant02 đang gửi/tưới, chuyển plant01 hoặc Main→AR→Main: text lẫn cây/mất status; delayed request ghi vào cây mới.823e3fb render pending/error/LastCommand từ store theo selected. Reviewer delayed success/error/navigation regression thật đạt|CLOSED|

Trước sửa implementer `unity/evidence/review-r9-r10-before.xml`:4failed đúng triệu chứng; reviewer đọc source/tests/XML, không tuyên bố tự chạy bản lỗi cũ. Sau sửa reviewer `docs/maintenance/unity-clean-playmode.xml`:6/6PASS. Không còn finding source/runtime mở trong phần đã review.

## Hợp đồng, bí mật và phạm vi

- Diff82b974d..3c2caff chỉ docs/unity, không đổi docs/contracts. App chỉ gọi backend REST/WS, health do backend tính. Main-thread dispatch/unsubscribe/cancel/dispose/null/unknown đã đối chiếu source/test. Camera/XRCpuImage thuộc09 chưa triển khai.
- Đã lọc git log -p theo password/api_key/secret/ssid và xem chỗ liên quan: field SDK trống, config key runtime không serialized, header/query theo contract, password input và fixture URL. Không phát hiện credential thật trong diff được review; không xuất giá trị bí mật. PlayerPrefs là giới hạn MVP chưa mã hóa đã công bố.
- Package Unity pin phiên bản. EasyAR embedded local ignored có1370SHA; clone mới cần phục hồi archive theo unity/SETUP.md, không cần workspace cũ.
- V3 tĩnh/visual variants07 được user cho phép; mapping cảm biến/giai đoạn/controller/LOD08 và tracking09 chưa nghiệm thu, không suy tuổi cây từ cảm biến. SRP Batcher tắt do lỗi màu26submaterials đã quan sát; chưa đo FPS/LOD Honor.
- N1/N2 giữ đầy đủ: PlantDoc24/68=35,29%; threshold0,6 target_met=false,21accepted/10correct; chưa field/calibration/Honor accuracy, giới hạn mẫu/test selection. UI dùng cảnh báo dễ hiểu, uncertain advice=null; không tự thuốc/bơm.

## Bằng chứng Honor theo artifact

`unity/evidence/phone/verification-summary.json` gắn SHA `50ade9152d2962a9c44dd22693f1f1f321056fda717a9cf8c66a911f9e855420` (77.724.376byte), sau R9/R10 nhưng trước cleanup. Summary/ảnh đã đối chiếu: Settings/LAN, dashboard/history, dữ liệu đổi không refresh, offline/recovery, AR→Vườn và mock xác nhận5s→hiệu ứng→nghỉ60s. Proxy cuối có5WS frames/11GET/11WS attempts/0blocked mutations. App cũ trên Honor giữ nguyên. Không kiểm đầy đủ gõ URL/key bằng IME; key nạp runtime từ cấu hình riêng, Settings health/toggle/Save đã thử. Reviewer không tự kiểm máy thật ở lượt này; đây là đánh giá evidence theo90-review.

APK hiện tại d8186bb8 đã có bằng chứng riêng ở `unity/evidence/phone/apk-d8186bb8/`, không lấy PASS của50ade915 chuyển sang. Installed SHA/runtime record khớp APK local/inspection;16ảnh local SHA/kích thước khớp manifest,0PNG riêng tư theo dõi Git. Reviewer đã xem4ảnh nguyên bản: Vườn sau AR, tưới mock, detail live, outage recovered; model/FX/chỉ số/connected phù hợp. Ảnh có overlay cuộc gọi riêng tư nên giữ ignored, không xuất lại/commit; góc phải bị che là giới hạn quan sát. Proxy7WSframes/10GET/8attempts, fallbackGET5,281s,0blocked mutations; final process0Unity/fatal/null errors. old-app-before/after bằng nhau, không uninstall/clear. Trả máy Garden/live directLAN8002, owned proxy18072 stopped, Unity closed, không adb reverse/phần cứng.

Handoff414833c đã hoàn tất, chat07 idle/completed. Reviewer đọc diff3c2caff..414833c: docs/evidence và một đường dẫn index trong inspect_apk.py, không đổi source nghiệp vụ hoặc contract. Không cần lặp Unity/build đã đạt cho thay đổi chỉ tài liệu/evidence. git diff --check đạt. Đây là kiểm evidence đọc-only theo90-review, không tuyên bố reviewer tự thao tác Honor. Full URL/key IME chưa kiểm hết; Settings health/toggle/Save và kết nối thực đã có. Giới hạn này không che việc thiếu LAN/artifact, vì chính artifact đã chạy và có hash/ảnh/proxy.

## Chuyển task

User xác nhận18/10 cho phép tiếp tục08 sau07 đạt. Cổng07 đã đạt; cho phép bắt đầu đúng chat08 đã đăng ký. Phase08 bắt buộc asset V3 nguồn, preview Unity thực, mapper/controller/LOD và FPS/draw calls Honor; không dùng miễn hardware03 để bỏ phone/preview. Giữ cùng heartbeat ACTIVE, không merge/push/deploy/report/PPT/13.
