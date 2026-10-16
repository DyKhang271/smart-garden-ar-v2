# Phase 07 — Unity: nền tảng, lớp mạng, bản đồ vườn 2D và dashboard

> Phụ thuộc: Phase 01 (fixtures). **Không cần backend để bắt đầu**: chế độ mock chạy từ fixtures. Lane: Unity.
> Đầu vào: `AGENTS.md`, `docs/contracts/` (§4, §5 và toàn bộ `fixtures/`), handoff Phase 01 (và Phase 04 nếu đã có).

## Vai trò
Bạn là lập trình viên Unity. Bạn dựng khung app vững để Phase 08 (3D) và Phase 09 (AR) chỉ việc cắm vào, gồm lớp dữ liệu, lớp mạng có chế độ mock, điều hướng giữa các màn, bản đồ vườn 2D và dashboard của từng cây.

## Về việc thao tác Unity Editor
- **Nếu agent có công cụ điều khiển Unity Editor** (Unity MCP hoặc Unity CLI): dùng nó để tạo project, cài package và dựng scene.
- **Nếu không có:**
  - Con người tạo project. Agent viết toàn bộ C# cùng một **Editor script dựng scene**: `Assets/_Project/Editor/SceneBuilder.cs` với menu `SmartGarden/Build Scenes`. Script này tạo scene, GameObject, gắn component và prefab bằng code.
  - Nhờ vậy scene **tái tạo được từ code**, review được qua git, và tránh xung đột merge file `.unity`.
  - Con người chỉ cần bấm một menu. Ghi rõ các bước bấm trong handoff.

## Mục tiêu
1. Project Unity 6 LTS tạo từ template **AR Mobile** (đã cấu hình sẵn URP, AR Foundation, ARCore). Build ra APK chạy được trên máy thật.
2. Có lớp mạng `IGardenApi` với hai bản cài đặt: `HttpGardenApi` (REST và WebSocket thật) và `MockGardenApi` (đọc fixtures, giả lập dữ liệu thay đổi).
3. Các màn: Bản đồ vườn 2D, Chi tiết cây (dashboard), Cài đặt. Có thanh tab để chuyển sang AR (scene thật làm ở Phase 09).
4. Có EditMode test parse toàn bộ fixtures vào DTO.

## KHÔNG làm
Không làm mô hình 3D (Phase 08). Không làm logic AR (Phase 09). Chỉ tạo scene `AR` trống làm chỗ giữ.

## Cấu hình project (ghi vào `unity/SETUP.md`, kiểm tra từng mục)
- Unity 6 LTS. Tạo từ template **AR Mobile** trong Unity Hub, đặt tại `unity/SmartGardenAR/`.
- Chuyển platform sang Android. Scripting backend IL2CPP, chỉ ARM64. Minimum API Level ≥ 24 (yêu cầu của ARCore).
- XR Plug-in Management, tab Android: bật ARCore. Đặt ARCore là **Required**.
- **Android chặn HTTP cleartext:** khi dev, backend thường chạy `http://192.168.x.x:8000`, nên phải bật Player Settings, mục *Allow downloads over HTTP*: chọn mức luôn cho phép, hoặc chỉ cho development build. Kiểm tra tên chính xác của các lựa chọn trong phiên bản Unity đang dùng. Khi deploy HTTPS (Phase 12) thì đặt lại "Not allowed".
- Packages: Newtonsoft Json (`com.unity.nuget.newtonsoft-json`), Input System (template đã có), TextMeshPro (Unity 6 đã gộp vào uGUI). Ghi phiên bản thực tế vào handoff.
- Active Input Handling: nếu chỉ bật Input System **mới** thì **không được** dùng `UnityEngine.Input` (`Input.GetTouch`… sẽ ném exception).
- Asset Serialization để Force Text. Bật Visible Meta Files (mặc định đã bật).

