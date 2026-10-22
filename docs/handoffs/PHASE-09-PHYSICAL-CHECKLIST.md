# Checklist thực tế09 hoãn theo user — chuyển sang10

Ngày21/10/2026, user yêu cầu “mấy cái thực tế lưu lại làm sao . chuyển task10 đi”. Lưu các mục dưới ở trạng thái **DEFERRED / CHƯA KIỂM**, cho phép Task10 bắt đầu theo chỉ đạo trực tiếp; không phải PASS các bài này hoặc nghiệm thu toàn09. Không yêu cầu lại bản in/lá thật khi điều kiện chưa đổi. Video toàn luồng đã được user bỏ, không phải mục còn thiếu. Không báo cáo/PPT.

Bản xuất phát: APK `2a28fd5bf0e05b75a8481d213f18bb9fe5236cc57fa16f8bae5596eb24cf1c6d`,78.590.057byte, installed Honor PTP-AN10 xác minh16:22:24UTC21/10, dữ liệu giữ nguyên. Cây lớn/sáng, không che Chụp lá, footer sát đáy và xoay tự do3D đã được user duyệt;15Navigation cuối PASS. Handoff nguồn: PHASE-09.md, manifest unity/evidence/phase09-source-snapshot.json. APK mới hơn phải ghi SHA và kiểm lại các phần chịu ảnh hưởng.

| ID | Bài còn thiếu | Điều kiện và cách kiểm khi sẵn sàng | Cần lưu | Trạng thái |
|---|---|---|---|---|
| P09-1 | Marker thật | pot-01/pot-02 in8×8cm phẳng/giấy mờ, ánh sáng phòng;10lần detect ở30–80cm, thay góc/di chuyển và chạm nút | Khoảng cách/góc/ánh sáng, thời điểm found/lost, số lần đạt/thất bại, nhận xét rung; không dùng screen marker thay số đo | DEFERRED |
| P09-2 | Lá thật và UI diagnosis | Lá cà chua thật; kiểm crop/hướng/ảnh sạch AR HUD, đủ disease/healthy/uncertain, advice/nguồn/scroll và cập nhật twin; error không giữ kết luận sai | JPEG private, diagnosis ID/time/label/confidence/uncertain, kết quả UI từng nhánh. Nhãn dự đoán không tự coi là ground truth | DEFERRED |
| P09-3 | Latency điện thoại | Ít nhất10lượt hợp lệ qua backend baseline; đo từ bấm chụp đến kết quả, tách inference_ms | CSV từng mẫu, n/median/p95 và điều kiện mạng/ảnh/APK; không lấy inference_ms làm e2e | DEFERRED |
| P09-4 | Nhánh tưới Mock native | Natural done, timeout/không retryON; kiểm lại confirm/Hủy/countdown/hạt nước/Dừng/cooldown sau layout mới. Chỉ Mock, không actuation thật | Timeline/command ID/count; Hủy không gửi, timeout không phát thêmON, OFF/tắt hiệu ứng đúng; desktop regressions không thay native proof | DEFERRED |
| P09-5 | Lifecycle/mạng/bộ nhớ/hiệu năng APK cuối | AR/Main nhiều vòng, Home/resume camera và WS reconnect; Profiler heap/texture khi tracking và chụp; frame/render metrics có counter hợp lệ | APK SHA/PID/time, số vòng/sample, memory/frame CSV/log. Counter0/invalid/unattached phải ghi unavailable; PSS không thay Unity heap/texture | DEFERRED |

Ảnh lá số user chụp qua baseline21/10, pause/pump/profile af8, phản hồi giảm rung8a và duyệt footer0cd là bằng chứng lịch sử riêng; không tự chuyển sang APK2a28. User đã duyệt free3D trên2a28 nhưng không phải số đo bản in/accuracy/hiệu năng. Mục P09-2 không yêu cầu chứng minh model đúng mọi lá; phải ghi kết quả thực và giới hạn N1/N2.

Khi thực hiện, thêm hàng kết quả dưới hoặc evidence JSON/CSV liên kết từ đây: ngày/giờ UTC, ID bài, người thao tác, điều kiện, SHA APK, kết quả thực, file evidence và hạn chế. Chỉ đổi DEFERRED thành PASS/FAIL sau khi có bằng chứng; không điền số ước lượng. Ảnh/prefs/log cá nhân để trong raw ignored, không đưa key/license vào tài liệu. Không yêu cầu quay video toàn luồng.

Task10 tiếp tục phần tích hợp phần mềm/Mock/simulator khả thi, giữ các bài cần người/phần cứng hoãn cho đến khi có điều kiện. Task05/ML upgrade/revision02 vẫn dừng, release baseline giữ nguyên. Chưa có quyền bật bơm thật hoặc flash ESP32; các bài an toàn bơm vật lý của10 cần điều kiện/quyền riêng, không giả là đã PASS.
