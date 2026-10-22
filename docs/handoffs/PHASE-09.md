# Phase 09 — EasyAR marker và chẩn đoán trong AR

Cập nhật 21/10/2026. **BÀN GIAO ĐỂ REVIEW ĐỘC LẬP; DoD vật lý còn thiếu, chưa nghiệm thu toàn Phase09.** License, APK và kết nối backend đã hoạt động trong lượt19/10; không suy rằng Honor còn kết nối hôm nay. Không mở10, không tự PASS09. Không stage/commit/push/merge; bảo toàn thay đổi có trước. Cấu hình chat được chấp nhận: gpt-6.1-sol/high. Theo chỉ đạo21/10, Task05 và ML upgrade/revision02 GIỮ DỪNG; không giao lại hoặc chạy smoke/train/inference nhánh ML.

## Phạm vi và hành vi hiện tại

**Chỉ đạo trực tiếp mới của user21/10:** “mấy cái thực tế lưu lại làm sao . chuyển task10 đi”. Đã lưu backlog đo thực tế tại [PHASE-09-PHYSICAL-CHECKLIST.md](PHASE-09-PHYSICAL-CHECKLIST.md), trạng thái DEFERRED/chưa kiểm; user cho phép chuyển Task10 ngay, không tự coi các bài đã PASS hoặc toàn09 được review lại. Chỉ đạo này thay điều kiện chờ đủ DoD vật lý trước mở10 ở các đoạn lịch sử. Task10 tiếp tục phần tích hợp khả thi; các mục cần người/thiết bị giữ bằng chứng và làm sau. Task05/ML upgrade/revision02 vẫn dừng, không quyền actuation bơm thật/flashESP32.

**Trạng thái cuối21/10:** APK3D2a28fd5b… build/inspect đạt và cài-r/verified Honor16:22:24UTC, giữ prefs/app cũ. User đã duyệt cây lớn/sáng/không che nút, footer sát đáy và xác nhận “Đúng kiểu xoay 3D rồi”.15Navigation cuối PASS; còn DoD vật lý/latency/Profiler, chưa tự PASS09/mở10. Chi tiết/provenance cuối file; đo camera/capture/profile af8 là lịch sử. Video toàn luồng đã bỏ theo user.

Đầu vào08: reviewer PASS WITH NOTES, R11 CLOSED tại 4f6705f3386282069411594a51bda7406ccda629. Unity6000.6.0f1, URP17.6, EasyAR embedded4003.2.0+5332.a9f798278/native4.11; áp dụng ADR EasyAR/V3. Không ARCore/AR Foundation/plane placement. Không sửa contract, backend, firmware hoặc model release; N1/N2 tiếp tục áp dụng.

- ArGardenRuntime tạo image-tracking session, hai target pot-01/pot-02 rộng0,08m, ánh xạ cây qua GardenStore.ByMarker.
- Panel world-space rộng0,18m, lệch lên0,12m, billboard trụcY, hiển thị tên Việt/chỉ số/health/kết nối/cảnh báo. ArMarkerSpace bù scale của ImageTargetController để kích thước con thực sự theo mét. Khi mất tracking: giữ pose cuối, alpha40%, khóa chạm, ẩn twin. Chưa có cây tương ứng thì khóa hành động và xóa trình bày cũ.
- Dùng V3 PlantTwin_LOD của08, bind từng store/marker. Bản21/10 fit bounds cao tối đa0,16m/rộng tối đa0,12m trước view-scale theo yêu cầu cây lớn của user; hai cột cây trái/bảng phải, vuốt ngang vùng cây để xoayY. Đèn key/fill riêng AR layer28; không sửa mesh/material nguồn. Chưa đo kích thước/hiệu năng trên bản in.
- Camera sau chọn kích thước lớn nhất; log thực Honor2560×1440, cấu hình30fps. Đây không phải phép đo render FPS.
- Chụp vùng guide từ frame đã hiển thị đúng hướng, ẩn HUD/panel/twin, resize512×512, JPEG85, dùng lại và dọn buffers. Nhóm nút chụp đã stretch theo HUD để không nằm ngoài màn hình. Có JPEG debug/thumbnail trong development build; ảnh cá nhân không vào Git.
- Chẩn đoán chỉ qua IGardenApi/backend, timeout60s/hủy khi rời scene; cập nhật store và refresh health. Bệnh/healthy có confidence, severity, advice/nguồn cuộn và HTTP(S) links. Uncertain xóa advice/nguồn và gợi ý chụp lại. Chụp cần kết nối backend, không đòi cảm biến/bơm online. Mất marker trong lúc ngắm không ghi đè hướng dẫn chụp.
- Tưới AR chỉ khi cả Config.useMock và kiểu API MockGardenApi đúng. Modal xác nhận, slider1–30s, cooldown60s, tái dùng pump state07, không retry ON, OFF bypass cooldown, auto-water tắt. Không gửi lệnh bơm thật.
- Main Loading/placeholder không che camera; Back/Chi tiết giữ cây đã chọn. Event/token/session/texture được dọn khi rời scene.
- SDK diagnostics không mở do nhiều lần chạm thường. Lối developer thay thế: development build đọc file phase09-diagnostics.request trong persistentDataPath; không bật trong lúc capture. Validation/lỗi và watermark Personal vẫn giữ. Profiling opt-in dùng lại TwinPerformanceCapture; tên file trên thiết bị vẫn phase08-profile.request/json.

