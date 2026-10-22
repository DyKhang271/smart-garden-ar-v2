# Checkpoint Phase 09 — lịch sử và mốc chốt

**Mốc hiện hành: phần “Kết nối lại Honor21/10” ở cuối tệp và docs/handoffs/PHASE-09.md. Các đoạn blocked/đang build/chưa tracking bên dưới là lịch sử, không phải trạng thái hiện tại. Task05/ML giữ dừng theo chỉ đạo21/10.**

Ngày: 18/10/2026  
Repo: smart-garden-ar-v2  
Branch đang checkout: task/04-backend-api  
HEAD tại lúc nhận task: 4f6705f3386282069411594a51bda7406ccda629  
Phase 08: reviewer độc lập kết luận PASS WITH NOTES, R11 đóng ở snapshot trên. Xem docs/reviews/PHASE-08-review.md, mục “Kết luận cuối sau R11”.  
Phase 09: manager.current_phase=9; task phase 09 đã đăng ký active trong task-threads.json. Mục tiêu là EasyAR image tracking pot-01/pot-02 trên Honor, không ARCore/AR Foundation.

## Môi trường đã quan sát

- Unity 6000.6.0f1 (revision f7f8ed4d1e24), URP 17.6.0, Input System 1.20.0, uGUI 2.6.0.
- EasyAR embedded local package 4003.2.0+5332.a9f798278 tại Packages/com.easyar.sense.
- Honor Magic 7 Pro PTP-AN10, Android 17, ADB serial AN6B024B07001307, trạng thái authorized.
- Package com.smartgarden.ar.v2 đang foreground. Không gửi lệnh bơm, không đọc/ghi credential.
- Scene Assets/_Project/Scenes/AR.unity tại baseline: chưa fingerprint ở checkpoint này; vẫn là scene hiện có trong dirty working tree.

## Hợp đồng và giới hạn

- Marker map: pot-01/pot-02 tương ứng plant-01/plant-02, tra qua GardenStore; không thay schema.
- Chẩn đoán đi qua IGardenApi.Diagnose/Backend API; giới hạn N1/N2 giữ nguyên. Nếu uncertain, không hiện advice.
- Pump ON chỉ mock/dry-run; cần confirm, tối đa 30 giây, cooldown 60 giây, không retry ON sau timeout; OFF bypass cooldown; auto-water remains off. Không kích hoạt relay/bơm thật.
- Dispose mọi CPU image/buffer/texture/HTTP request; tracking loss và offline phải hiển thị rõ.
- Không lưu debug ảnh/credential vào Git. Không stage/commit/push/merge. Manager phụ trách file điều phối và review độc lập.

## Working tree khi bắt đầu

Working tree đã dirty trước Phase 09. Có thay đổi ngoài Unity: .gitignore, AGENTS.md, TASKS.md, task-threads.json, maintenance/review docs, ML experiments và evidence; trong Unity có scene/package/asset/evidence đã sửa từ các phase trước. Không reset hoặc ghi đè các thay đổi này. git status/diff tại thời điểm bắt đầu được lưu trong log lượt giao task.

task-threads.json ban đầu còn bản ghi phase 08 cũ (R11 mở, phase 09 queued); sau đó manager cập nhật trạng thái chính thức: phase 08 final PASS WITH NOTES, next_phase_allowed=true, phase 09 active. Không tự cập nhật metadata điều phối trong task implementation.

## Trạng thái ban đầu

Chưa có triển khai Phase 09 trong lượt này. Honor đang mở app v2. Checkpoint này ghi nhận đầu vào trước khi bắt đầu code; handoff PHASE-09.md sẽ chứa kết quả cuối khi triển khai xong.

## Tiếp tục triển khai — 18/10/2026

