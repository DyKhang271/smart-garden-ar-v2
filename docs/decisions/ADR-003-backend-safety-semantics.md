# ADR-003 — Health thiếu dữ liệu và thời gian/trạng thái ACK

- Ngày: 2026-10-16. Trạng thái: quyết định triển khai Task 04, chờ review độc lập.
- Bối cảnh: v1 chưa định nghĩa online/all-null; firmware03 dùng ACK ts=0 khi chưa NTP và có thể báo thời gian chạy thực lớn hơn duration yêu cầu khi task trễ. Timeout không chứng minh relay đã tắt.

## Quyết định (contract v1.1, không đổi shape mạng)

1. Online nhưng không có thành phần health khả dụng (kể cả ban đêm chỉ còn light) trả value=null/state=unknown; components vẫn đủ ba khóa. Không chia cho zero, không giả health=0/1. Health có thể unknown dù device_online=true.
2. Telemetry dùng giờ nhận khi ts=null hoặc lệch >300s. ACK luôn dùng giờ server nhận cho acked_at/done_at; ts là thông tin thiết bị, không làm đồng hồ timeout/cooldown. Như vậy ts=0, clock lệch, queued ACK sau reconnect không tạo epoch1970 hoặc cooldown đã hết giả. ACK duplicate không cập nhật timestamp.
3. ACK phải đúng UUIDv4 và device_id lấy từ topic trùng device_id lưu trên command. ACL broker là lớp kiểm tra publisher; backend không thể chứng thực publisher thật nếu credential backend bị lộ. Unknown/mismatched/duplicate/transition sai bị bỏ qua. done có thể đến trước accepted (QoS0 mất gói) và có thể hoàn tất timeout; accepted/rejected đến sau timeout bị bỏ qua, terminal done/rejected không hồi quy. OFF done phải ran_s=0/stop_reason=off_cmd. ON done ghi nguyên ran_s thực 0–30, kể cả vượt requested duration; không clamp để giả timing đúng. >30 sai schema, bỏ ACK và chờ timeout; giữ log invalid-count, không tuyên bố phần cứng an toàn.
4. Chặn ON nếu có sent/accepted, cooldown từ done_at. Timeout chưa accepted bảo vệ đến requested_at+ack_timeout+30s rồi nghỉ60s; timeout sau accepted lấy acked_at+duration+10s rồi nghỉ60s. Đây là bound bảo thủ cho lệnh đã có thể được gửi; không phải xác nhận relay OFF. Late done đặt lại bound theo giờ nhận thực. Bound lưu được từ command, không phụ thuộc RAM/restart. Hệ thống không tự retry ON sau timeout; người dùng có thể OFF.
5. OFF vẫn kiểm tra online/kết nối MQTT nhưng bỏ busy, cooldown và rate limit; OFF idle không tạo cooldown. Rate limit6/phút tính các ON được chấp nhận gửi, sau kiểm tra an toàn. AUTO_WATER mặc định false; 3 readings liên tiếp soil<30 và không có yêu cầu ON trong10phút mới thử ON5s, vẫn đi qua cùng guard.

## Hệ quả và kiểm chứng

Schema health và ran_s đã biểu diễn được quyết định trên nên không đổi cấu trúc JSON. Cập nhật semantic oracle bỏ ràng buộc ran_s<=requested và định nghĩa no-components; thêm fixtures online/all-null, WS tương ứng, ACK/command overrun và ts0. Unit/contract tests cùng integration phải xác minh. Các task Unity dùng unknown để hiển thị thiếu dữ liệu; Phase06 gắn diagnosis/KB sau. Không dùng simulator để nhận hardware03 PASS.
