> **Checkpoint22/10:** Tài liệu bên dưới giữ bối cảnh lúc viết. Trạng thái hiện hành và cách chuyển máy: [START-HERE](../docs/transfer/START-HERE.md). Tất cả feature work PAUSED;05/ML dừng riêng. Backend/model-server đã hiện thực; dùng Compose hiện tại, các câu “chưa triển khai” bên dưới là lịch sử.

# Unity Task 07

Ngày17/10 người dùng đã duyệt bản hình mới nhất (“oke đẹp rồi á”): growth revision02 và condition revision03. Reviewer đã đóng R9/R10 và kiểm source/desktop đạt. APK sau dọn dùng SDK embedded có SHA d8186bb8 đã build/inspect và kiểm Honor/LAN smoke đạt18/10; chờ reviewer nghiệm thu cuối07. Bằng chứng phone ngày17/10 chỉ thuộc APK50ade915 trước dọn; bằng chứng mới ở phone/apk-d8186bb8/. User cho phép08 sau07 đạt; chưa tự mở08 trước nghiệm thu.

Project duy nhất: `unity/SmartGardenAR/` trong repo v2. Unity **6000.6.0f1 (f7f8ed4d1e24)**, URP **17.6.0**, Input System **1.20.0**, uGUI/TMP **2.6.0**, Newtonsoft **3.2.2**, Test Framework **1.8.0**. `Packages/packages-lock.json` ghi dependency thực tế sau resolve.

EasyAR local **4003.2.0+5332.a9f798278** (package.json) được nhúng độc lập tại `unity/SmartGardenAR/Packages/com.easyar.sense` sau yêu cầu dọn bản cũ ngày17/10/2026. Binary log của SDK này tự báo EasyARSense4.11.0.12415-960954aa1; ghi cả hai định danh để tránh nhầm phiên bản wrapper/binary. Không copy settings/license cũ; không khởi tạo camera/tracking tại07. SDK được giữ local (gitignored); máy khác giải nén SDK được cấp, copy nguyên thư mục package thành Packages/com.easyar.sense. Unity tự nhận package embedded; không còn đường dẫn tới bản cũ. docs/maintenance/easyar-source-sha256.json xác minh1370file nguyên byte. Theo ADR001 không cài ARFoundation hoặc đặt ARCoreRequired; SDK có binding ARCoreoptional trong APK, không bắt Honor có ARCore. AR scene chỉ có thông báo và nút trở về.

## Mở và tái tạo

1. Mở project bằng Unity 6000.6.0f1. Menu **SmartGarden → Sync Fixtures** đồng bộ 50 fixture top-level hợp lệ, bỏ `invalid/`.
2. **SmartGarden → Build Scenes** tạo lại Bootstrap/Main/AR, URP settings và font. Các GameObject uGUI là hierarchy thật để xem/chỉnh trong Editor; code nguồn bố cục là `Scripts/UI/GardenAppView.cs`. Scene được lưu ForceText, kèm `.meta`; ghi đè scene giữ GUID hiện có.
3. Play bắt đầu ở Bootstrap. Mặc định MOCK; hai cây và biểu đồ là dữ liệu tổng hợp từ contract, không đại diện phần cứng/model thực. Thanh tab: Vườn, Cây, AR, Cài đặt.
4. **SmartGarden → Capture UI Previews** render trực tiếp Canvas scene qua URP tại 1080×1920 sang `unity/evidence/ui-*.png`; dữ liệu MOCK, không phải screenshot điện thoại. Menu không lưu thay đổi cấu hình phục vụ capture vào scene sản phẩm.

## Android

SceneBuilder cấu hình portrait/safe area, Input System mới (không dùng `UnityEngine.Input`), Android min API26/target36, IL2CPP **ARM64 duy nhất**. Editor máy này có Android SDK platforms34/36/37, NDK **r27c /27.2.12479018**, OpenJDK **17.0.18**; dùng toolchain bundled Unity.

Menu **SmartGarden → Build Android Development APK** xuất `SmartGardenAR/Builds/SmartGarden-v2-phase07.apk`. Package id **com.smartgarden.ar.v2**, khác app cũ `com.smartgarden.ar`; chỉ cập nhật v2 bằng install -r, không uninstall/clear app. Development build bật `PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly`, Internet permission. `AndroidManifestPolicy` chỉ sửa Gradle project sinh ra: bỏ phone-state/legacy-storage permissions, dùng cleartext theo DevelopmentOnly; không sửa SDK nguồn. Release/HTTPS ở12 đặt `NotAllowed` và manifest sẽ tắt cleartext.