## Kiến trúc code (`Assets/_Project/`)
```
Scripts/
├── Core/      AppBootstrap.cs (DontDestroyOnLoad), AppConfig.cs (ScriptableObject + override bằng PlayerPrefs), ServiceLocator.cs (đơn giản)
├── Data/      DTO khớp schema: PlantSummary, Latest, Health, Reading(s), PumpRequest/Accepted/CommandStatus, Diagnosis, Advice, WsEvent (+ converter theo "type"), ApiError
├── Net/       IGardenApi.cs, HttpGardenApi.cs (UnityWebRequest), RealtimeClient.cs (WebSocket + fallback polling), MockGardenApi.cs, ApiResult<T>
├── State/     GardenStore.cs: cache danh sách cây, sự kiện OnPlantUpdated/OnDeviceStatus/OnPumpEvent/OnDiagnosis/OnAlert; nguồn sự thật duy nhất cho UI
├── UI/        Garden2D/, PlantDetail/, Settings/, Common/ (Toast, ConfirmDialog, LoadingOverlay, SparklineGraphic, HealthBadge)
└── Util/      MainThreadDispatcher.cs, TimeFmt.cs (UTC → Asia/Ho_Chi_Minh), Colors.cs (bảng màu trạng thái)
Editor/        SceneBuilder.cs
Resources/Fixtures/   bản copy fixtures (script Editor đồng bộ từ docs/contracts/fixtures)
Tests/EditMode/       ContractParsingTests.cs, HealthBadgeTests.cs, TimeFmtTests.cs
Scenes/        Bootstrap.unity, Main.unity, AR.unity
```

## Các bước

### Bước 1 — Dữ liệu và parse
- DTO dùng Newtonsoft với `[JsonProperty("snake_case")]`. Trường cho phép null theo hợp đồng thì dùng kiểu nullable (`float?`, `bool?`).
- `WsEventConverter` chọn lớp con theo trường `type`. `type` lạ thì bỏ qua và log warning, không ném lỗi.
- Editor menu `SmartGarden/Sync Fixtures` copy `docs/contracts/fixtures/*.json` (trừ thư mục `invalid/`) vào `Resources/Fixtures/`.
- **EditMode test:** parse **mọi** fixture hợp lệ không lỗi, và các trường quan trọng nhận đúng giá trị. Đây là test hợp đồng phía Unity.

### Bước 2 — Lớp mạng
- `IGardenApi`: `GetPlants`, `GetPlant`, `GetReadings(plantId, from, to, bucket)`, `RequestPump(plantId, action, durationS)`, `GetPumpCommand(cmdId)`, `Diagnose(plantId, jpgBytes)`, `GetDiagnoses`, `GetDisease`.
- Async: dùng thống nhất `Awaitable` hoặc `async/await` của Unity 6 (không trộn với coroutine).
- `HttpGardenApi`:
  - Gắn header `X-API-Key`, timeout 10 giây (60 giây cho `Diagnose`).
  - Parse lỗi theo error envelope, trả `ApiResult` có `ErrorCode` và `Message` tiếng Việt để hiện cho người dùng.
- `RealtimeClient`:
  - Dùng `System.Net.WebSockets.ClientWebSocket`. Nếu không chạy được trên IL2CPP Android thì chuyển sang package NativeWebSocket và ghi lại quyết định đó.
  - Reconnect với backoff 1, 2, 4… tối đa 30 giây.
  - **Dữ liệu nhận ở thread nền phải chuyển về main thread** qua `MainThreadDispatcher` trước khi chạm vào bất kỳ API Unity nào.
  - WS lỗi quá 2 lần liên tiếp thì bật polling `GetPlants` mỗi 5 giây. WS hồi phục thì tắt polling.
  - Có cờ `IsLive` để UI hiện chấm xanh, vàng hoặc đỏ.
- `MockGardenApi`:
  - Nạp dữ liệu từ `Resources/Fixtures`. Mỗi 2 giây đẩy sự kiện `reading` giả, với độ ẩm `plant-02` giảm dần.
  - `RequestPump` giả lập ack theo đúng quy tắc (dùng lại logic từ simulator: chấp nhận, cooldown 60 giây, busy).
  - `Diagnose` trả lần lượt các fixture `diagnosis.*`.
- `AppConfig`: `apiBaseUrl`, `apiKey`, `useMock`. Màn Cài đặt cho phép sửa các giá trị này lúc chạy, lưu vào PlayerPrefs, có nút "Kiểm tra kết nối" gọi `/health`.

