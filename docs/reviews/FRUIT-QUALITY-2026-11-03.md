# Đếm quả — giảm nhận nhầm lá/nền, 03/11/2026

User cho tiếp tục giao diện AR và nâng bộ đếm; xác nhận lỗi chính **lá/nền bị nhận thành trái**. Đây là phạm vi bộ nhận quả, không resume Task05/revision02 hay thay baseline bệnh.

## Hiện trạng và cổng kiểm

FruitPhotoDetector dùng pretrained Laboro Tomato YOLOv8 ONNX, SHA `0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a`, score0,45, NMS class-agnostic0,45. Hai ảnh development công khai trước đây cho6/24proposal và chỉ kiểm pipeline; không phải bằng chứng tổng quát hóa. Chưa có ảnh lỗi của user để tái hiện trường hợp cụ thể. Không suy nhận nhầm là do một nguyên nhân trước khi đo.

1. Audit luồng chụp/letterbox/RGB/tọa độ/overlay/NMS và model provenance.
2. Tạo bộ kiểm có ảnh chỉ lá/nền/đất và ảnh quả nhiều màu/kích thước; provenance, reference labels và khóa split trước chọn thay đổi. Tách ảnh phát triển cũ và dữ liệu có thể trùng train.
3. Đo precision, recall, số false-positive trên ảnh âm, false-alarm rate và count MAE. So sánh cùng ảnh/cùng preprocessing; không chỉ báo số đếm khớp hai ảnh.
4. Chỉ đưa thay đổi vào app khi có bằng chứng giảm nhận nhầm mà vẫn kiểm mức bỏ sót, parity/backend và thời gian chạy. Không nâng threshold mò, không lọc HSV loại quả xanh, không thay lỗi bằng trả0 âm thầm.

## Điều phối

- UI implementer `/root/ar_ui_finish_1103`: gpt-6.1-sol/high, độc quyền Unity/GPU tới handoff, hoàn thiện Field Lens từ r5. Không APK/ADB/install trước preview review.
- Fruit implementer `/root/fruit_quality_1103`: gpt-6.1-sol/high, source/research/pure tests trước; chưa grant inference/train/GPU trong lúc UI active.
- Manager kiểm độc lập, chỉ sửa quản lý/review. Không reset/stage/commit/push, không hardware, heartbeat giữ PAUSED.
- Agent UI/reviewer cũ tối02/11 failed usage-limit; XML r5 có2/2PASS do tác giả, không coi lỗi limit là final handoff hoặc nghiệm thu độc lập.

Kết quả đang chờ đo. Không hứa độ đúng ngoài vườn hoặc gán số desktop thành số điện thoại.

## Khóa dữ liệu và baseline CPU thật

User bổ sung lỗi xảy ra **trong Unity trên máy tính**, không mặc định quy về APK cũ. Sau UI13/13 independentPASS, reviewer nhãn kiểm toàn ảnh và manager pin manifest `1b20a24924d0a0603c9390dda6cefb38ecc95cfce726b3956ad30ffe35d4a79f`. 40ảnh canonical512:20lá +14background +6positive/20quả; loại6crop mơ hồ trước score. Raw AgRob449ảnh/6084box không exhaustive theo policy quả nhìn thấy; đã giữ nguyên và không dùng làm GT hoàn chỉnh. Tên hai prefix đều06Aug, không recover mapping ngày08, nên **toàn bộdevelopment, hai sourcegroups, không holdout**.

CPU-only baseline pinmodel cũ, score0,45/NMS0,45,40ảnh/2threads,11,13giây, exit0. Source/tensor/output giữ tại `ml/experiments/fruit20261103/runs/baseline-cpu-01/`:

| Chỉ số | Kết quả tác giả; reviewer đang audit |
|---|---:|
| TP / FP / FN, IoU≥0,5 |7 /1 /13|
| Precision / Recall |0,875 /0,35|
| CountMAE trên6positive |2,0quả/ảnh|
| CountMAE gộp40ảnh |0,30; bị34ảnhâm làm nhỏ, không dùng che kết quảpositive|
| Ảnhâm có falsealarm |0/34; Wilson95upper≈0,1015, không chứng minh lỗi user đã hết|

Tác giả xem FP1 là boxgộp nhiều quả trên ảnhpositive, chưa phải lá/nền. Chưa tái hiện trường hợp user. Watchdog đo nhầm PIDvenvlauncher, nên **không xác minh được peakRAM NN≤1GiB**; giữ log thật, không đổi4,4MB thành số đo NN.

Manager cấp lượt tiếp test-only Unityproductionparity: tối đa50forwards/600giây, strictCPU/GPU/backend/tensor/canonical512 và kiểmcapture nếu làm được; chỉ thêm `FruitQualityRuntimeTests.cs`+meta, chưa sửa detector/UI/modelrelease hoặc APK. Các ảnh crop150→512 là diagnostic, chưa chứng minh Graphics.Blit/camera thật. Sau handoff phải review kết quả độc lập. Task05/revision02/baseline bệnh và heartbeat không thay đổi.
