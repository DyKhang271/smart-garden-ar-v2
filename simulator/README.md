# Simulator thiết bị MQTT v1

Python 3.12, aiomqtt 2.4.0 + paho-mqtt 2.1.0. Mỗi device có client riêng, username bằng
device_id, client ID sim-{device_id}. Không chạy trùng ID firmware thật trên cùng broker.
Không tính health hoặc ghi DB. [Contract](../docs/contracts/README.md).

```powershell
python -m pip install -r simulator/requirements-dev.txt
# Nạp MQTT_DEVICE_CREDENTIALS từ infra/.env vào môi trường phiên chạy; không in secret.
python simulator/sim.py --devices esp32-02 --scenario drying --interval 10 --host localhost --port 1884
python simulator/sim.py --devices esp32-01:hot esp32-02:night --interval 10 --port 1884
python -m pytest simulator/tests -q
```

Cách đơn giản là `python infra/manage.py sim`; Compose tự truyền credentials.
MQTT_HOST/MQTT_PORT là default CLI. --devices nhận danh sách device hoặc device:scenario;
--scenario dùng cho mục không override. Interval mặc định 10s; đổi interval chỉ phục vụ test.

- normal: đất ~55%, nhiệt ~25°C, ẩm ~70%, ánh sáng theo chu kỳ ngày/đêm giờ Việt Nam.
- drying: đất giảm 1 điểm %/phút; hot: nhiệt tăng dần ~36°C; night: lux 0.
- flaky: ngẫu nhiên một sensor null và outage 30s sau 90–150s online.
  Outage chủ động publish offline rồi disconnect; LWT thực kiểm tra bằng infra/verify.py --full.
- Sensor có nhiễu nhỏ; bơm tăng đất 2 điểm %/s tới 85%; seq tăng qua reconnect,
  reset khi restart process; ts Unix UTC, fw sim-1.0.0.
- Publish telemetry/status/ack QoS0; status/LWT retained; subscribe pump QoS1; keepalive 15s.
  IP 127.0.0.1, RSSI -45 là thông tin giả lập, không phải số đo mạng.

pump.py là class thuần nhận monotonic clock và UTC timestamp: max 30s, cooldown 60s từ lúc
dừng, busy, FIFO 8 cmd_id, off cho cả hai correlation, tắt khi phát hiện mất MQTT/WiFi.
UUID v4 hợp lệ nhưng payload sai nhận rejected; payload không có UUID hợp lệ bị bỏ qua vì
không thể tạo ack đúng schema có cmd_id hợp lệ. Không thay contract để cho ack giả đi qua.
Hằng safety khác 30/60 khiến simulator dừng sớm thay vì âm thầm lệch contract.

Outbox giữ ack đến khi publish thành công; ack done trong RAM được gửi sau reconnect.
QoS0 không bảo đảm broker đã nhận khi publish trả về; kill/reset process mất RAM/outbox/dedup.
Mất MQTT được phát hiện qua socket/keepalive; network blackhole không thể phát hiện tức thì.
Loop 100ms mô phỏng thời lượng, không thay relay/watchdog phần cứng.
Process bị OS kill chỉ có LWT, không tuyên bố gửi được ack từ process đã chết.

Simulator dùng actuator theo thời gian logic: lệnh on tại 100s trong 3s kết thúc ở 103s,
kể cả khi tick sau tới 110s. Lượng tưới chỉ tích phân [100,103], ran_s=3, timestamp done
được quy về thời điểm 103s từ cặp clock monotonic/UTC của lần quan sát, cooldown bắt đầu 103s.
Firmware phải dùng thời điểm relay THỰC SỰ tắt; nếu phần cứng chạy quá hạn thì đó là lỗi
safety cần đo và xử lý, không được clamp ran_s hoặc ghi lùi thời gian để che overrun.

Tests phủ safety logic, 2.000 mẫu telemetry qua mọi scenario, status/ack schema, CLI,
outbox retry và tích phân thời gian bơm. `infra/verify.py --full --multi` dùng broker thật,
2 client/scenario, bơm và LWT; xem [infra README](../infra/README.md).
