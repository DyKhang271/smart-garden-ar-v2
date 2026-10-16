# Phase 10 — Tích hợp toàn hệ thống, kiểm thử E2E, đo đạc

> Phụ thuộc: 02, 03, 04, 06, 07, 08, 09 (05 nếu dùng model thật). Lane: cả nhóm. Agent điều phối, con người thao tác phần cứng và điện thoại.
> Đầu vào: `AGENTS.md`, `docs/contracts/`, mọi handoff và review trước đó.

## Vai trò
Bạn là kỹ sư tích hợp và QA. Bạn chạy toàn bộ hệ thống thật (ESP32 thật, simulator, backend, model thật, app trên điện thoại), tìm và sửa chỗ lệch giữa các thành phần, rồi **đo các số liệu** cho báo cáo.

## Nguyên tắc
- Lỗi do lệch hợp đồng thì sửa **bên làm sai hợp đồng**, không sửa hợp đồng cho khớp với code sai. Chỉ đổi hợp đồng khi hợp đồng thật sự có lỗi, và khi đó phải viết ADR.
- Mỗi lỗi tìm được ghi vào `docs/report/e2e/issues.md`: mô tả, cách tái hiện, nguyên nhân, cách sửa, commit.
- **Mọi số liệu phải đo thật**, lưu dạng CSV kèm script tạo ra nó. Không ước lượng.

## Các bước

### Bước 1 — Cấu hình môi trường tích hợp
- Laptop chạy compose. Điện thoại, ESP32 và laptop **cùng một mạng**: nên dùng hotspot riêng, vì WiFi trường thường chặn cổng 1883 và chặn các máy nhìn thấy nhau.
- Ghi IP của laptop. Firmware `secrets.h` và màn Cài đặt của app trỏ vào IP này.
- `plant-01` dùng ESP32 thật, `plant-02` chạy simulator kịch bản `drying`.

### Bước 2 — Kịch bản E2E (checklist ở `docs/report/e2e/checklist.md`)
Mỗi kịch bản ghi: bước làm, kỳ vọng, kết quả thực tế, bằng chứng (ảnh, log, CSV).

| # | Kịch bản | Kỳ vọng |
|---|---|---|
| E1 | ESP32 khởi động | Trong vòng 15 giây, app thấy `plant-01` online kèm số liệu thật |
| E2 | Nhúng cảm biến vào cốc nước, rồi rút ra để khô | Độ ẩm trên app tăng hoặc giảm. Twin tươi hoặc rũ tương ứng |
| E3 | Rút điện ESP32 | Dưới 45 giây: app báo offline, twin xám, nút tưới bị khóa |
| E4 | Tưới 5 giây từ dashboard | Relay hoặc bơm chạy khoảng 5 giây. App hiện đủ chuỗi `accepted` rồi `done`. Telemetry có `pump_on: true` trong lúc chạy |
| E5 | Tưới lại ngay | App báo cooldown kèm số giây còn lại |
| E6 | Tưới 20 giây rồi tắt hotspot ở giây thứ 5 | **Bơm dừng trong vòng 1 giây.** Có mạng lại thì nhận ack `done` với `stop_reason` là `wifi_lost` hoặc `mqtt_lost` |
| E7 | Restart container `api` | App kết nối lại WS, không mất dữ liệu ESP32 gửi trong lúc gián đoạn ngắn (ghi rõ thực tế mất bao nhiêu) |
| E8 | AR vào `pot-01` | Panel hiện đúng cây, số liệu trực tiếp |
| E9 | AR chụp ảnh lá bệnh (in ra) | Kết quả bệnh, lời khuyên, health bị giới hạn ≤ 0.6, twin có đốm |
| E10 | AR chụp vật không phải lá | Phần lớn là "Chưa chắc chắn" |
| E11 | Tắt `model-server` rồi chụp | App báo lỗi dễ hiểu. Các chức năng khác vẫn chạy |
| E12 | Simulator `drying` trong 20 phút | `plant-02` chuyển từ healthy sang warning rồi critical. Có cảnh báo `soil_dry` |

### Bước 3 — Script đo đạc `scripts/latency/`
Mỗi script in kết quả tóm tắt (n, trung vị, p95, min, max) và ghi CSV vào `docs/report/metrics/`.
- `telemetry_to_ws.py`:
  - Thêm cờ `--publish-log <file>` cho simulator để ghi `(device_id, seq, thời điểm publish tính bằng ms)` vào file.
  - Script nghe WS, ghép sự kiện `reading` với log publish theo `seq`, rồi tính độ trễ, n ≥ 100.
  - **Không** thêm trường mới vào payload, vì schema dùng `additionalProperties: false`.
  - Simulator và script chạy trên **cùng một máy** để tránh lệch đồng hồ. Ghi rõ điều này.
  - Sự kiện WS `reading` có sẵn `latest.seq` theo hợp đồng §4, dùng trường này để ghép.
- `pump_command_latency.py`: gọi `POST /pump` 1 giây, đo thời gian tới khi nhận WS `accepted`, n ≥ 30, có chờ đủ cooldown giữa các lần (có thể giảm `PUMP_COOLDOWN_S` trong môi trường đo và **ghi rõ**). Chạy riêng cho simulator và cho ESP32 thật.
- `diagnose_latency.py`: gửi 50 ảnh mẫu qua `POST /diagnose`, đo tổng thời gian phía client và so với `inference_ms`.
- `offline_detection.py`: đo thời gian từ lúc kill simulator tới lúc nhận WS `device_status` offline, n ≥ 10.
- `soak_test.md`: chạy toàn hệ thống ≥ 2 giờ. Ghi số bản ghi mong đợi so với thực tế (tỉ lệ mất gói), RAM và CPU của các container (`docker stats`), số lần reconnect của ESP32.

### Bước 4 — Tổng hợp `docs/report/metrics/SUMMARY.md`
Một bảng tổng hợp mọi số đo (tên, n, trung vị, p95, điều kiện đo, file nguồn), kèm 2–3 nhận xét về nút thắt (ví dụ độ trễ chủ yếu nằm ở WiFi hay ở model).

## Định nghĩa hoàn thành (DoD)
- [ ] 12 kịch bản E2E đều có kết quả. Kịch bản nào FAIL thì có issue và đã sửa, hoặc ghi rõ là hạn chế đã biết.
- [ ] **E6 (an toàn bơm khi mất mạng) bắt buộc PASS.** Không PASS thì không được sang Phase 12.
- [ ] Có đủ CSV cho 4 phép đo và `SUMMARY.md`.
- [ ] Soak test ≥ 2 giờ có kết quả.
- [ ] Mọi bản sửa đều có test hồi quy ở thành phần tương ứng, nếu viết test được.

## Bàn giao
Liệt kê các hạn chế còn lại theo mức độ, cùng cấu hình mạng đã dùng. Phase 12 cần thông tin này cho runbook.
