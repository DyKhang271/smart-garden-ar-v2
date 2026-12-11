# Tự chạy Smart Garden AR qua Wi-Fi, không cần cáp điện thoại

Cập nhật: **29/10/2026**. Hướng dẫn dành cho laptop Windows và Honor đang dùng trong dự án.

## 1. Hiểu cách chạy

Laptop chạy server bằng Docker. Điện thoại mở app và kết nối server qua Wi-Fi. ESP32 gửi dữ liệu về laptop qua MQTT.

```text
Honor ── Wi-Fi / HTTP :8002 ── Laptop chạy Docker
ESP32 ── Wi-Fi / MQTT :1884 ──┘
```

- Điện thoại không cần cắm USB khi đã cấu hình Wi-Fi đúng.
- Laptop phải bật, không ngủ, và Docker phải chạy trong lúc sử dụng.
- ESP32 cần nguồn điện. Có thể cấp bằng USB laptop hoặc nguồn USB phù hợp; dữ liệu truyền bằng Wi-Fi.
- Không cần mở Unity, build APK hoặc nạp lại ESP32 mỗi lần chạy.
- Không cần chạy lại Task05/train model. Model-server sử dụng model baseline đã có.

### Cấu hình hiện tại

| Thành phần | Giá trị |
|---|---|
| Thư mục dự án | `D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2` |
| Wi-Fi ESP32 đã cấu hình trong source local | `DyK` |
| Địa chỉ broker ESP32 đã cấu hình | `192.168.137.1` |
| MQTT thường / MQTT TLS | `1884` / `8883` |
| Cổng API cho điện thoại | `8002` |
| Thiết bị / cây / marker | `esp32-01` / `plant-01` / `pot-01` |
| Tự động tưới | `false` |

Giá trị trên được đối chiếu với `infra/.env` và cấu hình firmware local ngày29/10. Nếu đã nạp firmware khác sau đó, cần đối chiếu lại bản đã nạp. File này không chứa mật khẩu hoặc API key.

## 2. Bật hotspot trên laptop — cách phù hợp cấu hình hiện có

1. Mở **Settings / Cài đặt → Network & Internet / Mạng và Internet → Mobile hotspot / Điểm truy cập di động**.
2. Kiểm tra tên mạng là **DyK**.
3. Mật khẩu phải khớp mật khẩu đã cấu hình trong ESP32. Không tự đặt mật khẩu khác nếu muốn dùng firmware hiện tại.
4. Chọn băng tần **2,4 GHz** nếu có lựa chọn. Firmware đã dùng mạng WPA2; tránh mạng chỉ hỗ trợ WPA3.
5. Bật hotspot.
6. Tắt tùy chọn tiết kiệm điện tự tắt hotspot khi chưa có thiết bị kết nối.
7. Trên điện thoại, vào Wi-Fi và kết nối **DyK**. Chọn giữ kết nối nếu điện thoại báo mạng không có Internet.

Hotspot phải duy trì trong lúc chạy. Khi thử kết nối, có thể tạm tắt dữ liệu di động trên điện thoại để tránh máy tự chuyển mạng.

### Xác nhận IP laptop

Mở PowerShell hoặc Terminal và chạy:

```powershell
ipconfig
```

Tìm adapter của Mobile hotspot / Local Area Connection và dòng **IPv4 Address**. Với cấu hình hiện tại, địa chỉ cần là:

```text
192.168.137.1
```

Đừng chọn `127.0.0.1` hoặc địa chỉ `vEthernet (WSL)` để nhập vào app qua Wi-Fi.

**Nếu hotspot có IP khác:** ESP32 hiện nhắm tới `192.168.137.1`, nên không chỉ đổi URL trong app là đủ. Cần xử lý để broker host của firmware và IP laptop khớp nhau. Không sửa mật khẩu/firmware ngẫu nhiên; trước hết kiểm tra đúng adapter và hotspot đã bật.

## 3. Mở Docker và khởi động server

1. Mở **Docker Desktop** từ Start.
2. Chờ Docker báo engine đã chạy. Dự án sử dụng Linux containers.
3. Mở **PowerShell**.
4. Chạy lần lượt:

