# Review độc lập đếm quả / bảng điều khiển AR

- Reviewer: gpt-6.1-sol/high, tiếp tục ngày 02/11/2026. HEAD nền `1e096dc76a9621c05db98872fdd62c10d0ab4979`; tính năng đang ở working tree chưa commit.
- Trạng thái: **chưa nghiệm thu**. Implementation giữ độc quyền Unity/GPU/build; reviewer hiện chỉ đọc mã, dữ liệu và ảnh evidence. Chưa tự chạy Unity, inference, GPU, network, dịch vụ hoặc ADB trong lượt này.
- Phạm vi mới được user xác nhận qua manager ngày 02/11: cần **bảng điều khiển AR lớn và đọc/chạm được**, cây vừa phải; không lấy cây lớn thay cho bảng lớn. Giữ hai marker 0,08 m, định danh cây, ảnh lá/chẩn đoán và guard bơm. User để APK cài sau; không thao tác điện thoại/bơm, không commit/push.

## Finding đã gửi — nguồn mới có sửa, chờ lượt runtime độc lập

| ID | Mức | File / evidence | Tái hiện và ảnh hưởng | Điều kiện kiểm lại |
|---|---|---|---|---|
| FC-13 | MAJOR | `unity/evidence/fruit-count-20261030/nn-preview-r4/fruit-photo/default-ar-50cm.png`; `Scripts/AR/ArTwinPresentation.cs:31` | Ảnh portrait 1080×1920 có panel chỉ khoảng 322 px rộng. Text nguồn 26 tương ứng khoảng 10,5 px; nút nguồn cao 86 chỉ còn khoảng 35 px. Bảng quá nhỏ để đáp ứng yêu cầu mới user xác nhận. Cây lớn/fit frustum không chứng minh bảng điều khiển đủ lớn. | Manager đã giao implementation cân lại bảng khoảng 80–90% chiều ngang portrait, chữ/hit target lớn, cây vừa phải. Xem render thật 30/50/80 cm và vị trí marker sát mép; kiểm capture, định danh, hai marker và guard bơm. Chưa đóng bằng bằng chứng cũ. |
| FC-14 | MAJOR (bằng chứng) | `unity/SmartGardenAR/Assets/_Project/Tests/PlayMode/FruitPhotoRuntimeTests.cs:181`; `unity/SmartGardenAR/Assets/_Project/Scripts/Twin/FruitPhotoDetector.cs:27` | Lượt được gọi là GPU chạy `DetectAsync(raw)` mặc định, cho phép CPU khi thiếu compute hoặc GPU ném lỗi rồi fallback. Test vẫn ghi `*-unity-gpu.json` và gọi assertion là CPU/GPU. Tái hiện về logic: `supportsComputeShaders=false`, hoặc lỗi GPU với CPU thành công ⇒ test vẫn PASS và xuất tên GPU dù chỉ chạy CPU. Kết quả số giống nhau không chứng minh đã chạy GPU. Reviewer chưa cố tình gây lỗi backend hoặc chạy model. | Ghi backend thực tế và lý do fallback trong evidence; chỉ gọi kết quả GPU khi xác nhận `GPUCompute` thực sự hoàn thành. Có thể tách test strict GPU khỏi test fallback; không bỏ fallback sản phẩm. Sửa cả lời kết luận của bằng chứng trước. Manager xác nhận audit trước chỉ chứng minh numerical parity, chưa có actual-GPU proof. |
| FC-16 (đề xuất ID) | MAJOR (xác nhận UI, mock) | `unity/SmartGardenAR/Assets/_Project/Scripts/AR/ArGardenRuntime.cs:808` và `:817` | `ConfirmPump` ghi số giây vào câu xác nhận một lần. Không có listener `durationSlider.onValueChanged` trong nguồn AR. Mở hộp thoại khi slider=5, đổi slider thành20 ⇒ câu hỏi vẫn ghi5giây nhưng `SendMockPump` đọc giá trị mới và gửi20. Lỗi có từ hộp thoại cũ và được dùng lại trong bảng mới; chỉ là bơm thử, không có thao tác phần cứng của reviewer. | Cập nhật câu xác nhận theo giá trị slider, giữ `pumpPlantId` đã khóa; test đổi5→20 rồi đối chiếu prompt và duration của lệnh mock. Chưa chạy runtime; đã gửi manager. |

