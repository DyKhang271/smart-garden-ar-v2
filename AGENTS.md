> **Chọn model 18/11/2026:** Người dùng giao quản lý chọn model và mức suy luận theo công việc, với `gpt-6.2-sol` là mức cao nhất cho cả triển khai lẫn review. Dùng Sol cho ca cần phân tích sâu và chọn mức suy luận theo độ khó, tránh Astra để đủ token làm việc. Các yêu cầu cố định `gpt-6.1-sol/high` trong ghi chép dưới đây là lịch sử. Quyền chạy từng task và thứ tự review giữ nguyên.

> **Chuẩn giao diện 18/11/2026:** Trước mỗi lượt nâng cấp UI điện thoại, đọc [lộ trình UI Smart Garden](docs/maintenance/SMART-GARDEN-UI-ROADMAP.md). Dùng cùng quy tắc lề, vùng an toàn, thanh đáy và thành phần uGUI. Cập nhật mốc ảnh, kết quả kiểm và bước kế tiếp trong lộ trình khi bàn giao.

> **Chỉ đạo05/11/2026 — cây/marker tự phục vụ:** User yêu cầu tự thêm/xóa cây và tải marker in dán chậu không cần developer. Cho phép xuyên backend/DB/contract/Unity/AR/export, giữ marker cũ và dữ liệu; soft archive, ID không tái dùng, không xóa khi bơm chưa chắc dừng. Brief docs/reviews/SELF-SERVICE-PLANTS-2026-11-05.md; implementer/reviewer gpt-6.1-sol/high, runtime review/preview trước APK. Heartbeat/ML giữ dừng; không tự cài phone, actuation, commit/push. DB test phải riêng, không livevolumes.

> **Kết quả05/11/2026 — sửa lá/nhãn quả:** Đã có [APK05Nov](unity/SmartGardenAR/Builds/SmartGarden-v2-leaf-fruit-repair-20261105.apk), SHA8c230fd25a7586add59e0728784ed15190e33b6a08845fdf99d287bc736d5930. Review độc lập14Edit/40Play và package/signature/CRC PASS WITH NOTES; nguồn2204/7APKcũ/data bảo toàn. Có xoay180, khôi phục vùng nhạt thủ công/undo8 cho ảnh vừa chụp, giữ cảnh báo, sửa số quả chồng/tràn; đây không phải nâng model đếm. Cây dùng ảnh lá trên khung cà chua mẫu; bóng màu/tách nền tự động và physicalHonor còn giới hạn. Chưa cài điện thoại; mọi tài nguyên đã trả manager, heartbeat vẫn PAUSED. Xem [review cuối](docs/reviews/LEAF-FRUIT-2026-11-05-independent.md).

> **Chỉ đạo05/11/2026 — sửa phần chưa hoàn hảo và đánh giá cây từ lá:** User yêu cầu kiểm/sửa tiếp dấu đếm và toàn luồng ảnh lá→V3. Đọc [review05Nov](docs/reviews/LEAF-FRUIT-2026-11-05.md). Agent triển khai/review gpt-6.1-sol/high; implementer độc quyền Unity/GPU đến handoff, preview và kiểm độc lập trước APK mới. Không tự đổi24 thành22, không nhận là tái dựng toàn cây từ một ảnh lá. Giữ dữ liệu, APK04Nov, model bệnh/Task05/revision02 và heartbeat dừng; không ADB/install/hardware/commit/push.

> **Ưu tiên mới03/11/2026 — tiếp tục UI và giảm nhận nhầm quả:** User cho tiếp tục, yêu cầu cải thiện bộ đếm và xác nhận lỗi chính là **lá/nền bị nhận thành trái**. Mọi agent triển khai/review vẫn gpt-6.1-sol/high, không fallback. Hoàn thiện Field Lens rồi kiểm độc lập; fruit audit/evaluation tách khỏi model bệnh/Task05/revision02, không tự mở lại chúng. UI giữ độc quyền Unity/GPU tới handoff; fruit trước mắt source/research/pure tests, inference chỉ sau grant tuần tự. Hai agent tối02/11 dừng do usage-limit, không phải handoff/DoD; hiện đã tạo agent tiếp tục đúng model. Không tự APK/ADB/install trước preview review; heartbeat vẫn PAUSED. Xem [review fruit mới](docs/reviews/FRUIT-QUALITY-2026-11-03.md).

