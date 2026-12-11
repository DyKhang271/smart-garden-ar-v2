# Field Lens AR — kiểm độc lập 03/11/2026

**Kết luận: PASS kiểm phần mềm/bố cục trong phạm vi13test; mỹ thuật chờ user, điện thoại/physical AR chưa kiểm.** Source nằm trong dirty working tree, không commit; APK75cacc06 vẫn là UI cũ, chưa build/cài Field Lens.

Manager đọc AGENTS/TASKS/contract/ADR007, brief02Nov, handoff03Nov và90-review; áp dụng ui/uGUI, frontend-design và design-critique. Sau author trả tài nguyên và xác nhận không còn Unity process, manager tự chạy Unity6000.6 graphics bằng runner đã đọc toàn bộ và filter13fullname. Không chọn cả class có neural tests.

## Kết quả tự chạy

- `docs/reviews/evidence/ar-field-lens-20261103-independent/results.xml`: **13/13PASS**, không test bỏ qua/lỗi. Render artifact mới dưới `render/`; không ghi đè ảnh/XML tác giả.
- Kiểm snapshot code/editor/tests/package/settings **332/332SHA khớp** và project assets **700/700SHA khớp** sau Unity; chi tiết `source-preservation-audit.json`.
- **30/30** tệp dirty-current bảo toàn; Unity chỉ đổi NotoSans font cache, runner khôi phục đúng byte trước lượt reviewer. Không restore theo Git. Harness xác nhận ảnh lá/quả plant01/02 không đổi; không gọi Save/Accept cho chúng, mock preference khôi phục trong finally.
- Không chạy inference/train/model bệnh/fruit NN trong13test. Cached24 chỉ làm dữ liệu review ảnh, không là accuracy mới. Không network/hardware/ADB/install/build APK.

## Hành vi và thị giác

Manager xem ảnh render mới healthy1080×1920, framing1080×1600, fruit review1080×1600 và confirmON2 với STOP1. Tham chiếu ảnh tác giả final-contact cho các trạng thái bổ sung; assertion của lượt độc lập kiểm hai kích thước, tên100ký tự,512marks, context cây, preferred-height, raycast trên cùng, camera intent, cancel/reset, leaf persistence/fallback và3regression Navigation/pump/lifecycle10vòng.

| Mục | Kết quả |
|---|---|
| RUI06 chrome/hint đè review lá | CLOSED, chrome/hint tắt và title đúng cây đích |
| RUI07 note24/512 đè selection | CLOSED, reflow đủ chiều cao/khoảng cách; Save/Hủy footer riêng |
| RUI08 caption framing chậm do throttle | CLOSED, test mở trong cooldown đã tái hiệnFAIL ở tác giả; reviewer chạy source mớiPASS, ảnh thấy đủ hướng dẫn |
| RUI09 viền crop chìm/đè hint màn thấp | CLOSED, nền petrol/viền sáng nhìn rõ; geometry trên1600 tách feedback và caption, không đổi phép crop từ rect |
| STOP/Save/Hủy | PASS trên cùng raycast; STOP đúng cây1 khi xem/xác nhận cây2, ngoài scroll. Lệnh chỉ Mock; không retryON |
| Header dài/cảm biến null/cũ/uncertain | PASS theo scenario và source; không lấy stale/null làm khỏe hoặc thay advice-null bằng chắc chắn giả |

Palette petrol/mint có phân cấp title→health→sensor→công cụ. Bảng lớn, cây nhỏ vừa; không phóng cây theo lỗi hiểu cũ. Trên1600, ảnh camera vẫn có chrome nên không gọi22%là viewfinder thuần. 48dp dựa giả định harness360dp, chưa đo cảm ứng Honor. Preview dùng background Laboro công khai CC BY-NC-SA4.0, tracking/data mô phỏng với AppBootstrap/MockGardenApi; không phải ảnh điện thoại user.

Không có finding source cụ thể còn mở cho phạm vi UI này. Độ đúng bộ đếm là công việc riêng tại `FRUIT-QUALITY-2026-11-03.md`; nghiệm thuUI không chấp nhận detector. Chưa user duyệt thiết kế hoặc cấp cài app. Giữ mọi giới hạn camera/tracking/performance/native memory/physical09 và bơm thật trước đây.
