# Firmware ESP32

PlatformIO ESP32 DevKit/Arduino 2.0.17 (espressif32@6.10.0); logic thuần C++14, native Unity tests.
Đường truyền: Firebase Realtime Database qua REST HTTPS (ADR-011). Hợp đồng:
`../docs/contracts/firebase-rtdb.md`, luật: `../firebase/database.rules.json`. Payload telemetry/ack/lệnh
giữ shape v1 (`../docs/contracts/README.md` §2–3).

```powershell
python -m pip install platformio==6.1.19
# Native cần GCC/G++ trên PATH, không dùng Xtensa compiler. Không có MinGW riêng thì dùng gói của PlatformIO:
$env:PATH = "$env:USERPROFILE\.platformio\packages\toolchain-gccmingw32\bin;$env:PATH"
python -m platformio test -e native
# Cấu hình GIẢ trong .pio ignored; nếu lỡ nạp, abort trước WiFi/bơm.
python tools/compile_validate.py
python tools/compile_validate.py --dht
# Hoặc build một env có sẵn ở chế độ kiểm biên dịch (không cần secrets.h):
$env:PLATFORMIO_BUILD_FLAGS = "-DFIRMWARE_COMPILE_VALIDATION"; python -m platformio run -e esp32dev_dht11; Remove-Item Env:PLATFORMIO_BUILD_FLAGS
# Build dùng thật: con người tạo include/secrets.h từ secrets.example.h trước.
python -m platformio run -e esp32dev_dht11
```

Chạy các lệnh PlatformIO tuần tự: native test có thể dọn các thư mục build khác.
Thiếu secrets.h, hoặc secrets.h cũ còn khóa MQTT mà thiếu khóa Firebase, thì build dừng bằng `#error`.
Scripts không upload. Xem WIRING.md/CALIBRATION.md trước khi nạp.

## Cài thiết bị vào Firebase

1. Firebase console → Authentication → Sign-in method: bật **Email/Password**.
2. Authentication → Users → Add user: email `esp32-01@devices.smartgarden` (đúng `<DEVICE_ID>@devices.smartgarden`,
   tài khoản này dùng chung cho các kênh của chính mạch), mật khẩu dài ngẫu nhiên.
3. Realtime Database: lấy URL (dạng `https://<project>-default-rtdb.<region>.firebasedatabase.app`).
   Project settings → General: lấy **Web API key**. Luật triển khai từ `firebase/database.rules.json`.
4. Chép `include/secrets.example.h` thành `include/secrets.h` (bị gitignore, không commit) và điền
   `WIFI_*`, `FIREBASE_DB_URL`, `FIREBASE_API_KEY`, `DEVICE_ID`, `DEVICE_EMAIL`, `DEVICE_PASSWORD`.
   Khóa `MQTT_*` cũ không còn dùng, xóa được. `DEVICE_ID` phải dạng `esp32-NN` và khớp email, nếu không
   firmware dừng ngay khi khởi động.
5. Build env đúng phần cứng rồi con người tự nạp. Serial 115200 sẽ in `firebase sign-in ok` rồi `firebase ready`.

## Chọn số chậu trước khi nạp

Firmware 1.1.0 dành cho ESP32 DevKit có Bluetooth LE và flash 4 MiB. Dùng `min_spiffs.csv` để chứa cả Bluetooth và Firebase, giữ vùng NVS và hai vùng ứng dụng. Nếu mạch đang lưu tệp trong SPIFFS, sao lưu trước khi đổi phân vùng.

| Đầu đo đất đã nối | Cấu hình PlatformIO | Kênh gửi lên Firebase |
|---|---|---|
| 1 | `esp32dev_dht11_soil_ldr` | `esp32-01` |
| 2 | `esp32dev_dht11_soil_ldr_2ch` | Thêm `esp32-01-ch2` |
| 3 | `esp32dev_dht11_soil_ldr_3ch` | Thêm `esp32-01-ch3` |