> **Ưu tiên mới02/11/2026 — xây lại AR UI:** User cho phép đập đi xây lại bố cục và tìm thêm skill để làm hiện đại/đẹp hơn. Đọc [brief mới](docs/reviews/AR-REDESIGN-2026-11-02.md); brief style/checkpoint75cacc06 cũ chưa duyệt. Đã cài/đọc frontend-design, ui-ux-pro-max, design-critique bên cạnh2skill Unity. Được tái cấu trúc presentation nhưng giữ plantID/capture/data/pump guard/cây vừa. Implementer gpt-6.1-sol/high độc quyền Unity/GPU; preview mới rồi review, chưa APK/ADB. Heartbeat PAUSED.

> **Ưu tiên mới02/11/2026 — skill Unity UI:** User bác bỏ thẩm mỹ AR hiện tại, yêu cầu tìm skill trước khi sửa tiếp. Đã đọc/cài `ui` và `ui-ugui` chính thức Unity, pin089bedeb, tại `C:/Users/DyK/.codex/skills/`. Xem [skill và cách áp dụng](docs/reviews/UNITY-UI-SKILLS-2026-11-02.md). APK75cacc06 chỉ là checkpoint kỹ thuật, chưa duyệt UI; dừng brief style cũ, giữ panel lớn/cây vừa/chức năng. Implementer đã trả toàn bộ Unity/build/GPU về manager. Preview Unity thực phải được xem trước khi chốt UI/APK kế tiếp. Mọi agent gpt-6.1-sol/high; heartbeat giữ PAUSED.

> **Cập nhật30/10/2026 — cây từ ảnh lá:** Đã thêm chụp/tách nền/xác nhận/lưu/xóa ảnh lá theo từng cây, hiển thị trên cây V3 trong AR và dashboard. Triển khai/reviewer dùng gpt-6.1-sol/high; reviewer độc lập144/144 EditMode và6/6 feature PlayMode PASS, implementation25/25 Navigation/Twin/feature PASS. APK cuối `SmartGarden-v2-leaf-photo-20261030-r2.apk`, SHA `ec23ec3436c8c0c749b3f6f1d38e7316ab0c8bc35b340f0a459c4ce7f7bdf05d`, build/signature/package/shader audit PASS. User chọn để APK cài sau; camera/tracking/FPS mới trên Honor chưa kiểm. Đây là cây minh họa dùng ảnh lá, không tái dựng hình dáng toàn cây thật. Xem [hướng dẫn](unity/LEAF-PHOTO-GUIDE.md), [review](docs/reviews/LEAF-PHOTO-3D-2026-10-30-review.md). Task05/ML và heartbeat giữ dừng; không tự mở lại pipeline hay push.

> **Cập nhật29/10/2026:** Đã mở dự án Unity và4dịch vụ healthy; cài đè APK4ad6439a lên Honor giữdata, hash installed khớp, app mở và kết nối Live qua USB reverse8002. Chỉ kiểm launch/render/Live, không fullPASS physicalAR/pump/performance. Sensor hiện thiếu dữ liệu mới; Task05/ML và heartbeat vẫn dừng. Evidence docs/reviews/evidence/phone-update-2026-10-29/update.json.

> **Kết quả bổ sung24/10/2026:** Đã sửa các lỗi đồng bộ UI, twin khi xóa cây, cảnh báo cũ, MQTT publish chưa xác nhận, preview Android và test ghi đè evidence bằng gpt-6.1-sol/high. Reviewer độc lập132/132 EditMode PASS;19/19 Navigation+Twin PASS. APK mới4ad6439a build/inspect PASS, chưa cài/chưa kiểm Honor. Xem [review24Oct](docs/reviews/PROJECT-2026-10-24-review.md).748 hash nguồn khớp sau build; giới hạn physical/cloud/provenance ảnh vẫn ghi rõ. Task05/ML và heartbeat giữ dừng; không bơm thật.

> **Kết quả mới nhất22/10/2026 sau sửa:** Đã sửa các lỗi limiter/restore/verify/LAN/VPS bằng gpt-6.1-sol/high và manager kiểm độc lập:161backend+34model+142script/simulator+16security live PASS; Unity113Edit+15Nav PASS. API đã cập nhật; APK6e60d70f build đạt/chưacài vìADBkhôngdevice. E1/TLS/watchdog đã audit; E12đủ32phút/cảnhbáo đấtkhô nhưng warning-only do24hdiseasecap. Xem [review mới](docs/reviews/PROJECT-2026-10-22-recheck.md). Physical09/relay/cloud/diễn tập/soakđủ2giờ chưafullPASS; ML05 và heartbeat vẫn dừng. Các trạng thái pending/FAIL phía dưới là lịch sử.

