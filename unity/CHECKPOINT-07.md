# Task07 — hiện hành18/10/2026: Honor APKd8186bb8 đã kiểm, chờ review cuối

- Sau user “thử lại”, PC thấy Honor PTP-AN10 authorized. Install-r v2 thành công, installed SHA d8186bb8dabb5e1a68753491e0a02dce4a429a2d84e1426ca95949f6fe941921 khớp APK59.153.131byte. Không uninstall/clear; app cũ version/timestamps giữ nguyên.
- Phone smoke07: Vườn/detail/AR-return/Settings, live LAN REST/WS, mất mạng/poll/recovery, verified-mock ONLY confirm5s→FX→OFF→nghỉ60s đạt. WS thật7frames/10GET/8attempts/0blockedmutations. Hai ảnh cách11s nhiệt25,2→24,9°C/ẩm69,5→69,3%. Screenshot ws_off có lúc ghi mất kết nối trong nhịp retry dù GETpoll5,28s tiếp tục; recovery đã thấy connected và số liệu mới.
- Bằng chứng mới phone/apk-d8186bb8/verification-summary.json, runtime-summary.json, proxy*.json. Raw ảnh có overlay cuộc gọi cá nhân giữ local ignored; local-capture-manifest.json lưu tên/hash để xem tại máy. Evidence50ade915 giữ nguyên riêng.
- Backend lúc đầu chưa chạy; đã mở Docker Desktop và start dịch vụ v2 có sẵn, không rebuild/changevolume. Kết thúc phone mở Vườn/live direct http://192.168.1.5:8002, PChealth ok/db/mqtt connected. Proxy18072 dừng/0listener, Unity đóng; không adb reverse hoặc actuation ESP32.
- Reviewer trước đó source/runtime79EditMode/6PlayMode/1network đạt và R9/R10 CLOSED. Chờ reviewer chốt DoD07 với evidence phone mới; chưa tự ghi review PASS hoặc start08. User cho phép08 sau07 đạt. Không merge/push/report/PPT.

## Trạng thái trước khi Honor kết nối bên dưới là lịch sử

- Reviewer source/runtime đạt, R9/R10 CLOSED; user cho phép08 sau07 đạt. Chưa mở08, chưa kết luận DoD phone cho APK hiện tại.
- APK hiện tại d8186bb8dabb5e1a68753491e0a02dce4a429a2d84e1426ca95949f6fe941921,59.153.131byte, build397,83s/0errors/inspection PASS. SDK local embedded Packages/com.easyar.sense,1370file nguyên byte; không cần thư mục cũ đã dọn theo user. Archive/license/guide ở ../resources; xem docs/maintenance/legacy-cleanup-2026-10-17.md.
- Hash/kích thước APK đã đối chiếu18/10 với inspection. Phone APKd8186bb8 chưa cài/test; unity/evidence/phone/apk-d8186bb8/verification-summary.json pending_device. Manager báo lần kiểm USB gần nhất chưa có Honor; không chờ vòng lặp hoặc lặp hỏi user.
- Bằng chứng Honor root phone/verification-summary.json thuộc APK50ade915 trước cleanup; không gán sang d8186bb8. phone/artifact-index.json liên kết riêng từng artifact. Trạng thái live/proxy đã dừng bên dưới là quan sát17/10, cần kiểm lại khi thiết bị trở về.
- Reviewer đã chạy79EditMode/6PlayMode/1network sau dọn; không lặp desktop/build nếu code không đổi. Không sourcefix/package change trong lượt docs này, không Unity/proxy/device mutation khi chưa có máy.
- Chỉ còn install-r v2/đối chiếu SHA và Honor UI/LAN/WS/offline-poll-recovery/mockpumpONLY. Giữ raw ảnh cá nhân ignored; key chỉ runtime. Cuối lượt mới trả live directLAN, stop proxy rồi bàn giao. Không merge/push/deploy/report/PPT.

## Snapshot17/10 bên dưới là lịch sử, không phải trạng thái APK hiện tại

# Task07 — trạng thái cuối ngày17/10/2026

Triển khai/kiểm chứng07 đã xong, sẵn sàng review độc lập lại. Chưa tự kết luận review PASS hoặc mở08. Handoff hiện hành: docs/handoffs/PHASE-07.md; mọi ghi chú “chưa duyệt/chưa build/chưa test Honor” phía dưới là lịch sử đã được thay thế.

