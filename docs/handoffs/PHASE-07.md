# Handoff — Phase07: Unity nền tảng và giao diện2D

- Agent: Codex; ngày17/10/2026.
- Base kế thừa: `task/04-backend-api` @ `82b974d8c4bb992c4be846408b58aa44829a651d`. Implementation07 chưa commit ở thời điểm bản nháp này.
- **Hoàn thành một phần:** APK cuối đã build/inspect PASS; chờ người dùng kết nối Honor để test máy thật/LAN. Chưa review độc lập, không mở08.

## Đã làm

Project `unity/SmartGardenAR`: Unity6000.6.0f1/URP17.6/InputSystem1.20/uGUI2.6/Newtonsoft3.2.2/TestFramework1.8. EasyAR wrapper4003.2.0+5332.a9f798278 resolve từ SDK local chỉ đọc; theo ADR001 không ARCore/ARFoundation, scene AR hiện placeholder. Android min26/target36, ARM64 IL2CPP development, package riêng `com.smartgarden.ar.v2`.

DTO nullable/UTC và converter WS theo contract; REST `UnityWebRequest`10s/diagnose60s, header key, không retry ON; mock đọc50fixtures và phát telemetry. Store tập trung, realtime main-thread dispatch, backoff1/2/4…30s, polling5s sau2lỗi, phục hồi ngừng polling/resync. Cancel/dispose không cập nhật store tiếp. API key chỉ runtime/PlayerPrefs local, không hardcode hoặc ghi URL/query/key vào log.

Vườn2D/card/sơ đồ theo map.x/y, health tiếng Việt + hình dấu, chỉ báo Dữ liệu mẫu/kết nối; detail chỉ số/24h/history/advice, cài đặt URL/key/mock/health. Pump xác nhận1–30s, OFF riêng, giữ request/guard/cooldown qua đổi scene, không retry ON, timeout không giả OFF. Hiệu ứng tưới overlay riêng từng plant_id theo yêu cầu trực tiếp người dùng. Không gửi lệnh phần cứng trong kiểm chứng này.

Đã sửa AR→tabMain bị trắng cây, chọn cây khi detail đang tải, toggle OFF, lifecycle request/pump guard. SceneBuilder tái tạo hierarchy thật; Meta audit264GUID không trùng/thiếu/orphan sau tái tạo.

Người dùng duyệt mẫu ngày17/10 với **“oke đẹp rồi á”** sau growth revision02 và condition revision03. Các vòng trước bị từ chối; không dùng chúng làm duyệt. Theo yêu cầu trực tiếp,07 import OBJ/MTL healthy V3 và49file Parts/manifest nguyên byte (provenance/SHA). Main dùng1model/camera/RenderTexture tĩnh; gallery riêng4giai đoạn +3tình trạng ở `unity/evidence/appearance-review/`, không vào Android Build Settings. Tư thế héo đã điều chỉnh12–22°, hoa vàng có cuống gắn thân. Đây là hình minh họa; chưa có tuổi/ngày trồng, mapping cảm biến/giai đoạn, controller hoặc LOD08. Không giả cây tự lớn từ độ ẩm.

## File chính

`unity/SmartGardenAR/Assets/_Project/{Scripts,Editor,Tests,Scenes,Resources/Fixtures,Art/TomatoV3Preview}`; `Packages/{manifest,packages-lock}.json`, `ProjectSettings`; `unity/SETUP.md`, `CHECKPOINT-07.md`, `tools/verify_network.py`, `evidence/`.

## Kiểm chứng đã chạy

| Kiểm chứng | Kết quả | Bằng chứng trong unity/evidence |
|---|---|---|
| Unity CLI EditMode |79/79passed|editmode-final.xml|
| PlayMode navigation/mock UI |2/2passed|mock-navigation-resume.xml; GPU pixel/texture, AR→Main, xác nhận ON/OFF/cooldown, hiệu ứng riêng cây, chuyển cây nhanh|
| PlayMode REST/WS backend v2 thật qua proxy chỉ đọc |1/1passed|network-playmode.xml; network-proxy.json có frame WS thật và telemetry mới|
| Fault/recovery/dispose |Đạt trong ca mạng trên|Hai lỗi→poll5s, phục hồi ngừng poll, outage, main-thread callbacks, auth, cancellation/dispose; không dùng backend cũ|
| Xóa rồi tạo lại Bootstrap/Main/AR |passed|scene-recreation.json:0missing scripts,5model textures,1model camera, chỉ3scene vào build|
| Duyệt hình Unity |Người dùng duyệt mẫu mới nhất|appearance-review/revision-02/ui-growth.png; revision-03/ui-health-states.png|
| EditMode sau thay dependency/build |79/79passed|editmode-post-apk.xml|
| APK/manifest/ABI/signature |PASS|android-build.json + apk-inspection.json:arm64-v8a/IL2CPP/min26/target36/devcleartext/debug/Internet/signaturev2; khôngphoneState/legacyStorage/ARCoreRequired|
| Honor Magic7Pro PTP-AN10, LAN/REST/WS/UI |Chưa chạy|Chưa có bằng chứng máy thật|

