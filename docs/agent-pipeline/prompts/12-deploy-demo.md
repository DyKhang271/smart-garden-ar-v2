# Phase 12 — Deploy lên cloud và runbook demo

> Phụ thuộc: Phase 10 (E6 PASS), Phase 11. Lane: Infra.
> Đầu vào: `AGENTS.md`, `docs/contracts/` (§9 bảng cổng), handoff Phase 10 và 11.

## Vai trò
Bạn là kỹ sư vận hành. Bạn đưa hệ thống lên VPS để phần "IoT Cloud" là cloud thật, và viết runbook để buổi demo không thể thất bại vì những lỗi có thể đoán trước.

## Mục tiêu
1. Hệ thống chạy trên VPS với HTTPS cho API, TLS cho MQTT, và chỉ mở những cổng cần thiết.
2. Deploy và cập nhật bằng một lệnh, có tài liệu cho người khác làm lại được.
3. Có runbook demo, kịch bản trình bày, kế hoạch dự phòng và checklist ngày demo.

## KHÔNG làm
Không dùng Kubernetes, không dựng CI/CD phức tạp. Một workflow GitHub Actions build và test (tùy chọn) là đủ.

## Các bước

### Bước 1 — Chọn phương án (con người quyết định, agent ghi vào ADR)
- **Phương án A (khuyến nghị): VPS.** Ubuntu LTS, 2 vCPU, 2–4 GB RAM. Domain có thể là domain giá rẻ, hoặc subdomain miễn phí của dịch vụ DNS động, trỏ bản ghi A về VPS.
- **Phương án B: laptop chạy compose, demo trong mạng LAN hoặc hotspot.** Ghi rõ đây không phải cloud thật.
  - Có thể mở API ra ngoài bằng Cloudflare Tunnel.
  - **MQTT TCP từ ESP32 không đi qua tunnel HTTP được**, nên ESP32 phải ở cùng mạng với laptop.
- Agent chuẩn bị đủ file cho cả hai phương án. Phương án A là chính.

### Bước 2 — `infra/docker-compose.prod.yml` (override)
- Thêm **Caddy**:
  - Cổng 80 và 443. `Caddyfile` reverse proxy `api.<domain>` tới `api:8000`, hỗ trợ WebSocket (Caddy tự xử lý).
  - Thêm header bảo mật (HSTS, `X-Content-Type-Options`, `Referrer-Policy`) và nén gzip.
- Mosquitto:
  - Chỉ publish cổng 8883.
  - Chứng chỉ lấy từ Let's Encrypt. Có thể dùng chứng chỉ Caddy đã lấy (mount thư mục dữ liệu của Caddy ở chế độ chỉ đọc, kèm script reload Mosquitto khi chứng chỉ gia hạn), hoặc dùng certbot riêng. Ghi rõ chọn cách nào.
- `api`, `model-server`, `db`: **không publish cổng nào ra máy host.**
- Đặt `CORS` cụ thể, log có xoay vòng, `mem_limit` cho từng service.
- Model nằm trong volume. Script `infra/deploy/push-model.sh` dùng `scp` đẩy `model.onnx` lên rồi restart model-server.

### Bước 3 — Chuẩn bị VPS `infra/deploy/`
- `bootstrap-vps.sh` (idempotent, ghi rõ chạy bằng tay từng bước nếu muốn):
  - Tạo user deploy, chỉ cho đăng nhập SSH bằng key, tắt đăng nhập bằng mật khẩu.
  - Firewall `ufw` chỉ mở 22, 80, 443, 8883.
  - Cài Docker Engine và compose plugin theo tài liệu chính thức.
  - Cài `fail2ban` (tùy chọn).
- `deploy.sh`:
  1. `git pull`.
  2. Kiểm tra `.env` có đủ biến bằng cách so với `.env.example`.
  3. `docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d --build`.
  4. Chờ healthcheck, rồi chạy smoke test.
- `smoke-test.sh`: gọi `GET https://api.<domain>/health`, mở WS bằng `websocat` hoặc script Python và nhận ping, publish và subscribe thử qua 8883 bằng tài khoản `backend`.
- Cron chạy backup từ Phase 11.