- User duyệt hình “oke đẹp rồi á”. Baseline c7367e3; R9 b2f8112; R10 823e3fb, từng lỗi có XML tái hiện trước và PASS sau sửa.
- Kiểm cuối:79/79 EditMode,6/6 PlayMode UI/review,1/1 PlayMode mạng thật, scene recreation/fixtures/meta đạt.263meta không thiếu/trùng/orphan.
- APK cuối77.724.376byte, SHA25650ade9152d2962a9c44dd22693f1f1f321056fda717a9cf8c66a911f9e855420, BuildReport Succeeded/0errors/105,55s; ARM64 IL2CPP/signaturev2/devHTTP/min26/target36 đạt.
- APK đã cập nhật trên Honor Magic7Pro PTP-AN10 Android17/API37; hash trên máy khớp. App cũ giữ nguyên version/timestamps; không uninstall/clear. LAN/health/REST/WS mới, mất mạng/polling/phục hồi, mock tưới5s→FX→nghỉ60s, AR→Vườn có model đã kiểm.
- Phone mở Vườn, live origin http://192.168.1.5:8002; không adb reverse. Key chỉ v2 runtime PlayerPrefs, seed qua adb/stdin, không export. Chưa kiểm đầy đủ gõ URL/key bằng IME.
- Proxy kiểm lỗi18072 đã dừng, Unity/build đã kết thúc; backend v2/simulator vẫn chạy. Không ESP32/pump thật. Không thay đổi volume/SDK/ZIP hoặc app cũ.
- Bằng chứng phone/verification-summary.json; chỉ allowlist ảnh app không có thông báo/bubble cá nhân. Raw khác giữ local ignored.
- Không sửa/stage file quản lý AGENTS/TASKS/task-threads/docs/reviews, không merge/push/deploy/report/PPT. Chờ review07 trước08.

---

## Lịch sử các vòng trước (không phải trạng thái hiện hành)

# Task 07 — checkpoint cập nhật ngày 17/10/2026

**Người dùng duyệt bản hình mới nhất với “oke đẹp rồi á” ngày17/10. APK cuối đã build/inspect PASS; chờ kết nối Honor để test, chưa hoàn tất07 hoặc review; không mở08. Các dòng chưa duyệt/đang build bên dưới là lịch sử các vòng trước.**

## Tiếp tục ngày 17/10/2026

- APK cuối sau `AndroidManifestPolicy`: BuildReport Succeeded/0errors/36,74s;59.194.205byte (~59,2MB), `com.smartgarden.ar.v2`, SHA256`ba85b988ba326a58950f23378ded3c7ba89d64aed957b2c34d964f82b7a46db6`. `tools/inspect_apk.py` chạy đạt: chỉarm64-v8a/libil2cpp, min26/target36, debug/devcleartext/Internet, signaturev2, không ARCoreRequired/phoneState/legacyStorage. EasyAR vẫn có optional ARCorebinding; không cài ARFoundation hoặc yêu cầuARCore. Bằng chứng `android-build.json`, `apk-inspection.json`; APK nằm Builds/ignored.
- `editmode-post-apk.xml`79/79 sau bỏ Sentis; đang chạy PlayMode cuối sau scene tái tạo. Chưa phone-tested. Đã hỏi người dùng kết nối USB Honor/cùngWi-Fi, chờ phản hồi. Không uninstall/clearapp cũ hoặc kích bơm thật.

- Build Android lần đầu chủ động dừng lúc compile408variant ConvGeneric của Sentis. Rà mã _Project không có consumer local inference; đã bỏ dependency trực tiếp `com.unity.ai.inference`2.6.1 không dùng, giữ Unity AI Assistant editor. AI sản phẩm vẫn qua backend. Đang resolve lock và build lại; log lần đầu `android-build-with-unused-inference.log` chỉ giữ local, không báo là build PASS.

- Đã nhận duyệt bản hình (growth revision02 + trạng thái revision03), tiếp tục bước APK đã chờ duyệt trước đó. Không coi duyệt hình là nghiệm thu tự sinh trưởng/controller08. Đang chạy `BuildVerification.RecreateAndBuildAndroid`: xóa/tái tạo3scene có backup cục bộ, kiểm script/texture/camera/buildlist rồi build IL2CPP ARM64 development. Chưa báo APK thành công trước khi có BuildReport.

- Tinh chỉnh tiếp theo theo người dùng “héo cụp tí nữa”: tăng pose héo từ8–16° lên khoảng12–22°, giữ màu lá/hoa/giai đoạn và pose khô. Chưa duyệt UI/APK.

