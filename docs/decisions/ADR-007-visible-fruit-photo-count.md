# ADR-007 — Đếm quả nhìn thấy trong một ảnh, xác nhận trên máy

- Chốt thiết kế 31/10/2026 theo yêu cầu user; phạm vi Unity, EasyAR/V3. Không đổi REST/MQTT/WS và không dùng model bệnh lá cho chức năng này.
- **Thay thiết kế CV ban đầu:** HSV/component cho 29 gợi ý trên ảnh tham chiếu 6 quả và 86 trên ảnh 22 quả, nhiều lá bị nhầm. Hough/gradient thử nghiệm cũng không đạt. Không đóng gói các thuật toán đó làm bộ đếm tự động; giữ mã/bằng chứng thử thất bại trong evidence để audit.

## Tích hợp bộ đếm huấn luyện của dự án — 03/12/2026

Luồng Đếm quả trong mã nguồn Unity dùng `TomatoTree.onnx` từ gói Kaggle phiên bản `376045640`. Nguồn gốc, SHA-256 của gói, trọng số và bản ONNX nằm trong `Assets/_Project/Resources/FruitDetector/tomato-tree-provenance.json`. Mô hình Laboro và bài kiểm tra đối chiếu với kết quả Laboro đã khóa vẫn có thể chạy riêng.

Đầu vào giữ RGB float32 NCHW `1×3×640×640` với letterbox 114/255. Đầu ra `1×5×8400` gồm xywh và điểm cho một lớp cà chua. Chọn điểm lớn hơn 0,425, NMS IoU 0,70 trên tọa độ model. Màu ước lượng từ vùng giữa hộp quả bằng pixel đủ sáng và đủ bão hòa. Khi màu không rõ, giao diện dùng nhóm vàng làm giá trị đề xuất để người dùng kiểm tra. Nhóm màu và kích cỡ 3D là quy ước minh họa như trước. Snapshot mới ghi mã `tomato-tree-kaggle-376045640`.

Bộ phát triển nội bộ 40 ảnh cho sai số trung bình trên 6 ảnh có quả là 1,17 quả (Laboro 2,00), recall theo IoU 0,5 là 60% (Laboro 35%). Có một ảnh chỉ lá bị nhận nhầm trong 20 ảnh và 0 trong 14 ảnh chỉ nền. Xem `unity/evidence/tomato-tree-20261203/development-comparison.json`. Đây là bộ ảnh phát triển, hiệu quả trên camera và vườn thực tế còn cần đo.

## Bộ nhận diện Laboro dùng để đối chiếu

