# Checkpoint tiếp tục quản lý cây và marker — 13/11/2026

**Chưa có APK self-service và chưa nghiệm thu.** Lượt triển khai/reviewer gpt-6.1-sol/high chạm giới hạn sử dụng; thông báo cho biết có thể thử lại lúc 02:42 ngày 14/11 theo giờ máy. Không chuyển sang model khác.

## Trạng thái dịch vụ và dữ liệu

- User đã xác nhận không có thiết bị/client kết nối để nâng cấp. Docker đã được mở; API cũ được dừng để sao lưu rồi manager khởi động lại đúng container cũ `smart-garden-ar-v2-api-1`, dùng DB gốc `smartgarden`. `/health` trả 200, DB và MQTT connected. Chưa chuyển production sang candidate và chưa có thiết bị thật được điều khiển trong lượt làm việc.
- Backup gốc, SHA/TOC, ảnh rootfs rollback và evidence nằm trong `infra/backup/dumps/self-service-20261113150438/` (riêng tư). Đã khôi phục vào `sg_candidate_20261113150438` và `sg_rollback_check_20261113150438`; kiểm dữ liệu sáu bảng, ba chunks, migration 003–005 lặp và smoke API mới/cũ trên TimescaleDB thật. DB gốc vẫn giữ riêng. Không in nội dung `.env` hay bí mật.
- Resolver/backup routing đang được hoàn thiện; **chưa được review/duyệt để chuyển DB đang dùng**. [Hướng dẫn nâng cấp đã chuẩn bị](SELF-SERVICE-BACKEND-UPGRADE.md). Trước bất kỳ lần chuyển tiếp theo phải kiểm lại dữ liệu, kết nối thiết bị, backup target, cấu hình và rollback, không dùng smoke phát MQTT thật.

## Unity và marker

- Reviewer độc lập: 179/179 EditMode và 24/24 PlayMode đạt trên snapshot trước fix. Đã tái hiện R-UNITY-PUMP-ORDER bằng hai lỗi WS/REST và hai ca đối chứng: `docs/reviews/evidence/selfserve-plants-20261113-independent/unity/pump-order-01/results.xml`.
- Implementer đã sửa GardenStore và test; author targeted 31/31, PlayMode 37/37 đạt. Full EditMode 193/194, một ca native thất bại vì Windows chặn `EasyAR.dll`. Ba lượt đều ghi bảo toàn 150 tệp user; runner Play đã ghi `preservation.json` và source-after. Cần reviewer độc lập kiểm lại fix trước khi build. Evidence: `unity/evidence/selfserve-plants-20261113-pump-order/`.
- Marker mới được thiết kế đen trắng, mẫu PDF đã kiểm hình học 8 × 8 cm; hai marker cũ và ảnh PNG đã cấp được bảo toàn. ORB trên ảnh tổng hợp và TargetLoad cũ không chứng minh quét thành công bản giấy. Native EasyAR ngày 13/11 bị Windows Code Integrity event 3077/error 4551 chặn DLL x64 không ký, SHA256 `F5EC4D4B676CE80103AF1ADE3DCDDF0608A7B0A1FE1BEFECCE5A8CCB79CD0E74`. Không bypass chính sách hoặc license. Cần kiểm APK, Android picker, camera và giấy in thật sau khi đủ điều kiện.
- Chưa build APK self-service. APK 05/11 là bản trước tính năng mới và không được giới thiệu là bản đã hoàn thành.

## Tiếp tục

1. Khi gpt-6.1-sol/high khả dụng, reviewer độc lập đối chiếu hash, chạy lại các probe WS/REST ACK-order, binding ABA, OFF và regression tương ứng; giữ failure evidence.
2. Reviewer kiểm resolver backup/restore và bản upgrade backend, bao gồm route tới candidate và bảo vệ cả DB gốc lẫn DB đang dùng. Chỉ chuyển nếu rollback và backup lâu dài được chứng minh; khôi phục cấu hình dịch vụ theo ý người dùng và không kích relay/bơm.
3. Xử lý việc Windows chặn DLL theo chính sách máy, giữ native license validation; sau review mới build và kiểm package/chữ ký. Các ca Honor, lưu file Android và bản in thực còn pending cho tới khi có bằng chứng thực tế.

Không stage, reset, xóa, commit hay push các file đang dở; không tự bật heartbeat hoặc ML. User data cần được giữ nguyên.