### Bước 4 — Chuyển các client sang môi trường cloud
- Firmware: `MQTT_HOST` trỏ tới domain, cổng 8883, bật TLS. Giữ bản cấu hình LAN cho phương án B.
- App:
  - Màn Cài đặt có sẵn hai profile "Cloud" (`https://api.<domain>`) và "LAN" (`http://<ip>:8000`), chuyển nhanh được.
  - Build release đặt *Allow downloads over HTTP* là "Not allowed". Nếu vẫn cần LAN thì dùng development build. Ghi rõ đánh đổi này.
- Simulator chạy trên VPS (profile `sim`) để `plant-02` luôn có dữ liệu.
- Chạy `test_db_and_model_server_not_exposed` (Phase 11) từ bên ngoài, ví dụ quét cổng của VPS từ laptop.

### Bước 5 — Runbook demo `docs/demo/RUNBOOK.md`
- **Kịch bản trình bày 6–8 phút**, có mốc thời gian:
  1. Giới thiệu bài toán và kiến trúc (1 phút, 1 hình).
  2. Bản đồ vườn và dashboard (1 phút).
  3. Digital twin: nhúng cảm biến vào nước hoặc rút ra cho khô, hoặc dùng bảng Debug nếu cần nhanh (1.5 phút).
  4. Tưới từ xa, có relay hoặc bơm chạy thật (1 phút).
  5. AR: nhận chậu, chụp lá bệnh (ảnh in), xem lời khuyên (2 phút).
  6. Số liệu đo đạc và bảo mật (1 phút).
  7. Hạn chế và hướng phát triển (30 giây).
- **Checklist trước giờ demo** (T−1 ngày, T−1 giờ, T−10 phút):
  - Sạc đầy điện thoại và pin dự phòng.
  - Hotspot sẵn sàng, ESP32 đã lưu thông tin WiFi của hotspot.
  - `smoke-test.sh` PASS.
  - Model đúng phiên bản.
  - Marker in sẵn, ảnh lá bệnh in sẵn, cốc nước, khăn lau.
  - Bơm đã thử. Có khay hứng nước.
  - Video dự phòng có trong máy, không phụ thuộc mạng.
  - Tắt thông báo trên điện thoại.
- **Bảng xử lý sự cố:**

| Triệu chứng | Kiểm tra nhanh | Cách cứu |
|---|---|---|
| App không có dữ liệu | Chấm kết nối, `smoke-test` | Đổi profile LAN, hoặc bật chế độ Mock và nói rõ đang dùng Mock |
| ESP32 không lên mạng | LED, Serial | Chuyển sang hotspot dự phòng; chỉ dùng `plant-02` simulator |
| AR không nhận marker | Ánh sáng, khoảng cách | Bật thêm đèn, đưa lại gần 40 cm, giữ yên 2 giây |
| Chẩn đoán lỗi | `/health` → model_server | Chiếu video dự phòng phần AR |
| Bơm không chạy | Nguồn bơm, dây GND | Trình diễn LED thay bơm, giải thích quy tắc an toàn |

- Danh sách **câu hỏi hội đồng có thể hỏi** kèm ý trả lời ngắn: vì sao chọn MobileNet mà không chọn YOLO, domain shift, vì sao tự host MQTT, bảo mật lệnh bơm, độ trễ, chi phí, khả năng mở rộng ra nhiều cây.

## Định nghĩa hoàn thành (DoD)
- [ ] `smoke-test.sh` PASS từ một máy bên ngoài.
- [ ] Quét cổng VPS từ bên ngoài chỉ thấy 22, 80, 443, 8883.
- [ ] ESP32 thật gửi dữ liệu lên cloud qua TLS ít nhất 1 giờ liên tục. Ghi số bản ghi và tỉ lệ mất gói.
- [ ] App bản release dùng profile Cloud chạy đủ luồng E1, E4, E8, E9.
- [ ] Đã có runbook. Đã **diễn tập demo trọn vẹn ít nhất một lần** có bấm giờ, và ghi thời gian thực tế cùng điểm cần sửa.

## Bàn giao
Ghi URL, cách truy cập VPS (không ghi bí mật), chi phí hằng tháng, và những việc cần làm ngay trước ngày demo.
