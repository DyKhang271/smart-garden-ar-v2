# Handoff — Phase07: Unity nền tảng và giao diện 2D

- Agent: Codex; cập nhật18/10/2026; branch task/04-backend-api.
- Kết quả hiện tại: reviewer source/runtime đạt, R9/R10 CLOSED; APK sau dọn d8186bb8 build/inspect và Honor/LAN smoke18/10 đạt. Chờ reviewer chốt nghiệm thu07; user đã cho phép08 sau07 đạt, chưa mở08.
- Snapshot: baseline c7367e3; sửa R9 b2f8112; sửa R10 823e3fb. Bàn giao trước cleanup3c2caff chứa bằng chứng APK/Honor50ade915. Cleanup/tái tạo/build sau đó do manager thực hiện; không gán phone PASS trước sang APK mới.
- Người dùng duyệt hình với “oke đẹp rồi á” (message01a149cd-77f3-74f1-a6dd-62beb17722a1), sau growth revision02 và condition revision03.

## 1. Đã làm

Unity6000.6.0f1/URP17.6/InputSystem1.20/uGUI2.6/Newtonsoft3.2.2/TestFramework1.8. EasyAR wrapper4003.2.0+5332.a9f798278 embedded local tại unity/SmartGardenAR/Packages/com.easyar.sense,1370file nguyên byte theo docs/maintenance/easyar-source-sha256.json; binary tự báo EasyARSense4.11.0.12415-960954aa1. Theo ADR001 không ARFoundation/ARCoreRequired. AR hiện là placeholder; SDK có binding ARCore optional.

DTO nullable/UTC khớp50fixtures, REST UnityWebRequest10s/diagnose60s, realtime ClientWebSocket main-thread dispatch; reconnect1/2/4…30s, polling5s sau2lỗi, dừng polling/resync khi WS hồi phục. Cancel/dispose không cập nhật store tiếp. Key chỉ runtime/PlayerPrefs, không hardcode/log URL query hoặc raw payload.

Vườn có card/model và sơ đồ map.x/y, health tiếng Việt + ký hiệu, chỉ báo mock/kết nối; detail chỉ số/24h/history/advice; Settings URL/key/mock/health. Pump xác nhận1–30s, OFF riêng, guard/cooldown/pending/error theo từng plant_id, giữ qua đổi scene; không retry ON. Hiệu ứng tưới riêng từng cây. Đã sửa AR→Main trắng model và chuyển cây lúc detail đang tải.

Theo yêu cầu trực tiếp của người dùng,07 import OBJ/MTL healthy V3 và49file Parts/manifest nguyên byte, có provenance/SHA. Main dùng model tĩnh qua một camera/RenderTexture; gallery4giai đoạn +3tình trạng ngoài Android Build Settings. Hoa đã rõ, héo12–22° đã được duyệt. Đây là biến thể minh họa từ mesh trưởng thành; chưa có tuổi/ngày trồng, mapping cảm biến/giai đoạn, controller hoặc LOD08.

## 2. File chính

| Vị trí | Nội dung |
|---|---|
| unity/SmartGardenAR/Assets/_Project/Scripts | Core, DTO, REST/WS/mock, store, UI và WateringEffect |
| Assets/_Project/Editor | SceneBuilder, BuildVerification, AndroidManifestPolicy, preview/gallery |
| Assets/_Project/Tests | EditMode79ca; PlayMode UI/pump/network |
| Assets/_Project/Scenes, Art, Resources/Fixtures | Scene thật, V3/font/provenance,50fixtures |
| unity/SETUP.md, CHECKPOINT-07.md, tools/ | Cách chạy lại, checkpoint và công cụ kiểm chứng |
| unity/evidence/ | XML/JSON, preview Unity, ảnh Honor đã kiểm tra không chứa thông báo cá nhân |

## 3. Artifact hiện tại sau dọn (18/10)

| Artifact | Build/inspection | Honor/LAN |
|---|---|---|
| Hiện tại d8186bb8dabb5e1a68753491e0a02dce4a429a2d84e1426ca95949f6fe941921 |59.153.131byte;397,83s/0errors; ARM64IL2CPP/min26/target36/devHTTP/signaturev2 PASS|Đã install-r, SHA installed khớp; UI/LAN/WS/fault/mockpump smoke18/10 đạt; phone/apk-d8186bb8/verification-summary.json|
| Trước dọn50ade9152d2962a9c44dd22693f1f1f321056fda717a9cf8c66a911f9e855420 |77.724.376byte;105,55s/0errors, inspection tại thời điểm17/10|Smoke PASS17/10, phone/verification-summary.json và ảnh root phone/ chỉ thuộc SHA này|