> **Yêu cầu mới22/10/2026:** User yêu cầu kiểm lại bản c6008f5 và tự sửa toàn bộ lỗi tái hiện được bằng gpt-6.1-sol/high. Manager giao agent sửa implementation, kiểm lại độc lập; được sửa/build/test local trong phạm vi này. Task05/ML vẫn dừng riêng; không flash/realpump/publicdeploy/merge/push. Không tự bật heartbeat. E12 run3 đang chạy, phải giữ nguyên dịch vụ và không tạo publisher cạnh tranh.

> **Review mới nhất22/10/2026 tại e835a9a:** Đã có triển khai10–12 (941df86), chưa nghiệm thu toàn bộ. Reviewer tái hiện regression OFF bị IP rate-limit và restore báo thành công khi pg_restore lỗi. Xem [review tổng thể](docs/reviews/PROJECT-2026-10-22-review.md). E1/E12/TLS/watchdog/LivePlayMode và handoff còn pending; LAN theo ADR004, cloud deferred. Task05/ML vẫn dừng; audit không bật heartbeat hay feature tasks.

> **Ưu tiên22/10/2026 — bàn giao Git:** User cho phép tạo/chuyển repo PRIVATE và commit/push toàn bộ công việc phục vụ chuyển máy. Quyền này thay hạn chế push của template cho đúng lần bàn giao này. Mọi feature task/services/heartbeat vẫn PAUSED theo lệnh21/10; Task05/ML dừng riêng đến khi user cho phép. Current phase10WIP;09physicalDEFERRED theo user, videoWAIVED, khôngfullPASS09. Đọc [docs/transfer/START-HERE.md](docs/transfer/START-HERE.md) và STATUS-AND-NEXT trước các ghi chép lịch sử bên dưới. Không tự resume khi clone.

> **Chỉ đạo31/10/2026 — model bệnh cà chua:** User làm rõ yêu cầu “model xịn” là model nhận diện bệnh cây cà chua, cho phép chuẩn bị/đánh giá ứng viên nâng cấp riêng. Chỉ đạo mới này gỡ lệnh dừng riêng cho công việc ứng viên chẩn đoán bệnh được yêu cầu, không tự thay release. Fruit-count/AR đang triển khai vẫn tiếp tục; implementer Unity hiện tại độc quyền Unity/build/GPU đến bàn giao. Nhánh disease trước mắt chỉ nghiên cứu nguồn/protocol/code, không load model/inference/train cạnh Unity; manager phối hợp cấp tài nguyên sau. Mọi agent gpt-6.1-sol/high. Baseline, threshold,10nhãn/API/preprocess và model trong app giữ nguyên đến khi ứng viên qua review chất lượng/PV-regression/calibration/parity/latency. Không tự mở heartbeat, commit/push hoặc chạy phần cứng. Các dòng Task05 dừng bên dưới là lịch sử đối với đúng phạm vi ứng viên mới này.

> **Đính chính02/11/2026 — AR:** User muốn **bảng điều khiển lớn hơn, không phải cây lớn hơn**. Bố cục mặc định ưu tiên bảng/chữ/nút dễ đọc và chạm; cây vừa phải, view cây lớn chỉ tùy chọn. Kiểm chuyển chậu giữ đúng plantID của ảnh/lệnh tưới đang chờ, không tự retarget hoặc retry ON. Chưa chốt APK khi chỉ có cây lớn và panel nhỏ. Tiếp tục đếm trái và ứng viên bệnh đã cho phép31/10 bằng gpt-6.1-sol/high; Unity owner độc quyền tài nguyên tới handoff, không tự bật heartbeat/cài điện thoại.

> **Steering tiếp02/11/2026 — UX/UI:** User duyệt kích thước bảng lớn, nhưng chưa duyệt thẩm mỹ và yêu cầu giao diện hiện đại, đẹp hơn. Giữ bảng lớn/48dp, thiết kế lại dashboard AR với thẻ cảm biến, health/tracking/alert tách rõ, nhóm hành động chính/phụ, bo góc và khoảng cách/màu xanh–kem đồng bộ Main. Preview phẳng large-panel-r2 không là UI/APK cuối. Xem review fruit-count cho brief/nguồn thiết kế; không bỏ chức năng/guard để làm đẹp. Mọi agent vẫn gpt-6.1-sol/high.

# AGENTS.md — Smart Garden AR

## Chỉ dẫn ưu tiên cho bản làm lại ngày 16/10/2026

Chỉ đạo trực tiếp21/10/2026: tiếp tục Task09 và các task kế tiếp khi đủ review/DoD; Task05 và toàn bộ ML upgrade/revision02 GIỮ DỪNG đến khi user cho phép riêng. Không giao task05 cho agent khác hoặc chạy test/smoke/train/inference của nhánh ML. Mọi chat triển khai/sửa lỗi/resume và agent con dùng gpt-6.1-sol với reasoning high. Chỉ đạo này thay các trạng thái ML active trong lịch sử.