- Đã thêm runtime EasyAR image tracking hai target, URP camera background feature, marker PNG, panel AR, capture crop/JPEG, luồng chẩn đoán và tưới chỉ Mock. Các thay đổi vẫn nằm trong working tree, chưa stage/commit.
- App đã chấp nhận cấu hình `gpt-6.1-sol/high` cho chat09 theo `model_override_dispatch` trong task-threads.json; không tự đổi fallback.
- Lần launch Unity ban đầu trả `-1073741502`, không có log/XML mới. Không có bằng chứng đủ để quy lỗi cho source hoặc khẳng định nguyên nhân OS. Lần chạy sau bằng editor thực `C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe`, không dùng `-quit` cho test runner, đã tạo báo cáo thật.
- Báo cáo mới `evidence/phase09-editmode-current.xml` ghi 5/5 crop tests PASS lúc 06:18:04 UTC; báo cáo 3/3 cũ chỉ áp dụng source trước khi thêm hai ca square crop.
- Navigation run đầu phát hiện reinitialize EasyAR với license rỗng và async Start của view đã bị hủy; đã sửa, đang chạy lại. Không đánh dấu test cũ hoặc run lỗi là PASS.
- EasyAR Settings của v2 có `LicenseKey` rỗng; chưa có license Android hợp lệ cho package v2 để kiểm tracking/build. Không ghi key vào checkpoint/handoff.
- ADB từng nhận Honor authorized ở đầu task; kiểm tra lại sau đó trả danh sách thiết bị rỗng. Không có cài APK09, không có thao tác bơm thật.
- Handoff cuối sẽ ghi đúng source/evidence hiện hành và các DoD trên máy thật còn bị chặn; chưa mở Phase10.

## Trạng thái cuối21/10 — xoay tự do3D đã cài và user duyệt

**Sau đó user yêu cầu lưu các mục thực tế và chuyển Task10.** Backlog bền vững ở docs/handoffs/PHASE-09-PHYSICAL-CHECKLIST.md, DEFERRED/chưa kiểm, không giả PASS. Được phép chuyển10 theo chỉ đạo trực tiếp này dù09 chưa đủ DoD vật lý; giữ review và bằng chứng còn thiếu minh bạch. Không sửa file điều phối của manager; bàn giao chat10 hiện có sau khi chốt source snapshot. Các câu “không mở10” phía dưới là lịch sử trước chỉ đạo mới. ML05 vẫn dừng; không hardwarepump/flash.

APK2a28fd5bf0e05b75a8481d213f18bb9fe5236cc57fa16f8bae5596eb24cf1c6d/78.590.057byte, build Succeeded0lỗi140,8297424s, inspection đạt, cài-r/verified Honor16:22:24UTC; prefs toàn map/app cũ/source fingerprint nguyên. Camera preview thật mở lại. User đã duyệt cây lớn/sáng/nút không bị che và footer sát đáy, rồi làm rõ muốn3D; bản cuối dùng quaternion xoay ngang/dọc/chéo quanh tâm V3, không giới hạntrụcY, không trôi tâm/đè nút qua orientation thử. User xác nhận “Đúng kiểu xoay 3D rồi”.

15/15Navigation cuối PASS phase09-free-rotation-playmode-21oct.xml,30,807s; gồm3D/pivot/layout/lostlock/footer1080×1920 và1080×2362,5/10HUDcycles. Hai preview render lại đã xem. Mapping/112EditMode trước đó không đổi; không chạy lại không cần thiết. Evidence free-rotation-build-source-21oct.json/free-rotation-install-21oct.json/free-rotation-user-observation-21oct.json. Không chuyển camera/capture/profile af8 hoặc user giảm rung8a sang bản cuối. Bản75 và0cd cùng build/inspection lưu riêng.

Chốt sửa UI theo user, chưa tự PASS09/mở10; DoD bản in8cm/lá thật/10latency/native pump natural done-timeout/Profiler còn thiếu, video đã bỏ. Không còn Unity/build/test/probe; trả quyền tài nguyên shared cho manager, Docker bốn container baseline để chạy theo user. ML upgrade/revision02 vẫn dừng, không pump thật/commit/push/merge. Handoff PHASE-09.md/source snapshot hiện hành có provenance.

## Trạng thái trước đó21/10 — cây lớn, sáng và vuốt xoayY

APK75cdd2445c8417c717835fe022ec20eaf1d5fcff59096a7c6127df7d14b8b13c/78.590.637byte đã build Succeeded0lỗi163,72976s, inspect đạt và cài-r Honor16:03UTC. Installed hash/prefs toàn map/app cũ khớp; source fingerprint trước build không đổi. Cây V3 fit bounds16cm/12cm trước view-scale, nằm trái bảng, đèn riêng AR, vuốt ngang xoayY và khóa chạm khi mấtmarker. AR mapper cập nhật màu/đốm từ recent confirmed diagnosis khi sensor offline, giữ channel pose chưa biết/null; không suy héo/tuổi/health từ ảnh. Dashboard mapper mặc định không đổi.

