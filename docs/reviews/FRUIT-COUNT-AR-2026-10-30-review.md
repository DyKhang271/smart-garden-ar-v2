> **Steering mới nhất02/11 — UI BỊ BÁC BỎ:** User yêu cầu tìm skill Unity UI trước khi tiếp tục. Đã cài/đọc2skill chính thức và ghi cách áp dụng tại [UNITY-UI-SKILLS-2026-11-02.md](UNITY-UI-SKILLS-2026-11-02.md). APK75cacc06 chỉ là checkpoint kỹ thuật, không phải UI đã duyệt; các lời mô tả modern/đẹp bên dưới là lịch sử hoặc ý định, không phải nghiệm thu thẩm mỹ. Unity/build/GPU đã trả manager; chưa sửa source/build lại trong lượt tìm skill.

# Review đếm trái và phóng lớn AR — 30/10/2026

Trạng thái: đang triển khai theo yêu cầu mới, chưa nghiệm thu. Implementation và reviewer dùng `gpt-6.1-sol/high`. Không cài điện thoại vì người dùng đã chọn để APK cài sau. Heartbeat tiếp tục dừng; yêu cầu nâng cấp model bệnh31/10 được chuẩn bị ở nhánh riêng, chưa thay baseline hay được cấp tài nguyên cạnh Unity.

**Steering mới02/11 sau preview bảng lớn:** user đã đồng ý kích thước, nhưng yêu cầu UX/UI hiện đại và đẹp hơn vì bản phẳng còn thô. Không chốt APK từ `large-panel-r2`. Giữ bảng88%/48dp và sửa cách trình bày thành dashboard: header/tabs/chip có phân cấp, health summary,4thẻ cảm biến có icon, cảnh báo riêng và nhóm hành động chính/phụ, ảnh lá/quả có trạng thái riêng. Tái dùng `SurfaceGraphic`, `IconGraphic`, `Palette` của Main, màu xanh–kem, bo góc và khoảng cách thoáng; giữ toàn bộ mapping/guard và độ đọc/chạm. Mọi code triển khai/review tiếp tục gpt-6.1-sol/high.

