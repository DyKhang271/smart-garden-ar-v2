# Phase 09 — Unity AR: neo thông tin lên chậu, chụp lá chẩn đoán, điều khiển bơm

> Phụ thuộc: Phase 07 (bắt buộc), Phase 08 (để có twin thu nhỏ). Cần Phase 04 và 06 để tích hợp thật, nhưng có thể làm trước ở chế độ Mock. Lane: Unity.
> Đầu vào: `AGENTS.md`, `docs/contracts/` (§1 marker, §4 Diagnosis/Pump, §5), handoff Phase 06, 07, 08.

## Vai trò
Bạn là lập trình viên AR. Khi người dùng hướng camera vào chậu, app nhận ra **đúng chậu** nhờ marker, hiện bảng chỉ số trực tiếp ngay trên chậu, cho phép chụp lá để chẩn đoán và hiển thị kết quả cùng hướng dẫn xử lý **trong không gian AR**.

## Mục tiêu
1. Scene `AR` với AR Session và XR Origin (lấy từ template), `ARTrackedImageManager` dùng thư viện ảnh `pot-01`, `pot-02`.
2. Nhận ra marker thì tra ra cây tương ứng và gắn `PlantInfoPanel` (world-space) bám theo marker.
3. Luồng chụp lá: khung ngắm, chụp frame từ camera AR, crop, gửi `Diagnose`, hiện kết quả và lời khuyên trong AR. Có luồng riêng cho kết quả không chắc chắn.
4. Bơm nước ngay trong AR, có hộp xác nhận và trạng thái từ WS.
5. Xử lý khi mất tracking hoặc mất mạng một cách mượt, không crash.

## KHÔNG làm
- Không dùng plane detection để đặt vật thể bằng tay.
- Không làm object detection để tìm lá.
- Không chạy model trên máy.

## Marker vật lý (ghi vào `unity/MARKERS.md`)
- Tự sinh ảnh marker bằng Python (`scripts/make_markers.py`):
  - Ảnh vuông 1024 px, **nhiều chi tiết và độ tương phản cao, không lặp mẫu**: nhiều hình khối ngẫu nhiên với màu sắc khác nhau.
  - Kèm chữ "POT 01" hoặc "POT 02" lớn ở góc để người nhận ra.
  - **Không dùng mã QR trơn** vì có quá ít điểm đặc trưng không lặp.
- Nếu có công cụ `arcoreimg` của ARCore SDK: chạy `arcoreimg eval-img --input_image_path=…` và chỉ chấp nhận ảnh đạt điểm ≥ 75. Ghi điểm vào MARKERS.md. Nếu không có thì ghi vào mục BLOCKED để con người chạy.
- In marker kích thước **8 cm × 8 cm** trên giấy mờ (không bóng). Dán lên que cắm vào chậu hoặc mặt trước chậu. **Kích thước vật lý trong Reference Image Library phải đúng 0.08 m.**
- Tên ảnh trong library bằng `marker_id` (`pot-01`). Ánh xạ sang cây bằng `GardenStore` tìm cây có `marker_id` tương ứng.

## Các bước

### Bước 1 — Cấu hình scene `AR`
- Bắt đầu từ scene mẫu của template. Xóa nội dung demo nhưng giữ AR Session và XR Origin.
- Kiểm tra URP Renderer có **AR Background Renderer Feature**. Nếu thiếu, camera sẽ hiện màn đen.
- Thêm `ARTrackedImageManager` gắn thư viện `PotMarkers`. `maxNumberOfMovingImages` bằng 2. Tắt các manager không dùng (plane, point cloud) cho nhẹ.
- **AR Foundation 6 dùng sự kiện `trackablesChanged`.** `trackedImagesChanged` cũ đã bị đánh dấu obsolete. Kiểm tra API đúng với phiên bản package đang cài.
- Kiểm tra trạng thái hỗ trợ ARCore (`ARSession.CheckAvailability`, `ARSession.state`). Nếu thiết bị không hỗ trợ hoặc chưa cài Google Play Services for AR thì hiện thông báo tiếng Việt và nút quay lại.

### Bước 2 — `MarkerBinder`
- Xử lý theo trạng thái của ảnh được track:
  - `added`: tạo `PlantAnchorRoot` làm con của tracked image.
  - `updated` với `TrackingState.Tracking`: hiện đầy đủ.
  - `updated` với `TrackingState.Limited`: làm mờ còn 40% và hiện "Đang tìm chậu…".
  - `removed`: hủy.
- Marker không có cây tương ứng thì hiện nhãn "Chậu chưa đăng ký: pot-03".
- `PlantAnchorRoot` gồm:
  - `PlantInfoPanel`: Canvas World Space, rộng khoảng 0.18 m, đặt **phía trên** marker khoảng 0.12 m, **luôn quay về phía camera** (chỉ xoay quanh trục Y), chữ đủ lớn để đọc ở khoảng cách 50 cm.
  - `PlantTwin` bản LOD thấp, cao khoảng 0.06 m, đặt cạnh panel. Tùy chọn, có nút ẩn hiện.
- `PlantInfoPanel` hiển thị: tên cây, HealthBadge, bốn chỉ số, thời gian cập nhật, biểu tượng online, cảnh báo đang mở. Có ba nút lớn: **Chụp lá**, **Tưới**, **Chi tiết** (mở `Main` ở cây này).
- Tương tác với UI world-space: gán **Event Camera** của Canvas là camera AR, dùng `GraphicRaycaster` thường, và EventSystem dùng `InputSystemUIInputModule`. Kiểm tra chạm được trên máy thật, kể cả khi panel nằm nghiêng.

