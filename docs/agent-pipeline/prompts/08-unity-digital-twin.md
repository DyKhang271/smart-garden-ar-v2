# Phase 08 — Unity: cây 3D "digital twin" héo hoặc tươi theo dữ liệu thật

> Phụ thuộc: Phase 07. Lane: Unity.
> Đầu vào: `AGENTS.md`, `docs/contracts/` (§4 PlantSummary, §7 health), handoff Phase 07.

## Vai trò
Bạn là lập trình viên Unity, phụ trách đồ họa và kỹ thuật. Bạn làm cây 3D phản ánh **trực quan và đúng** trạng thái của cây thật. Đây là phần "Digital Twin" để trình diễn, nên thay đổi phải dễ nhìn thấy ngay, mượt mà, và có cách ép trạng thái để demo nhanh.

## Mục tiêu
1. Prefab `PlantTwin` được dựng **thủ tục bằng code** (không phụ thuộc file 3D bên ngoài), có thể thay bằng model CC0 đẹp hơn sau này.
2. Hàm thuần `TwinStateMapper` ánh xạ `PlantSummary` sang `TwinVisualState`, có EditMode test.
3. `TwinStage` render ra RenderTexture hiển thị trong `PlantDetailPanel.TwinViewport`, xoay được bằng thao tác kéo.
4. Có bảng Debug ép trạng thái, dùng khi demo và khi test.
5. Prefab dùng lại được trong AR (Phase 09 đặt bản thu nhỏ lên chậu).

## KHÔNG làm
Không viết shader phức tạp, không mô phỏng vật lý. Dùng shader Lit của URP, đổi màu qua `MaterialPropertyBlock`.

## Thiết kế ánh xạ (ghi vào `unity/TWIN_MAPPING.md`)

| Đầu vào | Thuộc tính hình ảnh | Quy tắc |
|---|---|---|
| `health.components.soil` (s) | Độ rũ lá `droop` 0–1 | `droop = 1 − s`. Góc lá đi từ 15° (tươi) đến 75° (rũ). Thân cong thêm tối đa 20° |
| `health.value` (h) | Màu lá | Gradient: h = 1 là xanh lá đậm, h = 0.55 là vàng xanh, h = 0 là nâu |
| `health.components.temp` (t) và `temp_c` > 30 | Lá quăn mép | `curl = 1 − t` khi nóng. Scale theo chiều ngang của lá giảm tối đa 30% |
| `last_diagnosis` là bệnh và không `uncertain` | Đốm bệnh | Bật lớp đốm trên lá. Mật độ đốm theo `severity` trong advice: low 1, medium 2, high 3 |
| `soil_moisture_pct` | Màu đất trong chậu | Đất khô là nâu nhạt, đất ẩm là nâu sẫm, nội suy tuyến tính trong khoảng 20–80% |
| `pump_on` | Hạt nước | Particle System tưới từ trên xuống, chỉ chạy khi `pump_on = true` |
| `device_online = false` hoặc `state = unknown` | Xám hóa | Giảm bão hòa màu 80%, hiện biểu tượng mất kết nối, **giữ nguyên tư thế cuối** |
| Ban đêm (giờ VN 18:00–06:00) | Ánh sáng | Đổi màu đèn chính sang xanh lam tối. Chỉ để trang trí |

**Chuyển trạng thái mượt:** mọi tham số dùng `Mathf.SmoothDamp` với thời gian khoảng 1.5 giây. Không được giật khi có dữ liệu mới.

## Các bước

### Bước 1 — `TwinStateMapper` (hàm thuần, làm trước theo TDD)
- `static TwinVisualState Map(PlantSummary p, DateTime nowLocal)`. Kết quả gồm `Droop`, `LeafColor`, `Curl`, `SpotLevel`, `SoilColor`, `Watering`, `Greyed`, `IsNight`.
- EditMode test với ít nhất 6 trường hợp lấy từ fixtures: healthy, warning do khô, critical, bệnh, offline, `components` thiếu `light` vào ban đêm. Kiểm tra từng giá trị theo bảng ánh xạ, sai số cho phép 0.01.

### Bước 2 — `ProceduralPlant` (dựng hình)
- Chậu: hình trụ côn tự sinh mesh hoặc ghép từ primitive, cùng một đĩa đất có material riêng.
- Thân: 4–6 đoạn nối nhau theo dạng chuỗi transform, mỗi khớp có thể xoay để làm cong.
- Lá: 8–12 lá, mỗi lá là mesh dạng hình thoi cong (tự sinh, hai mặt) gắn vào **một pivot ở cuống lá**. Rũ lá bằng cách xoay pivot.
- Tham số hóa bằng seed để mỗi cây trông hơi khác nhau, dùng `plant_id` làm seed.
- Đốm bệnh: texture đốm sinh bằng code (vài chấm nâu có viền vàng), trộn vào material lá theo `SpotLevel`. Cách đơn giản nhất là có 4 biến thể texture đốm sinh sẵn rồi chọn theo mức.
- Có tham số `LOD`: bản chi tiết dùng trong dashboard, bản rút gọn (ít lá) dùng trong AR.

### Bước 3 — `PlantTwinController`
- Nhận `TwinVisualState` mục tiêu, nội suy mượt về trạng thái hiện tại rồi áp vào `ProceduralPlant`.
- Đăng ký `GardenStore.OnPlantUpdated` cho đúng `plant_id`, và hủy đăng ký trong `OnDestroy`.
- Dùng `MaterialPropertyBlock`. **Không** tạo material mới mỗi frame.

### Bước 4 — `TwinStage` trong scene `Main`
- Đặt ở vị trí xa camera UI, ví dụ (1000, 0, 0), với một camera riêng chỉ render layer `Twin` ra RenderTexture 1024×1024 (có anti-aliasing), gán cho `TwinViewport`.
- Thao tác kéo trên viewport để xoay quanh trục Y, chụm hai ngón để zoom có giới hạn. Dùng Input System hoặc sự kiện uGUI `IDragHandler`.
- Ánh sáng: một directional light và một ambient. Nền gradient nhẹ.
- Khi mở `PlantDetailPanel` của một cây thì gắn `plant_id` cho twin.

### Bước 5 — Bảng Debug (chỉ có trong development build hoặc khi bật cờ)
- Chạm 3 lần vào tiêu đề thì mở bảng có các slider soil, temp, health, các toggle "bệnh", "đang tưới", "offline", "ban đêm", và nút "Về dữ liệu thật".
- Khi đang ép trạng thái thì hiện nhãn "DEBUG" để không gây nhầm lẫn lúc demo.

## Định nghĩa hoàn thành (DoD)
- [ ] EditMode test của `TwinStateMapper` pass.
- [ ] Ở chế độ Mock: `plant-02` rũ dần và chuyển sang vàng theo dữ liệu. Bấm bơm thấy hạt nước rơi, độ ẩm tăng, cây tươi lại một cách mượt.
- [ ] Profiler trên điện thoại thật: cảnh twin không làm tụt FPS dưới 30. Ghi FPS và số draw call vào handoff.
- [ ] Có ảnh hoặc GIF so sánh 4 trạng thái (tươi, khô, bệnh, offline) ở `docs/report/img/twin-*.png`.
- [ ] Prefab `PlantTwin` (bản LOD thấp) thả vào scene trống vẫn tự chạy khi được gán `plant_id`, sẵn sàng cho Phase 09.

## Bàn giao
Ghi API của `PlantTwinController` (gán `plant_id`, chọn LOD, scale) cho Phase 09, cùng chi phí render đo được.
