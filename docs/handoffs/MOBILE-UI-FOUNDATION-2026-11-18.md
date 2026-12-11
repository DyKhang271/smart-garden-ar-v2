# UI điện thoại · khung Vườn và form cây · 18/11/2026

Trạng thái: **đã triển khai, C# biên dịch đạt; chưa chạy PlayMode/chưa kiểm ảnh Unity hoặc Android**. Chưa phải bản UI được duyệt và chưa tạo APK.

## Thay đổi

- Thêm `GardenAppView.MobileLayout.cs`, áp thuộc tính vào Canvas đã lưu trong Main ngay trong Awake, không tạo lại hoặc ghi đè scene.
- Nền thanh đáy là một lớp riêng ngoài SafeArea, chạy đến mép Canvas; chữ/nút vẫn trong SafeArea. AR placeholder không tạo lớp nền này. SafeArea hiện có tiếp tục sở hữu inset hệ điều hành đúng một lần.
- Dùng chung lề theo bề rộng khả dụng, navigation và footer. Quy đổi vùng chạm qua bề rộng canvas/bề rộng Android dp; các điều khiển vừa sửa nhắm 48 dp. Android dựa `Screen.dpi`, nên vẫn cần đối chiếu mật độ và OS inset trên Honor.
- Form có header và Lưu/Hủy bám đáy. ScrollRect chỉ chứa nội dung, dùng VerticalLayoutGroup + ContentSizeFitter, đo chữ theo chiều rộng thật. Lỗi rỗng không chiếm hàng. Khi lưu, nút hiện “Đang lưu…”, vẫn giữ khóa chống bấm lặp và request ID cũ.
- Validation/lỗi lưu tự đưa lỗi vào vùng cuộn nhìn được; cảnh báo tải cảm biến nền chỉ reflow, không tự đóng bàn phím đang nhập. Trường đang focus được giữ trong viewport thực khi Player resize; không trừ TouchScreenKeyboard.area lần hai. Android IME kiểu overlay chưa kiểm.
- Vườn dùng tiêu đề rõ hơn, count ngắn “03 cây”, thẻ đọc dễ hơn và một cột nếu không đủ hai thẻ 152 dp. Vị trí cuộn vẫn giữ khi đi Chi tiết rồi về.
- Map giữ nguyên cell/plant ID, phân trang và callback. Chiều cao hit rect, hàng map và pager/card tăng cùng nhau khi safe width hẹp để không co xuống dưới 48 dp hoặc chồng hàng.
- Màu trong Palette theo roadmap: nền F4F7F1, chữ 183128/446254, xanh 1D583D, cảnh báo 8A4A16, xóa A12E32. Các màn dùng màu chung cần chụp hồi quy trước khi duyệt.

Không đổi API, ownership marker, map identity, thao tác lưu/xóa/xuất marker hoặc guard bơm. Không chạy Docker, backend/live hardware, ML, heartbeat, APK hay ADB.

## Kiểm chứng hiện có

Evidence: `unity/evidence/mobile-ui-20261118/`.

| Kiểm | Kết quả |
| --- | --- |
| Unity 6000.6.0f1 PlayMode `MobileFoundation` | **BLOCKED** trước import: exit 198, “Access token is unavailable”, 0 entitlement; `mobile-play.log`. Không có XML hoặc screenshot mới. |
| Runtime Editor C# (51 source) | PASS, Roslyn chính Unity + response/reference hiện có; `compile/SmartGarden.Runtime.json/.log` |
| PlayMode C# (14 source) | PASS, liên kết runtime mới; `compile/SmartGarden.PlayModeTests.json/.log` |
| Runtime Android C# (51 source) | PASS, define/reference từ Android response file; `compile/SmartGarden.Runtime.Android.json/.log` |
| Tài nguyên trước/sau | 47/47 hash khớp, gồm font TMP dirty, scene, URP và ProjectSettings; `asset-preservation.json`. Không cần restore. |

Các warning compiler chỉ nằm trong SparklineGraphic và các test cũ (serialization/obsolete reflection). Compile chạy với cwd `unity/SmartGardenAR`, output riêng dưới evidence; không viết Library hoặc chạy Unity thay thế. Manifest chứa lệnh, define, hash response và toàn bộ source đã biên dịch. DLL/PDB tạm đã xóa sau khi ghi hash.

`changed-source-sha256.json` nhận diện mã của lượt sửa, không dùng commit đơn lẻ để nhận diện bản dirty. `baseline/` giữ bản trước lượt sửa của UI/Palette cùng các asset đã snapshot; không tự restore cả thư mục này.