### Bước 3 — Luồng chụp lá
1. Bấm "Chụp lá" thì vào chế độ chụp: overlay màn hình có **khung vuông hướng dẫn** ở giữa với dòng "Đưa một lá vào khung, giữ yên", và một nút chụp.
2. Chụp:
   - Dùng `ARCameraManager.TryAcquireLatestCpuImage(out XRCpuImage img)`.
   - Gọi `img.Convert(...)` sang `RGBA32`, sau đó **luôn `Dispose()`**.
   - Xoay ảnh đúng theo hướng màn hình: ảnh CPU là ảnh cảm biến, thường nằm ngang, nên phải xử lý xoay cho portrait.
   - Crop phần tương ứng với khung hướng dẫn, resize sao cho cạnh ngắn bằng 512 px, encode JPEG chất lượng 85.
   - Không đặt `Texture2D` mới mỗi lần mà dùng lại buffer.
3. **Độ phân giải:** ảnh CPU mặc định của ARCore thường chỉ 640×480. Khi vào scene, duyệt `ARCameraManager.GetConfigurations()` và chọn cấu hình có ảnh CPU lớn nhất mà máy hỗ trợ (ưu tiên ≥ 1280×720). Ghi cấu hình đã chọn vào log.
4. Development build lưu ảnh vừa gửi vào `Application.persistentDataPath/debug/last.jpg` và hiện thumbnail nhỏ, để kiểm tra hướng và vùng crop.
5. Gửi `IGardenApi.Diagnose(plantId, jpg)`, hiện "Đang phân tích…" với hiệu ứng chờ. Timeout 60 giây.
6. **Kết quả** hiện bằng `DiagnosisPanel` world-space, thay chỗ của `PlantInfoPanel`:
   - Có kết quả chắc chắn: tên bệnh tiếng Việt, thanh độ tin cậy, mức độ (màu và chữ), danh sách "Làm ngay" và "Phòng ngừa", nguồn tham khảo (bấm vào mở URL), nút "Xong".
   - `uncertain = true`: "Chưa chắc chắn" kèm gợi ý (đủ sáng, chỉ một lá, lá chiếm phần lớn khung, không mờ) và nút "Chụp lại". **Không hiện lời khuyên.**
   - Lá khỏe: thông báo tích cực và mẹo chăm sóc ngắn.
   - Lỗi `MODEL_UNAVAILABLE` hoặc mất mạng: thông báo dễ hiểu và nút thử lại.
7. Sau khi có kết quả, `GardenStore` nhận sự kiện `diagnosis`, twin và health tự cập nhật (giới hạn do bệnh).

### Bước 4 — Tưới trong AR
- Bấm "Tưới" mở hộp xác nhận world-space: slider thời gian, nút "Tưới" và "Hủy". Dùng lại logic trạng thái lệnh của Phase 07, không viết lại.
- Khi `pump_on` thì twin nhỏ hiện hạt nước, và panel hiện thời gian đếm ngược.

### Bước 5 — Độ bền
- Chuyển scene `AR` ↔ `Main` nhiều lần không rò bộ nhớ: hủy đăng ký mọi sự kiện, dọn `XRCpuImage`.
- App vào nền rồi quay lại: AR Session tiếp tục chạy, WebSocket kết nối lại.
- Mất mạng trong AR: panel hiện số liệu cuối kèm "Mất kết nối", nút Tưới bị khóa.

## Định nghĩa hoàn thành (DoD) — làm trên điện thoại thật
- [ ] Nhận ra `pot-01` và `pot-02` ở khoảng cách 30–80 cm, ánh sáng trong phòng bình thường. Panel bám ổn định. Ghi thời gian từ lúc hướng camera tới lúc panel hiện (trung bình 10 lần) vào `docs/report/metrics/ar_detect.csv`.
- [ ] Chụp lá thật thì ảnh debug đúng hướng, đúng vùng crop, cạnh ngắn ≥ 448 px. Kèm ảnh mẫu ở `docs/report/img/ar-capture-*.jpg`.
- [ ] Chụp ảnh lá bệnh (in từ PlantDoc, hoặc hiển thị trên màn hình khác) thì nhận kết quả bệnh và lời khuyên trong AR. Chụp tay hoặc vật không phải lá thì đa số trả "Chưa chắc chắn".
- [ ] Đo thời gian từ lúc bấm chụp tới lúc có kết quả (10 lần, ghi trung vị và p95) vào `docs/report/metrics/diagnose_e2e.csv`.
- [ ] Tưới trong AR đủ vòng trạng thái. Twin nhỏ hiện hạt nước.
- [ ] Chuyển scene 10 lần liên tiếp không crash. Bộ nhớ không tăng mãi (dùng Profiler).
- [ ] Có video quay màn hình 60–90 giây của toàn bộ luồng AR, đặt ở `docs/report/video/ar-demo.mp4`. Video này cũng là **phương án dự phòng khi demo trực tiếp thất bại**.

## Bàn giao
Ghi các điều kiện cần để AR ổn định (ánh sáng, khoảng cách, góc nghiêng), cấu hình camera đã chọn, và hạn chế đã biết. Những thông tin này đi vào runbook demo ở Phase 12.