```powershell
cd D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2
```

```powershell
.\.venv\Scripts\python.exe infra\manage.py up
```

Chờ lệnh kết thúc. Lệnh sử dụng source hiện có để build/start dịch vụ, giữ dữ liệu trong Docker volumes và không chạy train model.

Kiểm tra:

```powershell
.\.venv\Scripts\python.exe infra\manage.py ps
```

Bốn dịch vụ cần đang chạy và có trạng thái `healthy`:

- `mosquitto`: broker MQTT cho ESP32.
- `db`: database.
- `api`: API và WebSocket cho app.
- `model-server`: chẩn đoán ảnh bằng model baseline.

Sau khi khởi động xong, có thể đóng cửa sổ PowerShell. Docker và laptop vẫn phải chạy.

### Kiểm tra server trên laptop

Mở trình duyệt trên laptop:

```text
http://localhost:8002/health
```

Kết quả bình thường:

```json
{"status":"ok","db":"connected","mqtt":"connected"}
```

`mqtt: connected` ở đây xác nhận API kết nối broker, chưa chứng minh ESP32 đã online.

## 4. Kiểm tra điện thoại truy cập được laptop

Trong trình duyệt trên điện thoại đang nối Wi-Fi **DyK**, mở:

```text
http://192.168.137.1:8002/health
```

Phải thấy JSON health giống bước trên. Trang health không cần API key.

- Laptop mở được nhưng điện thoại không mở được: kiểm tra mạng/IP/firewall trước, chưa cần sửa app hay build lại APK.
- Trình duyệt điện thoại mở được health: đường Wi-Fi tới server đã thông.

## 5. Cấu hình app Honor để bỏ kết nối USB

1. Mở app **Smart Garden v2** đang cài.
2. Chọn tab **Cài đặt**.
3. Tắt **Dữ liệu mẫu**.
4. Ở **Địa chỉ máy chủ**, nhập chính xác:

```text
http://192.168.137.1:8002
```

5. Giữ **Khóa truy cập** đã lưu. Nếu trường khóa trống hoặc báo không có quyền, lấy giá trị `API_KEY` trong file local `infra/.env` và nhập vào app. Không dùng `MQTT_PASS`, mật khẩu Wi-Fi hay mật khẩu database làm API key; không gửi ảnh chụp có key lên Git/chat công khai.
6. Bấm **Kiểm tra kết nối**.
7. Bấm **Lưu thay đổi** để áp dụng cả URL, key và chế độ dữ liệu.
8. Về **Vườn**, kiểm tra nhãn **Đã kết nối**.
9. Rút cáp điện thoại, mở lại app và kiểm tra vẫn kết nối.

**Điểm cần đổi so với cấu hình USB đã dùng:** URL cũ `http://127.0.0.1:8002` đi qua `adb reverse`. Khi dùng Wi-Fi, phải đổi sang IP laptop như trên. `127.0.0.1` trên điện thoại chỉ chính điện thoại. Với URL Wi-Fi, không cần chạy lệnh `adb reverse` nữa.

Nút Kiểm tra kết nối kiểm tra tình trạng server; các trang dữ liệu vẫn cần API key đúng.

## 6. Cấp nguồn ESP32 và xem Cà chua 1

1. Giữ hotspot **DyK** và Docker đang chạy.
2. Cắm nguồn cho ESP32 đã có firmware dự án.
3. Mạch tự tìm Wi-Fi đã lưu, kết nối broker và gửi dữ liệu. Không cần mở Serial Monitor để mạch hoạt động.
4. Mở **Vườn → Cà chua 1** trên điện thoại.
5. Kiểm tra thời gian cập nhật mới dần và trạng thái online; số đo cũ còn trong database không chứng minh mạch đang gửi.

Mạch hiện dùng DHT11 nên có **nhiệt độ** và **độ ẩm không khí**. Độ ẩm đất và ánh sáng có thể hiện `—` khi chưa gắn cảm biến tương ứng. Không đổi `—` thành số giả.

App báo Đã kết nối nhưng cây xám/ngoại tuyến nghĩa là app kết nối server được, còn thiết bị chưa có kết nối/dữ liệu mới. Kiểm tra nguồn, Wi-Fi, broker host/port và credential của ESP32.

