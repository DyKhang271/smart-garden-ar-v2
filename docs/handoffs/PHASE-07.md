# Handoff — Phase07: Unity nền tảng và giao diện 2D

- Agent: Codex; ngày 17/10/2026; branch task/04-backend-api.
- Kết quả: triển khai và kiểm chứng DoD07 đã xong, sẵn sàng review độc lập lại; chưa tự kết luận review PASS, chưa mở08.
- Snapshot: baseline c7367e3; sửa R9 b2f8112; sửa R10 823e3fb. Commit bàn giao tiếp theo chứa scene tái tạo, bằng chứng APK/Honor và tài liệu cuối.
- Người dùng duyệt hình với “oke đẹp rồi á” (message01a149cd-77f3-74f1-a6dd-62beb17722a1), sau growth revision02 và condition revision03.

## 1. Đã làm

Unity6000.6.0f1/URP17.6/InputSystem1.20/uGUI2.6/Newtonsoft3.2.2/TestFramework1.8. EasyAR wrapper4003.2.0+5332.a9f798278 từ SDK local chỉ đọc; binary tự báo EasyARSense4.11.0.12415-960954aa1. Theo ADR001 không ARFoundation/ARCoreRequired. AR hiện là placeholder; SDK có binding ARCore optional.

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

## 3. Kiểm chứng DoD sau R9/R10

| Kiểm chứng | Kết quả | Bằng chứng trong unity/evidence |
|---|---|---|
| EditMode cuối |79/79,0failed|review-final-editmode.xml|
| PlayMode navigation/pump/regression |6/6,0failed|review-r10-after.xml|
| REST/WS backend v2 thật |1/1,0failed|network-playmode.xml; network-proxy.json|
| Fault/recovery/dispose desktop |PASS trong ca mạng|Hai lỗi→poll5s, phục hồi ngừng poll, outage, main-thread, auth, cancel/dispose; không mutation|
| Xóa rồi tái tạo Bootstrap/Main/AR |PASS|scene-recreation.json:0missing scripts,5model textures,1model camera,3build scenes|
| Fixtures/meta sau build cuối |50/50 nguyên byte;263meta,0duplicate/missing/orphan|asset-audit.json|
| Duyệt hình |Người dùng duyệt|appearance-review/revision-02/ui-growth.png; revision-03/ui-health-states.png|
| Android build cuối |Succeeded,0errors,105,55s|android-build.json|
| APK/manifest/ABI/signature |PASS|apk-inspection.json:ARM64/IL2CPP/min26/target36/signaturev2/devHTTP; không phoneState/legacyStorage/ARCoreRequired|
| Honor Magic7Pro PTP-AN10 |PASS smoke07 trên Android17/API37/arm64/1280×2800|phone/verification-summary.json; preflight.json|
| Honor LAN/health/REST/WS |PASS, dữ liệu thay đổi không bấm refresh|phone/final-direct-lan-health.png; final-direct-lan-garden.png; final-live-detail-a.png; final-live-detail-b.png|
| Honor mất mạng/polling/phục hồi |PASS qua proxy LAN chỉ đọc|phone/network-proxy-final.json:5frame WS thật,11GET danh sách,11WS attempts,0blocked mutations; final-offline.png; final-outage-recovered.png|
| Honor UI/mock tưới |PASS xác nhận5s→waterFX→nghỉ60s; AR→Vườn có model|phone/final-mock-confirm.png; final-mock-watering.png; final-mock-cooldown.png; final-garden-after-ar.png|
| App cũ được giữ |Version/timestamp không đổi; không uninstall/clear|phone/old-app-before.json; old-app-after.json|
| APK trên máy khớp APK cuối |SHA256 khớp; app đang chạy,0Unity error/fatal trong process kiểm cuối|phone/verification-summary.json; runtime-diagnostic-summary.json|