Các bản trên dùng DHT11 và quang trở chung. Mỗi kênh có trạng thái bơm, thời gian nghỉ, hàng đợi phản hồi và lịch sử riêng. Mốc đất 4095/1500 chỉ là tạm tính. Xem [hiệu chuẩn](CALIBRATION.md) và [sơ đồ dây](WIRING.md).

Lần đầu hoặc khi đổi số chậu, ngắt nguồn bơm. Từ thư mục `firmware`, dùng `pio device list` để tìm cổng CH340 rồi nạp đúng cấu hình. Ví dụ với một chậu ở COM10, chạy `pio run -e esp32dev_dht11_soil_ldr -t upload --upload-port COM10`. Số COM có thể thay đổi khi chuyển cổng USB. Khi giảm số kênh, xác nhận dừng tưới và gỡ liên kết kênh sắp bỏ trước khi nạp.

## Đổi Wi-Fi từ Android

1. Dừng tưới, để điện thoại gần mạch. Lần đầu, mở Serial Monitor 115200 baud trên máy riêng. Dùng `pio device monitor --port COM10 --baud 115200` với số COM thực tế.
2. Nhấn thả EN, đợi nửa giây, giữ BOOT khoảng 2 giây rồi thả. Mạch mở cửa sổ cài đặt 3 phút, mọi ngõ tưới tắt. Giữ BOOT trước khi nhấn EN sẽ vào chế độ nạp firmware.
3. Lần đầu, lưu kín mã 32 ký tự ở dòng `private board code`. Mỗi mạch có mã riêng. Mã không đổi khi khởi động lại, có thể đọc lại bằng bước 2. Không đăng ảnh log có mã. Các lần sau dùng mã đã lưu, không cần laptop.
4. Vào **Cài đặt → Đổi Wi-Fi ESP32 → Tìm thiết bị**. Chọn đúng mạch, cấp quyền Bluetooth khi được hỏi. Android 8–11 cần quyền vị trí để quét BLE. Nhập mã riêng, tên mạng 2,4 GHz (1–31 byte UTF-8) và mật khẩu (8–63 byte). Dùng mạng WPA2 cá nhân.
5. Mạch thử kết nối và nhận IP trong tối đa 18 giây trước khi lưu rồi khởi động lại. Nếu sai mật khẩu, mạng đã lưu trước đó được giữ. Khi mất kết nối Bluetooth giữa chừng, kiểm tra số đo mới trên Firebase trước khi thử lại. Nhận IP chưa đảm bảo có Internet.

Nếu chưa gửi cấu hình, nhấn thả EN một lần, không giữ BOOT, để thoát cài đặt. Lần khởi động sau, mạch ưu tiên thử mạng vừa lưu trong tối đa 10 giây. Nếu không vào được, WiFiMulti thử các mạng đã biết.

### Mạng dự phòng trong firmware

Đặt tên mạng và mật khẩu trong `WIFI_SSID_1` và `WIFI_PASS_1` của `include/secrets.h`. Đặt `WIFI_PRIMARY_ONLY` bằng `1` để bỏ mạng thứ hai trong tệp. Mạng lưu qua Bluetooth vẫn được ưu tiên khi khởi động. Cần nạp lại nếu sửa tệp. Giữ riêng tệp cấu hình và bản firmware đã biên dịch vì cả hai chứa thông tin đăng nhập.

Nếu đã thấy `wifi up` nhưng còn lỗi `DNS Failed for identitytoolkit.googleapis.com`, kiểm tra DNS của điểm phát. Hai biến tùy chọn `WIFI_DNS_1` và `WIFI_DNS_2` trong tệp mẫu cho phép dùng máy chủ DNS IPv4 đang hoạt động trên mạng đó. Bo vẫn nhận IP và gateway qua DHCP. Nếu không khai báo DNS riêng, bo dùng DNS do mạng cấp.