Chỉ đạo trực tiếp ngày18/10/2026: mọi lượt triển khai, sửa lỗi và tiếp tục các task phải dùng model `gpt-6.1-sol` với reasoning `high`. Manager phải truyền cấu hình này khi gửi lệnh sang chat task; không tự fallback sang model khác nếu model bị từ chối. Task chưa đến lượt vẫn chờ đúng thứ tự, không khởi chạy chỉ để đổi model.

Đọc TASKS.md trước khi thực hiện. Đây là repo mới smart-garden-ar-v2; mọi lệnh sửa file phải chạy trong repo này. Không sửa ../smart-garden-ar, ../project/project hoặc các ZIP gốc khi chưa tới task được giao. Bản cũ chỉ để tham khảo; không dùng test/log cũ để đánh dấu đạt cho bản mới.

Người dùng yêu cầu làm lại theo từng task và không làm báo cáo hay slide. Không triển khai Phase 13; chỉ giữ tài liệu kỹ thuật tối thiểu, contract, test và handoff phục vụ chuyển task.

Người dùng đã cung cấp asset cây tại ../resources/archives/SmartGardenAR_Tomato_Unity_V3_RealModel.zip, được giải nén tại ../asset-sources/SmartGarden_Tomato_Unity_V3. Phase 08 bắt buộc dùng model/controller đó, sửa và tối ưu nếu cần; không dựng lại cây primitive thay cho asset đã cung cấp. Tách rõ bản dashboard và LOD AR, kiểm tra hình ảnh thực tế trong Unity.

Cập nhật trực tiếp từ người dùng trong chat07 ngày16/10/2026 (message01a1455b-2168-7fd2-95f9-14f241300588): giao diện đầu chưa được duyệt, cần thiết kế lại bớt thô và thay hình cây bằng model trong ZIP đã cung cấp. Cho phép import/hiển thị model V3 ngay trong Task07 để làm preview UI; logic digital twin theo cảm biến, controller/LOD và nghiệm thu đầy đủ model vẫn thuộc Task08. Không coi preview đầu hoặc EditMode tests là duyệt UI; gửi preview Unity mới cho người dùng kiểm tra trước khi chốt UI/APK.

Phản hồi UI tiếp theo của người dùng (message01a14572-aaa6-7211-9d04-6eb7a788bf2d): bỏ tên cây bằng tiếng Anh, đặt model ở giữa, bỏ các nội dung kiểu dành cho developer trong giao diện, thêm hiệu ứng khi cây đang tưới và chỉnh tổng thể bớt cảm giác nhựa. Hiệu ứng tưới là phản hồi trực quan từ trạng thái/mock, không phải quyền tự kích bơm thật. Preview V3 lần hai vẫn chưa được duyệt; giữ thông tin an toàn và giới hạn chẩn đoán cần cho người dùng bằng ngôn ngữ sản phẩm dễ hiểu.

Ngày17/10 người dùng yêu cầu xem các trường hợp cây héo, cây khô, cây con, cây tươi và từ nhỏ tới lớn (chat07 message01a149ab-dfec-7b40-94e2-3da2f9d7ce02). Cho phép làm preview thị giác các biến thể/giai đoạn bằng asset V3 ngay trong07. Giai đoạn sinh trưởng cần dữ liệu/ngày trồng riêng; không suy tuổi cây từ cảm biến hoặc giả đây là diễn tiến sinh học đã kiểm chứng. Mapping dữ liệu/controller/LOD và nghiệm thu digital twin đầy đủ vẫn ở08; không tự mở phase08 hoặc đổi contract để minh họa UI.

Thiết bị mục tiêu là Honor Magic 7 Pro PTP-AN10; phiên trước đã dùng EasyAR thành công, không có ARCore khả dụng. Phase 07 và 09 dùng Unity 6000.6.0f1, URP 17.6 và EasyAR 4003.2 theo SDK người dùng có sẵn. Giữ chức năng marker pot-01/pot-02 của hướng dẫn mới, hiện thực bằng EasyAR image tracking thay API AR Foundation/ARCore. Không tự chuyển lại cơ chế đặt mặt bàn của bản cũ. Ghi ADR cho hai thay đổi công nghệ/asset này; không đổi schema/API nếu không cần.

Làm TUẦN TỰ Task 01→12; không dùng sơ đồ lane song song để tự chạy nhiều task triển khai. Mỗi task cần handoff và review độc lập ở phiên mới. Task đang chờ chỉ đọc và xác nhận phạm vi, không sửa repo, không tạo branch, không chạy dịch vụ. Bảng task và các liên kết chat được điều phối từ TASKS.md và task-threads.json.