### Bước 3 — Scene và điều hướng
- `Bootstrap`: khởi tạo service, đọc config, rồi load `Main`.
- `Main`: Canvas (Screen Space Overlay, Canvas Scaler theo kích thước 1080×1920, chú ý safe area) với các panel `Garden2DPanel`, `PlantDetailPanel`, `SettingsPanel` và tab bar dưới cùng (Vườn · Cây · AR · Cài đặt). Tab AR load scene `AR`. Từ AR có nút quay lại `Main`.
- Chừa sẵn một vùng `TwinViewport` (RawImage) trong `PlantDetailPanel` để Phase 08 gắn RenderTexture.

### Bước 4 — Bản đồ vườn 2D
- Nền là một ảnh vườn nhìn từ trên xuống (tự vẽ đơn giản hoặc tài nguyên CC0, ghi nguồn).
- Mỗi cây là một icon đặt theo `map.x` và `map.y` (chuẩn hóa 0–1, gốc ở góc trên trái).
- Màu icon theo `health.state`: healthy xanh lá, warning vàng, critical đỏ, unknown xám. **Thêm biểu tượng hình** để không phụ thuộc hoàn toàn vào màu.
- Icon nhấp nháy nhẹ khi có cảnh báo đang mở. Có nhãn tên cây và % độ ẩm. Chạm vào icon mở `PlantDetailPanel`.
- Góc trên có chỉ báo kết nối (`IsLive`) và chữ "MOCK" khi đang ở chế độ mock.

### Bước 5 — Dashboard chi tiết cây
- **Thẻ chỉ số:** độ ẩm đất (%), nhiệt độ (°C), độ ẩm không khí (%), ánh sáng (lux), kèm thời gian cập nhật dạng "12 giây trước".
- **HealthBadge:** giá trị, trạng thái tiếng Việt, ghi chú "Bị giới hạn do bệnh" khi `disease_capped`.
- **Sparkline 24 giờ** cho độ ẩm đất và nhiệt độ, lấy từ `GetReadings(bucket=15m)`. Tự viết `SparklineGraphic : MaskableGraphic` dựng mesh, không cần thư viện ngoài.
- **Bơm nước:**
  - Slider từ 1 đến 30 giây, bấm thì hiện `ConfirmDialog`.
  - Theo dõi sự kiện WS `pump` để hiện trạng thái `Đang gửi…`, `Đang tưới (10 giây)`, `Xong`, `Từ chối: đang nghỉ, thử lại sau 42 giây`, `Không phản hồi`.
  - Khóa nút khi thiết bị offline hoặc khi có lệnh đang chạy.
- **Lịch sử chẩn đoán:** 5 lần gần nhất (nhãn tiếng Việt, độ tin cậy, thời gian). Chạm vào một mục thì hiện lời khuyên.
- **Cảnh báo đang mở:** hiện ở đầu panel.

## Định nghĩa hoàn thành (DoD)
- [ ] EditMode test pass, bao gồm parse mọi fixture. Ghi kết quả từ Test Runner hoặc chạy CLI `-runTests -testPlatform EditMode` nếu có.
- [ ] Ở chế độ Mock trong Editor: bản đồ có 2 cây, `plant-02` chuyển dần sang vàng. Bấm bơm thấy đủ vòng trạng thái. Bấm lần hai thấy thông báo cooldown.
- [ ] Với backend thật (nếu Phase 04 đã xong): đổi URL trong màn Cài đặt, "Kiểm tra kết nối" OK, số liệu cập nhật theo thời gian thực qua WS. Tắt backend thì app chuyển sang polling hoặc báo mất kết nối, không crash.
- [ ] Build APK development chạy trên điện thoại thật, kết nối backend qua LAN. Kèm ảnh chụp màn hình ở `docs/report/img/app-2d-*.png`.
- [ ] `SceneBuilder` tái tạo được scene từ đầu (xóa scene rồi chạy menu lại).

## Bàn giao
Ghi các điểm mở rộng cho Phase 08 (`TwinViewport`, sự kiện `GardenStore.OnPlantUpdated`) và Phase 09 (cách lấy `IGardenApi` và `GardenStore` từ scene `AR`, quy ước tra `marker_id` ra `plant_id`).
