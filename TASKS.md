# Kế hoạch làm lại Smart Garden AR

Ngày bắt đầu: 16/10/2026. Mỗi task là một chat riêng, làm theo thứ tự và có review độc lập. Không bắt đầu task tiếp theo trước khi task hiện tại đạt điều kiện hoàn thành. Bản cũ ở ../smart-garden-ar được giữ để tham khảo, không dùng kết quả test cũ để nghiệm thu bản mới.

| Task | Nhiệm vụ | Trạng thái |
|---|---|---|
| 01 | Khởi tạo repo mới, chuẩn hoá hợp đồng, schema và fixtures | Đang triển khai |
| 02 | Docker, Mosquitto auth/ACL, TimescaleDB và simulator | Chờ 01 |
| 03 | Firmware ESP32 và máy trạng thái an toàn bơm | Chờ 02 |
| 04 | Backend API, health index và WebSocket | Chờ 03 |
| 05 | Pipeline train/eval MobileNetV3 cho 10 nhãn cà chua | Chờ 04 |
| 06 | Model server, tri thức bệnh và chẩn đoán qua API | Chờ 05 |
| 07 | Thiết kế giao diện, nền tảng Unity, vườn 2D và dashboard | Chờ 06 |
| 08 | Import cây cà chua V3 có sẵn và tích hợp digital twin | Chờ 07 |
| 09 | EasyAR marker, panel chậu, camera chẩn đoán và điều khiển bơm | Chờ 08 |
| 10 | Tích hợp E2E, APK trên máy thật và đo đạc | Chờ 09 |
| 11 | Bảo mật, lỗi mạng và độ tin cậy | Chờ 10 |
| 12 | Cấu hình triển khai, hướng dẫn chạy và kiểm tra demo | Chờ 11 |

## Phạm vi đã chốt cho lần làm lại

- Theo bộ ../smart-garden-agent-pipeline, không theo hợp đồng đời đầu của bản cũ.
- Không làm Phase 13, báo cáo học phần, PDF hoặc PowerPoint.
- Cây dùng ZIP ../SmartGardenAR_Tomato_Unity_V3_RealModel.zip. Nguồn giải nén đặt ở ../asset-sources/; Task 08 import mesh, materials, pivots và controller có sẵn, không thay bằng cây primitive cũ.
- Giữ thiết bị Honor Magic 7 Pro và EasyAR đã thử được. Dùng Unity 6000.6.0f1/URP phù hợp máy hiện tại; không tự yêu cầu ARCore trên thiết bị này.
- Bám chức năng marker pot-01/pot-02 của hướng dẫn mới. Phase 09 dùng EasyAR image tracking thay API AR Foundation/ARCore; không mặc nhiên mang cơ chế đặt bàn của bản cũ sang.
- Task 07 cần preview giao diện và bố cục rõ ràng trước khi hoàn tất phần UI; Task 08 cần preview model thực tế trong Unity. Test logic đạt chưa đủ để kết luận hình ảnh đạt.
- Mọi mock, dữ liệu huấn luyện chưa chạy và kiểm tra phần cứng chưa đo phải được ghi rõ.

## Cổng nghiệm thu

Mỗi task đọc AGENTS.md, prompt đúng phase và hợp đồng mới; chỉ sửa phạm vi của task; chạy kiểm chứng; viết handoff ngắn; reviewer độc lập kiểm tra lại. Các task đang chờ không sửa file hoặc chạy Unity/Docker. Các vướng mắc cần phần cứng hoặc tài khoản được ghi cụ thể, không tự bịa kết quả.

Các chat task được ghi vào task-threads.json sau khi tạo. Task 13 không được tạo.
