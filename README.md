# Smart Garden AR v2 · 0.7.32

Ứng dụng Android giúp quản lý vườn cà chua, xem số đo cảm biến, quét mã chậu bằng AR, chụp lá để nhận diện bệnh và đếm quả trong ảnh.

Nhánh `main` chứa mã nguồn và mô hình của bản Android **0.7.32 (39)**. ESP32 gửi số đo đến Firebase Realtime Database. Điện thoại đọc số đo, gửi lệnh tưới và chạy mô hình chẩn đoán lá, đếm quả. Điện thoại và mạch có thể dùng hai mạng khác nhau. Laptop có thể tắt khi dùng Firebase.

[Thiết lập Firebase](firebase/README.md) · [Nối dây ESP32](firmware/WIRING.md) · [Mã chậu](unity/MARKERS.md) · [Nguồn khuyến cáo chăm sóc](docs/knowledge/khuyen-cao-ca-chua.md)

## Tải mã nguồn và mô hình

Cài Git, Git LFS và Python 3.12. Chạy các lệnh sau trong PowerShell tại thư mục muốn đặt dự án.

```powershell
git lfs install
git clone https://github.com/DyKhang271/smart-garden-ar-v2.git
Set-Location smart-garden-ar-v2
git lfs pull
python scripts/transfer/verify_checkout.py
```

Khi tải đủ, `required_missing` và `missing_or_invalid_models` đều là `[]`, còn `baseline_onnx_hash_ok` là `true`. Các mục SDK, cấu hình riêng và giấy phép có thể báo `false` trên máy mới. Kho mã nguồn không kèm APK, SDK EasyAR, giấy phép hay mật khẩu.

## Build Android từ Unity

1. Cài Unity **6000.6.0f1** qua Unity Hub cùng Android Build Support, SDK, NDK và OpenJDK. Dự án dùng **EasyAR Sense**, không yêu cầu ARCore.
2. Trước khi mở dự án, đặt EasyAR Sense Unity Plugin `4003.2.0+5332.a9f798278` sao cho có tệp `unity/SmartGardenAR/Packages/com.easyar.sense/package.json`.
3. Đặt giấy phép EasyAR hợp lệ cho `com.smartgarden.ar.v2` tại `../resources/private/easyar-license-v2.txt`, tính từ gốc kho mã. [Hướng dẫn tệp riêng](docs/transfer/PRIVATE-FILES.md)
4. Nếu dùng vườn riêng, [cấu hình Firebase](firebase/README.md) trước khi build. Có thể dùng dữ liệu mẫu để xem giao diện và thử AR.
5. Mở `unity/SmartGardenAR`, chọn **SmartGarden → Build Current Android Release**. Tệp tạo ra là `unity/SmartGardenAR/Builds/SmartGarden-0.7.32-39.apk`.

## Dùng thử trên điện thoại

1. Chép APK đã build sang điện thoại Android, mở tệp rồi chọn **Cài đặt**. Nếu đã có bản Smart Garden cùng chữ ký, chọn **Cập nhật** để giữ dữ liệu.
2. Mở **Smart Garden**. Với lần cài mới, ứng dụng dùng **Dữ liệu mẫu** để bạn khám phá ngay, kể cả khi chưa có ESP32 hay máy chủ.
3. Trong **Vườn**, chạm vào một cây. Cuộn màn **Chi tiết** để xem cây 3D, độ ẩm không khí, ánh sáng rồi đến thẻ **Tưới nước**.
4. Muốn thử AR, mở [mã chậu pot-01](unity/SmartGardenAR/Assets/_Project/Resources/Markers/pot-01.png) trên màn hình khác hoặc dùng bản in. Trong chế độ mẫu có chậu tương ứng, chọn **AR**, cho phép dùng camera rồi hướng máy vào mã. Với vườn thật, dùng mã được cấp cho chính cây đó.

| Bạn muốn làm gì? | Nơi thực hiện |
| --- | --- |
| Xem số đo và tưới | Vào **Vườn**, chọn **Xem cây** rồi cuộn đến thẻ **Tưới nước**. |
| Xem **24 giờ qua** | Xem khoảng thấp nhất đến cao nhất của độ ẩm đất và nhiệt độ. Mỗi điểm là trung bình 15 phút. |
| Nhận diện bệnh lá | Chọn chậu trong **AR** rồi bấm **Chụp lá**. Khi dùng Firebase, ứng dụng phân tích ảnh trên điện thoại. |
| Đếm quả trong một ảnh | Chọn **Đếm quả**, chụp chùm quả, kiểm tra các dấu rồi xác nhận. Model chạy trên điện thoại. |
| Dùng ảnh lá cho cây 3D | Cũng từ lần chụp đó, ứng dụng tự tách nền và cập nhật lá trên cây mẫu. Chỉ dùng **Chỉnh lá 3D** khi muốn sửa thêm. [Hướng dẫn ảnh lá](unity/LEAF-PHOTO-GUIDE.md) |

## Kết nối với ESP32 đang dùng Firebase

1. Bật Wi-Fi **2,4 GHz** đã cấu hình trong [firmware ESP32](firmware/README.md). Điện thoại có thể dùng bất kỳ mạng nào có Internet.
2. Trong **Cài đặt**, tắt **Dữ liệu mẫu**, mở **Chỉnh kết nối**. Nhập URL Realtime Database của dự án đã cấu hình khi build vào **Địa chỉ máy chủ**.
3. Trong **Khóa truy cập**, nhập tài khoản chủ vườn theo dạng `email:mật khẩu`. Trên Android, **Kiểm tra kết nối** hiện **Lưu để xác thực Firebase**. Bấm **Lưu** để đăng nhập.
4. Mở **Vườn**, chọn cây gắn với ESP32 và kiểm tra thời gian của số đo mới. Bo gửi dữ liệu khoảng 5 giây một lần. Có thể kiểm tra kết nối mà không bật bơm.

