# Sửa đồng bộ trạng thái Unity — 24/10/2026

## Phạm vi và trạng thái

Implementation bằng `gpt-6.1-sol/high`, theo yêu cầu rà và sửa lỗi tái hiện được, `99-bugfix.md` và `docs/reviews/PROJECT-2026-10-22-ui-review.md`. Snapshot nền HEAD vẫn là `c6008f5` cùng các thay đổi chưa commit có trước phiên. Đây là bàn giao nguồn để review độc lập; không kết luận toàn bộ phase/dự án PASS.

| Finding | Thay đổi | Kiểm chứng |
|---|---|---|
| UI22-1: REST cũ ghi đè WS/diagnosis | `GardenStore.BeginRefresh()` chụp revision và thứ tự request trước GET. Snapshot cũ không hồi quy reading/health/status mới; request cũ hơn snapshot đã áp dụng không phục hồi ID đã xóa. GET mới sau device event vẫn cập nhật online/offline khi timestamp reading bằng nhau. Lịch sử diagnosis merge theo ID, sắp thời gian giảm dần và giữ tối đa 5; summary không hồi quy khi event/history đến sai thứ tự. Chart series cũng chặn GET hoàn tất sai thứ tự. | Repro trước sửa 3 FAIL; regression sau sửa PASS, gồm device freshness, removed IDs, diagnosis và chart out of order. |
| UI22-2: xóa cây giữ watering trên twin | Thay toàn bộ dictionary trước khi phát event cho cả ID bị xóa và ID còn lại; xóa cache detail/alerts của cây bị xóa. Controller đang bind nhận trạng thái thiếu dữ liệu, watering false và greyed. | Repro trước sửa FAIL; regression target và Navigation/Twin PASS. |
| UI22-3: banner cảnh báo đã giải quyết không tự cập nhật | Session tự GET alerts đang mở cho các cây hiện có, nghỉ 5 giây giữa các lượt; timeout 10 giây mỗi GET, không đổi contract. GET alerts giữ AlertEvent phát sinh sau khi request bắt đầu và bỏ response cũ hơn response đã áp dụng. Kiểm cancellation sau await, không áp dụng kết quả đã hủy. | Root repro backend: DB resolved, không resolution event. Test client tự clear alert sau lượt poll tiếp theo, giữ concurrent event, bỏ late GET và canceled late completion đều PASS. |
| MQTT publish không rõ kết quả | `MQTT_UNAVAILABLE` giữ ON uncertain như `NETWORK`/`INVALID_RESPONSE`. `DEVICE_OFFLINE`, `VALIDATION`, `UNAUTHORIZED` vẫn là lỗi xác định. Request bị cancel giải phóng pending nhưng giữ uncertain cho ON; không tự retry. | Repro MQTT trước sửa FAIL; 6 error cases và pending cancellation PASS; RequestCount=1. |
| UI22-4: portrait preview chọn sai group | Chọn GameViewSizes group đang active, tái sử dụng fixed 1080×1920 có sẵn. Kiểm `targetSize` sau repaint, thử tối đa 30 Editor callbacks; chỉ log READY khi kích thước thực đúng. | GPU EditMode active group Android, actual 1080×1920, gọi hai lần count=18 không tăng. |
| Evidence của test ghi đè lịch sử | Hai suite PlayMode dùng chung `TestEvidence.PathFor()`, mặc định tạo `unity/evidence/test-runs/<UTC-GUID>/`, hoặc thư mục do `SG_TEST_EVIDENCE_DIR` chỉ định. Chỉ đổi đường dẫn, giữ nguyên mọi assertions. | Rerun 19/19 PASS; 10 hash lịch sử trước/sau giống nhau, outputs mới nằm riêng. |

Không thay thiết kế UI, cảnh báo TMP ellipsis không bị gán thành lỗi thị giác. Sáu PNG/JSON audit 1080×1920, 1440×2960, 480×800 trước sửa vẫn nằm trong `docs/reviews/evidence/ui-audit-2026-10-22/`; kiểm logic/GPU này không thay nghiệm thu notch, bàn phím hay điện thoại.

## Kết quả chạy thực

Unity `6000.6.0f1`, trên cùng project local, chạy tuần tự và đã thoát Editor trước bàn giao:

- Trước sửa do reviewer độc lập: `unity/evidence/ui-state-repair-20261024/before-deferred.xml`: 6 tests, 5 FAIL / 1 PASS. Bản log cũng đã giữ tại cùng thư mục.
- Sau sửa lần đầu: `editmode-initial.xml`: 130/130 PASS.
- Lượt thử preview với `-nographics`: `editmode-nographics-preview.xml`: 131 PASS / 1 FAIL. Không có graphic device nên GameView không thể kiểm target size đúng; giữ nguyên evidence thất bại.
- Snapshot cuối, GPU EditMode: `editmode.xml`: **132/132 PASS**, 0 skip, 7.709 giây; suite UI regression có 19 cases. Log có `UI_REPAIR_PREVIEW_VERIFIED group=Android actual=1080x1920 count=18` và READY đúng kích thước, không còn cảnh báo verify sớm.
- GPU PlayMode filter `SmartGarden.PlayModeTests.NavigationRenderingTests;SmartGarden.PlayModeTests.TwinRuntimeTests`: `navigation-twin.xml`: **19/19 PASS** (15 Navigation + 4 Twin), 97.194 giây. Dữ liệu mock và endpoint loopback cố tình không khả dụng; không kiểm mạng thật hay gửi lệnh bơm thật.
- Sau sửa output paths, cùng filter GPU PlayMode: `navigation-twin-isolated.xml`: **19/19 PASS**, 0 skip, 94.655 giây. Đã đặt `SG_TEST_EVIDENCE_DIR` tới `unity/evidence/ui-state-repair-20261024/isolated-test-output/`; có 12 PNG/JSON mới ở đó. `historical-before-rerun.json` và `historical-after-rerun.json` chứng minh 8 file phase08 cùng 2 layout PNG phase09 không đổi qua lượt này.
- `git diff --check` cho implementation và hai test suite sạch. Các dòng licensing/account từ Unity không được coi là lỗi app.

Lệnh test: Unity.exe `-batchmode -projectPath <repo>/unity/SmartGardenAR -runTests -testPlatform EditMode -testResults <evidence>/editmode.xml -logFile <evidence>/editmode.log`; PlayMode thêm filter như trên. Preview/GPU test cần chạy có graphics, không dùng `-nographics`.

## Snapshot nguồn

- `unity/evidence/ui-state-repair-20261024/source-sha256.json`: hash riêng 4 implementation files, regression test, hai PlayMode suites và helper output mới.
- `project-source-sha256.json`: **748 files** lấy từ `git ls-files --cached --others --exclude-standard -- unity/SmartGardenAR`; bao gồm test/helper mới và các `.meta` chưa tracked. SHA-256 của manifest cuối: `d41d4cca84091b5391406f3157d3b5caf200b86c6219655c55b4f9604897d721`. Đã tạo sau Editor thoát nên không lẫn InitTestScene tạm.
- Snapshot trước sửa test output giữ tại `project-source-before-output-repair-sha256.json` (746 files, manifest SHA `4e315f9511f9870ddc37e9d2700582324483bd4aa37f5014e047c5b0f7b4c7f1`). Bốn implementation files và EditMode regression không đổi giữa hai snapshot.
- SDK/license bị ignore giữ theo cấu hình hiện tại, không đưa secret vào manifest nội dung.
- Helper audit tạm `UiAuditCapture20261022.cs` và `.meta` đã copy giữ nguyên byte tại `.utmp/ui-review-20261024/retained-audit-helper/`, rồi bỏ đúng hai file đó khỏi Assets trước lượt EditMode cuối.

## Lưu ý về evidence do test ghi file

Các test Navigation/Twin cũ ghi PNG/JSON vào đường dẫn evidence lịch sử. Outputs của lượt này đã giữ riêng tại `unity/evidence/ui-state-repair-20261024/` và `phase08-generated/`.

Tám file phase08 vốn clean trước phiên đã khôi phục lại nội dung HEAD/local LFS, git status phase08 sạch. Hai file `phase09-ar-layout-disease-21oct.png` và `phase09-ar-layout-healthy-21oct.png` vốn **đã dirty trước phiên** bị test ghi lại trước khi phát hiện side effect. Root đã khôi phục hai LFS object cache mới nhất trước 24/10: `e7155ae4…` / `b544d01f…`, khớp thời gian run Navigation ngày 22/10. Không có pre-run hash nên **không tuyên bố đây là xác minh đúng từng byte worktree trước phiên**. Provenance và hash outputs 24/10 đã giữ tại `historical-image-provenance.json`; outputs mới cũng giữ riêng. Lượt 19 tests sau sửa đường dẫn chứng minh 10 file lịch sử không bị ghi lại.