APK hiện tại sau chuyển SDK embedded: **59.153.131byte**, SHA256 **d8186bb8dabb5e1a68753491e0a02dce4a429a2d84e1426ca95949f6fe941921**; build397,83s/0errors, signaturev2/ARM64IL2CPP/min26/target36/manifest đạt. `evidence/android-build.json` và `apk-inspection.json` hiện mô tả APK này. BuildReport.size885.575.616byte là tổng output, không phải dung lượng APK. Đã install-r v2, đối chiếu hash trên Honor và kiểm UI/LAN/WS/offline-poll-recovery/mockpump18/10; bằng chứng tại `evidence/phone/apk-d8186bb8/verification-summary.json`.

APK trước dọn **50ade9152d2962a9c44dd22693f1f1f321056fda717a9cf8c66a911f9e855420**,77.724.376byte, đã kiểm Honor Magic7Pro PTP-AN10 Android17/API37/1280×2800: health/LAN/REST/WS, mất mạng/phục hồi, mock tưới và AR→Vườn. Hash APK trên máy khớp **bản50ade915 tại thời điểm17/10**, không phải APK hiện tại. Evidence `phone/verification-summary.json` và ảnh root `phone/` giữ nguyên cho bản cũ này; index `phone/artifact-index.json` phân biệt hai artifact.

Trong Cài đặt, nhập **origin** máy PC trên LAN, ví dụ `http://192.168.1.10:8002`, không thêm `/api/v1`, và API key runtime; tắt mô phỏng rồi Lưu. HTTP dùng header `X-API-Key`, WS dùng query theo contract nhưng không log URL/query/raw payload. Key không hardcode/đưa vào AppConfig asset; lưu PlayerPrefs local theo prompt MVP, không phải kho bí mật mã hóa. Dùng key dev riêng, không đưa thiết bị chứa key cho bên khác. Không đính kèm key vào log/evidence.

`System.Net.WebSockets.ClientWebSocket` đã chạy trên Honor/Android17/API37 với cả APK50ade915 trước dọn và APKd8186bb8 sau dọn. Proxy kiểm APK mới ghi7WS frames thật,0blocked mutations. Realtime marshal mọi thay đổi store lên main thread, reconnect1/2/4…30s, polling5s sau2lỗi liên tiếp, hủy polling khi WS phục hồi. Không cần đổi sang NativeWebSocket từ bằng chứng hiện có; chưa suy rộng sang mọi artifact hoặc thiết bị Android.

## Điểm mở rộng

- Bổ sung duyệt hình ngày17/10 theo yêu cầu trực tiếp của người dùng: `SmartGarden → Review → Create Plant Appearance Previews` dựng4giai đoạn minh họa (cây con/đang lớn/ra hoa/có quả) và3tình trạng (tươi/héo/khô) từ Parts V3 nguyên bản. Hình tại `evidence/appearance-review/`; `ReviewGrowth` và `ReviewConditions` là scene duyệt riêng, không nằm trong Android Build Settings. Giữ chậu/kích thước khung hình, thay số cành/hoa/quả và phần cây trên đất; héo/khô dùng tư thế cành gắn thân và màu lá riêng. Đây là biến thể hình minh họa từ mesh trưởng thành, không phải bộ model cây con riêng hoặc mô hình sinh trưởng được hiệu chuẩn. Không có trường tuổi/ngày trồng trong contract hiện tại; chưa lưu giai đoạn, không suy tuổi cây từ độ ẩm/health, không gắn trạng thái khô nâu tự động vào cảm biến. Mapping/controller/LOD thực tế và nghiệm thu08 còn chờ07. Nguồn/SHA49file Parts/manifest nằm trong provenance; không sửa asset nguồn.