### Đọc số đo và dùng thử an toàn

- Đầu dò đất D34 dùng mốc tạm 4095 và 1500. Nếu luôn hiện 0%, hãy [kiểm tra và hiệu chuẩn](firmware/CALIBRATION.md) trước khi quyết định tưới.
- Với `esp32-01`, ánh sáng D35 hiển thị **Yếu, Vừa, Mạnh** theo tín hiệu tương đối. [Cách đo và giới hạn](docs/decisions/ADR-012-provisional-soil-ldr-lux.md)
- Khi thử tưới, dùng một điện thoại để điều khiển. Chờ xác nhận bơm đã dừng trước khi xóa cây hoặc chuyển cảm biến. Kiểm tra thời điểm nhận số đo vì đồ thị có thể nối qua khoảng mất mạng.
- Kiểm tra lại dấu đếm và triệu chứng trên lá thật. Kết quả mô hình và điểm sức khỏe chỉ dùng để tham khảo.

## Chế độ máy chủ HTTP và MQTT trước đây

Các bước dưới đây dành cho máy chủ riêng. Luồng Firebase ở trên không cần Docker. Để chạy máy chủ riêng, cần **Git**, **Git LFS**, **Python 3.12** và **Docker Desktop** đang chạy ở chế độ Linux containers.

**Bước 1. Khởi tạo lần đầu.** Trong thư mục `smart-garden-ar-v2` vừa tải, chạy hai lệnh sau.

```powershell
python infra/manage.py init
python infra/manage.py passwd
```

`init` tạo `infra/.env` chứa khóa và mật khẩu riêng cho máy. Nếu đang chuyển vườn có dữ liệu, giữ bản sao lưu và `.env` tương ứng. [Hướng dẫn khôi phục dữ liệu](docs/transfer/PRIVATE-FILES.md)

**Bước 2. Bật máy chủ.** Dùng lại hai lệnh này mỗi lần khởi động.

```powershell
python infra/manage.py up
python infra/manage.py ps
```

Trên máy tính, mở `http://localhost:8000/health`. Nếu `API_PUBLISHED_PORT` trong `infra/.env` là `8002`, dùng `http://localhost:8002/health`. Khi kết nối đầy đủ, kết quả có `status` là `ok`, `db` và `mqtt` là `connected`.

**Bước 3. Kết nối điện thoại.** Cho điện thoại và máy tính vào cùng Wi-Fi. Trên Windows, chạy `ipconfig` để xem **IPv4 Address** của bộ điều hợp đang dùng. Trên điện thoại, vào **Cài đặt**, tắt **Dữ liệu mẫu** và chọn **Chỉnh kết nối**.

| Ô trên điện thoại | Giá trị cần nhập |
| --- | --- |
| **Địa chỉ máy chủ** | Ví dụ `http://192.168.1.20:8000`. Thay IP và cổng bằng giá trị trên máy bạn. Chỉ nhập địa chỉ gốc. |
| **Khóa truy cập** | Giá trị `API_KEY` trong `infra/.env` trên máy chạy server. Giữ khóa này riêng tư. |

Chọn **Kiểm tra kết nối**. Khi thấy **Kết nối thành công**, chọn **Lưu** trên Android rồi quay lại **Vườn**. Nếu muốn có số đo mô phỏng qua server, chạy `python infra/manage.py sim`.

### Nếu gặp lỗi kết nối

| Dấu hiệu | Cách xử lý |
| --- | --- |
| Máy tính cũng không mở được `/health` | Mở Docker Desktop, chạy `python infra/manage.py ps` và kiểm tra cổng trong `.env`. |
| Máy tính mở được, điện thoại không mở được | Trên trình duyệt điện thoại thử `http://<IP-máy-tính>:<cổng>/health`. Kiểm tra Wi-Fi và quyền tường lửa mạng riêng. `localhost` trên điện thoại trỏ về chính điện thoại. |
| App báo **Khóa bị từ chối** | Đối chiếu `API_KEY`, nhập đủ ký tự, kiểm tra lại rồi lưu. |
| Vào được vườn nhưng cây báo ngoại tuyến | Kiểm tra nguồn, Wi-Fi và kết nối MQTT của ESP32, hoặc bật simulator nếu đang dùng dữ liệu mô phỏng. |

[Hướng dẫn Wi-Fi và xử lý lỗi chi tiết](docs/HUONG-DAN-CHAY-WIFI.md)

## Kiến trúc và tài liệu

- [Luồng dữ liệu Firebase](docs/contracts/firebase-rtdb.md) mô tả số đo, lịch sử, lệnh tưới và phản hồi từ ESP32. Khi dùng Firebase, MobileNetV3-Small A phân loại lá thành bốn trạng thái và TomatoTree đếm quả trên điện thoại.
- [Báo cáo kỹ thuật](docs/bao-cao/Smart-Garden-AR-v2.md) và [bản Word](docs/bao-cao/Smart-Garden-AR-v2.docx) ghi lại phiên bản **0.7.19** dùng máy chủ FastAPI. Phần chẩn đoán và truyền dữ liệu của bản Firebase đã thay đổi.