Kiểm tra kết nối bằng Serial 115200 và đối chiếu `seq` cùng `server_ts` tại `/devices/esp32-01/latest` sau hai lần đo. Dòng `cloud=queued` chỉ xác nhận số đo đã vào hàng đợi trên bo. Không cần bật bơm để kiểm tra kết nối.

## Đường truyền

| Việc | Yêu cầu | Chu kỳ |
|---|---|---|
| Telemetry mới nhất | PUT `/devices/{dev}/latest.json`: telemetry v1 + `server_ts` (giờ máy chủ) | 5 s |
| Trạng thái | PATCH `/devices/{dev}/status.json`: `online, ip, rssi, fw` + `last_seen` | 5 s |
| Lịch sử | POST `/history/{dev}.json`: telemetry v1, `ts` = giờ máy chủ (ms) | 5 phút |
| Đọc lệnh | GET `/devices/{dev}/cmd.json`, rút gọn còn `{cmd_id, action, duration_s}` rồi `parseCommand` | 2 s |
| Ack | PUT `/devices/{dev}/acks/{cmd_id}.json` với `encodeAck`; chỉ xóa khỏi outbox khi HTTP 200 | khi có ack |

Mỗi vòng `loop()` chỉ làm một yêu cầu HTTPS, đọc lệnh được ưu tiên trước ack và telemetry nên ghi lỗi không
chặn được việc đọc lệnh. Kết nối TLS tới database được giữ (keep-alive); yêu cầu lỗi thì đóng phiên và lần sau
kết nối lại. Timeout TCP/đọc 3 s, bắt tay TLS 5 s. Telemetry/status/history ghi lỗi thì bỏ, lần đo sau gửi lại.

Xác thực: `accounts:signInWithPassword` lấy ID token (~1 giờ), làm mới qua `securetoken.googleapis.com`
5 phút trước khi hết hạn, gắn `?auth=<ID token>` vào mọi yêu cầu. HTTP 401 thì bỏ token và xác thực lại;
refresh token bị từ chối thì đăng nhập lại từ đầu. Lỗi xác thực thử lại sau 2 s, nhân đôi tới 60 s.
Phiên TLS xác thực mở riêng và đóng ngay sau mỗi lần gọi.

TLS chỉ tin hai gốc Google Trust Services (GTS Root R1, R4) trong `include/firebase_ca.h` (chứng chỉ công khai,
có SHA-256 trong file). mbedTLS của core 2.0.17 tắt `MBEDTLS_HAVE_TIME_DATE` nên không kiểm ngày chứng chỉ;
không cần chờ NTP trước khi kết nối. Không dùng thư viện ngoài: `WiFiClientSecure` + `HTTPClient` của core.

## An toàn bơm

`PumpController` vẫn là nơi quyết định cuối cùng (tối đa 30 s, nghỉ 60 s, dedup 8 `cmd_id`, outbox 32 ack).
- **Mất kết nối:** 3 lần đọc lệnh lỗi liên tiếp (~6 s), hoặc mất WiFi, thì tắt bơm qua `onConnectionLost`.
  `stop_reason` giữ `mqtt_lost` (enum v1, nghĩa là mất Firebase) hoặc `wifi_lost`. Thêm một chốt chặn:
  task an toàn tự tắt bơm nếu 10 s không có lần đọc lệnh nào thành công, kể cả khi `loop()` đang kẹt
  trong DNS/TLS/xác thực.
- **Lệnh lặp:** node `cmd` giữ lệnh cuối, nên mỗi 2 s đọc lại cùng `cmd_id`; dedup của `PumpController`
  bỏ qua, không chạy lại và không ack lại.
- **Lệnh cũ** · Lệnh `on` có `requested_at` lệch quá 15 s so với giờ NTP sẽ bị bỏ qua.
  Lần đọc đầu tiên sau khởi động cũng bỏ qua lệnh chưa xác định được tuổi và lệnh bật có trước
  lúc khởi động, kể cả khi đồng hồ đã đồng bộ và lệnh chưa quá 15 s. Lệnh `off` không bị lọc
  theo tuổi. Lệnh bị bỏ qua không có ack.