FC-10/11 đã được reviewer này phát hiện và gửi manager ở lượt trước; hiện mã đã đổi shutter thành “Chụp ảnh” và thêm `RetryFruitPhoto` giữ ID khi marker mất. FC-12 do manager phát hiện; source đã có số không ellipsis và Trước/Sau để chọn marker chồng nhau. Các mục này vẫn cần chạy kiểm độc lập sau bàn giao.

### Đọc bổ sung bảng HUD mới (WIP 02/11)

- `SelectScreenPot` chặn đổi chậu khi có pump dialog, capture controls, inference/capture hoặc hai review. Các callback được tái sử dụng theo index; `pumpPlantId` khóa riêng lúc mở xác nhận, `selectedPlantId` khóa riêng cho ảnh. Chưa phát hiện đường đổi nhầm ID cụ thể.
- OFF không yêu cầu marker đang track: `RefreshPlant` vẫn cho Dừng khi mock/online và pump/busy/uncertain; bảng chậu đang chọn giữ raycast khi marker mất. `StopMockPump(index)` lấy ID qua marker tương ứng và giữ guard mock. Cần kiểm runtime timeout/mất marker, chưa có kết luận PASS.
- Bản đầu `ConfirmPump` đặt dialog dưới anchor đã được chuyển vào `ScrollRect`/`RectMask2D`, nên modal thừa kế scroll/clip. Đã báo source concern; trước khi mở finding, author thêm `PositionScreenPumpDialog()` chuyển dialog sang safe HUD/top sibling và mở hit area slider. Không ghi đường cũ đã sửa thành lỗi đang mở. Cần xác minh ancestry/slider drag thực tế sau handoff.
- FC-15 do manager phát hiện: `UpdateFocusView` đã thêm guard `!screenPanels` cho entrance cũ; chưa tự chạy xác minh.
- Check chưa thành finding: font status tăng36 nhưng rect giảm còn350px, vẫn Ellipsis trong khi text có pump-uncertain/timestamp/alert. Cần render timeout + cảnh báo môi trường dài và kiểm `isTextOverflowing`; không đoán rằng outer ScrollRect tự làm text box cao lên.

## Đối chiếu nguồn hiện tại

- Đã đọc AGENTS/TASKS, hợp đồng, ADR-007, prompt 90-review và review chính; đối chiếu hash với `.utmp/fruit-count-20261030/baseline.json`. Có 13 file nền đổi hash; không có file nền bị mất. Thay đổi nguồn chính ở runtime AR/twin, font, build entry, asmdef, package/ProjectSettings và test; không có diff `docs/contracts/`.
- NN chuẩn bị RGB float NCHW 640×640, letterbox 114/255, chuyển pixel Unity từ dưới lên thành tensor từ trên xuống; sáu lớp gộp `% 3` theo classes. Decode kiểm shape, score, tọa độ hữu hạn; NMS không phân lớp, giữ giới hạn 512 bằng lỗi rõ, không cắt ngầm.
- `Run` giữ input/worker qua `await ReadbackAndCloneAsync`, kiểm token trước Decode; CPU fallback kiểm lại token đã hủy. Đã đối chiếu API bằng mã/tài liệu package 2.6.1 cài tại chỗ. Đây là review nguồn, chưa phải kiểm runtime giải phóng/cancel hoặc lỗi backend.
- Store dùng JSON+PNG cùng file, replace tạm, có giới hạn ảnh/envelope/marker; summary cache là chuỗi riêng. Appearance dùng một mesh V3 ghép theo màu, số mesh theo marks, ẩn decor và parent `AboveSoil` với offset. Chưa đo khác 0 và reset chưa đo được phân biệt trong nguồn.
- Ảnh review NN r3 đọc đủ số 10–24; marker chồng vẫn có đường Trước/Sau. Render bảng nhỏ FC-13 giữ là bằng chứng chưa đạt yêu cầu mới.
- Gói model có bản card upstream và full AGPL/GPL/CC texts. Tại thời điểm đọc chưa có NOTICE/provenance riêng trong `Resources/FruitDetector` chứa URL/SHA và xung đột card GPL / metadata AGPL như ADR mô tả; implementation đang làm, sẽ kiểm lại khi bàn giao.
- Số tự động 6/24 trên hai fixture development chỉ là kiểm pipeline. Có 22 center tham chiếu và 2 box chưa khớp trên ảnh thứ hai; không biến lượt sửa tay thành 6 thành accuracy tự động, không coi đây là benchmark mù hay chất lượng ngoài vườn, không có ground truth giai đoạn.

## Kiểm còn lại sau bàn giao

