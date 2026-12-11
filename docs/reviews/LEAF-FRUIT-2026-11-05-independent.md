# Review độc lập lá và nhãn quả — 05/11/2026

**Kết luận: PASS WITH NOTES cho phần mềm desktop và APK development đã kiểm độc lập.** Không còn lỗi implementation tái hiện được đang mở trong phạm vi đã kiểm. Tách nền còn bất định với bóng màu, mô lá nhạt và lỗ thủng; sửa tay không chứng minh chất lượng nhận diện tự động. Độ đúng bộ đếm và camera/tracking/FPS trên Honor chưa được nghiệm thu; APK chưa cài.

Reviewer `gpt-6.1-sol/high`, working tree chưa commit. Source khóa theo `unity/evidence/leaf-fruit-20261105/source-manual-final.json`: **25/25 SHA256 khớp trước và sau kiểm độc lập**. Đầu vào là AGENTS/TASKS/task-threads, contracts, ADR006/007, prompt90, handoff/review lá30Oct và Field Lens03–04Nov, cùng `docs/handoffs/LEAF-FRUIT-REPAIR-2026-11-05.md`. Áp dụng ui→ui-ugui và design-critique cho Canvas/hit target/copy. Reviewer không sửa implementation/tests.

Sau grant build, author chỉ thêm wrapper build hai dòng và cập nhật link/trạng thái trong hai guide + handoff. Reviewer kiểm lại **20/20 C# và meta đã review vẫn nguyên byte**; ba thay đổi tài liệu được đọc diff và ghi tại `apk/reviewed-manifest-post-build.json`. Số25/25ở trên mô tả thời điểm hai lượt Unity, không giả rằng tài liệu sau build vẫn có hash cũ.

## Kiểm chứng tự chạy

Evidence riêng: [`evidence/leaf-fruit-20261105-independent/result.json`](evidence/leaf-fruit-20261105-independent/result.json). Unity6000.6.0f1, graphics Direct3D12, không `-nographics`; manager cấp tài nguyên độc quyền sau source handoff. Filter PlayMode gồm **26 tên method đầy đủ**, không chọn cả lớp FruitPhotoRuntimeTests có neural tests.

| Mục | Reviewer tự kiểm | Kết quả |
|---|---|---|
| LeafPhotoTests + LeafPhotoRepairTests | `edit14/results.xml` | **14/14 PASS**,0 fail/skip;0,890giây test time. Full156EditMode là kết quả author, reviewer không tự chạy lại toàn bộ156. |
| Runtime lá/quả/UI và3Navigation regression | `play40/results.xml` | **40/40 PASS**,0 fail/skip;25,875giây test time. Gồm7fruit,13leaf,17extractor probes và3Navigation cases. |
| Contracts offline | `python scripts/validate_contracts.py` | PASS:20schema,51valid/16invalid fixture,8health vector,0failure. Không inference hoặc gọi dịch vụ. |
| Lưu, đọc lại, scene recreation, cách ly cây, xóa/fallback/lỗi ghi | Runtime tests trên source cuối | PASS. PNG hỏng fallback; ghi lỗi giữ ảnh trước; cancel không ghi; reset lá không mất6quả đã xác nhận. |
| Lifetime |8lần thay ảnh rồi hủy;8retry/clear manual;10vòng scene AR | PASS theo assertion material/texture/mesh/subscriber và scene cleanup. Không suy thành đo native memory/FPS trên Honor. |
| Pointer/rotate/undo/manual | Actual GraphicRaycaster + ExecuteHierarchy, pressEventCamera đúng Canvas | PASS ở1600/1920. Hai vùng thật36/18pixel được khôi phục, undo đúng sau180°, save failure giữ warning/undo, plantID không retarget. |
| Legacy PNG | Load PNG có RGB0dưới alpha0 vào capability scenario | Restore/Undo/raycast bị vô hiệu hóa, có hướng dẫn chụp lại; không tô đen, không version heuristic/migration. Sản phẩm không có luồng sửa mask ảnh lá đã lưu. |
| Nguồn và dữ liệu | Hai lượt snapshot Assets/Packages/ProjectSettings | **2204/2204 SHA khớp ở cả hai lượt**, không file nguồn mới/mất/đổi, không cần khôi phục byte font/settings nào; local leaf/fruit snapshots giữ nguyên. Backup đúng dirty-current vẫn có trong từng run. |
| Fixture thật | `fixture-integrity.json` |20/20JPEG khớp SHA/provenance trong release sample manifest. Chỉ decode ảnh; không dùng historical prediction để đánh giá model. |