Lệnh đã chạy với Editor6000.6.0f1, projectPath unity/SmartGardenAR:
- Unity -batchmode -runTests -testPlatform EditMode -testResults unity/evidence/review-final-editmode.xml.
- Unity -batchmode -runTests -testPlatform PlayMode -testFilter SmartGarden.PlayModeTests.NavigationRenderingTests -testResults unity/evidence/review-r10-after.xml.
- backend/.venv/Scripts/python unity/tools/verify_network.py.
- Unity -batchmode -quit -executeMethod SmartGarden.Editor.BuildVerification.RecreateAndBuildAndroid.
- backend/.venv/Scripts/python unity/tools/inspect_apk.py.
- Bundled adb -d install -r <APK>; kiểm pkg, UI bằng input tap/swipe, exec-out screencap, SHA256 APK đã cài và logcat theo process. Không uninstall/clear hoặc lệnh bơm thật.

APK: unity/SmartGardenAR/Builds/SmartGarden-v2-phase07.apk (ignored),77.724.376byte (~77,7MB), SHA256 50ade9152d2962a9c44dd22693f1f1f321056fda717a9cf8c66a911f9e855420. BuildReport.size904.031.586byte là tổng output, không phải dung lượngAPK. APK cuối được cập nhật sau cả R9/R10, đã đối chiếu hash trên Honor.

## 4. R9/R10 sau review sơ bộ

| ID | Tái hiện trước sửa | Sửa và kiểm lại |
|---|---|---|
| R9 BLOCKER |Timeout/HTTP lỗi bị Render đổi thành nghỉ75/95s; review-r9-r10-before.xml failed|b2f8112: uncertainty ở store, ưu tiên trên cooldown, chặn ON đến khi done, OFF vẫn có khi online; review-r9-after.xml2/2PASS, nằm trong6/6 cuối|
| R10 MAJOR |Status/pending/error của cây02 hiện lên cây01; XMLbefore failed|823e3fb: pending/error/LastCommand theo plant_id; Render lấy selected/store, không ghi text sau await của cây cũ;6/6PASS gồm navigation/AR và delayed success/error|

Chờ reviewer chạy lại90-review; chưa tự đổi tài liệu quản lý hoặc verdict review.

## 5. Cách chạy lại và trạng thái để lại

Xem unity/SETUP.md. Unity SmartGarden/Build Scenes → Play Bootstrap; mặc định mock trên cài mới. Trên Honor hiện mở Vườn, mock OFF, URL trực tiếp http://192.168.1.5:8002; PC và máy cùng Wi-Fi. Key đã nạp vào PlayerPrefs v2 qua adb run-as/stdin từ cấu hình local, không xuất file/key ra evidence. Đã thao tác Settings health, toggle và Save; không tuyên bố đã kiểm đầy đủ gõ URL/key bằng IME Android.

Proxy kiểm lỗi18072 đã dừng sau khi trả máy về URL8002; không adb reverse. Backend v2/simulator đang chạy, không đổi volumes hoặc backend cũ. Unity/build đã kết thúc. Chỉ test pump bằng mock đã xác minh; live/proxy chỉ đọc. Không có ESP32/pump thật được kích.

Ảnh thô chứa bong bóng/thông báo cá nhân giữ local ignored; chỉ allowlist ảnh ứng dụng đã xem. User cho phép tiếp tục khi bubble còn, không can thiệp app chat.

## 6. CONTRACT CHANGE và giới hạn

Không đổi contract. Theo ADR001/002/003 và yêu cầu trực tiếp của user về preview V3 ở07. SRP Batcher tắt do26submaterials bị dùng màu chậu trong URP17.6; evidence on/off và probe giữ lại. Chưa đo FPS/LOD Honor, chưa nghiệm thu AR/tracking hoặc camera chẩn đoán09.

Giữ N1/N2: PlantDoc24/68=35,29%, confidence chưa hiệu chuẩn, fallback0,6 chưa đạt mục tiêu. UI nói gợi ý có thể sai, uncertain không advice; số liệu dev nằm trong tài liệu. Không nối chẩn đoán với tự thuốc/bơm. PlayerPrefs MVP chưa mã hóa.

## 7. Bước tiếp

Review độc lập07 lại, giữ08 chờ đến khi PASS.08 nối TwinViewport/GardenStore.OnPlantUpdated/ServiceLocator.Store và controller/LOD/mapping;09 dùng ServiceLocator.Api/Store.ByMarker(marker_id), EasyAR marker/camera theo contract.03hardware vẫn DEFERRED. Không merge/push/deploy, không báo cáo/PPT/13.