- 08: `TwinViewport` RawImage, `GardenStore.OnPlantUpdated`, `ServiceLocator.Store`. Ban đầu07 chỉ chừa viewport. Trong lượt duyệt UI ngày16/10/2026, người dùng **yêu cầu trực tiếp thay cây tự vẽ bằng mô hình trong ZIP** và thiết kế lại giao diện. Vì vậy07 import đúng hai file OBJ/MTL healthy nguyên byte để hiển thị **tĩnh** trong UI. `Art/TomatoV3Preview/provenance.json` giữ SHA256/nguồn/quyền thay đổi phạm vi. Đã thêm49file Parts/manifest cho gallery duyệt riêng; chưa import controller/LOD hoặc mapping màu/rũ/đốm/đất/nước theo sensor; các mục đó vẫn thuộc08. Không sửa ZIP hoặc asset nguồn.
- 09: `ServiceLocator.Api`/`Store`, `Store.ByMarker("pot-01")`, scene AR placeholder. Chẩn đoán public API nhận multipart `image`, không gọi model-server trực tiếp; capture camera thuộc09.
- Điều hướng qua AR: mọi tab Vườn/Cây/Cài đặt trong scene AR phải load lại scene Main; không bật các panel của AR placeholder (không có rig/model). `NavigationState` giữ tab và plant_id. `NavigationRenderingTests` chạy PlayMode qua chính button callbacks, kiểm scene, store/selection, texture/alpha và pixel lá xanh trên GPU sau khi quay về; không dùng ảnh Editor tĩnh để thay kiểm luồng này.
- Unknown/null dùng dấu `—` và “Thiếu dữ liệu”. Health chỉ hiển thị giá trị Backend. Model chỉ là gợi ý: PlantDoc24/68=35,29%, confidence chưa hiệu chuẩn, fallback0,6 chưa đạt mục tiêu; uncertain không có advice. Không nối kết quả bệnh với tự động thuốc/bơm.
- Theo phản hồi UI trực tiếp của người dùng (ảnh dialog), bỏ các số liệu/ngưỡng/thuật ngữ đánh giá model khỏi luồng xem kết quả. Giữ nguyên giới hạn N1/N2 trong tài liệu kỹ thuật và handoff, không thay artifact/API/confidence. UI chỉ nói ngắn: “Gợi ý tự động có thể sai. Hãy kiểm tra trực tiếp trước khi xử lý cây”; uncertain chỉ hướng dẫn chụp lại và không đưa advice. Lịch sử không gọi điểm mô hình là độ chính xác.
- Người dùng yêu cầu hiệu ứng tưới ngay trong lần duyệt07: `WateringEffect` là overlay mesh uGUI riêng cho từng RawImage/cây, không thêm controller digital twin08. Theo `latest.pump_on`, device online và command accepted/done đúng plant_id; timeout không tự đặt pump_off. Hai cây có thể dùng chung camera/model tĩnh, nhưng overlay và nhãn “Đang tưới” độc lập. Preview`ui-watering.png` chỉ là mẫu tổng hợpplant02, không phải lệnh gửi phần cứng.
- ON gửi một lần, có xác nhận; GET trạng thái theo UUID, không tự retry ON. OFF có nút riêng không khóa vì busy/cooldown. Trong kiểm chứng chỉ dùng mock hoặc simulatorplant02, không actuateplant01.

## Kiểm chứng desktop ngày17/10/2026

Phản hồi dáng cây lần2: `evidence/appearance-review/revision-02/` giữ ảnh hoa vàng rõ hơn (3cuống từ mesh TopFlower có sẵn). Bản héo cuối ở `revision-03/` tăng rũ12–22°; người dùng đã duyệt. Đã render/kiểm tra qua Unity, không thêm test logic cho sửa hình minh họa. Bằng chứng Honor trước dọn ở `evidence/phone/verification-summary.json` gắn SHA50ade915; không thay cho kiểm APKd8186bb8.

`evidence/review-final-editmode.xml`:79/79; `review-r10-after.xml`:6/6 PlayMode sau sửa R9/R10 (AR→Main/model GPU, mock xác nhận ON/OFF, cooldown/hiệu ứng riêng cây, chuyển cây nhanh). `network-playmode.xml`:1/1 PlayMode với backend v2 thật, không gửi lệnh bơm. Chạy `backend/.venv/Scripts/python unity/tools/verify_network.py` khi Editor đã đóng; script lấy key từ `.env` qua biến môi trường, proxy loopback chỉ cho GET/WS, không ghi key vào log. Ca mạng kiểm frame WS và telemetry mới, main thread, hai lỗi→polling5s, reconnect dừng polling, outage/cancel/dispose; dữ liệu đếm trong `network-proxy.json`. Các kết quả desktop độc lập với bằng chứng Honor/IL2CPP trong evidence/phone/.

## Nguồn hình và chữ

