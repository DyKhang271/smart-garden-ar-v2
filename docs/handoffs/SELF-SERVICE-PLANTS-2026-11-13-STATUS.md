# Bàn giao trạng thái: thêm cây và marker trắng đen

Ngày 13/11/2026. **Chưa nghiệm thu và chưa có APK mới chứa tính năng này.** Đây là trạng thái mã nguồn đang làm dở, phục vụ người tiếp nhận tiếp tục công việc.

## Đã triển khai và có bằng chứng

- Mã nguồn có luồng thêm, sửa, xóa cây; ghép cảm biến; tạo và tải marker PNG/PDF; marker tạo mới dùng hai màu đen và trắng. Marker đã cấp được lưu ổn định và hai marker cũ được bảo toàn.
- Backend và hợp đồng đã bổ sung quản lý cây, migration, kiểm binding trước lệnh tưới và cơ chế đối chiếu thời điểm nhận dữ liệu/ACK. Reviewer đã chạy độc lập 86/86 kiểm thử trên wheel đúng phiên bản phụ thuộc, PostgreSQL thử riêng và MQTT mô phỏng. Bốn test integration và TimescaleDB thực không thuộc lượt đó. [Review độc lập](../reviews/SELF-SERVICE-PLANTS-2026-11-05-independent.md) · [Bàn giao backend](../reviews/evidence/selfserve-plants-20261111-backend/HANDOFF.md)
- Unity có kết quả tác giả 173/173 EditMode và 19/19 PlayMode trên snapshot gần nhất được ghi; 28/28 hash tệp trong snapshot nguồn PlayMode còn khớp khi kiểm ngày 13/11. Đây chưa phải lượt review runtime độc lập. [EditMode](../../unity/evidence/selfserve-plants-20261111/edit-02/results.xml) · [PlayMode](../../unity/evidence/selfserve-plants-20261111/play-02/results.xml)
- Mẫu PDF marker đen trắng 8 × 8 cm đã được render để xem và kiểm hình học. EasyAR đã nạp một marker trắng đen trong lượt thử ngày 07/11; nhận dạng bản in thật bằng camera, độ bám, và lưu file qua Android picker chưa được nghiệm thu. [Bản mẫu chỉ để tham khảo](../reviews/evidence/selfserve-plants-20261107-backend/pot-03-pdf-render.png)

## Chưa hoàn thành

1. Reviewer cần đối chiếu và chạy lại độc lập phần Unity trên nguồn cuối: sơ đồ nhiều cây, xác nhận tưới/ACK khi thay binding, lưu Mock khi lỗi và các luồng ảnh lá/quả. Lượt PlayMode gần nhất không có `source-after.json` hoặc `preservation.json`; cần kiểm bảo toàn các asset/settings được runner sao lưu trước khi tiếp tục.
2. Lượt Windows ngày 09/11 bị Code Integrity chặn `EasyAR.dll` x64, event 3077/error 4551. Tệp SDK này không có chữ ký Authenticode; cần kiểm và xử lý theo chính sách của máy/người quản trị, giữ nguyên kiểm tra license. Không coi kết quả ORB hoặc TargetLoad cũ là bằng chứng camera quét thành công.
3. Sau khi review và điều kiện build cho phép: build APK mới, kiểm package/chữ ký/nội dung, sau đó kiểm bằng điện thoại và bản in. Không dùng APK ngày 05/11 như thể đã có tính năng quản lý cây mới.
4. Cập nhật dịch vụ backend cùng phiên bản trước khi dùng tính năng trên app. Quy trình triển khai kiểm chứng bản sao lưu, chạy migration 003–005 trên database khôi phục và giữ database gốc để rollback. Chưa thực hiện migration trên cơ sở dữ liệu đang dùng. [Hướng dẫn nâng cấp backend](SELF-SERVICE-BACKEND-UPGRADE.md)

Các file trong workspace vẫn có thay đổi chưa commit; không reset hoặc xóa chúng. Chưa thực hiện stage, push, cài điện thoại hay điều khiển bơm thật trong lượt này.