APK hiện tại ở unity/SmartGardenAR/Builds/SmartGarden-v2-phase07.apk; đã kiểm trực tiếp hash/kích thước khớp apk-inspection.json ngày18/10. android-build.json và apk-inspection.json đã được cập nhật cho d8186bb8; BuildReport.size885.575.616byte là tổng output. Index phone/artifact-index.json phân biệt hai lượt. Không lấy tuyên bố “hash trên máy khớp” của50ade915 áp vào inspection mới.

Theo docs/reviews/PHASE-07-review.md: R9/R10 CLOSED; reviewer cold import79EditMode/6PlayMode/1network đều PASS. XML sau dọn ở docs/maintenance/unity-clean-editmode.xml, unity-clean-playmode.xml và network-playmode.xml. SDK source=embedded; v2 không cần thư mục cũ đã được user cho phép xóa. Nguồn/archive/license ở ../resources theo docs/maintenance/legacy-cleanup-2026-10-17.md. Không đổi code nghiệp vụ/contract và không chạy lại desktop/build khi chỉ cập nhật tài liệu.

Honor đã kết nối sau user yêu cầu “thử lại”; đã install-r chỉ v2, giữ preferences và app khác. Hash installed khớp d8186bb8. Backend lúc đầu chưa chạy: mở Docker Desktop bằng CLI và start đúng dịch vụ v2 có sẵn; không rebuild hoặc đổi volumes.

### Honor18/10 cho chính APKd8186bb8

| Mục | Quan sát | Bằng chứng riêng phone/apk-d8186bb8/ |
|---|---|---|
| Thiết bị/install/hash |PTP-AN10 Android17/API37 ARM64,1280×2800; install-r, installed SHA khớp|preflight.json; runtime-summary.json|
| Vườn/detail/AR-return |Model V3 có trong card/map/detail; AR placeholder quay về Vườn vẫn có cây|verification-summary.json; local-capture-manifest.json ảnh04/05/07|
| Settings/LAN/REST/WS |Key masked; UI toggleOFF/health/Save, server-ready. Hai ảnh cách11s nhiệt25,2→24,9°C/ẩm69,5→69,3%, không refresh|summary; manifest12/14/15/20/21|
| WS refused→poll |3attempts,4GET ban đầu; interval fallback5,281s. Ảnh16 hiện mất kết nối trong nhịp WSretry, GET vẫn chạy|proxy-polling.json; manifest16|
| Outage→recovery |Mất kết nối rồi Đã kết nối và số liệu mới; cuối7WSframes/10GET/8attempts/0blocked mutations|proxy-live/outage/final.json; manifest17/18/19|
| MockpumpONLY |Assert mock=1 trước taps; plant02 xác nhận5s→waterFX→OFF trong thời lượng→hếtFX/nghỉ60s|summary; manifest08/09/10|
| App khác/runtime |App cũ giữ version/timestamps,0Unity/fatal lỗi trong process cuối|old-app-before/after.json; runtime-summary.json|

Tất cả PNG dùng quan sát lượt này chứa overlay cuộc gọi cá nhân: giữ nguyên file local ignored, không commit ảnh; manifest ghi hash/kích thước/tên để reviewer xem riêng tại máy. Không dùng ảnh chỉnh sửa làm chứng cứ. Phần overlay che ở góc phải là giới hạn quan sát, không tuyên bố đã xem toàn bộ vùng đó.

Kết thúc: phone mở Vườn/live direct http://192.168.1.5:8002, health ok/db/mqtt connected. Proxy18072 đã stop và0listener; Unity đóng; không adb reverse hoặc pump thật. Full URL/key IME, FPS/LOD/mapping08/tracking09 vẫn ngoài kiểm chứng này. Bằng chứng phone50ade915 trước dọn giữ nguyên riêng.

## 3a. Kiểm chứng trước cleanup, gắn APK50ade915 (lịch sử)