Icon điều hướng/chỉ số là mesh vector uGUI trong `IconGraphic`; hình cây trong card, sơ đồ2D và viewport chi tiết dùng **mesh V3 người dùng cung cấp**, do camera URP render vào RenderTexture. Màu vật liệu đọc nguyên `Kd` từ MTL, chuyển sang URP/Lit; không lấy cây từ bản app cũ. Một model/camera dùng chung cho các RawImage; ảnh preview chưa chứng minh FPS/LOD trên Honor. Font Noto Sans Regular từ [noto-fonts](https://github.com/notofonts/noto-fonts/tree/main/hinted/ttf/NotoSans), [SIL OFL](https://github.com/notofonts/noto-fonts/blob/main/LICENSE) kèm trong `Art/Fonts/OFL.txt`. TMP Essentials lấy từ package uGUI bundled, giữ license gốc.

API HTTP dev được đối chiếu tài liệu [Unity InsecureHttpOption](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityeditor/insecurehttpoption), đồng thời compile trên6000.6 thực tế. URP Create/SingleCameraRequest và TMP CreateFontAsset đối chiếu source package17.6/2.6 cài trên máy.

## Honor và sửa sau review

Lượt17/10 kiểm APK SHA25650ade9152d2962a9c44dd22693f1f1f321056fda717a9cf8c66a911f9e855420. Dùng adb install -r đường_dẫn_APK_v2, không uninstall/clear app. Đã đối chiếu SHA256 APK50ade915 trên thiết bị và version/timestamps app cũ không đổi ở lượt đó. Bản sau dọn d8186bb8 đã install-r và kiểm riêng18/10, hash installed khớp artifact hiện tại; evidence mới ở phone/apk-d8186bb8/, giữ nguyên evidence cũ.

Ở lần kiểm máy17/10, URL/key được nạp vào PlayerPrefs v2 bằng adb run-as/stdin từ cấu hình local; không ghi key ra file/log. Đã kiểm Settings health/toggle/Save và nhập thử một ký tự bằng bàn phím thật; chưa kiểm đầy đủ gõ URL/key qua IME Android. Lúc kết thúc lượt đó phone mở Vườn live origin http://192.168.1.5:8002, không adb reverse. Đây là trạng thái đã quan sát17/10; cần xác minh lại khi kết nối, không coi là trạng thái hiện tại. Proxy LAN18072 khi đó chỉ cho GET/WS và đã dừng; không gửi POST live hoặc điều khiển ESP32.

R9 (b2f8112): store giữ uncertainty; Render ưu tiên cảnh báo không xác định trên cooldown, không cho ON mới đến khi nhận done; OFF vẫn dùng khi online. R10 (823e3fb): pending/error/command theo plant_id, chuyển cây/AR hoặc trả kết quả chậm không ghi trạng thái lên cây khác. XML tái hiện trước sửa và kết quả sau sửa trong evidence/review-*.xml;6/6 PlayMode cuối đạt.

Chỉ ảnh Honor không chứa thông báo/bong bóng cá nhân được allowlist vào Git. Ảnh thô khác giữ local ignored. Không dùng ảnh đã chỉnh sửa để giả bằng chứng màn hình. Chưa đo FPS hoặc kiểm tracking EasyAR09, không coi preview giai đoạn là logic sinh trưởng08.

## Kết thúc kiểm Honor APKd8186bb8 ngày18/10/2026

Honor đã nhận quyền USB, cập nhật v2 thành công và hash APK installed khớp d8186bb8 đầy đủ. Vườn/detail/AR-return, Settings health/live toggle/Save, LAN REST/WS có dữ liệu đổi không refresh, fault polling/outage/recovery và mockpump xác nhận5s→FX→OFF→nghỉ60s đều đã quan sát. App cũ trên điện thoại giữ version/timestamps. Backend lúc đầu chưa chạy; đã mở Docker Desktop và start đúng dịch vụ v2 có sẵn, không rebuild hoặc đổi volumes.

Dữ liệu hai ảnh cách11s: nhiệt25,2→24,9°C, ẩm69,5→69,3%. Proxy cuối7WS frames/10GET/8attempts/0blocked mutations. Nhánh ws_off vẫn có GET fallback khoảng5,28s dù ảnh tại một nhịp retry hiện “Mất kết nối”; khi live phục hồi chữ “Đã kết nối” và số liệu mới. Không coi label tại snapshot đó là bằng chứng polling tắt.

Phone để lại Vườn/live origin http://192.168.1.5:8002; health PC ok/db/mqtt connected. Proxy18072 đã dừng,0listener; Unity đóng, không adb reverse hoặc pump thật. Raw PNG có overlay cuộc gọi cá nhân giữ local ignored, không chỉnh sửa; hash/đường dẫn ở phone/apk-d8186bb8/local-capture-manifest.json để reviewer xem tại máy. Không có ảnh phone mới đưa vào Git. Chờ reviewer nghiệm thu07, không tự start08.
