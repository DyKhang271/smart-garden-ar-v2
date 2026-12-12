# Chuyển máy và tiếp tục — 22/10/2026

Để tiếp nhận 0.7.27 (34), xem [bàn giao ngày 12/12/2026](../handoffs/SMART-GARDEN-0.7.27-2026-12-12.md) và [hướng dẫn hiện hành](../../README.md). Phần bên dưới ghi lại lần chuyển máy tháng 10 trên nhánh `main`.
Snapshot này là checkpoint công việc, **không phải nghiệm thu tất cả các phase**.
User đang dừng toàn bộ triển khai/heartbeat. Việc đóng gói và đẩy Git không mở lại các task.
Task05/ML phải được user cho phép riêng mới chạy lại.

1. Đọc [trạng thái và việc còn thiếu](STATUS-AND-NEXT.md).
2. Cài Git, Git LFS, Python 3.12 và Docker Desktop Linux containers. Cài Unity đúng phiên bản nếu cần sửa app.
3. Clone với tài khoản có quyền repo:

```powershell
git lfs install
git clone https://github.com/DyKhang271/smart-garden-ar-v2.git
cd smart-garden-ar-v2
git lfs pull
python scripts/transfer/verify_checkout.py
```

4. Tải đủ3part và `smart-garden-state-2026-10-22.parts.json` tại [Release bàn giao](https://github.com/DyKhang271/smart-garden-ar-v2/releases/tag/transfer-2026-10-22), rồi ghép bằng script theo [cách khôi phục](PRIVATE-FILES.md). Lấy file khóa `.sgbackup.key` từ máy cũ bằng kênh riêng; Git không chứa khóa này.
5. Khôi phục SDK, cấu hình, APK, dữ liệu và volumes trước khi chạy Docker/Unity. [MACHINE-SETUP](MACHINE-SETUP.md) có lệnh và phiên bản cụ thể.
6. Chỉ khi user yêu cầu tiếp tục triển khai: dùng [CONTINUE-PROMPT](CONTINUE-PROMPT.md), tiếp tục Task10 từ checkpoint; 11/12 còn chờ. Không chạy lại Task05.

Không copy `Library`, `.venv`, Docker cache hoặc token GitHub từ máy cũ. Chúng được tạo lại. Không dùng `docker compose down -v` với dữ liệu cần giữ.
Các đường dẫn `D:\...`, UUID chat và kết quả test cũ trong hồ sơ là lịch sử của máy cũ; dùng đường dẫn clone mới và bằng chứng đúng artifact.

Kiểm chứng bàn giao: [verification-2026-10-22.json](verification-2026-10-22.json), [hash asset trên GitHub](remote-backup-verification.json). Đã clone Git/LFS mới và ghép với dữ liệu giải nén để kiểm SDK/config/license/model; chưa boot dịch vụ/Unity trên máy thứ hai. Máy nhận cần đăng nhập GitHub có quyền repo, không mang token từ máy cũ.

Hướng dẫn sử dụng hằng ngày, chạy app qua Wi-Fi không cần cáp điện thoại: [HUONG-DAN-CHAY-WIFI.md](../HUONG-DAN-CHAY-WIFI.md).