Không nối hoặc thử bơm/relay có tải chỉ để kiểm tra kết nối. Hướng dẫn này chỉ cần cấp nguồn mạch và quan sát cảm biến; tự động tưới giữ tắt.

## 7. Cà chua 2: dữ liệu mô phỏng tùy chọn

Cấu hình dự án ánh xạ mỗi ESP32 với một chậu. ESP32 thật `esp32-01` không tự gửi cho Cà chua 2.

Muốn Cà chua 2 có dữ liệu mô phỏng từ server, trong PowerShell tại thư mục dự án chạy:

```powershell
.\.venv\Scripts\python.exe infra\manage.py sim
```

App vẫn để **Dữ liệu mẫu tắt**: đây là simulator gửi dữ liệu về server cho `plant-02`, không phải chế độ mẫu nội bộ của app và không phải cảm biến thật.

Chỉ dừng simulator, giữ server:

```powershell
docker compose --env-file infra/.env -f infra/docker-compose.yml --profile sim stop simulator
```

## 8. Mở AR

1. Khi đã kết nối server, vào tab **AR**.
2. Cho phép camera nếu điện thoại hỏi.
3. Hướng camera vào marker `pot-01` để mở thông tin Cà chua 1; `pot-02` tương ứng Cà chua 2.
4. Marker nên được in phẳng **8×8 cm**, đủ sáng, không phản bóng. Xem [hướng dẫn marker](../unity/MARKERS.md).

Ảnh marker nằm trong `unity/SmartGardenAR/Assets/_Project/Resources/Markers/`. AR/crop/hiệu năng ngoài đời vẫn có checklist nghiệm thu riêng; build APK thành công không thay thế kiểm tra thực tế.

## 9. Khi dùng Wi-Fi chung của nhà/lớp thay cho hotspot

Điện thoại và laptop cần cùng mạng và mạng phải cho phép các thiết bị truy cập nhau. Mạng khách, AP/client isolation hoặc mạng trường có thể chặn việc này dù cùng tên Wi-Fi.

Chạy `ipconfig`, lấy IPv4 của adapter **Wi-Fi** laptop rồi đặt URL app là `http://<IP-laptop>:8002`. Ví dụ địa chỉ Wi-Fi laptop quan sát ngày29/10 là `172.22.185.188`; IP có thể thay đổi lần sau, không coi đây là địa chỉ cố định.

Riêng ESP32 hiện lưu SSID **DyK** và MQTT host **192.168.137.1**. Nếu chuyển cả hệ thống sang router khác, cấu hình mạng/broker trong firmware cũng phải phù hợp rồi mới nạp bản tương ứng. Đổi URL app không tự sửa firmware. Để chạy bằng cấu hình đã có, ưu tiên hotspot ở mục2.

## 10. Xử lý lỗi thường gặp

| Hiện tượng | Kiểm tra và cách xử lý |
|---|---|
| `docker` báo không kết nối engine / lỗi named pipe | Mở Docker Desktop, chờ engine chạy rồi chạy lại `up`. |
| Không tìm thấy `.venv\Scripts\python.exe` | Kiểm tra đã `cd` đúng repo. Máy mới cần thiết lập theo [MACHINE-SETUP](transfer/MACHINE-SETUP.md), không chạy `init` để ghi đè cấu hình đang có. |
| Laptop không mở được `/health` | Chạy `ps`; nếu dịch vụ chưa healthy, kiểm tra logs như dưới. |
| Laptop mở health được, điện thoại không được | Kiểm tra cùng Wi-Fi, IP đúng, hotspot không tự tắt, firewall và client isolation. |
| Health mở được nhưng app không lấy dữ liệu | URL phải là địa chỉ gốc, không thêm `/health` hay `/api/v1`; kiểm API key, tắt Dữ liệu mẫu và Lưu thay đổi. |
| App vẫn ghi Dữ liệu mẫu | Vào Cài đặt, tắt toggle rồi bấm Lưu thay đổi. |
| Rút cáp thì app mất kết nối | App có thể vẫn dùng `127.0.0.1`; đổi sang IP laptop theo mục5. |
| Đã kết nối nhưng Cà chua 1 xám | Server đang chạy nhưng ESP32 chưa online; kiểm hotspot DyK, nguồn và cấu hình broker. |
| Nhiệt độ/độ ẩm có nhưng đất/ánh sáng `—` | Bình thường nếu chưa gắn cảm biến đất/ánh sáng. |
| Cà chua 2 xám | Bật simulator nếu muốn dữ liệu mô phỏng; một mạch hiện chỉ ánh xạ Cà chua 1. |
| Lúc được lúc mất | Giữ laptop không sleep, hotspot không tự tắt; kiểm điện thoại có tự rời mạng không có Internet không. |