`edit14/audit.json`, `play40/audit.json`, `manifest-before.json`, `manifest-after.json` lưu đối chiếu thực. Reviewer không stage/commit/push/reset, không chạy neural/model/train, Task05/disease/revision02, dịch vụ, hardware hoặc lệnh ADB/install. Không build APK trong lượt kiểm này. Đã xác nhận **0Unity process** và trả Unity/GPU về manager sau kiểm; các việc tiếp theo chỉ là đọc artifact/viết review.

## Findings và trạng thái cuối

Các đường dẫn Scripts/Tests dưới đây thuộc `unity/SmartGardenAR/Assets/_Project/`.

| ID | File:dòng source cuối | Kết quả kiểm sau sửa |
|---|---|---|
| FR01 — nhãn16/17chồng,24vượt ảnh | `Scripts/AR/ArGardenRuntime.FruitPhoto.cs:189`,`:207` | **CLOSED cho repro**.24nhãn và outline chọn4px nằm trong ảnh;16/17tách nhau; actual raycast chọn đúng16/17/24. Redraw không đổi snapshot bbox/center/score;24detection vẫn là24, không tự sửa thành22. Leader/dot không chặn chạm. |
| FR02 — dense512 | Cùng file`:201`–202 | **BOUNDED**. Nhãn số đủ đến512; Prev/Sau modulo cho truy cập mọi ID, marker được chọn đưa lên trên. Actual selected512hit đúng, quay về1đúng. Không tuyên bố512nhãn đồng thời không chồng nhau hoặc từng marker nhỏ đạt48dp; điều hướng lớn là đường truy cập khi ảnh dày. |
| LF01 — bóng nền thành lá | `Scripts/Twin/LeafPhotoExtractor.cs:48`,`:96`,`:129` | **PARTIAL, inherent limitation còn**. Neutral/RGB-noisy shadow repro bị từ chối; tinted shadow170,180,170vẫn nhận với cảnh báo và còn đúng6575pixel opaque trong PNG độc lập. Support7chỉ kiểm continuity, foreground14/85giữ nguyên; không có bộ phân loại bóng/loài. Không gọi bóng màu đã được loại tổng quát. |
| LF02 — lỗ2393pixel bị tô giấy | Cùng file`:102`,`:113`,`:124` | **CLOSED cho macro-hole repro, bounded policy**. Chỉ micro-hole kín≤imageArea/4096được fill bằng RGB gốc:16pixelở256²/64ở512². Test cả đúng limit và một pixel trên limit PASS. Lỗ2393mặc định alpha, nhìn xuyên nền ở cả hai mặt. Lỗ thật rất nhỏ có thể bị fill. |
| LF03 — mất giải thích minh họa | `Scripts/AR/ArGardenRuntime.Modern.cs:186`, `ArGardenRuntime.Focus.cs:84` | **CLOSED**. Board/focus nói ảnh lá trên khung cây minh họa; màn review còn câu không tái dựng cả cây. Own dashboard PNG có dòng nhãn riêng dưới chậu. |
| LF04 — warning biến mất/đè ảnh, thiếu sửa hướng | `Scripts/AR/ArGardenRuntime.LeafPhoto.cs:147`,`:184`,`:222` | **CLOSED**.180°đổi pixel+alpha, giữ quality note qua xoay/save error. Title100ký tự và warning được đo preferredHeight, reflow controls/image/scroll; Save/Hủy footer riêng. Ảnh ngang vẫn cần chụp lại cuống xuống. |
| LF05 — raw alpha làm mất vết thật | `Scripts/Twin/LeafPhotoRepairSession.cs:16`,`:33`,`:41`,`:50`; runtime leaf`:121`,`:173` | **CLOSED bằng bounded auto + sửa tay rõ ràng**, không closed như automatic segmentation. Auto02còn54pixel ở vùng36/18alpha. Người dùng chọn đúng hai vùng kín thì khôi phục RGB gốc; Undo8và mapn−1−iđúng, vùng nối ra ngoài bị từ chối. Chỉ capture mới có capability; cancel/retry/reset/save/dispose clear đúng. |