Màn hình Vườn dùng cây đã đăng ký trong hệ thống, không cần quét để tạo/xem danh sách. Marker giúp AR xác định đúng chậu; chụp lá không tự nhận danh tính cả khu vườn.

## License và an toàn private

Key cũ được bảo toàn tại ../resources/private/easyar-license.txt. Native audit cùng SDK cho Android: package cũ com.smartgarden.ar=true, v2=false; Windows cả hai=true. Kết quả trước/sau initialize giống nhau; wrapper/native schema21320620 và sáu file SDK khớp nguồn bảo toàn. Evidence: phase09-license-audit.json, phase09-sdk-version-audit.json. Đây là binding package, không phải mất file key hoặc lỗi thứ tự initialize. Xem [native Engine](https://www.easyar.com/doc/en/api/native/easyar.Engine.html) và [FAQ Invalid Key](https://www.easyar.com/view/questions/165.html).

Sau khi user đăng nhập, đã tạo riêng Smart Garden AR v2, Sense4.x Personal, $0, package com.smartgarden.ar.v2; không sửa license cũ hoặc tạo SpatialMap database. Key mới chỉ ở ../resources/private/easyar-license-v2.txt. Native preflight Android/community/v2=true. Không đổi package, không bypass validation hoặc mua gói trả phí. Ảnh portal đã lưu tại unity/evidence/phase09-license-created.png không chứa key nhưng khung ảnh chỉ hiện các license cũ; không dùng ảnh này làm bằng chứng hàng v2. Bằng chứng hoạt động của license v2 là native preflight/build thành công và runtime Android đã mở camera.

Build hook đưa key vào resource tạm Phase09LocalLicense.txt đã local-exclude, xóa asset/meta trong finally. Recovery sau editor bị ngắt chỉ dọn resource có nội dung khớp key private. Tracked EasyAR Settings vẫn key rỗng, VerifyLicenseWhenBuild bật, initialize khi vào AR. Private audit kiểm cả hai license và API key, full value/64-byte edges; kết quả ở phase09-private-safety.json. Raw screenshot/JPEG/prefs được git-ignore và không thuộc source snapshot.

## Artifact Android lịch sử19/10 — af8 (bản hiện hành xem cập nhật21/10 cuối file)

| Thuộc tính | Giá trị |
|---|---|
| APK | unity/SmartGardenAR/Builds/SmartGarden-v2-phase09.apk |
| BuildReport | Succeeded, 0 lỗi, 78,6575764s |
| Package / ABI / backend | com.smartgarden.ar.v2 / ARM64 / IL2CPP |
| Dung lượng | 78.584.892 byte |
| APK SHA256 | af8fc7fad5525090bcac2f88fd716ae4900f11c6076f8e9c44556145e5c11387 |
| Installed SHA256 đọc lại từ Honor | af8fc7fad5525090bcac2f88fd716ae4900f11c6076f8e9c44556145e5c11387 |
| Cài đặt | install -r, 19/10 lúc05:16:55UTC; giữ dữ liệu |
| Thiết bị | HONOR PTP-AN10, Android17/SDK37 |
| Inspection | signature v2/ARM64/IL2CPP đạt, minSDK26/target36, không required ARCore hoặc quyền phone-state/storage cũ |

Build/inspection/install evidence: phase09-build.json, phase09-apk-inspection.json, phase09/phone/install.json. Timestamp app cũ com.smartgarden.ar trước/sau không đổi. Không lấy trạng thái Building hoặc errors=0 đơn lẻ làm bằng chứng thành công.

Các artifact trước chỉ là lịch sử, không gán kiểm chứng của chúng cho APK cuối:

| SHA prefix | Provenance / kiểm chứng riêng |
|---|---|
| 6747ca63… | initial-install.json, initial-camera-observation.json; mở camera lần đầu |
| 7eb25e7f… | pre-metric-install.json; ar-empty-profile*.json và pre-metric-lifecycle.json thuộc bản này |
| 593323d8… | pre-capture-install.json; sửa đơn vị mét, panel chữ đọc được trên camera |
| 8393e639… | pre-clean-install.json, pre-clean-capture-observation.json; sửa nút chụp, JPEG512 đúng hướng nhưng có UI SDK developer |
| af8fc7fa… | install.json, clean-capture-backend-observation.json, lifecycle.json; bản hiện hành |

Các JSON install/inspection lịch sử giữ SHA đầy đủ. APK trong Builds đã được thay bằng artifact cuối.

## Kiểm chứng đã có và giới hạn

| Kiểm chứng | Bằng chứng / kết quả |
|---|---|
| EditMode | 103/103 PASS, phase09-full-editmode.xml, 18/10 |
| Navigation | 11/11 PASS, phase09-navigation-playmode.xml, 18/10; gồm R9/R10/R11, Mock Main và HUD scene cycles |
| HUD lifecycle | 1/1 PASS phase09-final-hud-playmode.xml; sau sửa overlay: 1/1 phase09-phone-fixes-playmode.xml |
| Kích thước/chữ world-space | 1/1 PASS phase09-world-panel-playmode.xml, 19/10 05:00UTC; kiểm rộng0,18m/offset0,12m và so pixel glyph; phase09-ar-world-panel.png đã xem |
| Nút chụp trong bố cục portrait | 1/1 PASS phase09-capture-controls-playmode.xml, 19/10 05:08UTC; 10 HUD cycles và bounds nút. Harness sửa theo bố cục Android portrait vì batch GameView landscape |
| Preview HUD/capture controls | phase09-ar-hud.png, URP1080×1920; preview kiểm bố cục, không phải tracking thật |
| Hai marker từ màn hình PC | Camera thật có TargetFound cho pot-01 và pot-02, log/screenshot riêng; chưa có bản in hoặc đo30–80cm. Không giả lập TargetFound |
| Capture bản cuối | JPEG512×512, 49.375byte, SHA554a7421b84301ebe622b877624ba31c6838cff7b4a3182f0487d255885e9769; exec-out khớp hash file thiết bị. Đã xem: chữ/marker đúng hướng, không HUD/panel/twin/SDK debug trong crop |
| Backend thật từ Honor | Hai diagnosis plant-01 lúc05:18:02 và05:18:57UTC, confidence0,3553/0,3683, uncertain=true, model mnv3l-v1-20261016. Ảnh là marker trên PC, không phải lá |
| 10 vòng AR/Main trên APK cuối | lifecycle.json: 10/10, cùng PID13636, mỗi vòng session Running mới. PSS555.381→528.603KiB, không tăng đơn điệu trong lượt này; chưa chứng minh không rò Unity heap/texture |
| Pause/resume | Camera trở lại đã xem trên bản7eb25e7f…; không gán kết quả này sang APK cuối |
| Profile nền AR cũ | ar-empty-profile-summary.json: 3.615 frames/60,002s, khoảng60,25fps, frame p95=19,37ms trên7eb25e7f…, không có marker/panel. Draw handle valid nhưng toàn0 nên coi unavailable; render-thread counter invalid |
| Cấu hình điện thoại | config-restoration.json: Mock trả0, URL/key nguyên bản. Honor Test Health thành công; không gửi hardware pump |

103/11 tests cũ không bao phủ các thay đổi cuối; hai regression visual/layout có XML riêng. Thay đổi cuối về lối SDK debug, giữ hướng dẫn và cho phép chụp khi cảm biến offline được compile trong APK cuối và kiểm bằng clean capture/backend trên Honor; không chạy lại toàn suite không đổi.

JPEG lấy bằng adb exec-out; shell cat đã từng làm biến đổi binary, không dùng bản đọc lỗi làm evidence. Raw ảnh môi trường/prefs nằm riêng trong phase09/phone/raw đã ignore. Marker PNG1024×1024, 325,12DPI; SHA và cách in trong unity/MARKERS.md. unity/markers-preview.html hỗ trợ xem/in8cm, nhưng CSS/màn hình không thay phép đo bản in.

## DoD còn thiếu / điều kiện tiếp tục

User đã xác nhận chưa có marker in8×8cm. Không hỏi lại đăng nhập/cắm máy/in marker khi chưa có thay đổi.

- Đo pot-01/pot-02 bản in phẳng/giấy mờ ở30–80cm, ánh sáng phòng, 10 lần detect và độ bám/góc nghiêng/chạm. Screen marker dễ mất/bắt lại; chưa kết luận ổn định ngoài đời hoặc có quality score.
- Ảnh lá thật đúng hướng/vùng ngắm/chất lượng; JPEG512 từ màn hình chỉ chứng minh crop/transport.
- Luồng disease/healthy/uncertain và advice/nguồn trong AR bằng ảnh phù hợp; 10 mẫu latency e2e, median/p95. Hai uncertain của ảnh marker không chứng minh field accuracy hoặc phát hiện OOD; giữ N1/N2.
- Vòng tưới Mock:21/10 đã có video chạm thật cho confirm/sent/accepted/countdown/particles/OFF/done/cooldown và ON mở lại khi hết nghỉ. Natural done và timeout/no-ON-retry trên điện thoại còn thiếu; desktop regression đã bao phủ. Không hardware pump.
- Pause/resume camera trên APK cuối đã kiểm21/10 ở Mock; chưa kiểm reconnect WS. Unity Profiler heap/texture chưa có mẫu; hiệu năng lúc capture/diagnosis chưa đo. Android PSS/RSS và profile nền cũ chỉ bổ sung.
- **User21/10 đã bỏ yêu cầu quay video toàn luồng**: “video toàn luồng không cần quay đâu”. Không coi thiếu video là blocker, không yêu cầu user quay thêm. Không tạo báo cáo/PPT hoặc mở Phase10 để thay các DoD còn lại.

## Snapshot và bàn giao quyền kiểm tra

### Bổ sung21/10 — phần khả thi khi chưa có ADB

Preflight mới: không có Unity/build process, ADB không có thiết bị, APK local vẫn đúng SHA af8fc7fa…/78.584.892byte. So snapshot68 tệp sau bổ sung chỉ thay NavigationRenderingTests.cs để thêm test mới; production runtime/assets không đổi. Xem phase09-resume-21oct-preflight.json. Không rebuild, không cài/probe điện thoại, không chạy lại103EditMode/12Navigation đã được reviewer kiểm. Không hỏi lại login/key/USB/bản in đã biết khi chưa có điều kiện mới.

Đã thêm và chạy riêng ArPumpButtonsCompleteMockCycleAndStopUncertainWithoutOnRetry: **1/1 PASS**, 21/10 lúc12:44:47–12:44:52UTC, 5,385s. XML: phase09-ar-pump-desktop-21oct.xml; scope/hash: phase09-ar-pump-desktop-21oct.json. Test dùng MockGardenApi và prefab V3 thật, gọi listener của các nút AR; controller SDK bị disable và tracking là tín hiệu synthetic để dựng anchor. Không có native session/camera, raycast chạm máy thật, backend/network hoặc hardware pump.

Các nhánh kiểm mới: modal world-space đúng anchor; Hủy không gửi lệnh; sent→accepted và countdown; hiệu ứng tưới chỉ ở đúng twin; timeout khóa ON/không gửi lại; OFF vẫn done và tắt hiệu ứng; cây thứ hai tự done với cooldown60s; config Live chặn handler gửi thử; store/command/cooldown còn sau Back về Main. Kỳ vọng60s sau timeout/OFF ban đầu được sửa theo cơ chế store07: khóa ON bảo thủ giữ bound timeout dài hơn60s, OFF vẫn thành công. Không đổi GardenStore/runtime để ép test PASS; natural done vẫn kiểm58–60s.

Rà source capture/disposal/cancellation không phát hiện lỗi cụ thể cần thay runtime trong lượt này: buffer/RT được tái dùng, RT active phục hồi trong finally; OnDestroy hủy request/frame wait, tháo event/target tracker và release texture/RT/session; HttpGardenApi dùng request/linked-token có dispose và Abort khi hủy trên main thread. Đây là rà source, không phải phép đo native heap/texture hoặc chứng minh không leak.

Pause/resume exact APK, Profiler heap/texture/lifecycle/performance trên Honor và chuỗi Mock AR bằng chạm thật vẫn thiếu vì ADB hiện rỗng. Không gán test desktop mới hoặc profile cũ sang các DoD đó. Không mở dịch vụ/model/driver/ML05; baseline model và config điện thoại đã khôi phục19/10 được giữ nguyên, không truy cập lại prefs.

Source/evidence manifest cuối: unity/evidence/phase09-source-snapshot.json; không chứa raw private hoặc APK/key. SHA của các điểm neo để reviewer đối chiếu:

| Tệp | SHA256 |
|---|---|
| ArGardenRuntime.cs | ad4809421aa0aa4853a38421719e9259b7306997d28f98339f8a78ca946d6de3 |
| GardenAppView.cs | 08060d4d537a6fe2e65912d3389e739924764acaba6fe9ec184b91ebb279aa88 |
| Phase09Build.cs | 3a1e31a4919e675b7d20b747ff013b197483648ae9e52f01fab8c81a246ec498 |
| phone/lifecycle.json | bbe0a5426891d1b3364a977348c1947aec33cc3d8169db6d4a749c225def7fda |
| phone/clean-capture-backend-observation.json | 427a86f7943c4aa978ccca3076c0c105121e7a12e90ed45a17c74d9b8fa39af2 |

Checkpoint giữ lịch sử: unity/CHECKPOINT-09.md; các đoạn blocked/đang build trước đây là mốc lịch sử đã được bản chốt này thay thế. Không có CONTRACT CHANGE.

**Trả manager quyền điều phối shared probes/GPU/Unity/network/ADB khi chốt.** Task09 không giữ lượt build/test/probe độc quyền và không khởi chạy lại khi nguồn không đổi. Không còn Unity/build/lifecycle process của task09 đang chạy ở lúc đối chiếu chốt. Các dịch vụ đã mở để kiểm: Docker Desktop, db/broker/api/model-server và simulator esp32-02; không ESP32 hoặc bơm thật. Marker preview là tệp HTML local; không còn process server8099 của task09 ở lúc chốt.

Trả manager quyền điều phối shared probes/GPU/Unity/network/ADB sau lượt21/10; test Unity mới đã kết thúc, không giữ tiến trình độc quyền. Task05/ML tiếp tục dừng theo chỉ đạo mới, không grant ML smoke/train/inference. Manager review độc lập; Task09 không tự PASS và không start10.

### Kết nối lại Honor21/10, từ14:20UTC

Mốc này thay trạng thái ADB rỗng của lượt12:49UTC phía trên. `phone/reconnected-21oct.json`: Honor authorized, đọc APK đã cài bằng exec-out và SHA vẫn af8fc7fa…; không cài lại/build APK hoặc chạy lại suite desktop. Production runtime/assets trong manifest trước vẫn nguyên hash. Đã sao lưu prefs riêng trong raw bị ignore trước khi dùng UI bật Mock; URL/key giữ nguyên.

`phone/capture-recheck-21oct.json`: file JPEG mới nhất trên thiết bị có mtime19/10 12:20 giờ máy, 512×512/48.056byte, SHA5da0a7fd5ab82525b069d7453aa17eb30fe3a82a41f76690ff70ad7be2e6edcb. Đây là ảnh lá **hiển thị trên PC**, khác JPEG marker49.375byte đã kiểm19/10; không có AR HUD/twin/SDK debug, còn chi tiết/overlay của trang web nguồn. Không gán hai diagnosis đã ghi trước đó cho JPEG này hoặc coi câu trả lời chat đến muộn là lần chụp mới21/10. Docker daemon hiện dừng; không start backend/model hoặc chạy inference mới trong lượt này.

`phone/pause-resume-21oct.json`: đúng APK cuối, dữ liệu Mock, camera EasyAR thật. Home2s rồi resume giữ PID29077, preview camera trở lại và native pot-01/pot-02 found sau resume. Không kiểm reconnect WebSocket vì đang Mock.

`phone/flow-session-21oct.json`: user thao tác chạm thật khi nhìn marker trên màn hình PC. Đã đọc video ở22s: modal world-space cho Cà chua2/thời lượng5s; 24s: sent; 25s: accepted, còn5s và hạt nước chỉ tại twin2; 26s: thông báo Dừng thành công, done/cooldown60s; 28s/32s:59s/55s. Xác nhận raycast thực trên điện thoại ở góc màn hình của lượt này. Hủy rồi mở lại do user xác nhận; chưa có instrumentation đếm command trong APK để chứng minh riêng Hủy không gửi gì. Chưa thử natural done hoặc ép timeout/no-ON-retry trên điện thoại; những nhánh đó vẫn chỉ có desktop regression đã nêu.

Video thật89,9824s,720×1576,45.560.565byte, SHAc0ecca6ea90344e6b1f13bc0fa5b040d182d3e409083fab6b36e083eb39b73f5, chỉ nằm raw ignored vì có môi trường màn hình/call bubble. Đây là video phần tracking/tưới, **chưa phải video toàn luồng chụp/chẩn đoán**. Hai panel có lúc chồng nhau do hai marker xếp sát trên màn hình; twin của panel phía trên có thể che một phần modal. Không dùng lượt này để nghiệm thu bố trí/góc/độ bám trên bản in8cm.

Video75s còn11s nghỉ, ON khóa;88s hết nghỉ, ON mở lại. User sau đó chủ động bỏ yêu cầu video toàn luồng, nên không quay thêm hoặc giữ video là DoD chưa đạt. Manager cập nhật điều phối/review theo yêu cầu trực tiếp này; task09 không tự sửa file manager sở hữu.

`phone/ar-flow-profile-21oct.json` và summary: opt-in recorder có sẵn trong APK cuối, warm10s/capture60,0048s,3.615 mẫu ở1280×2800; marker/panel/V3 xuất hiện trong lượt tưới và Android screenrecord chạy đồng thời. Nhịp callback hiển thị60,245fps, frame median16,656ms/p95=20,347ms/max25,566ms. Đây không phải camera FPS hoặc benchmark capture/HTTP diagnosis. Draw counter valid nhưng toàn0 nên unavailable; render-thread counter invalid. Triangles có giá trị khác0 và FrameTiming GPU có3.600 mẫu khác0; không suy draw calls từ số tam giác. Chưa dùng record này làm bằng chứng Unity heap/texture.

Đã thử attach Unity Profiler bằng Editor-only helper `unity/tools/Phase09PhoneProfiler.cs`, không build hoặc vào Play Mode. Bản đầu helper gọi API internal không public gây compile error; đã sửa rồi compile được. Lượt14:30:17–14:32:07UTC kết thúc `no_player_frames`, connection vẫn Editor, không có sample; màn hình điện thoại về sau đen nên foreground/awake không được giữ suốt probe. Manual adb tunnel theo [Unity6000.6](https://docs.unity.com/en-us/engine/6000.6/manual/platform-specific/android/developing/testing-and-debugging/profile-on-an-android-device) cũng trả EOF và đã gỡ. Không kết luận player hỏng Profiler hoặc có/không leak. `phone/unity-profiler-21oct.json` giữ kết quả thiếu mẫu; script tạm trong Assets và meta đã dọn, source helper giữ để audit. Không lấy memory log của Editor thay số đo Honor.

`phone/config-restoration-21oct.json`: app dừng trước khi khôi phục; original prefs map khớp toàn bộ backup trước lượt, Mock0, URL/key giữ nguyên, old app timestamps và installed SHA đọc lại không đổi. Lần ghi XML qua exec-out stdin thất bại đã được phục hồi bằng shell -T/run-as/tee với stdin private; chưa launch app khi XML chưa hợp lệ. File chuyển tạm đã xóa. Không clear app data, không hardware pump, không chạy backend/ML mới. APK/runtime/assets không sửa, không build/reinstall hoặc chạy lại suite đã pass.

**Bàn giao sau lượt phone21/10:** còn bản in8cm/30–80cm và10detect, lá thật/luồng kết quả và10latency, natural done/timeout-no-ON-retry trên Honor, Profiler heap/texture/WS/capture performance. Video toàn luồng đã được user bỏ khỏi yêu cầu. Không tự PASS09 hoặc mở10. Đã dừng server marker8099 và Editor probe; app để dừng, shared Unity/GPU/network/ADB trả manager. Task05/ML vẫn dừng.

## Cập nhật mới nhất21/10 — Docker, lá số, giảm rung, cây lớn và xoay

Theo user, đã start lại bốn container có sẵn db/mosquitto/model-server/api, healthy; không build/recreate/đổi release. API8002, baseline mnv3l-v1-20261016/dummy=false, Docker để chạy phục vụ user. Không start simulator hoặc hardware pump. Task05/ML upgrade/revision02 vẫn dừng; chỉ request chẩn đoán user chủ động từ điện thoại đi qua baseline. Evidence phone/docker-leaf-ready-21oct.json.

Trên **APKaf8fc7fa…**, user chụp lá số từ PC. JPEG512×512/36.560byte SHA442fd8ea223b69fa0815b2b70331b7c797a105e7b3a7c269880bafa1058412b5 đã xem sạch AR HUD/panel/twin/SDK debug, còn header/mouse từ ảnh nguồn. Lượt cuối plant-01 ea59063a-6c9c-43aa-b931-c3b6adf002f5 lúc15:03:23,644494UTC: tomato_early_blight/confidence0,6905801892/uncertain=false. JPEG khớp stored image sau đúng bước reencode JPEG95 có sẵn của backend; không gọi model thêm. Tổng bốn lượt user gồm ba confirmed early-blight và một uncertain septoria. phone/leaf-user-21oct.json giữ provenance. Đây là ảnh số/crop/transport/diagnosis, không phải lá thật, xác minh nhãn hoặc field accuracy; inference4,178ms không phải latency e2e/10samples.

User báo rung: camera-relative pose filter có adaptive half-life/deadband, SDK CenterMode Camera để tránh rebasing giữa hai marker. **APK8a748634706ae97dc216458a56ac01acc4ed10dfb95aa1725eacf4cc5e14b91b**, 78.584.760byte, build0lỗi172,7026675s, cài-r15:19:29UTC; installed hash/prefs toàn map/app cũ đều khớp. User báo “đã hết nhiều”, chưa có đo jitter định lượng. Evidence phone/jitter-install-21oct.json / jitter-user-observation-21oct.json. Phản hồi này thuộc8a, không phải layout mới.

User sau đó báo cây che Chụp lá/màu tối/không cập nhật, rồi yêu cầu cây lớn/vuốt xoay. Bản mới chia hai cột cây trái/bảng phải, fit V3 bounds cao16cm/rộng12cm trước view-scale theo frustum portrait, yaw được giữ qua pose updates. Có vùng drag riêng và dòng “Vuốt để xoay”; mất marker/capture khóa tương tác. Key/fill layer28 làm sáng cây, không sửa mesh/material nguồn. Panel mặc định18cm/offset12cm vẫn là kiểm metric gốc; runtime co cây/bảng đồng bộ để vừa khung nhìn. Chưa đo kích thước/độ bám trên bản in8cm.

AR mapper riêng cập nhật màu lá/đốm từ confirmed diagnosis trong24h dù sensor offline; severity chỉ dùng khi detail khớp plant/label/time. Các channel droop/curl/soil chưa biết giữ null, không suy héo/tuổi/health/tưới từ ảnh. Ảnh healthy không xóa stress do cảm biến đã biết. Uncertain/stale xóa dấu bệnh cũ, không bịa advice; backend offline vẫn giữ pose/làm xám theo controller. PlantTwinController thêm mapper tùy chọn; dashboard mặc định giữ nguyên. Không sửa API/schema/backend health/model release.

| Artifact mới hiện hành | Kết quả |
|---|---|
| APK | unity/SmartGardenAR/Builds/SmartGarden-v2-phase09.apk |
| SHA256 / bytes | 75cdd2445c8417c717835fe022ec20eaf1d5fcff59096a7c6127df7d14b8b13c / 78.590.637 |
| Build | Succeeded, 0lỗi,163,72976s; phase09-build.json |
| Inspection | ARM64/IL2CPP/signaturev2/min26/target36, không required ARCore; phase09-apk-inspection.json |
| Install | -r16:03:01UTC21/10; installed SHA khớp, toàn prefs map/app cũ nguyên; phone/presentation-install-21oct.json |
| Source | phase09-presentation-build-source-21oct.json đối chiếu lại không đổi trước cài |
| Phone | Main đã launch/thấy kết nối backend; ADB mất lại sau cài, đang chờ user kiểm AR/cây lớn/xoay |

APKaf8/8a và build/inspection tương ứng đã lưu riêng (Builds ignored, phase09-pre-jitter-* / phase09-jitter-*). install.json/lifecycle/profile/capture af8 giữ provenance cũ, không gán sang75cdd244.

Kiểm chứng: **112/112 EditMode PASS** phase09-presentation-editmode-21oct.xml trước chỉnh lớn/drag cuối; **19/19 Play PASS** phase09-presentation-before-large-playmode-21oct.xml gồm15Navigation+4TwinRuntime trước layout cuối; sau chỉnh lớn/drag chạy lại **15/15 Navigation PASS** phase09-presentation-playmode-21oct.xml. Bài mới kiểm raycast handle/drag45°/lost-marker lock, silhouette ngoài panel qua góc marker, disease→healthy→uncertain khi sensor offline. Không cộng các lượt lặp thành số test độc lập. Hai preview URP1080×1920 phase09-ar-layout-disease-21oct.png / phase09-ar-layout-healthy-21oct.png đã xem: cây lớn/sáng/không che nút, màu/đốm khác nhau; dữ liệu/pose synthetic, không thay camera/tracking/diagnosis native.

DoD bản in8cm/10detect/lá thật/10latency, native natural done và timeout-no-retry, Profiler heap/texture/WS/capture vẫn còn. Cần user kiểm bố cục/xoay mới; không lấy lifecycle/profile af8 hoặc phản hồi giảm rung8a làm bằng chứng75cdd244. Video toàn luồng đã bỏ, không quay thêm. Không tự PASS09/mở10, không stage/commit/push/merge. Không còn Unity build/test đang chạy; giữ Docker cho user, trả quyền Unity/GPU/ADB/probes sau lượt này.

### Yêu cầu tiếp theo — xoay360° và cụm nút sát đáy

User đã thử75cdd244 và báo “oke rồi á”, rồi yêu cầu xoay360° và kéo các nút gần chân màn hình. phone/presentation-user-observation-21oct.json giữ phản hồi đúng artifact; không có đo native định lượng. Drag đổi sang tích lũy góc liên tục0,9°/pixel, cả hai chiều và nhiều vòng qua nhiều swipe, không snap giới hạn±180°. Gợi ý đổi thành “Vuốt xoay360°”. Cụm Về khu vườn/Chụp ảnh lá/hướng dẫn chụp dùng bottom anchors trong SafeArea, thay tọa độY tính từ đỉnh1920 vốn để trống đáy trên Honor2800px. Footer cách safe bottom24UI units, shutter cách footer24units; không nằm dưới navigation gesture.

**15/15 Navigation PASS** phase09-footer-playmode-21oct.xml,16:08:28–16:08:59UTC/30,559s. Bài xoay kiểm90°→450°→−270°, quaternion tương ứng và lost-marker lock; bài HUD kiểm footer24units ở1080×1920 và1080×2362,5, khoảng cách shutter/footer24units,10scene cycles. Preview phase09-ar-hud.png được render lại và đã xem: nút gần đáy, không phải camera native. Không chạy lại EditMode/mapping không đổi. Source trước build ở phase09-footer-build-source-21oct.json; artifact75cdd244/build/inspection/manifest trước sửa được lưu riêng.

Bản footer **0cd8d7e9fa4fb27a8e407afc646103a9e7f115318268ff8cbddff04a19908572**,78.591.903byte, build Succeeded0lỗi116,5273943s và inspect đạt, đã cài-r16:12:31UTC. Installed hash/prefs toàn bộ/app cũ nguyên; source fingerprint khớp. Camera preview thật và footer gần đáy đã xem; phone/footer-install-21oct.json / footer-native-observation-21oct.json. User xác nhận “Đã ổn cả xoay và vị trí nút” nhưng ngay sau làm rõ muốn xoay3D chứ không chỉ trụcY; không coi phản hồi đó là nghiệm thu free3D. phone/footer-user-observation-21oct.json giữ đúng phạm vi.

### Làm rõ của user — xoay tự do3D

Đổi drag sang quaternion tích lũy trong mặt phẳng nhìn: ngang/dọc/chéo đều quay, có thể lật ngược và xem đỉnh/đáy. Quay quanh tâm bounds V3, không vòng quanh chân chậu; state rotation giữ qua tracking pose update. Tách cột cây0,19m từ tâm panel và fit frustum theo0,38m để tree sau khi nghiêng vẫn không đè nút. Chiều cao fit16cm không đổi; không sửa mapping disease/sensor, light hoặc footer đã được user duyệt. Gợi ý “Vuốt xoay3D”.

**15/15 Navigation PASS** phase09-free-rotation-playmode-21oct.xml,16:16:33–16:17:04UTC/30,807s: full horizontal/reverse turns, vertical/diagonal quaternion đúng, tâm cây không trôi, silhouette không ra màn hình/đè panel ở các orientation thử, lost lock và footer safe-bottom regression. Hai preview layout disease/healthy được render lại và đã xem ở orientation nghiêng3D; fixture/synthetic không phải diagnosis native. Source trước build: phase09-free-rotation-build-source-21oct.json. Không chạy lại EditMode không đổi; chờ artifact/install mới.

Bản3D **2a28fd5bf0e05b75a8481d213f18bb9fe5236cc57fa16f8bae5596eb24cf1c6d**,78.590.057byte, BuildReport Succeeded0lỗi140,8297424s; inspection ARM64/IL2CPP/signaturev2/min26/target36 đạt. phase09-build.json / phase09-apk-inspection.json hiện thuộc bản3D này. ADB mất lại khi preflight cài nên chưa cài/không chạm prefs hoặc force-stop; đã hỏi user nối lại giữ dây. Không gán camera/footer/userapproval0cd sang free3D chưa thử native. Bản0cd/build/inspection được lưu riêng phase09-footer-* và APK ignored.

**Kết quả sau nối lại:** đã cài-r bản3D lúc16:22:24,241926UTC; installed SHA khớp2a28fd5b…, toàn bộ prefs map/app cũ không đổi và source fingerprint khớp. phone/free-rotation-install-21oct.json. Camera thật mở lại và footer gần đáy đã xem; ảnh môi trường/call overlay chỉ ở raw ignored. User thử ngang/dọc/chéo trên marker màn hình và xác nhận **“Đúng kiểu xoay 3D rồi”**; phone/free-rotation-user-observation-21oct.json. Đây là kiểm chức năng/duyệt UI, không phải phép đo ổn định bản in8cm hoặc hiệu năng.

Không còn Unity build/test/probe đang chạy khi chốt; trả quyền shared Unity/GPU/ADB/probes cho manager, không nhắn chat khi chưa có quyền gửi riêng. Docker baseline bốn container để chạy theo user. Không hardware pump/ML upgrade/Phase10/commit/push/merge. Handoff và checkpoint mới nhất ưu tiên các đoạn lịch sử bên trên; source/evidence hiện hành ở phase09-source-snapshot.json, không gán số đo af8/8a/75/0cd sang2a28. DoD bản in8cm/10detect/lá thật/10latency/native natural done và timeout-no-retry/Profiler heap-texture-WS-capture vẫn còn; video toàn luồng đã bỏ.