- Phản hồi tiếp theo: hoa chưa nhìn rõ, héo bị cụp quá. Chỉnh mẫu Ra hoa dùng3cuống hoa có sẵn, phóng2,2lần quanh gốc cuống và hướng mặt cánh về camera; cuống vẫn gắn vào thân. Héo giảm từ46° xuống khoảng8–16° tùy cành, giảm ngả vàng và giữ tán mở. Render lại `appearance-review/ui-{growth,health-states}.png`; vẫn chỉ là duyệt hình, chưa có người dùng chốt.

- Người dùng tiếp tục **chưa duyệt UI** và yêu cầu hình cho cây con→lớn, tươi/héo/khô. Đã dựng/render và kiểm tra hình4giai đoạn +3tình trạng bằng Parts V3; `Editor/PlantAppearanceReview.cs`, scene ReviewGrowth/ReviewConditions (ngoài Android Build Settings), ảnh `evidence/appearance-review/`. Camera/chậu cố định; cây con ít cành/không quả; héo/khô xoay cành theo geometry import (không dùng thẳng yaw gốc có thể đảo hướng). Không thêm growth/age contract hoặc nối cảm biến; chưa coi là hoàn tất controller08. Đang mở Unity để duyệt; chờ phản hồi về dáng cây.

- Đã sửa chi tiết cây khi chuyển nhanh trong lúc tải; toggle hiển thị rõ ON/OFF; giữ request/cooldown bơm ở store qua đổi scene và chặn gửi ON trùng. OFF vẫn khả dụng. Không gửi lệnh bơm thật.
- Realtime chỉ polling sau hai lỗi WS liên tiếp, dừng polling khi WS phục hồi, resync snapshot; hủy/dispose không cập nhật store tiếp.
- `evidence/editmode-final.xml`: **79/79 passed**. `evidence/mock-navigation-resume.xml`: **2/2 passed**, gồm luồng AR→Main, pixel model GPU, xác nhận ON, hiệu ứng riêng plant02, OFF/cooldown qua navigation và chuyển cây nhanh.
- `evidence/network-playmode.xml`: **1/1 passed** với backend v2 thật qua proxy chỉ đọc. REST/auth/history/KB, WS có frame thật và telemetry mới, polling5s sau hai lần lỗi, phục hồi dừng polling, mất mạng, main thread, cancellation/dispose. `network-proxy.json` ghi1frame relay, không có mutation. Không coi ca này là test Android/IL2CPP.
- Docker v2 đã mở lại; mosquitto/db/api/model-server và simulator đang chạy. Không tác động volume hoặc phần cứng.
- Đang mở Unity tương tác và chụp lại preview `evidence/ui-*.png` bằng dữ liệu MOCK. **Chưa duyệt giao diện; chưa build APK hoặc test Honor.** Các mục bên dưới là mốc nghỉ lịch sử ngày16/10.

## Mốc lưu

- Repo: `D:/Tailieuhoc/Nam_4/CNM/project/smart-garden-ar-v2`.
- Branch kế thừa `task/04-backend-api`; HEAD **82b974d8c4bb992c4be846408b58aa44829a651d**. Toàn bộ implementation07 hiện **chưa commit**, giữ trong `unity/`; không reset/clean hoặc stage lẫn file quản lý.
- File chính: `SETUP.md`, project `SmartGardenAR/{Assets,Packages,ProjectSettings}`, `evidence/`. Chưa có handoff cuối PHASE-07.md.
- Đã kiểm tra lúc nghỉ: không còn tiến trình Unity/Bee/dotnet/ADB có command line thuộc repo v2. Cửa sổ Unity vừa đóng trong lúc kiểm tra; không mở lại. Không có build APK07 hoặc probe07 đang chạy. Không tác động Docker/volume dịch vụ06 hoặc các app khác.

## Đã triển khai nhưng còn cần nghiệm thu