Tham chiếu primary đã đọc02/11: [Google Design — Material3Expressive](https://design.google/library/expressive-material-design-google-research) (color/shape/containment/action hierarchy) và [Android — large/simple controls](https://developer.android.com/guide/topics/ui/accessibility/views/apps-views) (touch target≥48dp). Đây là hướng thiết kế áp dụng cho Unity, không phải tuyên bố app dùng native Material components. Preview mới phải kiểm healthy/offline/timeout/cảnh báo dài/uncertain/confirm và review ảnh quả; không tạo test chỉ để kiểm màu/bo góc.

Tiếp tục31/10 theo user sau khi lượt30/10 bị usage-limit. Không coi lượt lỗi giới hạn là handoff/hoàn thành. Đã resume đúng agent/model; không fallback.

## Hành vi cần kiểm

- Chụp ảnh các trái nhìn thấy, gợi ý vị trí/số trái và giai đoạn; cho xem, thêm, xóa, đổi loại trước khi lưu. Không gọi hình tròn/khối màu là kết quả CNN nhận dạng cà chua.
- Chín đỏ, đang chín vàng, chưa chín xanh và nhỏ. Cây 3D ở AR/dashboard phải hiển thị đúng số đã xác nhận theo từng loại; không cộng thêm trái trang trí hoặc cắt bớt số mà không báo.
- Số đếm là snapshot một ảnh đã xác nhận, có thể sai/bỏ sót do che khuất/ánh sáng. Không cộng nhiều góc chụp thành tổng cả cây. Chưa chụp khác với đã xác nhận0trái.
- Lưu/xóa/cách ly từng cây, ảnh và số luôn cùng phiên bản; hủy/chụp lại/lỗi ghi giữ snapshot cũ. Không làm mất ảnh lá đã lưu.
- **Đính chính trực tiếp02/11:** user muốn **bảng điều khiển AR lớn hơn**, không phải phóng cây lớn. Cây mặc định vừa phải; bảng chiếm phần chính portrait, chữ dễ đọc và nút dễ chạm. Bố cục cây lớn/panel nhỏ r4 không được chốt APK. Focus/zoom tùy chọn có thể giữ; marker EasyAR vẫn0,08m, không đổi thành ARCore.
- Giữ các luồng chụp lá/chẩn đoán, dữ liệu cảm biến, 2marker, drag/lifecycle và an toàn bơm. Không thực hiện bơm thật.
- Phải xem render Unity từ mã thật và ảnh trái thật, chạy kiểm phần mềm phù hợp, build/inspect APK mới. Render desktop không thay camera/FPS/marker trên Honor.

## Nguồn kiểm thử

Snapshot trước sửa: `.utmp/fruit-count-20261030/baseline.json`,680file trong phạm vi snapshot, gồm các file của tính năng lá trước đó; không reset các file dirty/untracked này.

Ảnh thật `unity/evidence/fruit-count-20261030/fixtures/laboro/` lấy từ [Laboro.AI](https://github.com/laboroai/LaboroTomato), commit `1afeb891086dedde0f2ee153d4df125a21852b13`. Giấy phép nguồn **CC BY-NC-SA4.0**; dùng fixture kiểm thử học tập phi thương mại, không đóng gói ảnh vào APK. Provenance/hash nằm trong `provenance.json`. Chỉ ảnh `raw_` là đầu vào detector; ảnh `ann_` là hình tham chiếu nhãn upstream, không phải input hoặc kết quả của app.

Không nhập model/train/eval của Task05, không dùng số liệu mAP từ model công bố làm độ đúng của bộ xử lý trong app. Phần CV màu/hình nếu dùng phải ghi rõ là gợi ý, đánh giá sai/bỏ sót thật và có luồng hiệu chỉnh.

## Quyết định chất lượng31/10

CV màu/hình không được chọn làm bộ đếm tự động: trên hai ảnh raw gợi ý29/6 và86/22 so với số tham chiếu; thử đường viền chặt hơn vẫn44/6 và56/22, phần lớn là lá. Không coi lượt sửa tay thành6 là độ đúng tự động.

Chuyển sang thử mô hình **chỉ nhận diện trái** có sẵn [Laboro YOLOv8](https://huggingface.co/DavidAtRedpine/sentis-LaboroTomatoYoloV8), commit `2ae85999b9db203a6403549d991d7e9123fea2fe`. ONNX44.739.449bytes, SHA256 `0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a`, metadata6lớp thống nhất classes.txt. Card ghi GPLv3, metadata ONNX ghi AGPL-3.0, dataset CC BY-NC-SA4.0; giữ nguồn/thông báo giấy phép, không gán MIT. Đây không phải model bệnh của Task05 và không đụng baseline chẩn đoán lá.

Lượt CPU ban đầu của implementation (`pretrained-model/cpu-evaluation.json`): score0,45/NMSIoU0,45, ảnh1066 có6đề xuất/6khớp/0bỏsót; ảnh1246 có24đềxuất/22khớp/2chưakhớp/0bỏsót bằng phép ghép tâm1-1. Có trái cắt mép ảnh cần xem lại. Khoảng0,18s/ảnh trên CPU laptop2threads, không phải latency điện thoại. Đây là2ảnh development từ dataset có thể trùng tập train của model, chỉ chứng minh pipeline/khả năng gợi ý, không phải kiểm mù hay accuracy thực địa. Unity/Android và kết quả gợi ý giai đoạn vẫn cần kiểm độc lập.

Đang tích hợp Unity AI Inference có pin phiên bản. Bản2.4.1 vấp lỗi UAC0005 với Unity6000.6; implementation kiểm nguồn registry2.6.1 có xử lý API tương ứng, không tắt analyzer để che lỗi. Kết quả build cuối chưa có.

## Finding

Các vị trí sau là bản đầu được đọc, có thể đổi sau sửa. Đã gửi implementation; chưa kết luận PASS.

| ID | Vị trí bản đầu trong Scripts | Tái hiện/đường lỗi | Trạng thái |
|---|---|---|---|
| FC-1 | `Twin/FruitPhotoCounter.cs:21,73` | Một trái đổi màu chứa2mảng màu được chia thành2component và chưa có suppression giữa các màu; có thể gợi ý đếm đôi. Cần ca1trái2màu và báo sai/bỏ sót thật trên ảnh raw. | Đã giao sửa/kiểm |
| FC-2 | `Twin/FruitPhotoAppearance.cs:61` | Tìm parent GrowthRoot trong khi V3 dùng AboveSoil; quả fallback vào root nên không đi theo thân. Đổi parent cần đổi tọa độ vì AboveSoil offset0,28. | Đã giao sửa/kiểm |
| FC-3 | `Twin/FruitPhotoStore.cs:39,52,59` | PNG decode exception thiếu finally hủy texture; chữ ký PNG/IHDR chưa kiểm đủ. Save có thể ghi PNGbase64+marks vượt giới hạn4MiB của Load. | Đã giao sửa/kiểm |
| FC-4 | `AR/ArGardenRuntime.FruitPhoto.cs:36,45` | Không có snapshot bị gán “cây đang lớn”, suy giai đoạn cây khi chưa có bằng chứng. Phải là chưa đếm, khác với đã xác nhận0. | Đã giao sửa/kiểm |
| FC-5 | `AR/ArGardenRuntime.FruitPhoto.cs:42` | RefreshUI mỗi giây gọi Load đọc/parse toàn ảnhPNGbase64 cho từng cây, gây I/O/cấp phát lặp. Cache summary phải không làm editpending đổi snapshot đã lưu trước xác nhận. | Đã giao sửa/kiểm |
| FC-6 | `AR/ArGardenRuntime.Focus.cs:50` | everTracked01true nhưng01đãmất,02đangtrack: OpenFirstFocus chọn01 thay02 vì xét ever trước. | Đã giao sửa/kiểm |
| FC-7 | `AR/ArGardenRuntime.Focus.cs:32,64` | RenderTexture768×1024 và RawImage880×1040 khác tỷ lệ, kéo méo hình quả. | Đã giao sửa/kiểm |
| FC-8 | `Twin/TwinStage.cs:34` | Khi không có ảnh lá, viewport510px chồng dòng fruitNote448..524. Cần khoảng cách riêng cho fruit-only và fruit+leaf, unknown/zero/reset/đổi cây. | Đã giao sửa/render kiểm |
| FC-9 | `Twin/FruitPhotoAppearance.cs:21` | Lượt EditMode đầu31/10 tái hiện Bind trước Awake: decorative chưa khởi tạo. | Implementation đã sửa init trướcBind; chờ reviewer kiểm |
| FC-10 | `AR/ArGardenRuntime.cs:355,594` | Luồng chụp quả vẫn hiện shutter/status “Chụp ảnh lá” vì hard-code cho mọi mục đích. | Reviewer độc lập phát hiện từ nguồn; đã giao sửa |
| FC-11 | `AR/ArGardenRuntime.FruitPhoto.cs:48,100` | Chụp quả rồi mất marker khi xem review, nhấn Chụp lại gọi BeginFruitPhoto bị guard tracked chặn im lặng; cần giữ ID đã chọn và cho retry/hiện hướng dẫn. | Reviewer độc lập phát hiện từ nguồn; đã giao sửa/kiểm |
| FC-12 | `AR/ArGardenRuntime.FruitPhoto.cs`, `RedrawFruitReview` | Render thật `nn-playmode-r2/fruit-photo/raw_IMG_1246.png-automatic-review.png`: số1–9 rõ nhưng10–24 đều thành `...` trong nút46×46/defaultfont. Không thể đối chiếu gợi ý; ảnh dày còn có marker che nhau. Cần label đọc đủ tới512 và đường chọn từng quả khi marker chồng. | Manager phát hiện khi xem render; đã giao sửa/kiểm trước APK |
| FC-13 | `AR/ArTwinPresentation.cs` / `ArGardenRuntime.cs`, bố cục mặc định | Preview r4/default-ar-50cm.png1080×1920 có panel chỉ≈322px rộng; text≈10,5px và nút≈35px cao. User02/11 xác nhận muốn panel to, không muốn cây to. Fit frustum không chứng minh dễ dùng. Cần cân lại panel/cây, kiểm render chữ/hit-target thực. | Đã giao sửa, chặn finalAPK theo ý mới |
| FC-14 | `Tests/PlayMode/FruitPhotoRuntimeTests.cs:180`, `PinnedNeuralModelCountsRawFruitPhotosOnCpuAndGpu` | `DetectAsync(raw)` có thể fallbackCPU hoặc chọnCPU khi không supportcompute nhưng file luôn đặt `unity-gpu.json`. Parity số học của2file không chứng minh đã chạyGPU. Cần lưu actualbackend/fallback hoặc assert pathGPU trước khi gán nhãn. | Reviewer nguồn phát hiện02/11, đã giao sửa bằng chứng |
| FC-15 | `AR/ArGardenRuntime.Focus.cs`, `UpdateFocusView` | Panel HUD mới tắt `focusEntrance` cũ một lần, nhưng `UpdateFocusView` bật lại mỗi frame khi không chụp/review. Nút cũ xuất hiện cùng nút header mới, có thể che footer. Cần giữ một entrance phù hợp screenPanels. | Manager phát hiện nguồn02/11 trong lúc đổi panel, đã giao sửa |
| FC-16 | `AR/ArGardenRuntime.cs`, `ConfirmPump`/`SendMockPump` | Prompt chỉ dựng một lần theo giá trị slider5; đổi slider sang20 nhưng prompt vẫn hỏi5, lệnh lại dùng20. Cần text theo giá trị sống và plantID đã giữ, kiểm prompt/duration gửi khớp, chỉ Mock. | Reviewer nguồn phát hiện02/11, đã giao sửa |

Kiểm bổ sung bắt buộc: focus/UI/render phải tắt trước lấy ảnh camera; ba mục đích chụp lá/chẩn đoán/quả phải loại trừ nhau; hủy/retry/back giữ snapshot cũ và giải phóng ảnh pending.

Lượt EditMode đầu31/10 của implementation149/152: hai ca1trái2màu còn tạo3peak và lỗi initFC-9. Kết quả thử này không phải nghiệm thu; agent đã sửa distance-local-max/init và chạy lại. Các log/XML cũ giữ nguyên để đối chiếu.