## APK sau gate review độc lập

Root đã nhận kiểm độc lập GPU EditMode **132/132 PASS**, 0 skip, 7.503 giây, cùng 748 source hashes, 8 focused hashes và 10 historical hashes không đổi; sau đó mới cho phép một lượt Android build. Không gọi `SceneBuilder.BuildScenes`.

- APK mới: `unity/SmartGardenAR/Builds/SmartGarden-v2-ui-state-24oct.apk`, **79.105.699 byte**, SHA-256 `4ad6439a97204652192976a857181f38b7b5928dfb35846a2273254454f9ee53`.
- `SmartGarden.Editor.Phase09Build.Build`: **Succeeded, 0 errors, exit 0**, 292.7365517 giây. Native EasyAR preflight `licenseConfigured=true`, `androidLicenseMatches=true`, package `com.smartgarden.ar.v2`, SDK variant community.
- `build.json`, `apk-inspection.json`, `apk-signature.txt`, `apk-manifest.txt`, `apk-badging.txt`, `build-process-exitcode.txt` và `build.log` ở thư mục evidence của phiên. SDK aapt/apksigner xác minh package đúng, chỉ ARM64, IL2CPP, min SDK 26/target 36, signature v2 hợp lệ, portrait, Internet permission, không bắt buộc ARCore và không có phone-state/legacy-storage permission.
- Đây là Development APK: debuggable và cleartext cho cấu hình development hiện có. `phone_tested_by_this_tool=false`, `phone_evidence=null`; chưa cài hay nghiệm thu artifact này trên Honor.
- Đã backup byte toàn bộ 748 source files và 3 outputs legacy tại `.utmp/ui-state-build-20261024/` trước build. Sau copy APK mới, đã restore **đúng byte** APK phase09 `2a28fd5b…`, `phase09-build.json`, `phase09-apk-inspection.json`. APK phase10 `6e60d70f…` không đổi.
- Unity tự đổi newline sang LF của `Assets/UniversalRenderPipelineGlobalSettings.asset`; hash generated đúng với phép đổi CRLF→LF trên bản backup, đã restore byte gốc. `build-preservation-check.json`: **748/748 source hashes khớp**, 3 legacy hashes khớp, APK phase10 khớp, resource license tạm và `.meta` đều không còn. Manifest nguồn cuối vẫn SHA `d41d4cca84091b5391406f3157d3b5caf200b86c6219655c55b4f9604897d721`.
- `build-secret-log-audit.json`: build/aapt/manifest/signature logs không chứa full value hoặc prefix đã kiểm của hai license EasyAR local và API key cấu hình. Không in giá trị bí mật.
- Root cũng kiểm độc lập SHA/bytes/ARM64 của APK mới và SHA/bytes của APK `6e60d70f` cũ. Editor và compiler đã thoát; trả quyền Unity/GPU, không chạy build/test tiếp sau lượt đã đạt này.

## Giới hạn và bước kế

- Source đã qua gate review độc lập và APK local đã build/inspect. Chưa cài/chạy APK mới trên Honor; giữ APK `6e60d70f` và lịch sử phase09.
- Poll alerts cập nhật khoảng 5 giây khi GET nhanh; với hai cây, một lượt tối đa khoảng 25 giây nếu hai request chạm timeout 10 giây, chưa tính scheduling. Khi API lỗi, giữ cảnh báo cuối cùng đến một GET thành công; không suy diễn resolved từ telemetry.
- Chưa kiểm server/WS thật, Honor/notch/keyboard, tracking/crop/relay hay phần cứng. Không đổi REST/MQTT/WS schema/topic, không restart Docker/services/network, không flash/serial/ADB command/real ON.
- Task05, ML upgrade/revision02, training/inference/probes và heartbeat vẫn dừng. Không commit/stage/reset/prune/push; các patch backend/infra và manager docs có trước giữ nguyên.
- Root quản lý nghiệm thu theo `90-review.md`; không tự nghiệm thu toàn bộ các phase từ kết quả source/build này.
