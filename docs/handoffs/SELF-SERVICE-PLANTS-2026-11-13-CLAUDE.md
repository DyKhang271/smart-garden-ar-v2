# Bàn giao: chuyển backend sang bản self-service và build APK (13/11/2026, phiên Claude)

Phạm vi: các bước còn lại theo [CHECKPOINT](SELF-SERVICE-PLANTS-2026-11-13-CHECKPOINT.md), [STATUS](SELF-SERVICE-PLANTS-2026-11-13-STATUS.md) và [quy trình nâng cấp](SELF-SERVICE-BACKEND-UPGRADE.md).
- User đã chọn "Hoàn tất quản lý cây + APK" và trả lời "Cho phép" cho việc chuyển DB.
- Không commit/push. Không cài điện thoại, không bơm ON. Không in secret.

## 1. Kết quả

| Hạng mục | Kết quả |
|---|---|
| Review bản sửa thứ tự lệnh bơm + backend tests | 238/238 PASS |
| Unity EditMode | 183/184 (1 lỗi môi trường, mục 3) |
| Unity PlayMode | 73/79 (5 lỗi + 1 skipped, mục 3) |
| Backup DB, restore sang DB mới, áp migration 003–005 | PASS: dữ liệu khớp từng bảng |
| Chuyển API đang chạy sang DB mới | **ĐÃ CHUYỂN**, health 200 |
| APK self-service mới | **BUILD PASS** sau khi user tự tắt Smart App Control (mục 4b) |
| Test native EasyAR chạy lại | EditMode 1/1; PlayMode 12/13, nhận diện khung giả lập `pot-03` FAIL (mục 4c) |

## 2. Chuyển DB (live)

- Stamp: `20261113154839`. Thư mục làm việc: `infra/backup/dumps/self-service-20261113154839/`, chứa:
  - `before.dump` và `before.sha256`
  - `before.toc`
  - `before.check`, `restored.check`, `migrated.check`
  - `verify.compose.yml`, `upgrade.vars`
  - `env.before-switch` (bản sao `.env` cũ, không commit)
- DB mới: `sg_candidate_20261113154839` (restore từ `smartgarden` rồi áp `003_self_service_plants`, `004_reading_receipt`, `005_pump_command_binding`).
  - `smartgarden` vẫn còn nguyên, không sửa.
- Dữ liệu sau migration khớp DB cũ:
  - 2 plants, 2 devices
  - 5866 readings, 115 alerts, 102 diagnoses
  - 131 pump_commands, 0 lệnh đang chờ (sent/accepted)
- `infra/.env`: chỉ đổi tên DB trong `DATABASE_URL` thành `sg_candidate_20261113154839`.
  - `POSTGRES_DB=smartgarden` giữ nguyên (biến này chỉ dùng lúc khởi tạo volume).
  - Script `infra/backup/database_target.sh` trả `sg_candidate_20261113154839 smartgarden`, nên `backup.sh` sao lưu DB đang dùng, còn `restore.sh` từ chối ghi đè cả hai DB này.
- API đang chạy:
  - Image build lúc 2026-11-13T15:52:55Z, có hai tag `smart-garden-ar-v2-api:latest` và `smart-garden-ar-v2-api:self-service-20261113154839`.
  - `AUTO_STOP_ENABLED=true`, `AUTO_WATER_ENABLED=false`.
- Đã kiểm qua loopback:
  - health 200
  - không gửi key → 401
  - `/plants` 200
  - `/devices/available` 200
  - history theo từng cây OK
  - marker PNG/PDF 200, PNG trùng byte với seed `backend/app/marker_assets/pot-0X.png`
- Chưa kiểm qua `192.168.137.1` vì lúc đó hotspot DyK đang tắt, nên ESP32 và điện thoại đều offline.

### Rollback (nếu bản mới có vấn đề)

```bash
cd smart-garden-ar-v2
cp infra/backup/dumps/self-service-20261113154839/env.before-switch infra/.env
docker tag smart-garden-ar-v2-api:recovered-20261113150438 smart-garden-ar-v2-api:latest
docker compose --env-file infra/.env -f infra/docker-compose.yml up -d --no-deps --no-build --wait api
```

- Image `recovered-20261113150438` được dựng lại từ rootfs của container cũ, vì image gốc đã mất trước phiên này.
- Dữ liệu ghi vào DB mới sau thời điểm chuyển sẽ không có trong `smartgarden`.

### Dọn sau khi đã ổn định (chưa làm, cần user đồng ý)

- DB thừa: `sg_candidate_20261113150438`, `sg_rollback_check_20261113150438`, `sg_selfserve_review`.
- Thư mục rỗng `infra/backup/dumps/self-service-20261113154824`, do lần chạy đầu bị lỗi để lại.
- Image `self-service-20261113150438`.

## 3. Unity tests

Evidence: `unity/evidence/selfserve-plants-20261113-claude-review/`.

