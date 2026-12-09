# Field Lens AR — bàn giao 03/11/2026

Source và preview Unity đã ổn định để manager review độc lập. Chưa có duyệt mỹ thuật từ user, chưa build APK mới. Giữ bảng lớn, cây vừa, palette Field Lens của brief02Nov. Toàn bộ dirty/untracked đầu vào được kế thừa; không stage/commit/push/reset.

## Phạm vi và source

Đã đọc AGENTS/TASKS/task-threads, contracts, AR-REDESIGN-2026-11-02, prompt99 và skill ui/ui-ugui (kèm scrollview reference)/frontend-design/design-critique. Không chạy bệnh/ML revision02, không sửa detector, model assets hoặc Packages. Các sửa header100chars, scrim hướng dẫn, footer Save/Hủy cố định và AssertHit topmost helper đã có ở r5; lượt này kiểm lại, không làm lại.

Chỉ hai file source thay đổi so với đầu lượt03Nov, có SHA trước/sau trong `unity/evidence/fruit-count-20261030/field-lens-20261103/source-delta.json`:

- `Assets/_Project/Scripts/AR/ArGardenRuntime.Panels.cs`: vô hiệu Outline cũ bị nhân alpha0.04, thêm viền sáng4canvasunit với nền petrol12canvasunit không bắt raycast; RectTransform dùng tính crop giữ nguyên logic. Màn1600 giảm cạnh khung theo vùng trống sau camera feedback (feedback kết thúc296, crop từ320), tránh viền đè chữ. Reflow ngay khi chuỗi `leafCaptureGuide.text` đổi thay vì đợi throttle0.25s.
- `Assets/_Project/Tests/PlayMode/FieldLensPreviewTests.cs`: bỏ assertion STOP `hits.Any`, dùng kết quả đầu tiên do `EventSystem.RaycastAll` sắp thứ tự. Thêm capture/kiểm màn1600 cho các state, tên100chars/selector không đè, geometry crop/hint/caption, pixel viền trên nền trắng, hướng dẫn đầy đủ ngay khi mở trong cooldown, Save/Hủy/STOP ở trên cùng. Không gọi Save/Accept cho plant01/02.

Snapshot đầy đủ code runtime/editor/tests và tài nguyên nhỏ liên quan: `unity/evidence/fruit-count-20261030/field-lens-20261103/source-after/` (332files). Danh sách SHA/byte: `source-after.json`; toàn bộ `_Project` assets (bao gồm model không thay) có hash trong `project-assets-after.json`. Snapshot không nhân bản ONNX44MB hoặc font atlas lớn; hash có trong manifest, dirty-current font được backup nguyên byte riêng.

## Tái hiện và kiểm chứng tác giả

Evidence root: `unity/evidence/fruit-count-20261030/field-lens-20261103/`.

| Lượt | Kết quả | Ý nghĩa |
|---|---:|---|
| baseline.xml |1/1PASS|Source r5 kế thừa đạt scenario cũ|
| repro-framing.xml |1/1PASS|Lỗi caption không xuất hiện khi timing đã vượt cooldown; giữ bằng chứng, không gọi đây là reproFAIL|
| repro-framing-throttle.xml |0/1FAIL|Mở framing trong cooldown: required147.1px, actual96px, caption bị ellipsis|
| preview-r1.xml |1/1PASS|Sửa caption/viền; mở rộng screenshot và pixel proof. Visual1600 phát hiện crop còn chạm feedback|
| regression.xml |13/13PASS|Trước sửa geometry1600 cuối; giữ như checkpoint|
| final.xml |13/13PASS,18.242s|Sau sửa geometry1600 và assertion không chồng; đây là lượt source cuối|

Một test `FieldLensHealthyPreviewKeepsToolsVisibleAndStopOutsideScrollingContent` gồm nhiều bước/screenshot; không gọi31PNG là31test. Mười ba test chính xác được liệt kê từng fullname trong `regression-filter.txt`: preview, camera intents, cancel/reset,512labels/cycling,6leaf tests và3Navigation tests về pump mock/scene lifecycle/back.

Không chạy test `PinnedNeuralModelCountsRawFruitPhotosOnCpuAndGpu`, `RealPhotographsRunAutomaticCandidatesThenReviewCorrectPersistAndRenderBothLods`, hoặc test inference/cancel-neural. Không infer/train/model-load worker mới. Cached24marks từ `modern-final-r2/fruit-photo/raw_IMG_1246.png-unity-gpu.json` chỉ dựng review UI, không là bằng chứng chất lượng detector cải thiện.