- Unity6000.6.0f1/URP17.6/InputSystem1.20/uGUI2.6/Newtonsoft3.2.2/TestFramework1.8; EasyAR SDK local4003.2 đã resolve. Android IL2CPP/ARM64/min26/target36/dev HTTP được cấu hình; **chưa build hoặc test Honor**.
- DTO nullable, REST/WS, mock/store, navigation, settings, Garden2D/dashboard, lịch sử/biểu đồ và pump confirmation/status. Chưa kiểm hết network/lifecycle/DoD, không coi code đã chạy đầy đủ.
- SceneBuilder tái tạo Bootstrap/Main/AR; 50 fixtures hợp lệ copy nguyên byte; audit trước lượt cuối không trùng GUID, thiếu/orphan meta.
- UI đã qua nhiều lượt góp ý; bản gần nhất ở `evidence/ui-review-03-centered/`. **Chưa được người dùng chốt UI.**
- Người dùng yêu cầu trực tiếp dùng model ZIP tại07: đã copy nguyên OBJ/MTL healthy V3 vào `Art/TomatoV3Preview`, có provenance/SHA. Dùng model tĩnh qua camera/RenderTexture, chưa import controller/parts/LOD hoặc mapping health/disease của08. Không sửa ZIP/asset nguồn hoặc hai app cũ.
- Theo ảnh người dùng: bỏ tên Latin, model ở giữa, sức khỏe dưới cây, giảm bo góc/độ bóng; bỏ số liệu dev khỏi dialog, thu gọn dialog, bỏ điểm mô hình trong history. Giữ cảnh báo dễ hiểu về gợi ý có thể sai; N1/N2 thực tế35,29%/threshold chưa đạt vẫn lưu trong SETUP và phải mang vào handoff, không sửa artifact/API.
- Người dùng yêu cầu hiệu ứng tưới: `WateringEffect` overlay uGUI riêng từng cây và viewport, không làm controller08. Store phản ánh accepted/done đúngplant_id; timeout không giả bơm OFF. Preview watering chỉ là mockplant02, không gửi lệnh phần cứng.
- Bắt lỗi SRP batching trong cấu hình hiện tại:26submaterials của OBJ bị nhận màu chậu. So sánh bật/tắt ở `v3-srp-batching-{on,off}.png`, log rút gọn `v3-material-probe.txt`; cấu hình pipeline hiện tắt SRP Batcher để giữ đúng màu. Chưa đo hiệu năng Honor.

## Lỗi cuối vừa sửa: Vườn trắng hình sau khi qua AR

Ảnh người dùng cho thấy hai card và sơ đồ trống. Xác minh Editor đang ở sceneAR: các tab chỉ Navigate panel trong AR placeholder, scene này không có rig/model. Đã sửa để AR→Vườn/Cây/Cài đặt load đúng Main; `NavigationState` giữ tab/cây chọn. `ARBack` cũng dùng luồng đó.

`Tests/PlayMode/NavigationRenderingTests.cs`: **1passed/0failed** trong PlayMode thật, mock bắt buộc; qua button callbacks Main→AR→Garden/Detail/Settings→Main và ARBack, giữ plant02/store, đúng1camera, card/map texture+alpha và >1000pixel lá xanh từ GPU. `evidence/navigation-playmode.xml`, `navigation-playmode-summary.json`, log local `navigation-playmode-fix1.log`. ScreenCapture tùy chọn **không tạo PNG ở batch**; không tuyên bố có screenshot runtime từ ca này. Sau test đã mở lại Unity Play ở Garden để user xem; lúc nghỉ không còn Editor process.

EditMode trước các sửa UI/pump cuối: **76/76passed**, `evidence/editmode.xml`. Sau đó thêm regression pump isolation/timeout (**chưa chạy lại**). Không tuyên bố77tests đã đạt. Compiler/test lần đầu có duplicate TestRunner reference, đã sửa asmdef; lượt PlayMode cuối đạt. EasyAR có log key trống trong test/editor; chưa cấu hình license/tracking09, không coi là AR đạt.

## Khi được yêu cầu tiếp tục

1. Đọc lại AGENTS/TASKS và checkpoint; giữ mọi dirty của quản lý trong AGENTS/TASKS/task-threads/docs/reviews. Không tự mở08.
2. Mở project hiện có, kiểm lại ảnh Vườn sau bản sửa và lấy phản hồi/chốt UI. Không bắt user cắm Honor khi chưa có APK/bài test cần máy.
3. Rà và chạy lại test mới nhất; kiểm mock vòng bơm/cooldown/OFF/hiệu ứng, lifecycle/cancel/unsubscribe; xác minh REST/WS/reconnect1–30s/poll5s sau2lỗi và phục hồi. Có các điểm cần rà thêm: guard polling hiện có nhánh recovered; chọn cây khi detail đang tải; toggle off cần hiển thị rõ. Đây là phần chưa nghiệm thu, không khẳng định đều lỗi đã tái hiện.
4. Build development APK bằng toolchain sẵn có, package `com.smartgarden.ar.v2`; giữ app cũ/data, không uninstall/clear. Sau đó mới hướng dẫn USB tối thiểu để test Honor thật. Chưa có ESP32,03hardwareDEFERRED; chỉ mock hoặc simulatorplant02, không actuateplant01.
5. Sau khi đủ bằng chứng: handoff PHASE-07.md với versions/SHA/commands/preview/phone thật, selective commit07; dừng cho review độc lập. Không merge/push/public deploy/report/PPT/13.

**Không có việc tự chạy trong thời gian nghỉ.**