| Kiểm chứng | Kết quả | Bằng chứng trong unity/evidence |
|---|---|---|
| EditMode cuối |79/79,0failed|review-final-editmode.xml|
| PlayMode navigation/pump/regression |6/6,0failed|review-r10-after.xml|
| REST/WS backend v2 thật |1/1,0failed|network-playmode.xml; network-proxy.json|
| Fault/recovery/dispose desktop |PASS trong ca mạng|Hai lỗi→poll5s, phục hồi ngừng poll, outage, main-thread, auth, cancel/dispose; không mutation|
| Xóa rồi tái tạo Bootstrap/Main/AR |PASS|scene-recreation.json:0missing scripts,5model textures,1model camera,3build scenes|
| Fixtures/meta sau build cuối |50/50 nguyên byte;263meta,0duplicate/missing/orphan|asset-audit.json|
| Duyệt hình |Người dùng duyệt|appearance-review/revision-02/ui-growth.png; revision-03/ui-health-states.png|
| Android build trước dọn50ade915 |Succeeded,0errors,105,55s|Snapshot3c2caff; android-build.json hiện đã chuyển sang d8186bb8|
| APK50ade915/manifest/ABI/signature |PASS trước dọn, xem snapshot3c2caff; file inspection hiện mô tả d8186bb8|ARM64/IL2CPP/min26/target36/signaturev2/devHTTP; không phoneState/legacyStorage/ARCoreRequired|
| Honor Magic7Pro PTP-AN10 |PASS smoke07 trên Android17/API37/arm64/1280×2800|phone/verification-summary.json; preflight.json|
| Honor LAN/health/REST/WS |PASS, dữ liệu thay đổi không bấm refresh|phone/final-direct-lan-health.png; final-direct-lan-garden.png; final-live-detail-a.png; final-live-detail-b.png|
| Honor mất mạng/polling/phục hồi |PASS qua proxy LAN chỉ đọc|phone/network-proxy-final.json:5frame WS thật,11GET danh sách,11WS attempts,0blocked mutations; final-offline.png; final-outage-recovered.png|
| Honor UI/mock tưới |PASS xác nhận5s→waterFX→nghỉ60s; AR→Vườn có model|phone/final-mock-confirm.png; final-mock-watering.png; final-mock-cooldown.png; final-garden-after-ar.png|
| App cũ được giữ |Version/timestamp không đổi; không uninstall/clear|phone/old-app-before.json; old-app-after.json|
| APK50ade915 trên máy khớp tại17/10 |SHA256 khớp; app đang chạy,0Unity error/fatal trong process kiểm cuối|phone/verification-summary.json; runtime-diagnostic-summary.json|

Lệnh đã chạy với Editor6000.6.0f1, projectPath unity/SmartGardenAR:
- Unity -batchmode -runTests -testPlatform EditMode -testResults unity/evidence/review-final-editmode.xml.
- Unity -batchmode -runTests -testPlatform PlayMode -testFilter SmartGarden.PlayModeTests.NavigationRenderingTests -testResults unity/evidence/review-r10-after.xml.
- backend/.venv/Scripts/python unity/tools/verify_network.py.
- Unity -batchmode -quit -executeMethod SmartGarden.Editor.BuildVerification.RecreateAndBuildAndroid.
- backend/.venv/Scripts/python unity/tools/inspect_apk.py.
- Bundled adb -d install -r <APK>; kiểm pkg, UI bằng input tap/swipe, exec-out screencap, SHA256 APK đã cài và logcat theo process. Không uninstall/clear hoặc lệnh bơm thật.

APK: unity/SmartGardenAR/Builds/SmartGarden-v2-phase07.apk (ignored),77.724.376byte (~77,7MB), SHA256 50ade9152d2962a9c44dd22693f1f1f321056fda717a9cf8c66a911f9e855420. BuildReport.size904.031.586byte là tổng output, không phải dung lượngAPK. APK50ade915 được cập nhật sau cả R9/R10, đã đối chiếu hash trên Honor17/10. Nó đã được thay trong Builds/ bởi d8186bb8; không phải artifact hiện tại.

## 4. R9/R10 sau review sơ bộ

| ID | Tái hiện trước sửa | Sửa và kiểm lại |
|---|---|---|
| R9 BLOCKER |Timeout/HTTP lỗi bị Render đổi thành nghỉ75/95s; review-r9-r10-before.xml failed|b2f8112: uncertainty ở store, ưu tiên trên cooldown, chặn ON đến khi done, OFF vẫn có khi online; review-r9-after.xml2/2PASS, nằm trong6/6 cuối|
| R10 MAJOR |Status/pending/error của cây02 hiện lên cây01; XMLbefore failed|823e3fb: pending/error/LastCommand theo plant_id; Render lấy selected/store, không ghi text sau await của cây cũ;6/6PASS gồm navigation/AR và delayed success/error|

Reviewer đã kiểm độc lập và đóng R9/R10 theo docs/reviews/PHASE-07-review.md. Phone smoke APK sau dọn cũng đã hoàn tất18/10; còn reviewer chốt nghiệm thu, không tự đổi verdict/tài liệu quản lý.

## 5. Cách chạy lại và trạng thái kết thúc lượt17/10 (lịch sử)