112EditMode PASS trước chỉnh layout/drag cuối;19Play trước layout cuối;15Navigation hiện tại PASS gồm drag/raycast/lostlock/layout/diagnosis. Hai preview URP1080×1920 đã xem; synthetic không thay native proof. Đã launch Main thấy kết nối backend; ADB mất lại sau install nên user đang kiểm tab AR/cây lớn/xoay. Không gán profile/capture/lifecycle af8 hoặc phản hồi giảm rung8a sang75cdd244.

Baseline Docker db/mosquitto/model-server/api đã start theo user và để chạy, model release cũ không đổi; ML upgrade/revision02 vẫn dừng. Bốn diagnosis user chụp lá số trên PC thuộc APKaf8, không phải lá thật/accuracy. APK8a đã cài15:19UTC, user báo giảm rung nhiều. Handoff PHASE-09.md và phone/*21oct.json ghi provenance. Không tựPASS09/mở10; video toàn luồng đã bỏ, DoD vật lý/latency/Profiler còn thiếu. Không stage/commit/push/merge.

## Checkpoint bàn giao — 18/10/2026, sau kiểm chứng cuối

- Sửa mô tả blocker ở trên: license **không bị mất**. Manager chỉ ra file đã bảo toàn tại `../resources/private/easyar-license.txt`; đã đọc local-only và kiểm native SDK với Android/package `com.smartgarden.ar.v2`/variant `community`. `licenseConfigured=true`, `androidLicenseMatches=false`. File là một dòng không label/whitespace nội bộ. Cần license khớp tham số v2; không biết chi tiết binding nào sai chỉ từ bool của SDK.
- `unity/evidence/phase09-build.json` ghi BLOCKED đúng kết quả trên. Không gọi BuildPipeline, không có APK09, không cài đè app. Key của tracked EasyAR Settings vẫn rỗng và validation vẫn bật. Resource build riêng được local-exclude; không có resource key còn tồn tại sau preflight bị chặn.
- Final verification: 103/103 EditMode; 11/11 navigation PlayMode; sau hook private-license/clear-store, 1/1 HUD lifecycle pass với 10 vòng scene lúc 06:31:06–06:31:11 UTC. Ảnh fallback URP 1080×1920 đã render và xem; không đại diện camera/tracking thực.
- Hai marker cuối là hình học bất quy tắc, 1024×1024, metadata 325,12 DPI để cạnh in mặc định 8 cm. Hash cuối trong MARKERS.md và evidence/phase09-markers.json. Chưa có thử nhận diện thật.
- Source AR có panel/capture/diagnosis/pump Mock, dọn event/buffer/session, fallback camera, xử lý snapshot rỗng khi rebind store; không thay contract. Những nhánh cần SDK tracking thật vẫn chưa nghiệm thu do license/thiết bị.
- Handoff cuối: `docs/handoffs/PHASE-09.md`. Source/evidence snapshot: `unity/evidence/phase09-source-snapshot.json`. Giữ Phase09 BLOCKED, chưa đủ PASS hoặc mở Phase10; chờ license hợp lệ và review/kiểm chứng tiếp.

## Cập nhật kết nối sau bàn giao — 18/10/2026

Người dùng báo đã cắm điện thoại. Kiểm tra ADB mới nhận lại Honor PTP-AN10 authorized (`device`); đã lưu `evidence/phase09-phone-preflight.json`, chỉ đọc thông tin thiết bị/package. Không cài app, không gửi lệnh bơm. Blocker kết nối đã gỡ; blocker license còn nguyên vì file private không thay đổi. Không chạy lại Unity/test/build khi source và license chưa đổi.

## Điều tra và gỡ blocker license — 18/10/2026

- Theo quyền điều tra/sửa mới từ người dùng, đã kiểm matrix native trước/sau initialize: key cũ khớp Android `com.smartgarden.ar`, không khớp Android `com.smartgarden.ar.v2`; Windows khớp cả hai. Đây là bằng chứng package binding, không phải suy đoán từ một bool. Native schema 21320620 khớp wrapper; sáu file SDK chính khớp hash nguồn được giữ. Evidence: `phase09-license-audit.json`, `phase09-sdk-version-audit.json`.
- Cổng EasyAR ban đầu yêu cầu đăng nhập. Người dùng đã đăng nhập; đã tạo riêng license **4.x Personal, phí $0**, tên Smart Garden AR v2, Package Name Android `com.smartgarden.ar.v2`, không tạo SpatialMap database. License cũ không sửa/xóa. Ảnh overview không chứa key: `evidence/phase09-license-created.png`.
- Key mới chỉ lưu ngoài repo tại `../resources/private/easyar-license-v2.txt`. Build helper ưu tiên file v2 và giữ fallback cũ để phát hiện binding sai rõ ràng. Không in key hay chép vào tracked settings.
- Build Android09 đã đi qua native preflight và bước tạo resource private rồi vào BuildPipeline/IL2CPP. Đang chờ BuildReport/kiểm APK; JSON build cuối và handoff sẽ cập nhật sau khi hoàn tất. Honor vẫn authorized. Chưa có actuation bơm thật.

## Tiếp tục19/10 — build và camera Honor thật

- Build18/10 đã bị ngắt; trước khi tiếp tục đã kiểm không còn editor/build process. Resource private còn sót được kiểm khớp key v2 rồi dọn; build helper có recovery chỉ với resource đúng nội dung, không xóa file không liên quan.
- Build19/10 đầu Succeeded, 0 lỗi, 140,55 giây. APK SHA `6747ca63cfcca684aa8f21622f967bb5d6cde9ed98e5b9fb6da60a9ca185190d`; inspection manifest/chữ ký/ARM64/IL2CPP đạt. Đã cài `-r`, đọc lại installed APK khớp SHA và đối chiếu timestamp app cũ không đổi. Provenance của artifact đầu hiện lưu tại `evidence/phase09/phone/initial-install.json`; install.json được dành cho artifact cuối.
- Camera thật đã mở với EasyAR Android4.11; session Running và nguồn2560×1440/30fps theo SDK overlay. Đây là cấu hình, không phải phép đo render FPS. Chưa thấy marker trong khung camera; user xác nhận chưa có bản in. Screenshot môi trường giữ riêng trong thư mục raw được ignore; observation không có ảnh cá nhân ở `evidence/phase09/phone/initial-camera-observation.json`.
- Phát hiện SDK dump che hướng dẫn và Main loading overlay che camera. Đã tắt riêng continuous dump, giữ diagnostics/validation và developer switch; AR không chạy refresh Main khi mở, vẫn tải detail theo marker. Thêm log session/target load/tracking và dùng lại bộ đo opt-in TwinPerformanceCapture trong AR. Regression HUD10vòng1/1 PASS ở `phase09-phone-fixes-playmode.xml`.
- Đang build artifact sau sửa UI; bằng chứng camera/installed hash phía trên chỉ thuộc artifact đầu. ADB đã mất kết nối sau quan sát đầu. Chưa gửi bơm, chưa đổi PlayerPrefs live. Tracking/capture/chẩn đoán/world-space pump/latency/phone lifecycle/Profiler/video còn chờ; không mở10 hoặc tự nghiệm thu09.

## Chốt bàn giao19/10 — sau camera/tracking/capture thật

- **APK hiện hành đã build/cài:** `af8fc7fad5525090bcac2f88fd716ae4900f11c6076f8e9c44556145e5c11387`, 78.584.892byte, BuildReport Succeeded/0lỗi/78,6575764s. Installed SHA đọc lại từ Honor khớp; install -r giữ dữ liệu, app cũ nguyên timestamp. Xem phase09-build.json, phase09-apk-inspection.json và phase09/phone/install.json. Không dùng Building hoặc kết quả artifact cũ làm PASS cho bản này.
- Hai marker đã có TargetFound từ camera thật khi nhìn ảnh trên PC. Sau phát hiện panel quá nhỏ, đã bù scale target EasyAR để con theo mét; panel rộng0,18m/offset0,12m có chữ đọc được. Regression world-space1/1 PASS tại05:00UTC19/10; ảnh phase09-ar-world-panel.png. User vẫn chưa có bản in8cm; screen marker không phải phép đo30–80cm hoặc độ ổn định bản in.
- Sửa nhóm capture controls bị nằm ngoài màn hình; regression portrait/HUD10vòng1/1 PASS tại05:08UTC19/10. Ảnh phase09-ar-hud.png hiện là preview bố cục capture controls, không phải camera/tracking.
- JPEG thực đã được lấy và xem. Bản8393e639… có SDK developer UI chen vào crop; bản cuối thay lối debug8tap bằng file opt-in phase09-diagnostics.request, giữ validation/watermark và ẩn diagnostics trong lúc chụp. Bản cuối chụp sạch HUD/panel/twin/debug, 512×512,49.375byte, SHA `554a7421b84301ebe622b877624ba31c6838cff7b4a3182f0487d255885e9769`, exec-out khớp hash file trên máy, chữ/marker đúng hướng. Đọc binary bằng shell cat từng làm hỏng dữ liệu; không dùng bản đọc lỗi làm evidence.
- Capture cuối đã đi qua backend thật. Hai diagnosis plant-01 lúc05:18:02/05:18:57UTC có uncertain=true, confidence0,3553/0,3683, model release mnv3l-v1-20261016. Đây là ảnh marker trên PC, không phải lá; chỉ chứng minh crop/transport và hai lần uncertain, không chứng minh field/OOD hoặc10latency. Xem clean-capture-backend-observation.json; giữ N1/N2.
- Lượt lifecycle cuối đã kết thúc trước khi resume chốt:10vòng AR/Main, cùngPID13636, PSS555.381→528.603KiB. Không tăng đơn điệu trong lượt này nhưng Android PSS/RSS không thay Unity Profiler heap/texture. lifecycle.json thuộc đúng APK cuối. Không chạy lại bài đã đạt khi nguồn không đổi.
- Profile60s/3.615frame,60,25fps,framep95=19,37ms và pause/resume trước đó thuộc APK7eb25e7f…, không có marker/panel. Draw counter toàn0 coi unavailable. Đã giữ provenance riêng trong ar-empty-profile*.json và pre-metric-lifecycle.json, không gán sang APK cuối.
- Cấu hình đã khôi phục: Mock0, URL/key giữ nguyên, Honor TestHealth thành công; config-restoration.json. Không hardware pump. Có trạng thái done/cooldown trong lượt user thử Mock nhưng chưa đủ nghiệm thu toàn chuỗi tưới AR trên artifact cuối.
- Dịch vụ đã mở cho kiểm tra: Docker Desktop/db/broker/api/model-server và simulator esp32-02, không ESP32 thật; không đổi source backend/model/contract. Các screenshot/JPEG/prefs cá nhân ở raw được ignore, không snapshot hoặc commit. License/API key audit kiểm giá trị đầy đủ và64byte đầu/cuối; resource key tạm không còn.
- Handoff hiện hành: docs/handoffs/PHASE-09.md. Source/evidence SHA cuối ở evidence/phase09-source-snapshot.json; handoff ghi SHA các source/evidence chính. Không stage/commit/push/merge, không sửa file điều phối/review của manager.
- **DoD còn thiếu:** bản in8cm/10detect30–80cm và độ bám/góc/chạm, lá thật và disease/healthy/uncertain đủ luồng/advice,10latency e2e, chuỗi pump Mock đủ trạng thái, pause/resume bản cuối, Profiler khi tracking/capture, video60–90s. Không tự PASS09 hoặc mở10.
- **Trả manager quyền shared probes/GPU/Unity/network/ADB khi chốt.** Không còn Unity/build/lifecycle process của task09 tại lúc kiểm chốt; không tự chạy lại. Marker preview HTML vẫn có trong Unity; không còn server8099 của task09. Manager review độc lập và quyết định quyền ML smoke trong lúc09 chờ bản in. Không hỏi user lại đăng nhập/cắm/marker khi chưa có thay đổi.
- Đối chiếu ảnh portal lúc chốt: phase09-license-created.png chỉ chứa phần danh sách license cũ, hàng v2 nằm ngoài khung. Không dùng ảnh đó làm proof hàng v2; license v2 được kiểm bằng native preflight/build và runtime camera trên Honor, không mở lại portal hoặc yêu cầu đăng nhập.

## Tiếp tục và chốt21/10 — không có ADB, bổ sung kiểm Mock AR desktop

- Đọc lại AGENTS/TASKS/task-threads, prompt09/contract và review09 cuối. Reviewer đã kiểm103EditMode/12Navigation và68SHA; không chạy lại các bài đó. Giữ Task05/ML/driver/revision02 dừng, không giao subagent, không mở10.
- Preflight: không có Unity/build process trước lượt; ADB rỗng; APK local vẫn af8fc7fad5525090bcac2f88fd716ae4900f11c6076f8e9c44556145e5c11387. Không giả máy còn nối, không hỏi lặp USB/login/bản in, không thay config/key hoặc chạy backend/model. Evidence: phase09-resume-21oct-preflight.json.
- Chỉ thêm test desktop ArPumpButtonsCompleteMockCycleAndStopUncertainWithoutOnRetry vào NavigationRenderingTests.cs; runtime/assets/APK không thay. Đã chạy riêng1/1 PASS lúc12:44:47–12:44:52UTC21/10,5,385s; phase09-ar-pump-desktop-21oct.xml/json. Không rebuild/install.
- Test gọi listener nút AR, dùng MockGardenApi và V3 twin thật; SDK controller disabled, tracking synthetic. Kiểm cancel, confirmation world-space, sent/accepted/countdown, hiệu ứng nước đúng cây, timeout/no-ON-retry, OFF, natural done/cooldown, config guard và store/cooldown qua scene. Không coi là chạm/raycast/tracking/camera/phone proof. Kỳ vọng cooldown sau timeout/OFF được sửa theo bound bảo thủ của store07, không sửa runtime để ép kết quả; natural done vẫn58–60s.
- Rà source capture/disposal/cancellation và HTTP request abort/dispose không thấy regression cụ thể cần đổi runtime. Không dùng rà source làm Unity/native memory proof. Pause/resume exactAPK, Profiler phone, full Mock AR bằng chạm thật/video và DoD bản in/lá/latency vẫn thiếu vì điều kiện chưa có.
- Snapshot19/10 được lưu riêng trước khi cập nhật source/evidenceSHA mới; handoff ghi rõ một test mới, không gán13/13 hoặc phone PASS. Chỉ sửa source test/tài liệu/evidence thuộc09, bảo toàn dirty quản lý/ML.
- Trả manager shared probes/GPU/Unity/network/ADB khi chốt; Unity test đã kết thúc, không giữ worker độc quyền. Task05/ML vẫn dừng; không tự PASS09 hoặc mở10.

## Kết nối lại Honor21/10 —14:20 đến14:41UTC

ADB authorized; installed APK đọc lại khớp af8fc7fa… ở đầu/cuối lượt, không build/reinstall. Camera Home2s→resume giữPID29077, native nhận lại cả hai marker trên PC. Chạm thật theo user: confirm5s, sent→accepted/đếm5s/hạt nước, OFF→done/cooldown60→11s→ON mở lại. Hủy user báo đã thử; chưa có command-count instrumentation. Video raw89,9824s là phần tracking/pump, không phải toàn luồng. Phone natural done/timeout-no-retry còn thiếu, không gán desktop test sang máy thật.

Profile đúng APK cuối, warm10s/60,0048s/3.615frames, hai marker/panel/V3 trong lượt Mock+screenrecord:60,245fps, frame median16,656ms/p95=20,347ms. Draw0 unavailable, render-thread invalid; không suy heap/texture/no-leak. Editor-only Profiler probe compile sau sửa API internal, nhưng110s không nhận player frames (connection Editor); display về sau đen, không giữ foreground suốt probe. Temporary script/meta và adb tunnel đã dọn; giữ source helper và kết quả no_player_frames để audit. Không chạy thêm ML/backend/inference.

JPEG cuối device là ảnh lá trên PC từ19/10,512×512/48.056byte, không có AR UI, khác JPEG đã đối chiếu diagnosis trước đó. Không suy diagnosis mới21/10 từ câu trả lời cũ. Docker daemon đang dừng.

**Yêu cầu trực tiếp mới của user: “video toàn luồng không cần quay đâu”. Bỏ video toàn luồng khỏi điều kiện nghiệm thu, không hỏi/quay thêm; manager cập nhật registry/review.** Các mốc video thiếu phía trên là lịch sử trước yêu cầu này. Giữ DoD vật lý/latency/Profiler còn thiếu như handoff; không tự PASS09 hoặc mở10.

Original prefs đã khôi phục/đối chiếu toàn bộ map với backup, Mock0/URL/key nguyên, old app timestamps và APK SHA không đổi. App để dừng, không clear data. Ghi stdin exec-out không chuyển XML đã phục hồi qua shell -T/run-as/tee trước khi launch; private temp file đã dọn. Không hardware pump. Đã dừng Editor/server8099; trả Unity/GPU/network/ADB cho manager. Evidence mới trong unity/evidence/phase09/phone/*21oct.json; raw ảnh/video/prefs/log ignored. Handoff PHASE-09.md có phạm vi/provenance chi tiết; Task05/ML tiếp tục dừng.
