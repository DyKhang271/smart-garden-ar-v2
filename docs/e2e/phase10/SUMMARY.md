# Phase 10 — Metrics summary (22/10/2026)

Mạng: Windows Mobile hotspot `DyK` 2.4 GHz WPA2, laptop `192.168.137.1` chạy compose (api 8002, MQTT 1884 / TLS 8883). ESP32 thật `esp32-01` (DHT11, GPIO26 **không tải**), simulator `esp32-02` chạy trên cùng laptop. Mọi số dưới đây đo thật bằng script trong `scripts/latency/`; CSV/JSONL thô ở thư mục nguồn. p95 = nearest-rank.

| Phép đo | n | Trung vị | p95 | Min–Max | Điều kiện | Nguồn |
|---|---|---|---|---|---|---|
| Telemetry → WS (simulator) | 100 | **22.9 ms** | 35.3 ms | 11.9–69.0 | publish→WS cùng đồng hồ PC, interval 10 s, chạy song song soak | `20261022-telemetry-sim/` |
| Telemetry ESP32 thật: WS − dòng Serial | 100 | **42.7 ms** | 112.2 ms | 18.3–155.0 | cùng đồng hồ PC; chỉ đo thời điểm nhận WS trừ thời điểm nhận dòng Serial. Chưa đo riêng trễ UART/USB, không suy ra độ trễ publish→WS một chiều | `20261022-telemetry-esp32/` |
| Lệnh bơm API → WS `accepted` (simulator) | 30 | **128.9 ms** | 204.7 ms | 81.4–266.1 | ON 1 s, cooldown 60 s nguyên bản | `20261022-pump-sim/` |
| Lệnh bơm API → WS `accepted` (**ESP32 thật**) | 30 | **222.2 ms** | 515.4 ms | 133.2–560.7 | ON 1 s qua WiFi hotspot, GPIO26 không tải, user cho phép | `20261022-pump-esp32-run2/` |
| Diagnose client (PC loopback) | 50 | **70.3 ms** | 311.4 ms | 39.1–1096.1 | 50 ảnh PlantVillage test khác nhau, baseline `mnv3l-v1-20261016` | `20261022-diagnose/` |
| — trong đó `inference_ms` model | 50 | 14.7 ms | 166.8 ms | 7.8–666.4 | ONNX CPU | 〃 |
| Offline (kill simulator → WS offline) | 10 | 0.015 s | 0.030 s | 0.013–0.030 | socket-close trên PC (21/10), không phải AP-loss | `20261021-offline/` |
| E3 ESP32 giữ EN thấp → WS offline | 10 | **22.7 s** | 23.0 s | 14.6–23.0 | EN giữ thấp qua CH340 RTS (≈ mất nguồn với mạng); giới hạn 45 s; ≈ 1.5 × keepalive 15 s | `20261022-e1e3-esp32/` |
| E1 ESP32 nhả EN → bản ghi đầu trên WS | 10 | **8.0 s** | 9.2 s | 7.3–9.2 | sau sửa retry WiFi (I14); trước sửa 26–43 s, 1 lượt >60 s | 〃 |
| MQTT connect ESP32 không TLS / TLS 8883 | 2 / 1 | 19 ms, 754 ms / **750 ms** | | | heap trống 237–238 KB / **199 KB** (−39 KB) | `docs/security/{watchdog-test,mqtt-tls-esp32}-20261022/` |

## Soak

`20261022-soak/summary.json` — **PARTIAL_STOPPED_BY_USER ở 82 phút** (yêu cầu 2 h; user dừng: "chạy nãy giờ được rồi, vậy là đủ tốt"). Simulator publish 494, WS nhận 494 (0 mất), DB 493 (1 thiếu = bản đầu, nghi do mốc lọc thời gian truy vấn), 1 kết nối WS/0 lỗi. RAM đỉnh: api 81 MiB, db 50, model-server 131, mosquitto 5.5 — phẳng, không thấy rò rỉ trong 82 phút. ESP32: 448 bản ghi, 1 lần offline (hotspot power saving), 58 bản ghi null nhiệt độ (dây DHT11 lỏng). Có tải đo khác chạy song song.

## Nhận xét nút thắt

1. **Mạng WiFi là thành phần lớn nhất của độ trễ phần cứng:** lệnh bơm tới ESP32 thật chậm hơn simulator ~93 ms ở trung vị và đuôi p95 dài gấp 2,5 (515 vs 205 ms) — round-trip qua hotspot hai chiều; backend/WS chỉ đóng góp vài chục ms (telemetry simulator 23 ms).
2. **Chẩn đoán bị chi phối bởi phần ngoài model** (upload multipart, decode/kiểm ảnh, lưu JPEG, DB, WS): 52 ms trung vị so với 15 ms suy luận; đuôi dài (p95 311 ms) do vài lượt đầu nguội và CPU chạy chung đo khác.
3. **Độ tin cậy kết nối của ESP32 phụ thuộc cấu hình mạng hơn là phần mềm:** hai sự cố thật (hotspot tự tắt, WPA3-only) và lỗi retry WiFi (E1) đều ở biên WiFi; sau sửa retry, E1 giảm từ 26–43 s xuống 8 s trung vị.