RUI06 (leaf chrome/hint overlay) và RUI07 (fruit note/selection wrap) đã kiểm lại bằng ảnh/source/assertions. Review lá không có chrome/hint cũ; title có cây đích. Note24/512 đủ preferred height và cách selection ít nhất23canvasunit. Save/Hủy riêng ngoài scroll, STOP riêng ngoài scroll; cả hai review vẫn có action footer nhìn thấy và hit trên cùng ở1600. Header100a hiển thị một dòng dấu ba chấm, không đè selector; tên100ký tự trong store và route Details theo plantID không bị sửa.

## Preview cuối và giới hạn

Ảnh cuối tại `final/fruit-photo/` (31PNG, gồm1ảnh từ pump regression khác). Các cặp `.png` và `-1080x1600.png`: healthy, offline/stale/null, uncertain/advice-null, pump confirm20s, timeout/mất marker/long alert cuộn, chọn chậu2 nhưng STOP1, confirmON2 vẫn STOP1, framing, fruit review cached24, fruit review512overlapped, leaf review, header100chars. Có ảnh nền trắng kiểm viền `field-lens-framing-bright-feed.png` và ảnh healthy solid để kiểm hierarchy độc lập nền ảnh.

Giao diện được render bằng camera Unity/URP thực1080×1920 và1080×1600. Background Laboro công khai từ fixture ngoài Assets, tracking OnTracking mô phỏng/controller native tắt, AppBootstrap/MockGardenApi thật nhưng sensor/state override. Không network/relay/ESP32/phone. Hình cây là V3 overlay minh họa, không phải reconstruction. Mật độ360dp là giả định harness;144px ≈48dp trong harness, không phải đo Honor. Camera vùng trên màn1600 là22% safeheight gồm chrome, không claim22% viewfinder thuần.

Chưa kiểm camera/2marker/FPS/latency/capture crop thực trên Honor, field accuracy, bơm thật hoặc toàn bộ DoD vật lý09. Chưa APK/ADB/install; APK75cacc06 vẫn là UI cũ đã bị bác. Bước kế tiếp là manager kiểm độc lập/preview user; không tự build trước review.

## Bảo toàn dữ liệu và Unity side effects

Harness hash trước/sau bốn tệp fruit/leaf của plant01/02 và assert nguyên byte; `final/fruit-photo/user-photo-preservation.json` ghi không Save/Accept, mock preference khôi phục trong finally. Các test persistence khác dùng fixture plant95/96/97/98, không dùng01/02.

Trước Unity đã copy byte dirty-current của toàn ProjectSettings, URPglobal và3font vào `dirty-current-backup/`, SHA trong `dirty-current-before.json`. Sau toàn lượt chỉ NotoSans SDF.asset bị thay bởi font cache; đã khôi phục đúng byte đầu lượt (vốn dirty), không restoreToGit. `dirty-current-restored.json` xác nhận mọi before==restored; URP/ProjectSettings/font khác không thay. Source-after chụp sau khôi phục này.

## Chạy review độc lập, tránh neural tests

Từ repo root, dùng thư mục evidence mới; runner bảo vệ không ghi đè evidence, từ chối khi Unity đã chạy, backup/restore dirty-current bằng byte và chạy đúng13fullnames:

```powershell
& ./unity/evidence/fruit-count-20261030/field-lens-20261103/run-review.ps1 `
  -EvidenceDirectory 'D:/Tailieuhoc/Nam_4/CNM/project/smart-garden-ar-v2/unity/evidence/fruit-count-20261030/field-lens-manager-20261103'
```

Lệnh Unity bên trong: Unity6000.6.0f1 `-batchmode -projectPath <repo>/unity/SmartGardenAR -runTests -testPlatform PlayMode -testFilter <13fullnames joined by semicolon> -testResults <new>/results.xml -logFile <new>/unity.log`; `SG_TEST_EVIDENCE_DIR=<new>/render`. Có GPU graphics để render UI; không dùng `-nographics`, không truyền filter cả FruitPhotoRuntimeTests vì sẽ kéo neural tests. Runner đã parse PowerShell không lỗi; các lượt tác giả dùng cùng exact flags/filter nhưng chạy trực tiếp, chưa chạy lại runner để tránh vòng test trùng.

Tác giả đã dừng mọi Unity/UnityShaderCompiler của lượt này và trả Unity/build/GPU cho manager; không tự resume, service/hardware/heartbeat vẫn không thao tác, heartbeat PAUSED. Cần review độc lập theo90-review trước khi ghi nghiệm thu. Không có commit theo chỉ đạo hiện tại.
