# Bàn giao: tạo cây minh họa 3D từ ảnh lá — 30/10/2026

Phạm vi được user cho phép: thêm luồng chụp lá thật để dùng ảnh trên cây 3D trong AR, tiếp tục dùng cây V3 hiện có. Không commit/push, không thao tác điện thoại/phần cứng/bơm. Task05/ML/revision02 vẫn dừng; không gọi model-server hay chạy inference/train/eval.

## Hành vi và giới hạn sản phẩm

- **Tạo cây từ lá** là luồng riêng với **Chụp lá** chẩn đoán: chụp frame sạch EasyAR 512×512 theo khung, tách nền cục bộ, xem cutout, dùng/chụp lại/hủy. Ảnh chỉ lưu sau xác nhận, không gọi API.
- Nhận lá nguyên vẹn trên nền trơn, cuống xuống. RGB plane từ viền ảnh thích ứng gradient sáng; lọc sai biệt sắc độ bất kỳ + độ sáng mạnh, thành phần liên thông, viền/diện tích/tỷ lệ. Không kiểm chứng vật thể là lá hay loài. Có thể từ chối ảnh khó hoặc nhận nhầm vật tương tự; người dùng phải kiểm cutout.
- Giữ RGB ảnh và vết bệnh, không tự tô theo health index hay chồng đốm bệnh giả. Giữ V3 thân/cành/quả/chậu và pose/soil/pump controller. Dùng PNG trên mesh cong hai mặt tại 133 vị trí dashboard, 55 vị trí AR lấy từ mesh V3 import. Không dựng lại cả cây từ primitive; không tuyên bố tái dựng hình dáng thật.
- Lưu PNG riêng theo plant ID, dùng lại qua bind/chuyển scene/mở app. Từng instance sở hữu texture/material/mesh; thay ảnh/hủy scene giải phóng tài nguyên. **Xóa ảnh lá** xác nhận và xóa riêng cây đó; lỗi ghi/xóa giữ hình hiện tại, báo lỗi. File hỏng fallback về V3.
- Luồng local không ghi JPEG debug kể cả development build. Chẩn đoán tiếp tục giữ JPEG debug cũ và API/health semantics cũ. Ảnh local không đồng bộ backend, mất khi gỡ app/xóa Android data.
- Store trống/mất kết nối: hai marker mẫu cho tạo minh họa cục bộ theo seed `pot-01→plant-01`, `pot-02→plant-02`; UI nói chưa tải cây và khóa chẩn đoán/tưới. Có snapshot thì dùng ID theo marker trong store. Không tự xóa ảnh khi mất snapshot; nếu backend tái dùng ID/đổi mapping, xóa ảnh cũ trước khi chụp lại.
- Shader URP alpha clip hai mặt giữ màu ảnh, tham chiếu trực tiếp bởi material Resources. Ảnh mặt sau lặp ảnh mặt trước, không có hình học/màu đo được ở mặt sau. Tăng số renderer lá; FPS/overdraw trên Honor chưa đo.

CONTRACT CHANGE: không có. ADR: `docs/decisions/ADR-006-local-leaf-photo-plant.md`. Hướng dẫn: `unity/LEAF-PHOTO-GUIDE.md`.

## Mã nguồn thay đổi

- `Scripts/Twin/LeafPhotoExtractor.cs`, `LeafPhotoStore.cs`, `LeafPhotoAppearance.cs`: tách nền, lưu nguyên tử, kiểm PNG trước decode, tạo mesh và lifetime/fallback.
- `Scripts/AR/ArGardenRuntime.LeafPhoto.cs` và tích hợp vào `ArGardenRuntime.cs`: nút tạo/xóa riêng, hướng dẫn, cutout preview, xác nhận, local known-marker mode.
- `PlantTwinController.cs`, `TwinStage.cs`: bind đúng cây, ẩn/khôi phục lesion ngay cả HoldPose, nhãn ảnh minh họa dashboard.
- `Editor/LeafPhotoAssets.cs`, `Resources/LeafPhoto/`, `Shaders/PhotoLeaf.shader`: bake slot từ nguồn V3, material/shader Android.
- `Editor/AR/Phase09Build.cs`: thêm `BuildLeafPhoto` dùng tên APK/evidence riêng; giữ lệnh build phase09 cũ.
- `Tests/EditMode/LeafPhotoTests.cs`, `Tests/PlayMode/LeafPhotoRuntimeTests.cs`: fixture thật, lưu/khôi phục/cách ly, lỗi ghi/file hỏng, offline UI, shader/mesh/lifecycle, preview.
- `unity/tools/inspect_apk.py`: thêm tùy chọn đường dẫn APK/build/evidence cho artifact mới, kiểm CAMERA; default phase cũ giữ nguyên.

Các đường dẫn `Scripts/...` bên trên nằm trong `unity/SmartGardenAR/Assets/_Project/`. Metadata Unity được sinh kèm. Không thay các file dirty tồn tại trước của người dùng. Cache font NotoSans bị Unity test ghi lại đã được khôi phục từ bytes tracked (file sạch trước lượt này), không lấy thay đổi cache làm feature.

## Kiểm chứng và bằng chứng

Evidence mới: `unity/evidence/leaf-photo-20261030/`; không ghi đè bằng chứng phase cũ.

