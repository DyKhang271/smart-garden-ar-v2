# Handoff — Phase08: Digital twin V3

- Agent: Codex; ngày18/10/2026; repo smart-garden-ar-v2, branch hiện có task/04-backend-api.
- Commit triển khai và bằng chứng PC: **f1e32f5**. Bản ghi này bổ sung định danh sau commit; không đổi implementation/APK.
- Trạng thái: **PC đã review PASS; evidence Honor đã bàn giao, R11 còn mở**. PC review tại f1e32f5/09b1277; APK instrumentation7e09edef được đo riêng và reviewer đã tự tính lại raw. Không tự đổi verdict hoặc mở09; manager giữ TASKS/task-threads/review. Chốt bàn giao, không thao tác thêm điện thoại hoặc yêu cầu cắm máy trong lượt này.
- Đầu vào đã đọc: AGENTS/TASKS/task-threads, prompt08, contracts, ADR001/002/003, handoff/review07 PASS WITH NOTES414833c/APKd8186bb8. Giữ thiết kế đã duyệt growthrev02/conditionrev03.

## 1. Triển khai

Mapper thuần dùng health/components từ API, nullable từng kênh. Không tính health, không suy tuổi/growth. Controller được chuyển từ nguồn TomatoTwinController V3: pivot gắn cành, MPB cache, nội suy1,5s, pose/color/soil đóng băng ngay khi offline/unknown và xám hóa80%. Subscription lọc plant_id, gắn lại store khi đổi dịch vụ, unsubscribe khi hủy. Severity chỉ dùng advice chi tiết đúngplant_id/label/created_at; thiếu/uncertain/healthy không gán bệnh.

Hai cây có hai RT/camera riêng, detail chọn đúng cây; kéo xoay/pinchzoom giới hạn. Settings ngừng render twin. Đèn đêm trang trí. ParticleSystem nước theo telemetry known/online, không kích relay. Debug chạm3lần tiêu đề chỉ development, nhãn DEBUG rõ và Về dữ liệu thật; override không ghi store/API.

Dashboard dùng19cành/219.100tam giác V3. Prefab LOD dùng chính nguồn34.604tam giác, tách thành11pivot giữ nguyên mọi tọa độ/face. Không cây primitive. LOD không chứa camera/light/UI; API09 ở unity/TWIN_MAPPING.md. Spots/LOD/controller nguồn33file kiểm nguyên byte; provenance-phase08.json giữ hash archive/import. Controller nguồn được giữ dạng text, bản sửa nằm Scripts/Twin/PlantTwinController.cs.

Mock02 bắt đầu ẩm55, giảm2điểm mỗi2s xuống25, khi mockpump đang accepted tăng14điểm/2s tới68. Health chọn snapshot fixture đã soạn, không tính từ sensor trên client. Đây là timeline tổng hợp minh họa, không mô phỏng vật lý/sinh học hay phần cứng.

## 2. Kiểm chứng đã có

