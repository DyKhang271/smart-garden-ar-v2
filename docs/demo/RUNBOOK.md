# Runbook demo — Smart Garden AR v2 (phương án B: laptop + hotspot)

Cấu hình đã kiểm 22/10/2026: laptop Windows chạy Docker (api 8002, MQTT 1884 / TLS 8883), hotspot **DyK** 2.4 GHz WPA2, laptop = `192.168.137.1`. ESP32 = **Cà chua 1** (`plant-01`, DHT11), simulator = **Cà chua 2** (`plant-02`). Xem ADR-004. Đây **không phải cloud thật**.

## 1. Khởi động (5 phút)

1. Bật **Mobile hotspot** (Settings → Network & internet → Mobile hotspot): tên `DyK`, **Network band 2.4 GHz**, **Power saving OFF**. *Share my internet connection from* = **Ethernet** nếu muốn ESP32 có giờ NTP.
2. Mở **Docker Desktop**, chờ *Engine running*.
3. Git Bash tại repo: `bash infra/deploy/demo-lan.sh --sim` → phải in `SMOKE: PASS`.
4. Cắm ESP32 (USB vào laptop hoặc sạc dự phòng). Sau ≤15 s, Cà chua 1 online (E1 đo được, xem metrics).
5. Điện thoại vào WiFi `DyK` → app → **Cài đặt**: URL `http://192.168.137.1:8002`, API key = `API_KEY` trong `infra/.env`, tắt **Dữ liệu mẫu** → Lưu. Trên PC: Unity → **SmartGarden → Live → Open Live Preview**.

## 2. Kịch bản trình bày (7 phút)

| Mốc | Phần | Làm gì | Nói gì |
|---|---|---|---|
| 0:00–1:00 | Bài toán + kiến trúc | 1 hình kiến trúc (AGENTS.md §2) | ESP32 → MQTT → FastAPI → TimescaleDB; app chỉ nói chuyện với API; firmware quyết định an toàn bơm |
| 1:00–2:00 | Vườn + dashboard | Màn **Vườn** → **Cây** Cà chua 1 | Nhiệt độ/độ ẩm thật từ DHT11, cập nhật mỗi 10 s qua WebSocket (~23 ms) |
| 2:00–3:30 | Digital twin | Hà hơi/ấp tay vào DHT11 → độ ẩm tăng; Cà chua 2 (drying) chuyển warning→critical | Health index chỉ tính ở backend; twin đổi theo dữ liệu |
| 3:30–4:30 | Tưới từ xa | Bấm tưới 5 s Cà chua 1 → `accepted` → `done`; bấm lại → cooldown | ESP32 xác nhận ~160–580 ms; max 30 s, cooldown 60 s; mất mạng tự tắt (E6) |
| 4:30–6:30 | AR | Quét marker `pot-01`, chụp ảnh lá bệnh in sẵn → bệnh + lời khuyên | EasyAR image tracking; MobileNetV3 ONNX ~15 ms suy luận |
| 6:30–7:00 | Số đo + bảo mật | Mở `docs/e2e/phase10/SUMMARY.md`, `docs/security/threat-model.md` | MQTT auth+ACL+TLS 8883, rate limit, 16 test tấn công tự động |
| 7:00–7:30 | Hạn chế | — | PlantDoc 35,29% (domain shift); chưa có relay/cảm biến đất; LAN không phải cloud |

## 3. Checklist

**T−1 ngày:** sạc đầy điện thoại + pin dự phòng; `bash infra/deploy/demo-lan.sh` PASS; `make security-test` PASS; in marker `pot-01/pot-02` 8 cm và ảnh lá bệnh; nếu có relay: thử bằng LED trước rồi mới bơm, chuẩn bị khay hứng nước.
**T−1 giờ:** hotspot 2.4 GHz + Power saving OFF; Docker chạy; `smoke` PASS; Cà chua 1 online, nhiệt độ có số (dây DHT11 chặt — sự cố 22/10 12:20 do lỏng dây); model đúng phiên bản (`model_version` `mnv3l-v1-20261016`).
**T−10 phút:** tắt thông báo điện thoại; độ sáng màn hình max; mở sẵn app ở màn Vườn; đóng Unity Editor nếu không dùng (nặng CPU).

## 4. Xử lý sự cố

| Triệu chứng | Kiểm tra nhanh | Cách cứu |
|---|---|---|
| App không có dữ liệu | Chấm kết nối app; `python infra/deploy/smoke_test.py --api http://192.168.137.1:8002 --mqtt-host 192.168.137.1 --mqtt-port 1884` | Kiểm hotspot; nếu backend lỗi: bật **Dữ liệu mẫu** và nói rõ đang dùng Mock |
| ESP32 offline | Hotspot có đang **On**? Serial `python -m platformio device monitor -p COM9 -b 115200 -d firmware` | Bật lại hotspot (2.4 GHz); ESP32 tự kết nối ≤30 s; nếu không: rút/cắm nguồn ESP32. Chỉ demo Cà chua 2 |
| Nhiệt độ hiện "—" | Serial có `[W] dht read fail` | Ấn chặt 3 dây DHT11 (3V3, GND, D4); tự hồi phục sau 10 s |
| AR không nhận marker | Ánh sáng, khoảng cách | Bật thêm đèn, đưa lại gần 40 cm, giữ yên 2 s |
| Chẩn đoán lỗi | App báo "Dịch vụ chẩn đoán chưa sẵn sàng" | `docker compose ... up -d --wait model-server`; nếu chưa được: trình bày kết quả chẩn đoán đã lưu trong lịch sử cây và nói rõ model-server đang lỗi |
| Bơm không chạy | Chưa có relay (22/10) | Trình diễn chuỗi `accepted→done` + telemetry `pump_on`, giải thích quy tắc an toàn |

## 5. Câu hỏi hội đồng có thể hỏi

- **Vì sao MobileNetV3 mà không YOLO?** Bài toán là phân loại lá đã chụp cận, không cần phát hiện vị trí; MobileNetV3 nhẹ (~15 ms CPU), export ONNX dễ.
- **Domain shift?** PlantVillage 98,95% nhưng PlantDoc 35,29%: ảnh nền phòng thí nghiệm khác ảnh thực địa; có ngưỡng 0,6 → "Chưa chắc chắn"; không hứa độ chính xác thực địa.
- **Vì sao tự host MQTT?** Kiểm soát auth/ACL/TLS, không phụ thuộc dịch vụ ngoài, chạy được offline trong hotspot.
- **Bảo mật lệnh bơm?** Chỉ backend được ghi `cmd/pump` (ACL), thiết bị không ghi được topic của nhau, API key + rate limit, firmware tự giới hạn 30 s/cooldown 60 s và tắt khi mất mạng.
- **Độ trễ?** Telemetry→app ~23 ms (p95 35 ms) trên LAN; lệnh bơm tới ESP32 thật ~0,15–0,6 s; chẩn đoán ~70 ms.
- **Chi phí?** Phương án B 0 đồng; VPS 2 vCPU/2–4 GB khoảng 100–200 nghìn/tháng + domain.
- **Mở rộng nhiều cây?** Mỗi ESP32 một `device_id`/credential, ACL theo `%u`; TimescaleDB hypertable; WebSocket broadcast theo `plant_id`.

## 6. Diễn tập

Chưa diễn tập có bấm giờ (cần người trình bày + điện thoại + marker). Khi diễn tập, ghi vào bảng: ngày, tổng thời gian, phần vượt giờ, lỗi gặp, cách sửa.

| Ngày | Tổng thời gian | Ghi chú |
|---|---|---|
| | | |