- GPU EditMode `editmode-final.xml`: **144/144 PASS**, gồm 134 bài nền và 10 ca tính năng (ảnh thật xanh/bệnh, vật nền trống/chạm khung, ảnh màn hình rối bị từ chối, lá nâu, UV/mesh, ID path traversal).
- GPU PlayMode `playmode-r2.xml`: **23/23 PASS**, gồm 4 bài feature và 19 Navigation/Twin cũ; 10 lần chuyển scene AR của suite nền vẫn đạt.
- GPU PlayMode `playmode-final.xml`: **6/6 PASS** sau bổ sung trực tiếp nút Hủy, 8 lần thay ảnh rồi hủy instance kiểm đếm material/texture/mesh, và render nhãn dashboard. Lỗi thử save tạo thư mục chiếm `.tmp` giữ PNG cũ; PNG giả kích thước cực lớn bị từ chối trước tạo texture.
- Sau kiểm thị giác phát hiện nhãn dashboard chạm đáy chậu, đã thu nhỏ riêng viewport có ảnh về 510 px, chừa dòng nhãn trước badge ngoại tuyến; reset/chọn cây khác trở về 610 px. `editmode-r2final.xml` **144/144 PASS**, `playmode-r2final.xml` **25/25 PASS** (6 feature + 19 Navigation/Twin); `playmode-r2final/leaf-photo/portrait-dashboard-photo-note.png` là preview đã sửa. Các preview/runs trước giữ nguyên làm lịch sử, không coi ảnh dashboard trống/nhãn chạm chậu của harness trước là bản cuối.
- Preview được render bằng Unity GPU từ code thật: `playmode-final/leaf-photo/PlantTwin.png`, `PlantTwin_LOD.png`, `portrait-photo-review.png`, `portrait-ar-photo-controls.png`. Reviewer/implementer đã xem: nền alpha không có hình chữ nhật, màu/vết lá giữ nguyên, control không chồng nhau.
- Ảnh dương tính **chỉ đọc làm fixture**: `ml/artifacts/release/samples/18_tomato_healthy.jpg` và `08_tomato_septoria_leaf_spot.jpg`; nguồn PlantVillage và SHA trong `sample_predictions.json`. Model card nêu CC-BY-SA-3.0 và các giới hạn phân phối. Không chạy code ML, không chỉnh ảnh đầu vào, không đưa fixture vào APK Resources. Ảnh `leaf-user-21oct.jpg` lịch sử là ảnh chụp màn hình laptop có nền rối/lá cắt, được dùng làm ca từ chối, không gọi là nghiệm thu lá vật lý.
- Một số lượt đầu bị lỗi compile tên API Unity6000.6, môi trường `-nographics` và ngưỡng tách nền; đã sửa và giữ logs/runs cũ để audit. Kết quả cuối GPU ở trên thay các lượt thử đầu.

## APK và bước còn lại

APK trung gian trước chỉnh dòng nhãn: `unity/SmartGardenAR/Builds/SmartGarden-v2-leaf-photo-20261030.apk`, SHA256 `e537e4e8fc21f5568a8ed978c71f2eb383ebb624a2321cea3c96a2b648fea93a`, 79.128.949 bytes; `build.json` succeeded 0 errors/169,14 s và `apk-inspection.json` PASS. Giữ nguyên artifact này, không gọi là bản cuối sau khi mã viewport thay đổi.

**Bản cuối** dùng `SmartGarden.Editor.Phase09Build.BuildLeafPhotoR2`, APK `unity/SmartGardenAR/Builds/SmartGarden-v2-leaf-photo-20261030-r2.apk`: **79.126.940 bytes**, SHA256 **`ec23ec3436c8c0c749b3f6f1d38e7316ab0c8bc35b340f0a459c4ce7f7bdf05d`**. `build-r2/build.json`: succeeded, 0 errors, 87,13 s. `build-r2/apk-inspection.json`: PASS, package `com.smartgarden.ar.v2`, ARM64 IL2CPP, min26/target36, chữ ký v2, INTERNET+CAMERA, không bắt buộc ARCore, không quyền phone-state/legacy-storage. Shader `SmartGarden/PhotoLeaf` được đóng gói (manager kiểm độc lập APK).

`source-before-build-r2.json`/`source-after-build-r2.json`: 776 file Assets/ProjectSettings/package manifests. 774 hash bytes khớp trực tiếp; 2 file font/ProjectSettings chỉ chuẩn hóa CRLF→LF khi dọn side effect, bytes cuối bằng HEAD/index, không đổi nội dung. `validation-r2.json` ghi rõ đối chiếu newline. Baseline manager 426 file: 422 nguyên byte, chỉ 4 file hiện hữu thay đúng phạm vi feature. Test cuối `dashboard-final.xml` 1/1 PASS bổ sung assert đổi cây/reset trả viewport 610 px, trở lại cây có ảnh dùng 510 px. Chỉ sửa test harness sau build trung gian; mã cuối đã được build vào APK r2.

SDK license chỉ đọc từ file private hiện có, resource tạm và `.meta` đã dọn; scan evidence mới không chứa key, settings license tracked giữ nguyên. Ba file font/cache/settings sạch trước lượt được khôi phục nguyên nội dung checkout, giữ tất cả dirty file của user từ trước. Không còn process Unity khi bàn giao quyền GPU/Unity cho reviewer. Evidence/index hash ở `artifact-index-r2.json`; không cài điện thoại theo lựa chọn user “Để APK, tôi cài sau”.

Chưa cài APK vì điện thoại đã rút. Preview là ảnh dataset trong Unity, không phải camera mới chụp lá vật lý. Chưa nghiệm thu orientation/crop thực tế, ảnh nền khó, quyền camera/pause/resume, hai marker/rotation/touch, reset/persistence sau force-stop và FPS/memory trên Honor. Không ghi full PASS physical AR hoặc phần cứng.

Reviewer độc lập: `docs/reviews/LEAF-PHOTO-3D-2026-10-30-review.md` do manager sở hữu, implementation không sửa review.