Trước khi kết luận Task 07/08 hoàn tất, có preview giao diện/model để đánh giá hình ảnh; test logic không thay cho kiểm tra thị giác. Không tạo báo cáo/PPT để thay cho việc hoàn thiện sản phẩm.

Các chỉ dẫn bên trên ưu tiên hơn phần template bên dưới và các prompt sao chép khi có khác biệt.

### Task quản lý và kiểm tra

Theo yêu cầu người dùng, có một chat quản lý riêng ngoài 12 task triển khai. Chat này được cập nhật TASKS.md, task-threads.json, bảng trạng thái phase trong AGENTS.md và các file docs/reviews/. Vai trò là kiểm tra tiến độ, đối chiếu handoff với mã nguồn, chạy lại kiểm chứng và review độc lập theo prompt 90-review.md. Không sửa implementation để tự làm review PASS; lỗi được ghi cụ thể để task triển khai sửa. Task idle/đang chờ không được coi là đã triển khai xong. Không tự merge, push, chạy task sau, thao tác phần cứng hoặc tạo báo cáo/PPT. Đọc trạng thái các chat được phép; gửi yêu cầu sang chat khác chỉ khi người dùng cho phép rõ việc nhắn chat đó.

> Bối cảnh chung cho MỌI agent làm việc trên repo này. Đọc hết file này trước khi làm bất kỳ phase nào.
> Chi tiết hợp đồng giao tiếp (MQTT, REST, WebSocket, DB, health index, nhãn model) nằm ở `docs/contracts/README.md`
> (trước Phase 01 là `docs/agent-pipeline/CONTRACTS.md`). Đọc file đó **bất cứ khi nào** bạn chạm vào ranh giới giữa hai thành phần.

## 0. Cấu hình dự án (nhóm sửa trước khi chạy)

| Khóa | Giá trị | Ghi chú |
|---|---|---|
| Tên repo | `smart-garden-ar-v2` | Làm lại, giữ nguyên bản cũ |
| Cây demo | Cà chua (`tomato`) | Bắt buộc có trong PlantVillage |
| Chậu demo | `plant-01` (ESP32 thật), `plant-02` (simulator) | |
| Múi giờ | `Asia/Ho_Chi_Minh` | Lưu UTC, hiển thị giờ VN |
| Hạn nộp | `YYYY-MM-DD` | |
| Điện thoại test | Honor Magic 7 Pro PTP-AN10 | Dùng EasyAR đã thử được |
| Ngôn ngữ | Code, tên biến, commit: tiếng Anh. Docs, chuỗi UI, báo cáo: tiếng Việt | |

## 1. Dự án

App Android chăm sóc cây theo mô hình **Digital Twin**:

- ESP32 đo độ ẩm đất, nhiệt độ, độ ẩm không khí và ánh sáng, rồi gửi qua MQTT.
- Backend lưu dữ liệu vào TimescaleDB và tính **health index**.
- App Unity hiển thị bản đồ vườn 2D cùng dashboard, và một cây 3D héo hoặc tươi theo dữ liệu thật.
- Ở chế độ AR (ARCore), app neo bảng thông tin lên chậu cây bằng marker. Người dùng chụp lá để model CNN (MobileNetV3) chẩn đoán bệnh, và có thể bật bơm từ xa qua relay.

## 2. Kiến trúc

```
        (docker-compose: mosquitto · api · model-server · db)
 ESP32 ──MQTT──► Mosquitto ◄──MQTT──► Backend API ──SQL──► TimescaleDB
   ▲                                   │      ▲
   └──── lệnh bơm (MQTT) ◄─────────────┘      │ REST + WebSocket
                              HTTP nội bộ     │
                        Model server ◄────────┤
                        (ONNX Runtime)        │
                                       App Unity Android (2D · 3D twin · AR)
```

Quy tắc kiến trúc (không vi phạm):

1. App **chỉ** nói chuyện với Backend API qua REST và WebSocket. App không kết nối MQTT và không gọi thẳng model server.
2. Backend là **nơi duy nhất** ghi vào database.
3. **Firmware là nơi quyết định cuối cùng về an toàn bơm.** Backend cũng kiểm tra, nhưng firmware không được tin vào backend.
4. Health index chỉ được tính ở Backend. App chỉ hiển thị giá trị nhận về.
5. Mọi thứ đi qua ranh giới thành phần đều phải khớp `docs/contracts/` (có JSON Schema và fixtures).

## 3. Stack đã chốt (muốn đổi phải viết ADR)