**EditMode** (`EditMode.xml`): 183/184. Lỗi duy nhất là `SelfServiceNativeEligibilityTests.ExistingLicenseWindowsEligibilityWithoutChangingSettingsOrStartingCamera`. Nguyên nhân: `DllNotFoundException: EasyAR` (xem mục 4).

**PlayMode** (`PlayMode.xml`): 73 pass, 5 fail, 1 skipped.
- 3 bài `SelfServicePlantsRuntimeTests.Native*` (marker thứ 3, nhận diện 2 marker đơn sắc): cùng lỗi `DllNotFoundException: EasyAR`.
- `NetworkIntegrationTests.RealBackendRestWsFallbackRecoveryAndDispose`: cần chạy `verify_network.py` kèm key trong tiến trình test. Lỗi do môi trường, không phải sản phẩm.
- `FruitQualityRuntimeTests.ActualTakeCapturePreservesScreenPatchPixels...`: báo "Expected ≥512 but was 480". Nhiều khả năng do màn hình batchmode mặc định 640×480.
  - Lần chạy lại ở 1080×1920 bị dừng giữa chừng, nên **chưa xác nhận** (`PlayMode-fruit-1080.log`).
  - Lệnh chạy lại: `-runTests -testPlatform PlayMode -testFilter FruitQualityRuntimeTests -screen-width 1080 -screen-height 1920`.

## 4. APK lần đầu: BLOCKED bởi Smart App Control (đã gỡ chặn, xem 4b)

- Đã thêm wrapper `Phase09Build.BuildSelfServicePlants()`, ra file `Builds/SmartGarden-v2-self-service-20261113.apk` và evidence `unity/evidence/selfserve-plants-build-20261113/`.
- Batchmode dừng trước bước `BuildPlayer`:
  - `SenseLibrary.Variant` gọi native `easyar_Engine_variant`, và lệnh này ném `DllNotFoundException: EasyAR`.
  - Vì vậy `build.json` ghi `result: Blocked`, `androidLicenseMatches: false`. Kết quả này **không** có nghĩa license sai, mà là native không load được.
  - File license tạm `Phase09LocalLicense.txt` đã được dọn sạch, không có APK nào được tạo.
- Event log `Microsoft-Windows-CodeIntegrity/Operational` (ID 3033/3077) ghi rằng Unity.exe bị chặn load `Packages/com.easyar.sense/Runtime/Binding/LibFull/Windows/x64/EasyAR.dll` vì "did not meet the Enterprise signing level requirements".
- `VerifiedAndReputablePolicyState = 1`, tức Smart App Control đang ở chế độ chặn. Đây là cài đặt bảo mật của máy, agent không tự đổi.
- Kiểm tra license của SDK (BuildProcessor của EasyAR) cũng gọi native này, nên bỏ bước kiểm trong script cũng không giải quyết được. Không sửa SDK.

### Cần con người

Chọn một trong hai cách:

1. Build trên máy khác (không bật Smart App Control) với cùng repo và file license `resources/private/easyar-license-v2.txt`:
   ```
   Unity.exe -batchmode -nographics -quit -projectPath unity/SmartGardenAR -buildTarget Android -executeMethod SmartGarden.Editor.Phase09Build.BuildSelfServicePlants -logFile unity/evidence/selfserve-plants-build-20261113/unity-build.log
   ```
2. User tự tắt Smart App Control trong Windows Security → App & browser control → Smart App Control. Sau đó chạy lại lệnh trên và chạy lại 4 bài native test.
   - Lưu ý: trên nhiều bản Windows 11, tắt rồi thì không bật lại được nếu không cài lại Windows. Hãy đọc kỹ thông báo của Windows trước khi tắt.

Sau khi có APK, cần kiểm:
- size, SHA256
- package `com.smartgarden.ar.v2`
- chữ ký và chứng chỉ trùng APK 05/11 (SHA `8c230fd2…`)

Kiểm xong thì cài lên Honor.

## 4b. APK sau khi tắt Smart App Control

User tự tắt Smart App Control. Đã kiểm `VerifiedAndReputablePolicyState = 0` rồi build lại bằng `BuildSelfServicePlants`.

- `build.json`:
  - `result: Succeeded`, `errors: 0`, build mất 370 s
  - `androidLicenseMatches: true`, variant `community`
- File license tạm đã được dọn.
- APK: `unity/SmartGardenAR/Builds/SmartGarden-v2-self-service-20261113.apk`
  - Kích thước 123439875 byte
  - SHA256 `13979ac8bd7d367ccdde4d8eb742c0a38c250b63aa5e9d9f2dbdb3b81cfd6c9b`
- Package `com.smartgarden.ar.v2`:
  - versionCode 7, versionName 0.7.0 (giống bản 05/11)
  - minSdk 26, targetSdk 36
  - chỉ có `arm64-v8a`, build ở chế độ debuggable (Development)
- `apksigner verify`: chữ ký v2 hợp lệ.
  - Chứng chỉ `f434f3715fb5031df606cfb5abde40b1bbd5f10d841e09a774a8ba2d43f224e0`, trùng APK 05/11.
  - Vì vậy cài đè (`adb install -r`) sẽ giữ được dữ liệu.