Lệnh thực tế: Unity `-batchmode -runTests -testPlatform EditMode -testResults <editmode-final.xml>`; PlayMode filter `SmartGarden.PlayModeTests.NavigationRenderingTests`; `backend/.venv/Scripts/python unity/tools/verify_network.py` tự chạy PlayMode mạng với key qua env, proxy chỉ GET/WS, không ghi key. `-batchmode -quit -executeMethod SmartGarden.Editor.BuildVerification.RecreateAndBuildAndroid` đạt dựnglạiscene/build; sau bổ sung manifestpolicy chạy `SmartGarden.Editor.SceneBuilder.BuildAndroid` đạt36,74s/0errors. `backend/.venv/Scripts/python unity/tools/inspect_apk.py` PASS.

APK cuối: `unity/SmartGardenAR/Builds/SmartGarden-v2-phase07.apk` (ignored),59.194.205byte (~59,2MB), SHA256`ba85b988ba326a58950f23378ded3c7ba89d64aed957b2c34d964f82b7a46db6`. BuildReport.totalSize885.576.868byte là tổng output, không phải kích thướcAPK. Lần build đầu đã chủ động dừng ở shader Sentis không dùng; bỏ dependency`com.unity.ai.inference` (không có consumer trong _Project), giữ AI qua backend. Lock được Unity resolve lại. `AndroidManifestPolicy` chỉ sửa Gradle sinh ra, bỏ3permission thừa, bật cleartext đúng DevelopmentOnly; không sửa SDK dùng chung.

## Chạy lại và điểm mở rộng

Xem `unity/SETUP.md`. Dùng đúng Editor6000.6 và SDK EasyAR được cấp; không sửa repo cũ/ZIP. `SmartGarden/Build Scenes` → Play Bootstrap; mặc định mock. Cài đặt nhập origin LAN/key, kiểm tra health, tắt mô phỏng/Lưu để dùng backend. Key PlayerPrefs MVP không phải kho mã hóa.

08: `TwinViewport`, `GardenStore.OnPlantUpdated`, `ServiceLocator.Store`; chỉ approved visual concepts, chưa nghiệm thu digital twin/LOD hoặc hiệu năng Honor. 09: `ServiceLocator.Api`, `Store.ByMarker(marker_id)`, AR placeholder; chẩn đoán chỉ qua backend. Không tự kích bơmplant01; test mock hoặc simulatorplant02.

## CONTRACT CHANGE và giới hạn

Không đổi contract. ADR001/002/003 sẵn có quy định EasyAR/asset/toolchain; user cho phép preview model/hiệu ứng ngay07. Không import controller08 hoặc SDK/license từ app cũ. SRP Batcher hiện tắt vì cấu hình6000.6/URP17.6 nhận màu submaterial đầu cho cả OBJ; ảnh on/off và probe trong evidence. Chưa đo FPS Honor.

Phân biệt packagewrapper EasyAR4003.2.0+5332.a9f798278 với binarylog EasyARSense4.11.0.12415-960954aa1 từ chính SDKlocal. SDK có ARCoreoptionalbinding trong APK; manifest không có ARCoreRequired. Không kết luận hỗ trợ tracking trước09.

Giữ N1/N2: PlantDoc24/68=35,29%, confidence chưa hiệu chuẩn, fallback0,6 chưa đạt mục tiêu. UI bỏ số liệu dev theo yêu cầu, vẫn cảnh báo gợi ý có thể sai; uncertain không có advice. Không nối chẩn đoán với tự thuốc/bơm.

## Cần bước tiếp

## Sửa sau review (đang kiểm chứng)

| ID | Trạng thái | Snapshot/kiểm chứng |
|---|---|---|
| R9 | FIXED; chờ APK/DoD lại | Tái hiện PlayMode trước sửa: timeout bị ghi thành nghỉ75s, HTTPNETWORK thành nghỉ95s; `review-r9-r10-before.xml`. Sau sửa `review-r9-after.xml`2/2PASS: giữ uncertainty riêng trong store qua Render/navigation, chặn ON đến khi done, OFF vẫn khả dụng. Commit`b2f8112`. |
| R10 | FIXED; chờ APK/DoD lại | Hai test tái hiện trước sửa trong XMLbefore. `review-r10-after.xml`6/6PASS gồm2ca cũ+R9+R10: đổi cây/AR giữ đúng lệnh, transportmock trả chậm success/error không ghi lên cây khác. Render luôn suy trạng thái từ selected/store; pending/error riêng từngcây ởstore, không còn textlưu cục bộ. Commit riêng reviewR10. |

Cần chạy lại90-review.md sau sửa và kiểm Honor. Bản APK đã cài ban đầu chưa chứa sửaR9/R10; phải cập nhật trước nghiệm thu. Baseline07`c7367e3`. Honorpreflight xác minh PTP-AN10/Android17/API37/arm64/1280×2800; appcũcó/v2chưacó, cài v2thànhcông, chưa kết luận DoD.

Đã yêu cầu người dùng kết nối USB Honor/mởkhóa/cho phép debugger, cùngWi-Fi. Chờ phản hồi trước phần cần máy. Kiểm packagecũ trước khi cài song song, không uninstall/clear app cũ `com.smartgarden.ar`. Test máy thật (mock/UI/safe area, LAN/health/REST/WS/reconnect) mới quyết định phần DoD này; chưa đánh dấu đạt hoặc phase hoàn tất. Chưa ESP32,03hardwareDEFERRED. Không merge/push/deploy hoặc làm báo cáo/PPT13.