| Phần | Công nghệ |
|---|---|
| Firmware | ESP32 DevKit, PlatformIO + Arduino, PubSubClient, ArduinoJson v7, cảm biến điện dung v1.2, SHT31 (hoặc DHT22), BH1750, relay/MOSFET |
| Broker | Eclipse Mosquitto 2.x, có auth và ACL ngay từ đầu |
| Backend | Python 3.12, FastAPI, Pydantic v2, SQLAlchemy 2 async + asyncpg, aiomqtt, uvicorn **1 worker** |
| Database | PostgreSQL 16 + TimescaleDB (pin tag image cụ thể, không dùng `latest`) |
| ML | PyTorch + torchvision, MobileNetV3-Large pretrained ImageNet, export ONNX |
| Model server | FastAPI + onnxruntime (CPU) |
| App | Unity 6 LTS, URP, template "AR Mobile", AR Foundation 6.x + Google ARCore XR Plugin, uGUI + TextMeshPro, Newtonsoft Json, Input System |
| Hạ tầng | Docker Compose; Caddy (HTTPS) khi deploy VPS |
| Công cụ | `uv` (hoặc venv + pip), `ruff`, `pytest`, `pio test -e native`, Unity Test Framework |

## 4. Cấu trúc repo

```
smart-garden-ar/
├── AGENTS.md                  # file này
├── Makefile                   # lệnh tắt: up, down, test, sim, lint…
├── docs/
│   ├── agent-pipeline/        # bộ prompt (README, CONTRACTS.md, prompts/, templates/)
│   ├── contracts/             # NGUỒN SỰ THẬT: README.md, schemas/*.json, fixtures/*.json, labels.json
│   ├── handoffs/PHASE-NN.md   # bàn giao sau mỗi phase
│   ├── reviews/PHASE-NN-review.md
│   ├── decisions/ADR-NNN-*.md
│   └── report/                # số liệu, hình, bản thảo báo cáo
├── infra/                     # docker-compose*.yml, mosquitto/, db/init/, caddy/, .env.example
├── backend/                   # FastAPI: app/, tests/, Dockerfile, pyproject.toml
├── model-server/              # FastAPI + ONNX: app/, tests/, tools/, models/ (gitignored)
├── ml/                        # prepare/train/eval/export, notebooks/, artifacts/ (commit kết quả; checkpoint thì không), data/ (gitignored)
├── simulator/                 # thiết bị ESP32 giả lập bằng Python
├── firmware/                  # PlatformIO: src/, include/, lib/, test/, WIRING.md
├── unity/SmartGardenAR/       # project Unity
└── scripts/                   # validate_contracts.py, e2e/, latency/
```

## 5. Quy tắc làm việc cho agent

**Phạm vi**
- Mỗi phiên chỉ làm **một phase**, theo đúng file `docs/agent-pipeline/prompts/NN-*.md` được giao.
- Chỉ sửa trong thư mục thuộc phase của mình. Nếu cần sửa chỗ khác, ghi vào mục "Đề xuất cho phase khác" trong handoff thay vì tự sửa.
- Không làm thêm tính năng ngoài phạm vi. Ý tưởng hay thì ghi vào handoff.

**Hợp đồng**
- Không đổi hợp đồng một cách lặng lẽ. Khi bắt buộc phải đổi, làm đủ các bước sau trong **cùng một commit**:
  1. Viết `docs/decisions/ADR-NNN-*.md`.
  2. Cập nhật `docs/contracts/` (schema, fixtures, README).
  3. Chạy `python scripts/validate_contracts.py`.
  4. Ghi dòng `CONTRACT CHANGE:` vào handoff.
- Kiểu dữ liệu và đơn vị lấy đúng như hợp đồng: `%`, `°C`, `lux`, giây. Thời gian trong API là ISO 8601 UTC có `Z`; trong MQTT là unix giây.

**Chất lượng**
- Không bịa API của thư viện. Kiểm tra phiên bản đã cài và tài liệu của đúng phiên bản đó trước khi dùng.
- "Xong" nghĩa là đã **chạy** các lệnh kiểm chứng trong mục DoD và dán kết quả tóm tắt vào handoff. Không chấp nhận "chắc là chạy được".
- Viết test cho logic thuần: health index, máy trạng thái bơm, chuyển đổi cảm biến, parse payload, mapping trạng thái 3D.
- Bí mật (mật khẩu, API key, WiFi) **không bao giờ** commit. Chỉ commit `.env.example` và `secrets.example.h`.
- Commit nhỏ, theo Conventional Commits: `feat(backend): …`, `fix(firmware): …`, `docs(contracts): …`.