Chờ manager cấp Unity trước khi tự chạy EditMode và các PlayMode Navigation/Twin/Leaf/Fruit liên quan, kiểm lại backend thực tế/cancel và render mới, rồi đối chiếu APK/source/notice. Không dùng XML của implementation thay cho lượt độc lập. Chưa chốt PASS và chưa thay review chính do manager sở hữu.

## Cập nhật nguồn và bằng chứng modern-final-r2 — 02/11

Implementation đang build; reviewer vẫn chỉ đọc, chưa có quyền Unity/GPU/inference. Đã đọc handoff `docs/handoffs/FRUIT-COUNT-AR-2026-11-02.md` và nguồn `ArGardenRuntime.Modern.cs`/`Panels.cs` cuối. Không mở finding từ các phiên bản cũ đã sửa.

- FC-13: ảnh `modern-final-r2/fruit-photo/large-panel-50cm.png` và metrics thể hiện bảng950,4px/1080=88%. Card sức khỏe/sensor2×2 và chữ đọc được; cây gọn, nút xem cây riêng. Đây là khắc phục thị giác đúng đính chính user, chưa phải kiểm Honor. Source/ảnh sửa hợp lý; chờ tự chạy kiểm.
- FC-14: `DetectWithInfoAsync` trả backend/fallback, `requireGpu:true` ném lỗi nếu không có compute hoặc GPU lỗi. Test parity cuối assert actualGPUCompute/no fallback trước ghi file GPU. Recompute từ JSON lưu bằng PowerShell (không inference): cả CPU/GPU6 và24; max center delta≈1e-7, confidence4e-7 / 9,57e-7. Backend artifacts ghi CPU/GPUCompute, fallbacknull. Tensor SHA cuối lần lượt `d200390f160fa199da91e8c2571d22e92bd57e4c3ce8ab3b4744942d98f04897` và `96ef79d1174330fbc98db39400c210da9dc2a4323d67433f3cf54eb2feb37104`, khớp audit. Đây là kiểm file và source assertion, chưa phải reviewer chạy GPU riêng.
- FC-16: `durationSlider.onValueChanged` gọi `UpdatePumpDialogText`, đọc duration qua cùng clamp1–30 như gửi lệnh và tên qua `pumpPlantId`. Đã xem ảnh modal20giây; test nguồn kiểm20/30, frozenID và lệnh30. Chờ tự chạy lại.
- FC-15: entrance cũ có `!screenPanels`. Modal tưới vẫn safeHUD ngoài ScrollRect/mask, slider có hit band trong suốt và geometry track/handle riêng.
- Structured cards đọc typed `PlantSummary/GardenStore`, không parse text cũ: health chỉ hiện khi connected/deviceonline/reading≤120s/cóvalue; null hiện—; offline giữ số cache màu muted với notice, score—/Thiếu dữ liệu. Ảnh offline đúng quy tắc. Alert và pump-uncertain là card có preferred height riêng nên concern tràn350px trước đó đã được thay thiết kế; không giữ thành finding.
- Đã đọc các đường capture/review/focus: ba intent giữ ID riêng, retry giữID khi mất marker, review có ScrollRect và reset scroll, toànHUD/anchors/twins/focus tắt trước lấy pixel; đóng scene hủy token nhưng worker/tensor chờ readback xong mới dispose.
- Đã đối chiếu XML implementation cuối: `modern-final-edit-r2.xml`152/152 và `modern-final-r2.xml`35/35 đúng nội dung file. Các ca bao gồm null/offline/switch, longalert/uncertain, modal/OFF/lifecycle. Reviewer chưa tự chạy nên không chuyển chúng thành kết quả độc lập.
- Resources/FruitDetector nay có NOTICE và provenance đầy đủ URL/revision/SHA, mâu thuẫn cardGPL/metadataAGPL, tác giả/datasetCCBY-NC-SA và full license. Model trên đĩa vẫn đúng SHA`0de233be…`. Gap NOTICE trước đã có nguồn sửa.
- Đối chiếu baseline680file hiện12file đổi,0file mất; font NotoSans đã về hash baseline (cache test được author hoàn nguyên). `docs/contracts/` không có diff. APK lá cũ vẫn SHA`ec23ec3436c8c0c749b3f6f1d38e7316ab0c8bc35b340f0a459c4ce7f7bdf05d`.

Kết quả source/evidence hiện chưa có finding cụ thể mới. Các finding lịch sử ở trên đã có sửa trong source/evidence mới, nhưng nghiệm thu cuối còn chờ author trả Unity/GPU, lượt graphics Edit+35Play độc lập, kiểm render và APK/source cuối. Không gọi bản build đang chạy là đã build xong.