Xem logs dịch vụ cụ thể, tránh xuất toàn bộ file chứa mật khẩu:

```powershell
docker compose --env-file infra/.env -f infra/docker-compose.yml logs --tail 60 api
```

### Firewall: chỉ làm nếu điện thoại không truy cập được health

Trước hết xác nhận đúng mạng/IP. Với mạng riêng đáng tin cậy có profile **Private**, có thể mở PowerShell **Run as administrator** và tạo rule giới hạn trong mạng cục bộ:

```powershell
New-NetFirewallRule -DisplayName "Smart Garden API LAN" -Direction Inbound -Action Allow -Protocol TCP -LocalPort 8002 -Profile Private -RemoteAddress LocalSubnet
```

Nếu ESP32 cũng bị chặn kết nối broker TCP đang dùng:

```powershell
New-NetFirewallRule -DisplayName "Smart Garden MQTT LAN" -Direction Inbound -Action Allow -Protocol TCP -LocalPort 1884 -Profile Private -RemoteAddress LocalSubnet
```

Chỉ tạo rule một lần; không chạy lặp mỗi ngày. Rule Private không có tác dụng nếu adapter đang ở profile khác; với hotspot/máy trường cần kiểm tra profile và chính sách hiện có thay vì mở hết profile hoặc tắt firewall. Firmware TLS dùng cổng8883, cần xử lý riêng theo cấu hình TLS. Không cần mở database/model-server ra LAN hay chuyển tiếp cổng trên router.

## 11. Dừng và chạy lại hôm sau

Dừng dịch vụ, giữ dữ liệu:

```powershell
cd D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2
.\.venv\Scripts\python.exe infra\manage.py down
```

Hôm sau: bật hotspot → mở Docker → chạy `up` → cấp nguồn ESP32 → mở app. App nhớ URL/key đã lưu; chỉ sửa URL nếu IP laptop thay đổi. Không dùng thao tác xóa volumes, `prune`, `init`, `passwd` hoặc xóa dữ liệu app cho việc chạy thường ngày.

## 12. Checklist ngắn mỗi lần chạy

- [ ] Laptop thức, hotspot DyK 2,4 GHz bật và điện thoại đã kết nối.
- [ ] IP hotspot đúng với broker ESP32 đang cấu hình.
- [ ] Docker chạy; `manage.py up` hoàn tất, bốn dịch vụ healthy.
- [ ] Trình duyệt điện thoại mở được `http://192.168.137.1:8002/health`.
- [ ] App dùng URL Wi-Fi, key đúng, Dữ liệu mẫu tắt, đã Lưu thay đổi.
- [ ] ESP32 có nguồn; Cà chua 1 có thời gian cập nhật mới.
- [ ] Rút cáp điện thoại, app vẫn kết nối.

Tính năng bổ sung ngày30/10: [tạo cây 3D minh họa bằng ảnh lá](../unity/LEAF-PHOTO-GUIDE.md). Sau khi cài APK có tính năng này, bạn có thể chụp/tách nền và lưu lá ngay trên điện thoại; xem số đo và chẩn đoán vẫn cần server như hướng dẫn trên.

Tài liệu liên quan: [ADR triển khai LAN/hotspot](decisions/ADR-004-deploy-lan-hotspot.md), [thiết lập máy mới](transfer/MACHINE-SETUP.md), [trạng thái và giới hạn hiện tại](transfer/STATUS-AND-NEXT.md).