Dùng ONNX Laboro Tomato YOLOv8 do DavidAtRedpine công bố, pin commit `2ae85999b9db203a6403549d991d7e9123fea2fe` tại [nguồn model](https://huggingface.co/DavidAtRedpine/sentis-LaboroTomatoYoloV8/tree/2ae85999b9db203a6403549d991d7e9123fea2fe). File `laboro_tomato_yolov8.onnx`: 44.739.449 bytes, SHA256 `0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a`. Không tải/chạy `.pt` pickle, không train/fine-tune. Đây là model chuyên nhận quả cà chua; không dùng bộ nhận bệnh lá hay suy số quả từ cảm biến.

Model input RGB float32 NCHW `1×3×640×640`, output `1×10×8400`: xywh và6 score `b_fully_ripened, b_half_ripened, b_green, l_fully_ripened, l_half_ripened, l_green`. Letterbox giữ tỷ lệ, padding114/255, RGB0–1, tọa độ tensor từ trên xuống. Score≥0,45, NMS **không phân lớp** IoU0,45 loại box trùng cho cùng quả dù khác nhãn chín. Gộp hai nhóm b/l thành đỏ/vàng/xanh; xanh minh họa nhỏ, vàng vừa, đỏ lớn. Cỡ model/ảnh không phải đo cm và nhóm màu không chứng minh độ chín sinh học. Người dùng có thể sửa nhãn.

Chạy offline bằng Unity `com.unity.ai.inference` **2.6.1**, GPUCompute khi hỗ trợ, fallbackCPU nếu GPU lỗi; await readback rồi mới giải phóng worker/tensor. Mỗi lần chụp xử lý một ảnh, không chạy inference liên tục trên camera. 2.4.1 được thử trước nhưng bị Unity6000.6 chặn UAC0005 trong PluginInterfaces; bản2.6.1 có sửa chính thức cho `UNITY_6000_5_OR_NEWER`, không sửa package cache hay tắt analyzer. [Hướng dẫn cài](https://docs.unity3d.com/Packages/com.unity.ai.inference@2.6/manual/install.html), [API readback](https://docs.unity3d.com/Packages/com.unity.ai.inference@2.6/manual/read-output-async.html); đã đọc cả mã package cài thực tế.

Model card ghi GPLv3 nhưng metadata ONNX ghi **AGPL-3.0** (Ultralytics8.3.40). Giữ cả thông báo nguồn, full AGPL/GPL, và nguồn dữ liệu **CC BY-NC-SA4.0**; không gọi là MIT/permissive. Tài sản model/notice nằm trong `Resources/FruitDetector/`; provenance và bản upstream nguyên trạng trong evidence. Dùng cho demo học tập phi thương mại. Bất kỳ phân phối khác cần giữ các điều kiện/nguồn tương ứng, không tự suy rằng model card xóa điều kiện AGPL.

CPU ONNX Runtime mới chỉ dùng để kiểm model quả này trong venv riêng: 2ảnh raw Laboro cho6/6 và22/22 center tham chiếu được khớp, ảnh22 có thêm2box chưa khớp; cần đối chiếu thị giác riêng. Đây là ảnh phát triển công khai có thể trùng dữ liệu model, **không phải benchmark mù hoặc độ đúng ngoài vườn**. Không có ground truth nhãn chín ở bộ ví dụ này. Ảnh raw/ann fixture không đưa vào APK.

## Review, lưu và hiển thị

Sửa presentation05/11: nhãn số được clamp trong ảnh, tìm vị trí tránh đè khi≤128gợi ý và nối về tâm gốc nếu bị dời. Marks/bbox/confidence/count không đổi bởi layout. Ảnh rất dày vẫn có thể đè nhãn; Trước/Sau đưa ID đang chọn lên trên, đầy đủ số tới512. Review ghi Chưa xác nhận, không gọi gợi ý là ground truth. Cached24 vẫn24; ID17khuất/mơ hồ và24quảđỏmộtphần ởbiên không bị tự xóa để làm đẹp kết quả. Không đổi model/threshold hoặc coi sửa tay là bằng chứng độ đúng model.

- Mỗi lần lưu thay toàn bộ snapshot của riêng cây, chỉ quả nhìn thấy trong **một ảnh**, không cộng nhiều góc và không suy quả bị khuất. Review có ảnh và số trên từng box; chọn số đổi màu/xóa, chạm quả bị sót để thêm. Chỉ xác nhận mới ghi dữ liệu; hủy/chụp lại/lỗi ghi giữ snapshot cũ. Chụp lại dùng đúng ID đã chọn dù marker vừa mất.
- Xác nhận0 là số đo0 trong ảnh; xóa dữ liệu đưa về **chưa đếm**, không suy giai đoạn sinh trưởng. Ảnh lá/số đo/chẩn đoán giữ riêng.
- JSON có PNG cùng marker/màu/cỡ/score/modelID/timestamp trong một file thay nguyên tử theo plantID hợp lệ. Có giới hạn rõ512marker/ảnh, PNG≤1024mỗi chiều/3MiB, envelope≤4MiB; vượt giới hạn báo chụp nhóm nhỏ hơn, không cắt ngầm số đếm. Cache riêng summary, không chia sẻ object đang sửa với snapshot đã lưu.
- Dashboard và AR cùng appearance component: luôn ẩn quả trang trí V3; khi có snapshot vẽ đúng số đã xác nhận, gồm0. Một mesh quả lấy từ tài sản V3, ghép theo3màu; không tạo thêm quả vào tổng đã đo. Quả thuộc pivot AboveSoil và tọa độ được đổi theo offset0,28 để đi theo pose thân. Vị trí trên cây là phân bố minh họa, không tái dựng3D từ một ảnh.
- Cập nhật theo lời sửa rõ của user02/11: cần **bảng điều khiển lớn**, không phải phóng cây. Panel của chậu đang chọn chuyển lên HUD, rộng88% safe area, có cuộn; tái dùng handler/control hiện có, không clone world panel. Cây mặc định trở lại cỡ vừa0,16m, chỉ là thumbnail; view cây riêng có xoay/zoom vẫn tùy chọn. Marker EasyAR giữ0,08m và2marker. Đóng view/quay lại/chụp ảnh tắt camera/model riêng cùng toànHUD trước đọc pixel.
- Camera/FPS/GPU/marker thực tế trên Honor vẫn phải kiểm sau khi cài; user chọn để APK cài sau. Render/test desktop không thay kiểm thiết bị.


## Bảng điều khiển lớn — 02/11/2026

Tên cây có rect đủ cho font40; body font36 và chiều cao theo preferredHeight, nội dung timeout/cảnh báo dài không bị ellipsis. Vùng nhấn tối thiểu48dp đổi theo Screen.dpi/canvas.scaleFactor; khi DPI thiếu/sai dùng giả định chiều ngang360dp. Preview1080 ghi950,4px/88% panel, nút147,3px tương đương49,1dp **theo giả định DPI của harness**, không gọi147pixel là147dp hoặc nghiệm thu cảm ứng Honor. Có vùng cuộn cho toàn panel và nội dung chẩn đoán dài.

Chọn chậu là hành động rõ ràng, không tự đổi sang chậu khác khi mất marker. Chỉ một panel hiện tại được bật. Khóa chuyển chậu trong framing/processing/review và xác nhận tưới; ID ảnh và pumpPlantId được giữ riêng. Mất marker giữ panel đọc trạng thái; capture/ON dùng guard hiện hữu, OFF vẫn có thể nhận chạm khi API/device/chế độ cho phép. Modal tưới ở safeHUD/top sibling, nằm ngoài ScrollRect/RectMask2D, không cuộn theo panel; prompt cập nhật theo slider và chính pumpPlantId sẽ gửi lệnh. AR tưới thử giữ mock-only, không quyền bơm thật.

Bằng chứng backend trước31/10 chỉ chứng minh numerical parity vì lời gọi có fallbackCPU. Từ bản cuối, DetectWithInfoAsync trả Backend/FallbackReason; test GPU yêu cầu requireGpu=true và assert GPUCompute trước khi ghi tên unity-gpu. Sản phẩm vẫn có fallbackCPU, không đổi nhãn fallback thành GPU. Không tuyên bố mọi ONNX operator đều ở GPU hay hiệu năng trên Honor khi chưa đo.

## Giao diện AR hiện đại — steering 02/11/2026

User duyệt kích thước bảng nhưng yêu cầu hoàn thiện thẩm mỹ trước APK. Giữ rộng88%/48dp/safe area/cuộn; dùng SurfaceGraphic và IconGraphic đã có, Palette xanh315B3E–kemF4F5F0 của Main, thẻ bo góc, phân cấp chữ và hành động. Không thêm bitmap, dependency, blur hoặc đổi Main. Tham khảo [Material3Expressive](https://design.google/library/expressive-material-design-google-research) và [48dp Android](https://developer.android.com/guide/topics/ui/accessibility/views/apps-views).

Bảng đọc trực tiếp PlantSummary/GardenStore: health, timestamp/freshness,4sensor2×2, cảnh báo môi trường và trạng thái bơm tách riêng. Không parse anchorStatus đã format. Thiếu số đo hiện—; ngoại tuyến/số đo quá120giây không tô sức khỏe tốt. Số cũ vẫn xem được với nhãn rõ. Kết quả uncertain/advice/source giữ trong vùng chẩn đoán cuộn riêng; nút STOP nổi rõ khi có trạng thái đang tưới/chờ/chưa xác nhận. Ảnh lá/đếm quả thành hai thẻ riêng, xóa vẫn xác nhận, ID của tác vụ không đổi khi chọn chậu bị khóa.

Review ảnh và view cây có cuộn trên màn thấp, cùng hình dạng/màu nút, mục tiêu nhấn144referencepixels (48dp theo360dp portraitfallback). Modal tưới tiếp tục nằm ngoài nội dung cuộn; vùng nhấn slider lớn nhưng track mảnh, prompt đổi theo đúng thời lượng/plantID gửi. Cần preview dữ liệu khỏe/ngoại tuyến/timeout+cảnh báo dài/uncertain/modal và kiểm logic sau source cuối; bản phẳng large-panel-r2 không là thiết kế cuối.
