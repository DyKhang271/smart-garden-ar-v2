# Smart Garden AR v2

Ứng dụng Android giúp quản lý vườn cà chua, xem số đo cảm biến, quét mã chậu bằng AR, chụp lá để nhận diện bệnh và đếm quả trong ảnh. **Bản chính tại máy: 0.7.23 (30).**

**APK chính trên máy:** `unity/SmartGardenAR/Builds/SmartGarden-0.7.23-30.apk` · [Đọc báo cáo kỹ thuật](docs/bao-cao/Smart-Garden-AR-v2.md) · [Tải báo cáo Word](https://github.com/DyKhang271/smart-garden-ar-v2/raw/refs/heads/main/docs/bao-cao/Smart-Garden-AR-v2.docx)

**Cảm biến ánh sáng:** Chi tiết cây và AR hiện số ADC thật của mô-đun AO hoặc lux của BH1750. [Số đo, tài liệu đối chiếu và thứ tự cập nhật](docs/decisions/ADR-010-light-adc.md).

## Dùng thử trên điện thoại

1. Trên điện thoại Android, chép APK chính từ máy tính sang điện thoại, mở tệp rồi chọn **Cài đặt**. Nếu đã có bản Smart Garden cùng chữ ký, chọn **Cập nhật** để giữ dữ liệu.
2. Mở **Smart Garden**. Với lần cài mới, ứng dụng dùng **Dữ liệu mẫu** để bạn khám phá ngay, kể cả khi chưa có ESP32 hay máy chủ.
3. Trong **Vườn**, chạm vào một cây. Cuộn màn **Chi tiết** để xem cây 3D, độ ẩm không khí, ánh sáng rồi đến thẻ **Tưới nước**.
4. Muốn thử AR, mở [mã chậu pot-01](unity/SmartGardenAR/Assets/_Project/Resources/Markers/pot-01.png) trên màn hình khác hoặc dùng bản in. Trong chế độ mẫu có chậu tương ứng, chọn **AR**, cho phép dùng camera rồi hướng máy vào mã. Với vườn thật, dùng mã được cấp cho chính cây đó.

| Bạn muốn làm gì? | Nơi thực hiện |
| --- | --- |
| Xem số đo, lịch sử hoặc điều khiển tưới | **Vườn** → chọn cây → **Chi tiết** |
| Nhận diện bệnh lá | Chọn chậu trong **AR** rồi chụp lá. Khi dùng vườn thật, ảnh được gửi đến máy chủ để phân tích. |
| Đếm quả trong một ảnh | Chọn **Đếm quả**, chụp chùm quả, kiểm tra các dấu rồi xác nhận. Model chạy trên điện thoại. |
| Dùng ảnh lá cho cây 3D | Chọn **Ảnh lá**, chụp lá trên nền trơn, kiểm tra viền rồi lưu. [Hướng dẫn ảnh lá](unity/LEAF-PHOTO-GUIDE.md) |

## Chạy vườn thật trên máy tính mới

Cần **Git**, **Git LFS**, **Python 3.12** và **Docker Desktop** đang chạy ở chế độ Linux containers. Repo công khai, có thể clone trực tiếp.

**Bước 1. Tải mã và model.** Mở PowerShell trong thư mục muốn đặt dự án:

```powershell
git lfs install
git clone https://github.com/DyKhang271/smart-garden-ar-v2.git
cd smart-garden-ar-v2
git lfs pull
python scripts/transfer/verify_checkout.py
```

Lệnh trên lấy nhánh `main` trên GitHub. Không dùng tag `v0.7.19` để tái lập bản chính 0.7.22 trên máy.

**Bước 2. Khởi tạo lần đầu.** Từ thư mục `smart-garden-ar-v2`, chạy:

```powershell
python infra/manage.py init
python infra/manage.py passwd
```

`init` tạo `infra/.env` chứa khóa và mật khẩu riêng cho máy. Nếu đang chuyển vườn có dữ liệu, giữ bản sao lưu và `.env` tương ứng. [Hướng dẫn khôi phục dữ liệu](docs/transfer/PRIVATE-FILES.md)

**Bước 3. Bật máy chủ.** Đây cũng là bước dùng cho những lần mở lại:

```powershell
python infra/manage.py up
python infra/manage.py ps
```

Trên máy tính, mở `http://localhost:8000/health`. Nếu `API_PUBLISHED_PORT` trong `infra/.env` là `8002`, dùng `http://localhost:8002/health`. Khi kết nối đầy đủ, kết quả có `status` là `ok`, `db` và `mqtt` là `connected`.

**Bước 4. Kết nối điện thoại.** Cho điện thoại và máy tính vào cùng Wi-Fi. Trên Windows, chạy `ipconfig` để xem **IPv4 Address** của bộ điều hợp đang dùng. Trên điện thoại, vào **Cài đặt**, tắt **Dữ liệu mẫu**, chọn **Chỉnh kết nối** và điền:

| Ô trên điện thoại | Giá trị cần nhập |
| --- | --- |
| **Địa chỉ máy chủ** | Ví dụ `http://192.168.1.20:8000`. Thay IP và cổng bằng giá trị trên máy bạn. Chỉ nhập địa chỉ gốc. |
| **Khóa truy cập** | Giá trị `API_KEY` trong `infra/.env` trên máy chạy server. Giữ khóa này riêng tư. |

Chọn **Kiểm tra kết nối**. Khi thấy **Khóa truy cập hợp lệ**, chọn **Lưu kết nối** rồi quay lại **Vườn**. Nếu muốn có số đo mô phỏng qua server, chạy `python infra/manage.py sim`.

### Nếu gặp lỗi kết nối

| Dấu hiệu | Cách xử lý |
| --- | --- |
| Máy tính cũng không mở được `/health` | Mở Docker Desktop, chạy `python infra/manage.py ps` và kiểm tra cổng trong `.env`. |
| Máy tính mở được, điện thoại không mở được | Trên trình duyệt điện thoại thử `http://<IP-máy-tính>:<cổng>/health`. Kiểm tra Wi-Fi và quyền tường lửa mạng riêng. `localhost` trên điện thoại trỏ về chính điện thoại. |
| App báo **Khóa truy cập bị từ chối** | Đối chiếu `API_KEY`, nhập đủ ký tự, kiểm tra lại rồi lưu. |
| Vào được vườn nhưng cây báo ngoại tuyến | Kiểm tra nguồn, Wi-Fi và kết nối MQTT của ESP32, hoặc bật simulator nếu đang dùng dữ liệu mô phỏng. |

[Hướng dẫn Wi-Fi và xử lý lỗi chi tiết](docs/HUONG-DAN-CHAY-WIFI.md)

## Dành cho người phát triển

- **Project Unity:** mở `unity/SmartGardenAR` bằng Unity Hub, chọn Unity `6000.6.0f1` và cài Android Build Support, SDK/NDK, OpenJDK.
- **EasyAR:** khôi phục SDK `4003.2.0+5332.a9f798278` vào `unity/SmartGardenAR/Packages/com.easyar.sense/`. Đặt license phù hợp tại `../resources/private/easyar-license-v2.txt`, tính từ gốc repo. Giữ nguồn, model và APK hiện tại khi lấy SDK từ backup cũ. [Hướng dẫn dữ liệu riêng](docs/transfer/PRIVATE-FILES.md)
- **Build APK:** trong Unity chọn **SmartGarden → Build Current Android Release**. Điện thoại đã cài APK chính thức cần bản cập nhật cùng chữ ký.
- **Thông tin bản chính:** package `com.smartgarden.ar.v2`, `versionCode=30`. SHA-256 của APK là `ab3fd78441cc2ac4c706d93db2b17644545e823b5f13f94684c560f538c7da5d`. Trên Windows, dùng `Get-FileHash .\unity\SmartGardenAR\Builds\SmartGarden-0.7.23-30.apk` để đối chiếu. Nếu cài bằng ADB, dùng `adb install -r .\unity\SmartGardenAR\Builds\SmartGarden-0.7.23-30.apk` để cập nhật giữ dữ liệu.
- **Kiến trúc và model:** báo cáo mô tả đường đi của số đo, cơ chế quét tối đa bốn chậu, MobileNetV3-Small A trên server và TomatoTree ONNX trên điện thoại. [Báo cáo và phụ lục số liệu](docs/bao-cao/)