**Khi bị chặn**
- Việc cần tay người (nối dây, nạp firmware, tải dataset, train trên GPU, thao tác trong Unity Editor khi agent không có công cụ điều khiển Editor): dừng lại, ghi mục `BLOCKED — cần con người:` trong handoff với hướng dẫn từng bước, rồi làm tiếp phần không bị chặn.
- Gặp mâu thuẫn giữa prompt và hợp đồng: hợp đồng thắng. Ghi lại mâu thuẫn trong handoff.

**Kết thúc phase**
1. Viết `docs/handoffs/PHASE-NN.md` theo `docs/agent-pipeline/templates/HANDOFF.md`.
2. Cập nhật bảng ở mục 7 bên dưới.
3. Cập nhật mục 6 nếu có lệnh mới.

## 6. Lệnh hay dùng (cập nhật dần)

```bash
make up            # docker compose -f infra/docker-compose.yml up -d --build
make sim           # chạy simulator (profile "sim")
make test          # test backend + model-server + validate contracts
python scripts/validate_contracts.py
cd firmware && pio run && pio test -e native
```

## 7. Trạng thái phase (agent cập nhật khi kết thúc)

| Phase | Tên | Trạng thái | Handoff | Ghi chú |
|---|---|---|---|---|
| 01 | Bootstrap + hợp đồng | ✅ Review PASS | docs/handoffs/PHASE-01.md | e2bdcd9; R1 đã sửa, 43 valid/15 invalid/8 vectors/15 tests |
| 02 | Hạ tầng Docker + simulator | ✅ Review PASS | docs/handoffs/PHASE-02.md | 8351599; R2/R3 đóng,111 tests và Docker/MQTT đạt |
| 03 | Firmware ESP32 | 🟨 Software PASS; hardware DEFERRED | docs/handoffs/PHASE-03.md | ed6cff6; review03 xác minh22native/6samples/2builds, chưa nghiệm thu phần cứng |
| 04 | Backend API | ✅ Review PASS | docs/handoffs/PHASE-04.md | 3db47fb; R4/R5 đóng,107 tests +3 integration bản trước + smoke image/live đạt |
| 05 | Huấn luyện ML | ✅ Review PASS WITH NOTES | docs/handoffs/PHASE-05.md | aeac415; train/eval/parity thật đạt, PlantDoc35,29%/thresholdchưađạt giữgiớihạnN1/N2 |
| 06 | Model server + chẩn đoán | ✅ Review PASS WITH NOTES | docs/handoffs/PHASE-06.md | 82b974d; reviewer135+34tests/4integration/20parity/12URL/runtimeđạt;giữN1/N2 |
| 07 | Unity nền tảng + 2D | ✅ Review PASS WITH NOTES | docs/handoffs/PHASE-07.md | 414833c; R9/R10 CLOSED;79EditMode/6PlayMode/1network và APKd8186bb8 Honor/LAN đạt;giữN1/N2 |
| 08 | Unity 3D digital twin | ✅ Review PASS WITH NOTES | docs/handoffs/PHASE-08.md | 4f6705f; APK R11 5bef36b0… verified installed Honor; 98 Edit/14 of15 Play pass, R11 CLOSED; N5 offline placeholder count minor; SG07_API_KEY absent prevented unrelated live-network test in reviewer process |
| 09 | Unity AR | 🟨 Handoff đã review; chờ DoD vật lý | docs/handoffs/PHASE-09.md | APKaf8fc7fa…/68SHA/cleanJPEG/records audit; reviewer103Edit+12NavPlayPASS. Marker8cm/láthật/latency/Profiler/video thiếu; không mở10. Đã trảresources |
| 10 | Tích hợp E2E + đo đạc | ⬜ Chờ | | Chưa triển khai; chờ 09 review PASS |
| 11 | Bảo mật + độ tin cậy | ⬜ Chờ | | Chưa triển khai; chờ 10 review PASS |
| 12 | Deploy + runbook demo | ⬜ Chờ | | Chưa triển khai; chờ 11 review PASS |
| 13 | Báo cáo + slide | Loại khỏi phạm vi | | Theo yêu cầu người dùng ngày 16/10/2026 |

Ký hiệu: ⬜ chưa làm · 🟨 đang làm · 🟥 bị chặn · ✅ đã review PASS


## Chỉ đạo mới17/10/2026 — dọn bản cũ, giữ task08

Người dùng yêu cầu khoan làm08 và xóa bản cũ cùng rác dự án, với điều kiện v2 vẫn chạy. Chỉ đạo này cho phép manager tách phụ thuộc SDK và dọn các thư mục/dịch vụ cũ; các câu giữ nguyên bản cũ phía trên là lịch sử đã được yêu cầu mới thay thế. Không tự start08 cho đến khi user cho phép. SDK EasyAR được copy nguyên byte vào Packages/com.easyar.sense, dữ liệu/model/credentials v2 và asset nguồn được bảo toàn. Kết quả kiểm sau dọn ghi docs/maintenance/legacy-cleanup-2026-10-17.md.

