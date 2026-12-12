# Kiểm tra ảnh và mã chậu trong Unity

Các tệp trong thư mục này nằm ngoài `Assets`. Giữ chúng khi dọn thư mục `evidence`. Cần tải đủ Git LFS để Unity đọc được các tệp PNG.

- [Ảnh thử đếm quả](fruit/README.md) gồm hai ảnh gốc và dữ liệu cố định phục vụ kiểm tra bố cục.
- `markers/pot-03-color.png` là ảnh màu đã cấp trong lần kiểm tra backend ngày 06/11/2026, lấy từ `selfserve-plants-20261105-independent/backend/r3/marker-0.png`. Dữ liệu RGB đã được đối chiếu với `target_png("pot-03", monochrome=False)`.
- `markers/pot-03-honor-mock.png` là bản PNG dùng kiểm tra thao tác lưu và xuất mã chậu.
- Ảnh điện thoại riêng `unity/evidence/phase09/phone/raw/leaf-user-21oct.jpg` không đi kèm kho mã. Bài `HistoricalClutteredScreenPhotographIsRejected` báo bỏ qua khi thiếu ảnh này. Bài `ClippedLeafOnClutteredScreenIsRejected` luôn thử trường hợp lá bị cắt trên nền rối bằng dữ liệu tổng hợp.

## Chạy lại các bài cần môi trường riêng

Trong Unity 6000.6.0f1, đặt Game View dọc 1080 × 1920. Khi chạy qua dòng lệnh có thể dùng `-executeMethod SmartGarden.Editor.InteractivePreview.ConfigurePortrait` với `-runTests -testPlatform PlayMode`. Ghi kết quả mỗi lần chạy vào thư mục mới bằng biến `SG_TEST_EVIDENCE_DIR`.

1. Chạy `ActualTakeCapturePreservesScreenPatchPixelsAndExcludesVisibleHudAndTwinWithoutNeuralForward` trong Editor có Game View, bỏ cờ `-batchmode`. Bài này cần Unity kết thúc một khung hình thật để kiểm tra ảnh chụp.
2. Chạy nhóm nhận diện mã chậu EasyAR trong một lượt riêng có giấy phép Windows hợp lệ. Nhật ký `Custom Camera timed out` cho biết giới hạn phiên đã hết. Lượt này dùng khung hình tổng hợp, không cần camera thật.
3. Chạy `JpegPixelLayoutTests` và `OfflineDiseaseParityTests` trong EditMode để đối chiếu hướng JPEG và kết quả chẩn đoán với bộ mẫu của phiên bản phát hành.