## Ca PlayMode đã thêm, chưa chạy

Fixture gốc tải Bootstrap → Main đã lưu, rồi dùng ControlledApi/Mock. `SelfServicePlantsRuntimeTests` chỉ đổi khai báo thành partial để dùng lại fixture, không thay nội dung các test cũ.

- `MobileFoundationProfilesKeepFormActionsSafeAndContentNatural`: ảnh Vườn, Thêm, Sửa, lỗi ở 1080×1600/1920/2400 và 960×1920; raycast thực qua EventSystem của nav, Thêm, input, lựa chọn cảm biến, Lưu/Hủy; kiểm safe rect, 48 dp, lề, chiều rộng count và error tự hiện.
- `MobileFoundationResizedViewportKeepsFocusedNameAndSaveReachable`: viewport resize 1080×1080; bắt đầu từ trường focus đang bị cắt, kiểm đưa trở lại, Lưu/Hủy và lỗi tự hiện.
- `MobileFoundationNarrowInsetMapRowsDoNotOverlapAndKeep48Dp`: output 960×1920, safe width 304 dp do inset hai bên; 40 cây, raycast pin/pager, chiều cao hàng không chồng nhau.
- `MobileFoundationLongGardenKeepsPositionWhenReturningFromDetail`: 40 cây, Vườn → Chi tiết → Vườn giữ vị trí.

Đây là RenderTexture mô phỏng: CanvasScaler và SafeArea được tắt, root canvas/camera được đặt theo scale tương đương width-match của mốc 1080. Profile 960 px dùng canvas rộng 1080, cao 2160, scale 960/1080 và override 320 dp. Inset trên/dưới mô phỏng 84/72 px; ca 304 dp thêm inset trái/phải 24 px. Không nhầm chúng với ảnh Android thật hoặc test CanvasScaler/Screen.safeArea native.

## Chạy tiếp sau khi Unity Hub có license hợp lệ

User cần mở Unity Hub, đăng nhập và cấp lại license đang dùng. Không có file .ulf cục bộ được tìm thấy trong ProgramData/Unity hoặc Local/Unity. Không đổi tài khoản hoặc cấu hình license trong lượt này.

Trong PowerShell tại repo, chạy tuần tự, dùng evidence mới cho mỗi lần và không chạy APK:

```powershell
$uiEditor = 'C:/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Unity.exe'
$uiProject = (Resolve-Path 'unity/SmartGardenAR').Path
$uiRun = Join-Path (Resolve-Path 'unity/evidence').Path ('mobile-ui-20261118-runtime-' + (Get-Date -Format 'yyyyMMddTHHmmss'))
New-Item -ItemType Directory -Path $uiRun | Out-Null
$env:SG_TEST_EVIDENCE_DIR = $uiRun
$uiFilters = @(
  'MobileFoundation',
  'FormsGardenMapMarkerAndEmptyGardenRenderAtBothPortraitHeights',
  'MarkerSheetScrollReachesAllActionsAndPdfReturnsInLive',
  'MapPinsRemainClickableAfterArchiveAndAcrossFivePages',
  'NavigationRenderingTests',
  'FieldLensHealthyPreviewKeepsToolsVisibleAndStopOutsideScrollingContent'
)
foreach ($uiFilter in $uiFilters) {
  $uiArgs = @('-batchmode', '-projectPath', ('"' + $uiProject + '"'), '-runTests', '-testPlatform', 'PlayMode', '-testFilter', $uiFilter, '-testResults', ('"' + (Join-Path $uiRun ($uiFilter + '.xml')) + '"'), '-logFile', ('"' + (Join-Path $uiRun ($uiFilter + '.log')) + '"'), '-screen-width', '1080', '-screen-height', '1920')
  $uiProcess = Start-Process -FilePath $uiEditor -ArgumentList $uiArgs -WindowStyle Hidden -PassThru -Wait
  if ($uiProcess.ExitCode -ne 0) { throw ('Unity failed: ' + $uiFilter + ', exit ' + $uiProcess.ExitCode) }
}
Remove-Item Env:SG_TEST_EVIDENCE_DIR
```

Kiểm hash fonts/settings sau run, xem từng ảnh thực trong `$uiRun/mobile-foundation/`, đối chiếu Marker và AR trong các filter hồi quy. Chỉ sau preview và review mới quyết định APK. Nếu native EasyAR lỗi, giữ log riêng; không sửa SDK hoặc coi là UI PASS. Android thật vẫn cần kiểm cử chỉ/ba nút, safe area, IME/Back, dpi và thao tác dưới thanh hệ thống.