Không có BLOCKER/MAJOR mới được phát hiện trên source cuối. Những giới hạn ở LF01/02/05 là lý do giữ kết luận WITH NOTES.

## APK kiểm độc lập sau build

Artifact: [`SmartGarden-v2-leaf-fruit-repair-20261105.apk`](../../unity/SmartGardenAR/Builds/SmartGarden-v2-leaf-fruit-repair-20261105.apk), **123.331.598bytes**, SHA256 **`8c230fd25a7586add59e0728784ed15190e33b6a08845fdf99d287bc736d5930`**. BuildReport author ghi Succeeded/0errors/133,865giây; reviewer không build lại. Sau grant read-only riêng, reviewer tự chạy `inspect_apk.py`, Android SDK aapt2/apksigner và audit ZIP/hash/source; kết quả nằm tại [`apk/independent-audit.json`](evidence/leaf-fruit-20261105-independent/apk/independent-audit.json).

- Package`com.smartgarden.ar.v2`, ARM64/IL2CPP, minSDK26/target36; CAMERA+INTERNET, không bắt buộc ARCore, không phone-state/legacy-storage. Cấu hình development/debuggable/cleartext giữ như bản demo trước.
- APK Signature Scheme v2 PASS. Certificate SHA256`f434f3715fb5031df606cfb5abde40b1bbd5f10d841e09a774a8ba2d43f224e0`được tự đọc và khớp APK Field Lens04Nov, leaf-photo30OctR2 và fruit-count02Nov. Package/signing liên tục hỗ trợ cài đè; chưa chứng minh nâng cấp/data trên Honor.
- ZIP có711entry, CRC toàn bộ PASS; metadata đóng gói có tên helper/tap/restore/capability mới. Đây là kiểm artifact có mã, không là chạy thử Android.
- **2204/2204**file Assets/Packages/ProjectSettings khớp snapshot trước build sau author phục hồi side effect. So với source reviewer đã chạy, chỉ Phase09Build thêm wrapper; bỏ đúng block wrapper trên bản sao trong bộ nhớ tái tạo SHA cũ`9121e307…`chính xác. Không đổi runtime được review.
- **7/7APK cũ giữ SHA**. Local leaf/fruit files vẫn trống như baseline build; không truy cập dữ liệu điện thoại. Temporary private license resource và meta đều vắng mặt.
- Source Laboro vẫn SHA`0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a`. **Không xác minh packed-model identity** và không suy nó từ APK nhỏ hơn hoặc ZIP payload. Không có inference/accuracy mới.

Lượt artifact chỉ đọc APK/nguồn/dữ liệu desktop và ghi evidence riêng, không Unity/GPU/build/ADB/install/services/NN. Không còn công việc kiểm phần mềm/artifact cần chạy trong scope này; giới hạn điện thoại và model vẫn giữ.

## Kết quả ảnh và mô hình hóa

Reviewer đã **tự xem PNG do lượt PlayMode độc lập tạo**, gồm manual02sau sửa, warning100ký tự trên1600, cached24chọn24, dashboard, lá healthy trên PlantTwin133slot, Septoria trên LOD55slot cùng6quả mô phỏng, và synthetic brown-hole ở hai mặt. File nằm dưới `play40/render/`; không ghi đè ảnh author.

Manual02 được tự so sánh toàn bộ pixel: auto**24189opaque**→manual**24243opaque**; đúng**54alpha thay đổi**, **RGB toàn ảnh giữ nguyên byte**, không còn component alpha kín sau hai lựa chọn. Kết quả này có trong `result.json`, không chỉ dựa vào lời handoff. Trước khi bấm sửa tay, hai vùng36/18vẫn trong suốt và cảnh báo còn hiện; sau sửa, Undo(2)và nhãn “sửa tay” đọc được. Lỗ2393ở fixture khác được fill chỉ khi user chủ động chọn; actual Undo trả ảnh đúng trạng thái tự động. Đây minh họa sự khác nhau giữa user correction và hiểu biết semantic.