- **Auto-stop (chuyển từ backend):** bơm đang chạy và độ ẩm đất ≥ 75 % thì tắt, ack `done` với
  `stop_reason: off_cmd`. Ngưỡng `config::AUTO_STOP_SOIL_PCT` chép từ
  `backend/app/kb/tomato_conditions.json` (`auto_stop.stop_if_soil_at_least`), sửa thì sửa cả hai.
  Khi bơm chạy, đất được đọc lại mỗi 1 s. Đất chưa hiệu chuẩn hoặc không có đầu dò (null) thì không tự tắt.

Task an toàn FreeRTOS priority 23/core 1, ngủ 1 tick, kiểm WiFi/Firebase và tick độc lập với vòng mạng/cảm biến.
Mutex chỉ giữ qua logic/ghi GPIO, không giữ qua JSON/socket/Serial/I2C. Watchdog phần cứng 10 s theo dõi task
an toàn. `loop()` có thể chặn lâu hơn 10 s (DNS của lwIP tới ~15 s + kết nối + bắt tay), nên không đăng ký
watchdog trực tiếp: task an toàn chỉ nuôi watchdog khi `loop()` còn chạy trong vòng 20 s (`LOOP_STALL_MS`).
`loop()` kẹt lâu hơn thì chip reset trong tối đa 30 s, relay về off lúc khởi động. Mạng rất chậm (DNS + bắt tay
TLS gần 20 s) cũng có thể gây reset; điều này an toàn vì bơm đã tắt sau 10 s không đọc được lệnh. WiFiMulti scan có thể lâu hơn timeout 100 ms.
Chưa đo relay nên không tuyên bố hard real-time hoặc đúng hạn trên phần cứng.

OFF callback chạy tại thời điểm stop quan sát, không backdate deadline actuator ảo.
Unsigned subtraction xử lý millis rollover; tick xóa cooldown sau 60 s tránh mốc cũ
sống qua vòng 49 ngày. ran_s=floor(elapsed_ms/1000), ts tại stop, cooldown từ stop thật.
Độ trễ>100 ms latch fault, chặn ON tới reset, log ran_ms/overrun_ms. Đây là ngưỡng
chẩn đoán, không cho phép chạy quá thời lượng. ran_s>30 không serialize ack sai schema:
giữ evidence RAM, Serial báo lỗi, app báo hết hạn chờ. Không clamp để che overrun.

Outbox 32 ack; recent 8 UUID không phân biệt hoa/thường, ID active được bảo vệ thêm
khi flood đẩy khỏi cửa sổ 8. Admission giữ chỗ terminal/OFF. Khi đầy, lệnh mới bị bỏ
(app báo hết hạn chờ), OFF hợp lệ vẫn tắt. RAM không thể giữ vô hạn; reset mất outbox/dedup.

Telemetry chưa NTP thì `ts:null` (trong `latest`); `history` luôn có `ts` giờ máy chủ. Ack chưa NTP dùng `ts:0`
vì schema PumpAck bắt buộc integer. App tính online khi `now − last_seen < 30 s`; không còn LWT.

ADC1 analogRead 12 bit/11 dB, 16 mẫu bỏ min/max; dry/wet chưa đo (xem CALIBRATION.md). I2C timeout 25 ms,
lỗi trường nào thành null trường đó; sensor lỗi thử khởi tạo lại 60 s. SHT31 mặc định;
USE_DHT22=1 chọn DHT22, RELAY_ACTIVE_LOW=1 chọn relay mức thấp. CALIBRATE=1 in raw mỗi 5 s.
Kiểm thử native dùng dữ liệu tổng hợp. BLE chỉ bật khi cấu hình Wi-Fi tại chỗ. Firmware chưa hỗ trợ OTA và deep sleep.
