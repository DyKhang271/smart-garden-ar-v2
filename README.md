# Smart Garden AR v2

Bản chính **0.7.19 (26)**, package `com.smartgarden.ar.v2`. Mã Unity nằm trong `unity/SmartGardenAR`. Bản này giữ màn Chi tiết với phần xem cây và thông số phía trên thẻ Tưới, AR tối đa bốn chậu và phân biệt mất kết nối với vườn rỗng. Model bệnh mặc định là MobileNetV3-Small A (bốn nhãn) trên server. Đếm quả dùng TomatoTree ONNX ngay trên điện thoại.

## Chạy trên máy khác

Cài Git, Git LFS và Python 3.12. Đăng nhập GitHub bằng tài khoản có quyền đọc repo riêng.

```powershell
git lfs install
git clone --branch v0.7.19 https://github.com/DyKhang271/smart-garden-ar-v2.git
cd smart-garden-ar-v2
git lfs pull
python scripts/transfer/verify_checkout.py
```

Tag `v0.7.19` cố định mã nguồn bản này. Để phát triển tiếp ở đầu nhánh chính, clone `main`.

**Cài đúng APK đã ký:** tải `SmartGarden-v2-main-0.7.19-20261208.apk` từ [GitHub Release v0.7.19](https://github.com/DyKhang271/smart-garden-ar-v2/releases/tag/v0.7.19). SHA-256: `5f3da96474887b0bed772e0bbea058dd5c38adc091afa124c6995d6ac11a6a32`. Trên Windows dùng `Get-FileHash .\SmartGarden-v2-main-0.7.19-20261208.apk` để so trước khi cài. Trên điện thoại đang có bản cũ cùng chữ ký, dùng `adb install -r .\SmartGarden-v2-main-0.7.19-20261208.apk` để cập nhật giữ dữ liệu. Dữ liệu mẫu chạy ngay trong ứng dụng.

**Chạy Live với cơ sở dữ liệu mới:** mở Docker Desktop ở chế độ Linux containers. Từ thư mục gốc chạy lần lượt:

```powershell
python infra/manage.py init
python infra/manage.py passwd
python infra/manage.py up
python infra/manage.py ps
```

`init` sinh mật khẩu và API key riêng cho máy. Port mặc định là `8000`; có thể đặt `API_PUBLISHED_PORT=8002` trong `infra/.env` trước `up` để dùng port như máy phát triển. Kiểm `http://localhost:<port>/health`. Trong Cài đặt trên điện thoại, tắt Dữ liệu mẫu, nhập `http://<IPv4-LAN-của-máy-mới>:<port>` và `API_KEY` từ `infra/.env`, kiểm tra rồi lưu. Cho phép cổng API trên mạng riêng khi dùng Wi-Fi. Chạy `python infra/manage.py sim` nếu muốn dữ liệu cảm biến mô phỏng. Các lệnh trên dùng project Compose `smart-garden-ar-v2` và volume của nó; trên máy đang có dữ liệu, giữ `.env` và volume tương ứng. [Hướng dẫn Wi-Fi](docs/HUONG-DAN-CHAY-WIFI.md) · [Sao lưu dữ liệu](infra/README.md).

**Mở Unity / tự build:** cài Unity `6000.6.0f1` với Android Build Support, SDK/NDK và OpenJDK qua Unity Hub. Từ [bản sao riêng đã mã hóa](docs/transfer/PRIVATE-FILES.md) hoặc bộ SDK đã cấp, khôi phục đúng package EasyAR `4003.2.0+5332.a9f798278` vào `unity/SmartGardenAR/Packages/com.easyar.sense/` và license phù hợp vào `../resources/private/easyar-license-v2.txt` (đường dẫn tính từ gốc repo). Chỉ chép hai thành phần này nếu dùng backup cũ để phát triển 0.7.19; tránh chép đè nguồn, APK hay model mới bằng checkpoint tháng 10. Mở `unity/SmartGardenAR` trong Hub. Để build bản hiện tại chọn **SmartGarden → Build Current Android Release**. APK tự build dùng thiết lập ký của máy đó; để cập nhật điện thoại đang cài bản đã phát hành, dùng APK ở Release hoặc cùng khóa ký. Dữ liệu vườn thật, ảnh điện thoại và cấu hình ESP32 ở riêng trên từng thiết bị.