Xem unity/SETUP.md. Unity SmartGarden/Build Scenes → Play Bootstrap; mặc định mock trên cài mới. Lúc kết thúc lượt17/10 trên Honor mở Vườn với APK50ade915, mock OFF, URL trực tiếp http://192.168.1.5:8002; PC và máy cùng Wi-Fi. Key đã nạp vào PlayerPrefs v2 qua adb run-as/stdin từ cấu hình local, không xuất file/key ra evidence. Đã thao tác Settings health, toggle và Save; không tuyên bố đã kiểm đầy đủ gõ URL/key bằng IME Android.

Proxy kiểm lỗi18072 đã dừng sau khi trả máy về URL8002; không adb reverse. Backend v2/simulator khi đó chạy, không đổi volumes hoặc backend cũ; sau đó manager dọn bản cũ theo chỉ đạo mới, xem maintenance. Unity/build đã kết thúc. Chỉ test pump bằng mock đã xác minh; live/proxy chỉ đọc. Không có ESP32/pump thật được kích.

Ảnh thô chứa bong bóng/thông báo cá nhân giữ local ignored; chỉ allowlist ảnh ứng dụng đã xem. User cho phép tiếp tục khi bubble còn, không can thiệp app chat.

## 6. CONTRACT CHANGE và giới hạn

Không đổi contract. Theo ADR001/002/003 và yêu cầu trực tiếp của user về preview V3 ở07. SRP Batcher tắt do26submaterials bị dùng màu chậu trong URP17.6; evidence on/off và probe giữ lại. Chưa đo FPS/LOD Honor, chưa nghiệm thu AR/tracking hoặc camera chẩn đoán09.

Giữ N1/N2: PlantDoc24/68=35,29%, confidence chưa hiệu chuẩn, fallback0,6 chưa đạt mục tiêu. UI nói gợi ý có thể sai, uncertain không advice; số liệu dev nằm trong tài liệu. Không nối chẩn đoán với tự thuốc/bơm. PlayerPrefs MVP chưa mã hóa.

## 7. Bước tiếp

Honor/LAN APKd8186bb8 đã có bằng chứng; reviewer quyết định nghiệm thu07, user cho phép08 sau07 PASS.08 nối TwinViewport/GardenStore.OnPlantUpdated/ServiceLocator.Store và controller/LOD/mapping;09 dùng ServiceLocator.Api/Store.ByMarker(marker_id), EasyAR marker/camera theo contract.03hardware vẫn DEFERRED. Không merge/push/deploy, không báo cáo/PPT/13.

## R11 hotfix verification — 18/10/2026

R11 tái hiện trước sửa trong `unity/evidence/review-r11/before.xml` (3/3 lỗi giữ số liệu/hiệu ứng từ snapshot trước). `GardenAppView.Render` giờ render trạng thái theo hai ID cây hiện có trong store; cây vắng mặt trở về “Thiếu dữ liệu”/“—”, tắt hiệu ứng tưới, bỏ biểu đồ/cảnh báo/lịch sử cũ và cập nhật bộ đếm. Cây còn bản ghi offline trong cùng store vẫn giữ số đo gần nhất; modal xác nhận cũ đóng khi đổi store. Test sau sửa `after.xml` 3/3 PASS; EditMode 98/98 và PlayMode 14/14 PASS. APK thử được build/inspect riêng: `SmartGarden-v2-review-r11.apk`, SHA256 `5bef36b097ed84d9cea85acbb72e01790a712237f91c4bf91e9666d481d17aea`, 78.523.854 byte.

Honor PTP-AN10 được cài đè `-r` riêng package v2; SHA APK cài khớp. Không gỡ/clear app, app cũ giữ nguyên timestamps. Kiểm tra UI trực tiếp: cấu hình ban đầu trỏ `192.168.1.5` nhưng PC hiện dùng `192.168.1.3`, nên lần health đầu thất bại. Cập nhật tạm URL qua giao diện Settings tới IP hiện tại thì health báo máy chủ sẵn sàng và hai cây live hiện bình thường. Khi chuyển qua proxy chỉ đọc ở chế độ lỗi, Garden về `00 cây`, thẻ cả hai cây dùng trạng thái thiếu dữ liệu/độ ẩm `—`; Detail không còn số cảm biến, lịch sử hay cảnh báo cũ. Không gửi lệnh bơm. Cấu hình cuối đã trả đúng URL `192.168.1.5:8002`, mock OFF và fingerprint khóa trùng trước test; vì vậy máy hiện offline nếu PC tiếp tục dùng IP `192.168.1.3`. Ảnh thô chỉ ở `unity/evidence/review-r11/phone/raw/` và bị ignore cục bộ; summary/hash không chứa khóa.

Không mở Phase 09 và không đổi verdict Phase 08. Artifact R11, test XML, build/inspection và summary điện thoại nằm dưới `unity/evidence/review-r11/`.