## Cho phép tiếp tục18/10/2026

User xác nhận “Cho phép tiếp tục08 sau khi07 đạt”. Hold08 trước đây đã được gỡ; chỉ start08 sau nghiệm thu07, gồm Honor/LAN cho APK sau dọn. Không coi cho phép tiếp tục là miễn DoD hoặc duyệt artifact chưa thử.

## Nghiệm thu08 và chuyển09 — 18/10/2026

R11 đã được UI07 sửa ở commit `4f6705f3386282069411594a51bda7406ccda629`. Reviewer độc lập xác nhận regressions 2→0, 2→1 và Mock→unavailable Live đều pass, 98/98 EditMode pass, 14/15 PlayMode pass; một bài live-network không chạy vì tiến trình reviewer thiếu `SG07_API_KEY` (network/LAN đã xác minh ở07). APK `5bef36b097ed84d9cea85acbb72e01790a712237f91c4bf91e9666d481d17aea` khớp installed Honor. Phase08 kết luận PASS WITH NOTES; R11 đóng, N5 placeholder-count và N1/N2 ML vẫn ghi rõ. Chat09 đã được start theo đăng ký sau khi cập nhật review; dùng EasyAR, không ARCore, không pump thật. Xem `docs/reviews/PHASE-08-review.md`.

## Mở rộng ML riêng theo user18/10/2026

User yêu cầu nâng độ đúng model đồng thời08 tiếp tục build, trước mắt dùng dữ liệu công khai. Cho phép chat05 chuẩn bị ứng viên/notebook riêng trong ml/experiments/upgrade01/, không đổi release/backend/config/Unity đang dùng; manager.current_phase vẫn08. Không fulltrain/probe/inference chung trên PC cạnhUnity. Xem docs/reviews/ML-UPGRADE-01-plan.md; chỉ thay model sau train thật, review độc lập và kiểm tương thích. Đây là ngoại lệ user cho phép cho nghiên cứu ứng viên, không tự mở phase09 hoặc nghiệm thu song song các phase khác.

## Review độc lập18/10/2026 —08 PC và notebookML

08 đã có handoff f1e32f5/09b1277; reviewer chạy98EditMode/11PlayMode82,407s, kiểm7previewUnity/assets/108sourceSHA/contract/APK eba164d2 đạt. Chưa có Honor08/FPS/drawcalls; user chọn “Để sau, hoàn tất phần PC trước”, không nhắc thiết bị lặp, không mở09. Xem docs/reviews/PHASE-08-review.md.

Notebook upgrade01 source572d6bb9925ed783 được review CODE PASS WITH NOTES sau18puretests và smokeCPU1step/ONNX batch1-2 thực, khôngfulltrain. User có thể chạy đúng notebook trên ColabGPU rồi gửiZIPcandidate; chưa có accuracy mới/chưa thayrelease. Baseline e2a20d86 nguyên byte, N1/N2 vẫn áp dụng. Xem docs/reviews/ML-UPGRADE-01-review.md. Giữ cùng heartbeatACTIVE3phút, không resume/rebuild/tests lặp khi nguồn không đổi.

## Chỉ đạo chuyển10 trực tiếp21/10/2026

User chat09 message01a15f47-da5f-70d3-917f-1f3d80e1a5d7 hoãn P09-1…5 và yêu cầu chuyển10. Các dòng khôngmở10trước09fullDoD được ngoại lệ trực tiếp này thay thế; không giả09fullPASS. Checklist docs/handoffs/PHASE-09-PHYSICAL-CHECKLIST.md giữ đầyđủ. Task10 active, độcquyềnprobes; modelgpt-6.1-sol/high. Task05/ML giữ dừng.

## Cleanup theo user21/10

User cho dọn drafts/cache và Docker kể cả ngoài dự án. Đã chuyển cacheUnity/9APK cũ vàoRecycleBin, xóa3imageDocker thừa vàbuildercache; giữcurrentAPK2a28fd5b,source/model/data/SDK/credentials/assets và4volumes. 2998hash nguyên,4servicehealthy. Xem docs/maintenance/cleanup-2026-10-21/README.md. Chỉ đạo tránhcleanuptrùng trước đây không cấm lượt dọn cụ thể đãđượcusercho này; khôngtựlặp hoặc khôi phụcAPKs cũ/cache vôích. Task05 vẫn dừng.
