[![Smart Garden AR — Theo dõi độ ẩm đất, kiểm tra lá và đếm quả cà chua trên Android](web/dist/media/smart-garden-ar.jpg)](https://smart-garden-ar-vn.web.app/)

<p align="center">
  <a href="https://smart-garden-ar-vn.web.app/"><strong>Xem web</strong></a> ·
  <a href="docs/bao-cao/demo-0.7.38.md">Tài liệu</a> ·
  <a href="#bắt-đầu">Cài đặt</a> ·
  <a href="https://github.com/DyKhang271/smart-garden-ar-v2/releases/tag/v0.7.38">v0.7.38</a>
</p>

# Smart Garden AR

Quét mã trên chậu để xem cây cà chua trong không gian 3D, chụp lá để kiểm tra dấu hiệu bệnh và đếm quả ngay trên điện thoại. Khi ở xa, bạn có thể xem độ ẩm đất và tưới từng chậu qua Firebase.

<p align="center">
  <img src="web/dist/media/garden.webp" width="31%" alt="Khu vườn với ba chậu cà chua, một chậu cần chú ý">
  <img src="web/dist/media/detail.webp" width="31%" alt="Chi tiết cây với mô hình 3D, độ ẩm đất và nhiệt độ">
  <img src="web/dist/media/detail-bottom.webp" width="31%" alt="Điều khiển tưới, biểu đồ 24 giờ và lịch sử kiểm tra lá">
</p>

<p align="center"><sub>Giao diện Android 0.7.38 với dữ liệu mẫu</sub></p>

## Hệ thống hoạt động thế nào?

**ESP32** gửi số đo lên **Firebase Realtime Database** khoảng 5 giây một lần. Ứng dụng **Android** nhận dữ liệu mới, gửi lệnh tưới và hiển thị phản hồi từ mạch. Hai thiết bị có thể dùng hai mạng khác nhau. Bạn có thể tắt máy tính sau khi thiết lập.

| Thành phần | Vai trò |
| --- | --- |
| [Unity 6 và EasyAR Sense](unity/SmartGardenAR/Assets/_Project/Scripts/AR) | Nhận diện mã chậu, hiển thị cây 3D và cập nhật hình dáng lá theo [ảnh chụp](unity/LEAF-PHOTO-GUIDE.md). |
| [MobileNetV3-Small](unity/SmartGardenAR/Assets/_Project/Scripts/Twin/LocalLeafDiagnosis.cs) | Phân loại lá thành bốn nhóm gồm lá khỏe, đốm vi khuẩn, đốm vòng và mốc sương. |
| [YOLO26s](unity/SmartGardenAR/Assets/_Project/Scripts/Twin/FruitPhotoDetector.cs) | Đánh dấu từng quả nhìn thấy trong ảnh. Người dùng có thể sửa dấu trước khi lưu. |
| [Firebase](docs/contracts/firebase-rtdb.md) | Xác thực, đồng bộ hồ sơ cây, số đo, lịch sử và lệnh tưới. |
| [ESP32](firmware/README.md) | Đo độ ẩm đất và điều khiển tưới riêng cho tối đa ba chậu. Các chậu dùng chung cảm biến môi trường. |

Cả hai mô hình AI chạy **trên điện thoại**. Ứng dụng giữ ảnh lá và ảnh quả trên máy, gửi kết quả chẩn đoán lá lên Firebase để lưu lịch sử. Kết quả mang tính tham khảo.

## Bắt đầu

- **Xem ngay** trên [trang giới thiệu](https://smart-garden-ar-vn.web.app/) với dữ liệu minh họa, thử đếm quả và xoay cây 3D.
- **Thử trên Android** bằng cách tạo APK theo hướng dẫn dưới đây. Chế độ mẫu dùng được khi chưa có ESP32.
- **Dùng với vườn thật** bằng cách [cấu hình Firebase](firebase/README.md) trước khi tạo APK, sau đó [nối dây](firmware/WIRING.md) và [nạp firmware](firmware/README.md).

### Tải mã nguồn và mô hình

Cài Git, Git LFS và Python 3.12. Mở PowerShell trong thư mục muốn đặt dự án.

```powershell
git lfs install
git clone https://github.com/DyKhang271/smart-garden-ar-v2.git
Set-Location smart-garden-ar-v2
git lfs pull
python scripts/transfer/verify_checkout.py
```

Khi tải đủ, `required_missing` và `missing_or_invalid_models` đều là `[]`, còn `baseline_onnx_hash_ok` là `true`.

> [!IMPORTANT]
> Bản phát hành v0.7.38 chỉ cung cấp mã nguồn. Cần tải mô hình bằng Git LFS và chuẩn bị riêng SDK cùng giấy phép EasyAR để tạo APK. Các mục SDK, cấu hình riêng và giấy phép có thể báo `false` trên máy mới.

## Build Android từ Unity

1. Cài Unity **6000.6.0f1** qua Unity Hub cùng Android Build Support, SDK, NDK và OpenJDK. Dự án dùng **EasyAR Sense**, không yêu cầu ARCore.
2. Trước khi mở dự án, đặt EasyAR Sense Unity Plugin `4003.2.0+5332.a9f798278` sao cho có tệp `unity/SmartGardenAR/Packages/com.easyar.sense/package.json`.
3. Đặt giấy phép EasyAR hợp lệ cho `com.smartgarden.ar.v2` tại `../resources/private/easyar-license-v2.txt`, tính từ gốc kho mã. [Hướng dẫn tệp riêng](docs/transfer/PRIVATE-FILES.md)
4. Nếu dùng vườn riêng, [cấu hình Firebase](firebase/README.md) trước khi build. Có thể dùng dữ liệu mẫu để xem giao diện và thử AR.
5. Mở `unity/SmartGardenAR`, chọn **SmartGarden → Build Current Android Release**. Tệp tạo ra là `unity/SmartGardenAR/Builds/SmartGarden-0.7.38-45.apk`.

### Dùng thử trên điện thoại

1. Chép APK sang điện thoại và chọn **Cài đặt**. Nếu đã có bản cùng chữ ký, chọn **Cập nhật** để giữ dữ liệu.
2. Mở **Smart Garden**. Lần cài đầu, ứng dụng dùng **Dữ liệu mẫu**. Vào **Vườn**, chọn một cây để xem số đo và biểu đồ 24 giờ.
3. Mở [mã chậu pot-01](unity/SmartGardenAR/Assets/_Project/Resources/Markers/pot-01.png) trên màn hình khác hoặc [in mã](unity/MARKERS.md). Chọn **AR**, cấp quyền camera và hướng điện thoại vào mã.
4. Chọn **Chụp lá** hoặc **Đếm quả** để thử với ảnh của bạn. Xem [hướng dẫn demo kèm 12 ảnh](docs/bao-cao/demo-0.7.38.md) để đối chiếu từng bước.

<details>
<summary><strong>Thao tác với cây 3D, biểu đồ và ảnh chụp</strong></summary>

| Tác vụ | Cách thực hiện |
| --- | --- |
| Xoay và phóng to cây | Chọn **Xem 3D** hoặc **Xem cây** trong AR. Cây tự xoay một vòng trong 30 giây và tạm dừng 3 giây sau mỗi thao tác. |
| Đọc biểu đồ | Cuộn đến **24 giờ qua** để xem khoảng nhiệt độ và độ ẩm đất. Mỗi điểm là trung bình 15 phút. |
| Cập nhật lá 3D | Khi chụp lá, ứng dụng tách nền để lấy đường viền và tỷ lệ lá. Nếu tách nền thất bại, cây giữ lá cũ. |
| Kiểm tra số quả | Xem lại các dấu trên ảnh trước khi xác nhận. Kết quả mới thay lần đếm trước của cây đó. |

</details>

## Kết nối vườn thật

Mỗi chậu cần một đầu đo đất và một ngõ tưới riêng. Mã AR xác định cây cần hiển thị. Khi ghép kênh ESP32 với cây, hãy kiểm tra đúng đầu đo và bơm của chậu đó.

<details>
<summary><strong>Đăng nhập Firebase và kiểm tra số đo</strong></summary>

1. Bật Wi-Fi **2,4 GHz** đã cấu hình trong [firmware ESP32](firmware/README.md). Điện thoại có thể dùng bất kỳ mạng nào có Internet.
2. Trong **Cài đặt**, tắt **Dữ liệu mẫu**, mở **Chỉnh kết nối**. Nhập URL Realtime Database của dự án đã cấu hình khi build vào **Địa chỉ máy chủ**.
3. Trong **Khóa truy cập**, nhập tài khoản chủ vườn theo dạng `email:mật khẩu`. Trên Android, **Kiểm tra kết nối** hiện **Lưu để xác thực Firebase**. Bấm **Lưu** để đăng nhập.
4. Mở **Vườn**, chọn cây gắn với ESP32 và kiểm tra thời gian của số đo mới. Bo gửi dữ liệu khoảng 5 giây một lần. Có thể kiểm tra kết nối mà không bật bơm.

</details>

<details>
<summary><strong>Thêm cây và ghép kênh ESP32</strong></summary>

1. Vào **Vườn → Thêm cây**, nhập tên. Chọn **Ghép sau** nếu chỉ cần mã chậu, AR, chụp lá và đếm quả.
2. Đã lắp đầu đo thì chọn **Tìm cảm biến**. App kiểm tra các kênh đang gửi dữ liệu lên Firebase của vườn. Đối chiếu nhãn dây và số đo. Ví dụ, chậu thứ hai trên mạch 01 dùng **ESP32 01 · Kênh 2**.
3. Chọn kênh và bấm **Lưu cây**. Chờ một số đo mới rồi kiểm tra tên cây và kênh khi xác nhận tưới. Nếu không thấy kênh, kiểm tra nguồn, Wi-Fi, dây tín hiệu và bản firmware rồi bấm **Quét lại**.
4. Muốn ghép sau hoặc chuyển kênh, vào **Xem cây → Chỉnh sửa → Sửa thông tin**. Chờ bơm dừng, chọn **Bỏ ghép** rồi **Lưu cây** ở cây cũ trước khi ghép cho cây mới.

</details>

<details>
<summary><strong>Đổi Wi-Fi của ESP32 bằng điện thoại</strong></summary>

1. Dùng firmware 1.1.0, đứng gần mạch và dừng tưới. Vào **Cài đặt → Đổi Wi-Fi ESP32**. Bật Bluetooth.
2. Nhấn và thả **EN**, chờ nửa giây, giữ **BOOT** khoảng 2 giây rồi thả. Mạch mở Bluetooth trong 3 phút. Lần đầu, đọc mã riêng 32 ký tự qua USB ở 115200 baud, giữ kín để dùng lại.
3. Bấm **Tìm thiết bị**, cấp quyền khi máy hỏi, chọn đúng ESP32. Nhập mã riêng, tên Wi-Fi 2,4 GHz và mật khẩu. Gửi và chờ mạch tự khởi động lại. Mạng cũ có thể đã mất. [Cách kiểm tra và khôi phục](firmware/README.md).

</details>

### Đọc số đo và dùng thử an toàn

- Đầu dò đất D34 dùng mốc tạm 4095 và 1500. Nếu luôn hiện 0%, hãy [kiểm tra và hiệu chuẩn](firmware/CALIBRATION.md) trước khi quyết định tưới.
- Với `esp32-01`, ánh sáng D35 hiển thị **Yếu, Vừa, Mạnh** theo tín hiệu tương đối. [Cách đo và giới hạn](docs/decisions/ADR-012-provisional-soil-ldr-lux.md)
- Để tưới, vào **Vườn**, chọn **Xem cây** rồi cuộn đến **Tưới nước**. Dùng một điện thoại để điều khiển. Chờ xác nhận bơm đã dừng trước khi xóa cây hoặc chuyển cảm biến. Kiểm tra thời điểm nhận số đo mới nhất. Nếu mẫu cũ hơn 30 giây, kiểm tra Wi-Fi của mạch trước khi tưới.
- Kiểm tra lại dấu đếm và triệu chứng trên lá thật. Kết quả mô hình và điểm sức khỏe chỉ dùng để tham khảo.

## Chế độ máy chủ HTTP và MQTT trước đây

<details>
<summary><strong>Chạy FastAPI, MQTT và bộ mô phỏng bằng Docker</strong></summary>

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

</details>

## Tài liệu tham khảo

- [Khuyến cáo chăm sóc cà chua](docs/knowledge/khuyen-cao-ca-chua.md) và [hướng dẫn hiệu chuẩn cảm biến](firmware/CALIBRATION.md).
- [Mã nguồn website](web/dist) và [cấu hình Firebase Hosting](web/firebase.json). Để xem trên máy, chạy `python -m http.server 8080 --bind 127.0.0.1 --directory web/dist` từ thư mục gốc rồi mở [localhost:8080](http://127.0.0.1:8080/).
- [Báo cáo kỹ thuật](docs/bao-cao/Smart-Garden-AR-v2.md) và [bản Word](docs/bao-cao/Smart-Garden-AR-v2.docx) mô tả phiên bản **0.7.19** dùng FastAPI. Xem [tài liệu 0.7.38](docs/bao-cao/demo-0.7.38.md) để đối chiếu kiến trúc Firebase và AI trên điện thoại.
