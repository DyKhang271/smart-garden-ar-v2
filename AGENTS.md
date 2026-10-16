# AGENTS.md — Smart Garden AR

## Chỉ dẫn ưu tiên cho bản làm lại ngày 16/10/2026

Đọc TASKS.md trước khi thực hiện. Đây là repo mới smart-garden-ar-v2; mọi lệnh sửa file phải chạy trong repo này. Không sửa ../smart-garden-ar, ../project/project hoặc các ZIP gốc khi chưa tới task được giao. Bản cũ chỉ để tham khảo; không dùng test/log cũ để đánh dấu đạt cho bản mới.

Người dùng yêu cầu làm lại theo từng task và không làm báo cáo hay slide. Không triển khai Phase 13; chỉ giữ tài liệu kỹ thuật tối thiểu, contract, test và handoff phục vụ chuyển task.

Người dùng đã cung cấp asset cây tại ../SmartGardenAR_Tomato_Unity_V3_RealModel.zip, được giải nén tại ../asset-sources/SmartGarden_Tomato_Unity_V3. Phase 08 bắt buộc dùng model/controller đó, sửa và tối ưu nếu cần; không dựng lại cây primitive thay cho asset đã cung cấp. Tách rõ bản dashboard và LOD AR, kiểm tra hình ảnh thực tế trong Unity.

Thiết bị mục tiêu là Honor Magic 7 Pro PTP-AN10; phiên trước đã dùng EasyAR thành công, không có ARCore khả dụng. Phase 07 và 09 dùng Unity 6000.6.0f1, URP 17.6 và EasyAR 4003.2 theo SDK người dùng có sẵn. Giữ chức năng marker pot-01/pot-02 của hướng dẫn mới, hiện thực bằng EasyAR image tracking thay API AR Foundation/ARCore. Không tự chuyển lại cơ chế đặt mặt bàn của bản cũ. Ghi ADR cho hai thay đổi công nghệ/asset này; không đổi schema/API nếu không cần.

Làm TUẦN TỰ Task 01→12; không dùng sơ đồ lane song song để tự chạy nhiều task triển khai. Mỗi task cần handoff và review độc lập ở phiên mới. Task đang chờ chỉ đọc và xác nhận phạm vi, không sửa repo, không tạo branch, không chạy dịch vụ. Bảng task và các liên kết chat được điều phối từ TASKS.md và task-threads.json.

Trước khi kết luận Task 07/08 hoàn tất, có preview giao diện/model để đánh giá hình ảnh; test logic không thay cho kiểm tra thị giác. Không tạo báo cáo/PPT để thay cho việc hoàn thiện sản phẩm.

Các chỉ dẫn bên trên ưu tiên hơn phần template bên dưới và các prompt sao chép khi có khác biệt.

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
| 01 | Bootstrap + hợp đồng | 🟨 Chờ review | docs/handoffs/PHASE-01.md | Chưa review độc lập |
| 02 | Hạ tầng Docker + simulator | ⬜ | | |
| 03 | Firmware ESP32 | ⬜ | | |
| 04 | Backend API | ⬜ | | |
| 05 | Huấn luyện ML | ⬜ | | |
| 06 | Model server + chẩn đoán | ⬜ | | |
| 07 | Unity nền tảng + 2D | ⬜ | | |
| 08 | Unity 3D digital twin | ⬜ | | |
| 09 | Unity AR | ⬜ | | |
| 10 | Tích hợp E2E + đo đạc | ⬜ | | |
| 11 | Bảo mật + độ tin cậy | ⬜ | | |
| 12 | Deploy + runbook demo | ⬜ | | |
| 13 | Báo cáo + slide | Loại khỏi phạm vi | | Theo yêu cầu người dùng ngày 16/10/2026 |

Ký hiệu: ⬜ chưa làm · 🟨 đang làm · 🟥 bị chặn · ✅ đã review PASS
