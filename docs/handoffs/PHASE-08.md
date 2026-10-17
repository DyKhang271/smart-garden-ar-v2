# Handoff — Phase08: Digital twin V3

- Agent: Codex; ngày18/10/2026; repo smart-garden-ar-v2, branch hiện có task/04-backend-api.
- Commit triển khai và bằng chứng PC: **f1e32f5**. Bản ghi này bổ sung định danh sau commit; không đổi implementation/APK.
- Trạng thái: phần PC đã triển khai/build; **chờ đo Honor theo lựa chọn trực tiếp của user18/10 “Để sau, hoàn tất phần PC trước”**. Chưa đạt toàn bộ DoD08, chưa mở09. Manager giữ TASKS/task-threads/review.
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
| Android08 |Succeeded,0errors,26,780s lượt cuối;59.978.577byte, SHA eba164d2…; build.json và apk-inspection.json riêng08|
| APK inspection |Chữ kýv2/ARM64/IL2CPP/min26/target36/debuggable/Internet/devHTTP đạt; không ARCoreRequired hoặc phone-state/legacy-storage permissions|
| Asset audit |50 fixtures nguyên byte, không thiếu/orphan/trùng GUID; asset-audit.json|
| Honor FPS/drawcalls/CPU/GPU |CHƯA ĐO, user để sau; không dùng Editor/thông số mesh để thay|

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

APK08 ở `unity/SmartGardenAR/Builds/SmartGarden-v2-phase08.apk`, **59.978.577 byte**, SHA256 **eba164d24dec8e191e0b1d7cb6c0e9534ee7065d343fb45732bb8ee23e317548**. Lượt build đầu408,38s; sau sửa đốm cuối, build incremental26,780s/0errors. Inspection hiện tại khớp APK cuối. Không ghi đè bằng chứng/APK07; không lấy bằng chứng Honor07 áp cho08. Chưa cài APK08 lên Honor.

Profiler opt-in development marker `Application.persistentDataPath/phase08-profile.request`: warmup10s, đo60s, frame delta thực, ProfilerRecorder Main/Render Thread và DrawCalls/Triangles; FrameTimingManager GPUms (0=không khả dụng). Cần đo trên Honor, đối chiếu SHA APK installed và báo rõ thời lượng/build/counter khả dụng. Công cụ summarize_twin_profile.py tính meanFPS/p95/min1s/slowestframe, không suy đoán từ Editor. Bài đo Vườn2cây/Detail1cây và cách tiếp tục ở `unity/CHECKPOINT-08.md`.

## 4. Chạy lại

Build Scenes tạo prefab/rig Main và giữ Bootstrap/Main/AR là3scene sản phẩm. Play Bootstrap mặc định cấu hình runtime hiện có. Bật mô phỏng trong Settings trước kiểm tưới; chọnplant02, đợi khoảng19s, xác nhận tưới5s. Không gửi pump live. `SmartGarden.Editor.Phase08Build.Build` tạo APK riêng. `python unity/tools/inspect_apk.py --phase 08` kiểm manifest/hash.

## 5. CONTRACT CHANGE

Không có. PlantSummary không có advice: controller lấy diagnosis chi tiết từ GardenStore. Không thêm tuổi/giai đoạn, không suy severity từ confidence.

## 6. Cần phần cứng

APK và bài đo đã sẵn sàng. Đã kiểm ADB không có thiết bị; user chọn để Honor sau và hoàn tất PC trước. Không nhắc cắm lặp hoặc tự coi đó là nghiệm thu. Cần user tiếp tục kiểm máy để đo **FPS>=30/drawcalls/CPU/GPU** và quan sát APK cuối. Chưa có phép đo phone08, chưa hoàn tất DoD/FPS.

Giữ app/data, chỉ install-r com.smartgarden.ar.v2, không uninstall/clear. Không chạm app cũ/ảnh cuộc gọi/thông báo cá nhân; chưa tạo ảnh phone08. PNG phone thô nếu có ở lượt sau phải giữ local ignored, không chỉnh sửa/commit. Không có dịch vụ/proxy mới hoặc lệnh bơm thật trong08.

## 7. Giới hạn và phần tiếp

N1/N2 giữ nguyên: PlantDoc24/68=35,29%, threshold0,6chưa đạt mục tiêu, confidence chưa hiệu chuẩn. Hình đốm không chứng minh chẩn đoán chính xác; không thuốc/tựbơm.03hardwareDEFERRED. LOD phân cụm dựa hình học nguồn, cần đánh giá với marker thực ở09. PlayerPrefsMVP chưa mã hóa từ07. Chưa làm tracking/camera09, không merge/push/deploy/report/PPT/13.

Working tree đã dirty trước08: docs quản lý/reviews/maintenance, packages embedded cleanup, scenes và evidence07. Commit08 chỉ chọn nguồn/artifact08 và Main được tạo lại cho twin. Không stage Bootstrap/AR, Packages, .gitignore, file quản lý, evidence07 hoặc MLcandidate. Main được tạo lại từ SceneBuilder trên cấu hình sau cleanup; GUID các script/asset giữ nguyên. Khi checkout/review cần giữ phần embedded SDK cleanup local chưa commit, không khôi phục phụ thuộc đường dẫn cũ. `phase08/source-snapshot.json` gắn SHA APK với108source/generated input thực tế; đã đối chiếu lại sau test, không trôi nguồn. Không có Unity/build process còn chạy sau kiểm. Đã bỏ4file scene/meta tạm từ2lượt test bị ngắt.

LOD hiện dùng đốm dạng tam giác nhỏ trích mặt lá để giảm chi phí; đó là hình minh họa giản lược, cần kiểm kích thước marker khi09 và đo chi phí thực trên Honor. Không tuyên bố hình bệnh mô phỏng chính xác bệnh thật.