| Mục | Kết quả/bằng chứng |
|---|---|
| EditMode |98/98PASS; unity/evidence/phase08-editmode.xml (79ca cũ+19mapper)|
| Mapper riêng |19/19PASS; phase08-mapper.xml|
| PlayMode |11/11 PASS ở lượt cuối logic/viewport/dashboard spots (84,819s), unity/evidence/phase08-playmode.xml; visual riêng1/1 PASS (35,219s) sau chỉnh hướng đốm LOD, phase08-visual.xml|
| Mock02 thực tế qua event/controller |Dry droop khoảng0,58→0,0036 sau tưới5s; particles start/stop, soil>40, plant01pump không đổi; phase08/mock-cycle.json|
| Contract |20schemas/50valid/15invalid/8vectors,0failures. Không đổi contract|
| Source |provenance-phase08.json:33file nguồn nguyên byte; splitLOD giữ34.604face|
| Preview |4 trạng thái dashboard +3 trạng thái LOD, render Unity URP thật với2đèn/MSAA4; đã tự xem ảnh cuối tại unity/evidence/phase08/twin-*.png; preview-manifest.json giữ SHA. Không phải ảnh phone|
| Android08 |Succeeded,0errors,212,735s lượt instrumentation cuối;78.520.923byte, SHA7e09edef…; build.json và apk-inspection.json riêng08|
| APK inspection |Chữ kýv2/ARM64/IL2CPP/min26/target36/debuggable/Internet/devHTTP đạt; không ARCoreRequired hoặc phone-state/legacy-storage permissions|
| Asset audit |50 fixtures nguyên byte, không thiếu/orphan/trùng GUID; asset-audit.json|
| Honor FPS/drawcalls/CPU/GPU |Đã đo2lượt60s sau warmup10s trên đúng installedSHA7e09edef; mỗi khung đều>30FPS; bảng chi tiết ở mục6, phone/*-summary.json và JSON.gz gốc|
| Honor UI/mock |Đã tự thao tác hai cây/detail, drag, hai ngón pinch, triple-title DEBUG/return, AR-return, mock25%→tưới5s→49%/xanh; OFF riêng/cooldown không mở xác nhận ON mới. Raw ảnh local ignored, manifest giữSHA|

Lệnh đã chạy với Editor6000.6.0f1:

```
Unity -batchmode -projectPath unity/SmartGardenAR -runTests -testPlatform EditMode -testResults unity/evidence/phase08-editmode.xml
Unity -batchmode ... -runTests -testPlatform PlayMode -testFilter SmartGarden.PlayModeTests.TwinRuntimeTests;SmartGarden.PlayModeTests.NavigationRenderingTests -testResults unity/evidence/phase08-playmode.xml
backend/.venv/Scripts/python unity/tools/split_v3_lod.py
backend/.venv/Scripts/python scripts/validate_contracts.py
backend/.venv/Scripts/python unity/tools/audit_twin_assets.py
backend/.venv/Scripts/python unity/tools/inspect_apk.py --phase 08
Unity -batchmode ... -executeMethod SmartGarden.Editor.Phase08Build.Build -quit
```

Một lượt test harness lỗi trùng tên scene, một lượt độc lập bị unload scene của test runner/WaitForEndOfFrame trong batch: đã sửa setup/capture dùng scene riêng và yieldnull. Không tính lượt đó là sản phẩm PASS. XML cuối là nguồn kết quả.

## 3. Phiên bản và artifact

Unity6000.6.0f1/f7f8ed4d1e24; URP17.6.0; InputSystem1.20.0; uGUI2.6.0; Newtonsoft3.2.2; TestFramework1.8.0. EasyAR wrapper4003.2.0+5332.a9f798278 embedded SDK nguồn; binary4.11.0.12415-960954aa1. Không ARCore. Android ARM64/IL2CPP/min26/target36, developmentHTTP theo cấu hình07.

APK08 hiện tại ở `unity/SmartGardenAR/Builds/SmartGarden-v2-phase08.apk`, **78.520.923 byte**, SHA256 **7e09edefb110c08633150a436e6ecc05bb307c1853a5fb19e06434f6a5169677**. Build212,735s/0errors, đã install-r và đối chiếu SHA APK đã cài. Chỉ đổi bộ thu thập profiler opt-in; không đổi mapper/gameplay/pump/model/contract. Scene/prefab tái tạo từ cùng builder. Reviewer PC đã tự chạy98/11 trước sửa instrumentation; không gán lần đó thành kiểm lại code profiler, code mới đã compile/build và chạy thực trên Honor.

Artifact PC cũ eba164d2/59.978.577byte giữ riêng tại Builds/SmartGarden-v2-phase08-eba164d2.apk (ignored) và phone/initial-eba164d2-*; lượt đo Garden đầu chỉ dùng chẩn đoán counterlegacy trả0. Không trộn ảnh/đo cũ vào artifact mới; không ghi đè bằng chứng/APK07.

Profiler opt-in development marker `Application.persistentDataPath/phase08-profile.request`: warmup10s, đo60s, frame delta thực, ProfilerRecorder Main/Render Thread và DrawCalls/Triangles; FrameTimingManager GPUms (0=không khả dụng). Cần đo trên Honor, đối chiếu SHA APK installed và báo rõ thời lượng/build/counter khả dụng. Công cụ summarize_twin_profile.py tính meanFPS/p95/min1s/slowestframe, không suy đoán từ Editor. Bài đo Vườn2cây/Detail1cây và cách tiếp tục ở `unity/CHECKPOINT-08.md`.

## 4. Chạy lại

Build Scenes tạo prefab/rig Main và giữ Bootstrap/Main/AR là3scene sản phẩm. Play Bootstrap mặc định cấu hình runtime hiện có. Bật mô phỏng trong Settings trước kiểm tưới; chọnplant02, đợi khoảng19s, xác nhận tưới5s. Không gửi pump live. `SmartGarden.Editor.Phase08Build.Build` tạo APK riêng. `python unity/tools/inspect_apk.py --phase 08` kiểm manifest/hash.

## 5. CONTRACT CHANGE

Không có. PlantSummary không có advice: controller lấy diagnosis chi tiết từ GardenStore. Không thêm tuổi/giai đoạn, không suy severity từ confidence.

## 6. Honor18/10 — kết quả và trạng thái trả máy

Honor Magic7Pro PTP-AN10, Android17/API37, ARM64, Adreno830/Vulkan,1280×2800. Development build, không Deep Profiling; USB powered, pin100%, battery sensor37,0°C ở đầu cả2lượt. Mỗi lượt khởi động app, marker opt-in, warmup10s rồi capture60s, app foreground. Screenshot warmup trước cửa sổ đo; không drag/pinch/pump/probes trong60s đo. fps lấy khoảng cách callback bằng Time.realtimeSinceStartupAsDouble, không lấy timestep engine đã được làm mượt. Cả2lượt dùng SHA7e09edef ở trên.

| Số đo thật | Vườn2cây | Detailplant02/1camera |
|---|---:|---:|
| Số mẫu / thời lượng |3616 /60,016150s|3615 /60,016171s|
| FPS trung bình |60,250|60,234|
| FPS thấp nhất cửa sổ1s đầy đủ |60,131|59,145|
| Frame p95 / chậm nhất (ms) |17,419 /19,950|17,308 /25,931|
| FPS khung chậm nhất |50,125|38,564|
| Frame>33,333ms / cửa sổ1s<30FPS |0 /0|0 /0|
| CPU main FrameTiming median/p95 (ms) |6,431 /7,403|5,015 /6,163|
| CPU main ProfilerRecorder median/p95 (ms, gồm wait) |16,592 /17,435|16,583 /17,334|
| CPU render FrameTiming median/p95 (ms) |0,663 /0,954|0,671 /0,783|
| GPU median/p95/max (ms) |7,207 /7,535 /9,530|7,548 /7,811 /9,645|
| Standard Draw Calls Count median/p95/max |354 /354 /354|178 /178 /178|
| Null Geometry Draw Calls Count |1|1|
| SetPass Calls Count |62|34|
| Triangles Count |435.051|219.231|

Counter `Draw Calls Count` legacy trả0 dù hợp lệ: **không** dùng0 để kết luận không có draw. Sửa bộ đo enumerate GetAvailable/GetDescription và giữ tên chính xác. Có `Standard Draw Calls Count`354/178 và `Null Geometry Draw Calls Count`1; các nhóm SRP/BRG/indirect/instanced được ghi riêng,0 trong lượt này. Không suy từ mesh. Native metadata unit của các counter mới làUndefined, tên/giá trị/valid được giữ nguyên. `Render Thread` ProfilerRecorder không khả dụng (valid=false); CPU render ở bảng lấy từ FrameTimingManager, không giả làm recorder đó. GPU>0 có3608/3597mẫu; timing/counter0 ở các mẫu đầu không được tính median/p95, FPS wall-clock vẫn dùng mọi frame. Tham khảo API và cách phân biệt counter: [Unity6000.6 Rendering Profiler](https://docs.unity3d.com/6000.6/Documentation/Manual/ProfilerRendering.html).

Evidence ở `unity/evidence/phase08/phone/`: preflight.json (installedSHA, appcũtimestamps giữ nguyên), garden/detail-context.json, garden/detail-summary.json, profile-archive-manifest.json, capture*.json.gz lossless (JSONSHA gốc), local-capture-manifest.json, runtime-summary.json. Ảnh thô ở phone/raw local ignored, đã tự xem, không chỉnh sửa hoặc commit. Không log/export key. Hai lượt này chưa phải đo release build, AR tracking hoặc LOD trên marker.

UI trên đúng7e09edef: ảnh14dry,15drag,16/17pinch bằng hai pointer MotionEvent thật (shell app_process, không cài APKhelper),18triple-title panel,19DEBUG ép hình tươi trong khi số liệu vẫn25%/63,20về dữ liệu mẫu rũ và bỏ nhãnDEBUG,21AR→Vườn đủ model. Mock được xác minhPlayerPrefs=1 trước pump:23xác nhận5s,24nước chỉplant02/plant01vẫn55%,25plant02ẩm49%/xanh/hết nước,26nghỉ57s,27tapOFF không lỗi,28tapON khi nghỉ không mở modal mới. Không gửi pump live hoặc kiểm relay thật;03hardwareDEFERRED.

Kết thúc đã trả mockOFF như lúc nhận máy, so sánh URL/key trong bộ nhớ bằng nhau (không lưu giá trị vào evidence), không uninstall/clear/appcũ thay đổi. Đã xóa marker/profile/gesturejar của probe trên máy, không ADBforward/reverse hoặc proxy mới, Unity/build/profiler đã dừng. App để Vườn với origin LAN cũ192.168.1.5:8002 đang không kết nối; **không tuyên bố kiểm LAN08 đạt**. Đã restart sau đổi mode; ảnh32 chỉ ghi startup, chưa xác minh UI sau khi load. Không dùng restart làm bằng chứng sửa lỗi. Chờ reviewer đánh giá artifact mới và phone evidence, không tựPASS hoặc mở09.

## 7. Giới hạn và phần tiếp

N1/N2 giữ nguyên: PlantDoc24/68=35,29%, threshold0,6chưa đạt mục tiêu, confidence chưa hiệu chuẩn. Hình đốm không chứng minh chẩn đoán chính xác; không thuốc/tựbơm.03hardwareDEFERRED. LOD phân cụm dựa hình học nguồn, cần đánh giá với marker thực ở09. PlayerPrefsMVP chưa mã hóa từ07. Chưa làm tracking/camera09, không merge/push/deploy/report/PPT/13.

Working tree đã dirty trước08: docs quản lý/reviews/maintenance, packages embedded cleanup, scenes và evidence07. Commit08 chỉ chọn nguồn/artifact08 và Main được tạo lại cho twin. Không stage Bootstrap/AR, Packages, .gitignore, file quản lý, evidence07 hoặc MLcandidate. Main được tạo lại từ SceneBuilder trên cấu hình sau cleanup; GUID các script/asset giữ nguyên. Khi checkout/review cần giữ phần embedded SDK cleanup local chưa commit, không khôi phục phụ thuộc đường dẫn cũ. `phase08/source-snapshot.json` gắn SHA APK với108source/generated input thực tế; đã đối chiếu lại sau test, không trôi nguồn. Không có Unity/build process còn chạy sau kiểm. Đã bỏ4file scene/meta tạm từ2lượt test bị ngắt.

LOD hiện dùng đốm dạng tam giác nhỏ trích mặt lá để giảm chi phí; đó là hình minh họa giản lược, cần kiểm kích thước marker khi09 và đo chi phí thực trên Honor. Không tuyên bố hình bệnh mô phỏng chính xác bệnh thật.

**R11 — MAJOR, reviewer đã ghi nhận và giao manager điều phối UI07:** quan sát thực khi đổi Mock→Live trong lúc API không khả dụng: GardenAppView.Render bỏ qua card khi store mới không có plants, nên card còn text55%/25% và nhãn mẫu cũ dù headerMất kết nối và twin đã xám/giữ pose đúng. Đã restart nhưng chưa có capture sau startup xác minh text được xóa. Đây là luồng trình bày empty-store kế thừa07, đã ghi runtime-summary/local ảnh31 để reviewer phân loại và điều phối sửa; không coi các con số đó là telemetry thật hoặc che bằng kết quả FPS. Không tự sửa ngoài mapper/rig/profiler08 trong lượt này.

Chốt bàn giao:108SHA nguồn/APK khớp;3archive gzip lossless khớpSHA;2summary cuối tái tạo đúng từ raw. Không chạy lại Unity tests/build hoặc gọi ADB trong lượt chốt. Shared Unity/build/ADB/profiler/network đã trả cho manager điều phối; chưa mở09. R11 được theo dõi tại docs/reviews/PHASE-08-review.md, không tự sửa UI07 trong commit08.