- File nén: 712 mục, không mục nào lỗi CRC, có `lib/arm64-v8a/libEasyAR.so`.
- Code self-service (`ArchivedPlant`, `MarkerExport`, `PlantEdit`, `MarkerEntry`) có trong `global-metadata.dat` của APK mới và không có trong APK 05/11.
- APK 05/11 `8c230fd2…` được giữ nguyên.

## 4c. Chạy lại test native EasyAR (DLL đã nạp được)

Evidence: `*-native-afterSAC.{xml,log}` trong thư mục review.

- EditMode `SelfServiceNativeEligibilityTests`: 1/1 PASS.
- PlayMode `SelfServicePlantsRuntimeTests`: 12/13. Hai bài nạp/gỡ marker thứ 3 (bản thường và trắng đen) giờ đã PASS.
- **FAIL: `NativeRecognizesTwoMonochromeMarkerIdsFromSyntheticFrames`.**
  - Thông báo: "Tracked IDs for the synthetic pot-03 frame. Expected [pot-03], actual []".
  - Bài test ghép marker `pot-03` (380 px) vào khung RGB 720×540 dựng sẵn, chụp thẳng, không dùng camera. Thử 16 lần, mỗi lần chờ tối đa 3 s.
  - Đây là **lần đầu** thuật toán thật sự chạy: lượt 09/11 và lượt đầu 13/11 đều dừng ở bước nạp DLL.
  - Ảnh marker có rất nhiều đường nét. Log không có cảnh báo nào từ EasyAR hay license.
  - Chưa xác định lỗi nằm ở cách test dựng khung hình (desktop, ảnh dựng sẵn) hay ở khả năng nhận diện thật.
- **Hệ quả:** khả năng nhận diện marker mới (`pot-03` trở đi) **chưa được chứng minh**, kể cả trên máy tính. Phải in marker 8 cm và quét bằng Honor để kết luận.
  - Marker cũ `pot-01`/`pot-02` không thuộc bài test này.

## 4d. Điều tra bài nhận diện (14/11)

- **Lỗi của test, đã sửa:** `TargetStatus` của EasyAR 4003 chỉ có `NotTracking` và `Tracking`, không có `Tracked`.
  - Test so với chuỗi `"Tracked"` nên không bao giờ pass được. Đã đổi thành `"Tracking"` ở `SelfServicePlantsRuntimeTests.cs` (hàm `TrackedNativeNames`).
  - Code app không dùng chuỗi này (app dùng event của `ImageTargetController`), nên sản phẩm không bị ảnh hưởng.
- **Sau khi sửa, chạy 3 lần:** blank → `pot-03` nhận được → blank đều đạt. Nhưng `pot-04` không nhận được trong 16 khung, cả 3 lần đều vậy (`PlayMode-recognize-fix-{1,2,3}.xml`).
- **Hai test chẩn đoán tạm** (đã xoá, chỉ giữ evidence `marker-diag.txt`, `marker-diag2.txt` và log):
  - Ảnh `pot-03` 0/255 nhận được ngay từ khung đầu, nhưng ảnh `pot-03` 24/232 chạy ngay sau `start` thì không nhận được trong 30 khung.
  - Khi cho `pot-04` lên trước, cả `pot-04` lẫn `pot-03` sau đó đều không nhận được trong 60 khung.
  - Kết luận: trên desktop với khung tĩnh dựng sẵn, EasyAR phát hiện marker **không ổn định và phụ thuộc thứ tự**. Kết quả này không đủ để đánh giá chất lượng marker.
  - Kịch bản thứ hai (`pot-03` → `pot-04` 120 khung) báo lỗi khi khởi tạo EasyAR lần hai, chưa có số liệu.
- **Còn lại:** khả năng nhận diện `pot-04` vẫn chưa chứng minh. Hướng xử lý tiếp:
  - (a) làm khung có chuyển động hoặc phối cảnh và thêm khung chờ, hoặc
  - (b) bỏ yêu cầu nhận `pot-04` trên desktop và kiểm bằng marker in quét trên Honor.

## 5. Còn lại (vật lý)

- Cài APK lên Honor, kiểm thêm/xóa cây bằng Android picker.
- In marker mới (8 cm) và kiểm tracking.
- Bật hotspot DyK (2.4 GHz), kiểm ESP32 và app qua `192.168.137.1:8002`.

## 6. File đã sửa trong phiên này

- `infra/.env` (không commit)
- `unity/SmartGardenAR/Assets/_Project/Editor/AR/Phase09Build.cs`: thêm wrapper `BuildSelfServicePlants`
- `unity/SmartGardenAR/Builds/SmartGarden-v2-self-service-20261113.apk` (mới)
- Ngoài repo: user tự tắt Windows Smart App Control (không bật lại được nếu không cài lại Windows)
- Thư mục mới:
  - `unity/evidence/selfserve-plants-20261113-claude-review/`
  - `unity/evidence/selfserve-plants-build-20261113/`
  - `infra/backup/dumps/self-service-20261113154839/` (không commit)
- File này