Matrix extractor20JPEG tự chạy lại: **6nhận bình thường +4nhận có warning +10từ chối**. Trước sửa11nhận/9từ chối; chỉ`15_tomato_yellow_leaf_curl_virus.jpg`đổi nhận→từ chối.02/07/11/16có warning. Những cutout cũ của07/11/15đã có vùng tối ngoài phiến, nên không lấy số lượng ảnh được nhận làm độ đúng mask. Bộ này thiếu ground truth segmentation và không là benchmark mù. Nguồn PlantVillage/CC-BY-SA3.0theo release model card; không tải ảnh ngoài. Fixture synthetic và count6đều được đặt tên/ghi phạm vi rõ, không phải ảnh camera Honor hoặc số quả suy ra từ ảnh lá.

Từ một ảnh, sản phẩm hiện **phủ ảnh một phiến lá lên khung cà chua V3 có sẵn**:133slot dashboard/55slot LOD, mỗi slot dùng mesh cong91vertex và UV0..1. JSON có giá trị hữu hạn, axis gần vuông góc normal(max|dot|<1,43e−6). Một ảnh không xác định hình dáng thân/cành, số lá thật, cách phân nhánh, độ dày, kích thước vật lý hoặc mặt sau toàn cây. Hai mặt shader dùng cùng ảnh; không có ảnh đo mặt sau. Đây là minh họa3D, không là tái dựng cây thật.

Shader CullOff/alpha clip/unlit và bài render hai mặt giữ RGB nâu, lỗ cho thấy nền magenta. Ảnh thật giữ màu/vết gốc sau chọn vùng; không bị health tint hoặc chồng lesion giả khi có ảnh. Curl/droop/đất tiếp tục theo controller,6quả thử giữ nguyên sau reset lá và nằm trên AboveSoil. Vị trí quả là phân bố minh họa, số6trong render là dữ liệu mô phỏng đã cấp, không là inference. Store/appearance/lifecycle đã được kiểm bằng Unity trên source cuối như bảng trên; không còn chỉ là nhận xét source.

Scroll không được coi là chọn vùng theo luồng InputSystem chuẩn: AR scene dùng InputSystemUIInputModule; source package hiện có hủy eligibleForClick khi drag của ScrollRect khác pointerPress ở image, rồi chỉ phát click khi còn eligible. Reviewer đọc đường này; pointer tests thực thi raycast/click/scroll tới vị trí nhìn thấy, **không thay kiểm gesture cảm ứng trên Honor**.

## Lịch sử phát hiện và giới hạn nghiệm thu

Các reproduction được giữ nguyên để audit: pure port source gốcSHA400522ef…tái hiện6575pixel bóng và2393pixel lỗ bị opaque; author C#repro4/7PASS với3FAILđúng lỗi. Guard14đơn thuần làm11ảnh nhận→6; independent `support-policy.json` chứng minh hạ7mở tinted-shadow counterexample. Bỏ mọi fill làm ảnh02mất163alpha, bounded micro-fill thu còn54. Các vòng lỗi/harness cũ của author không được dùng như kết quả cuối. `segmentation_probe.py`/contact sheet gắn nhãn SIMULATION chỉ là numerical port của thuật toán gốc, không được dùng thay kết quả Unity hiện tại.

Chất lượng detector quả vẫn **unresolved**; không có neural inference, model đổi, threshold đổi hoặc chứng cứ giảm nhận nhầm lá/nền từ lượt này. Cached24chỉ kiểm presentation/selection, không là24quả ground truth. Không tự sửa24→22.

Camera, quyền/pause-resume, marker thật, orientation/crop trên điện thoại, touch, force-stop persistence, FPS/native memory/latency trên Honor chưa kiểm. 48dp trong harness dựa giả định portrait360dp, không là đo thiết bị. APK development đã qua artifact audit ở trên; kết luận này không nghiệm thu installation/physical AR hoặc tự bật heartbeat.
