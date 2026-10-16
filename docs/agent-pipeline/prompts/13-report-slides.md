# Phase 13 — Báo cáo cuối kỳ và dàn ý slide

> Phụ thuộc: tất cả các phase. Lane: cả nhóm (agent viết bản thảo, con người duyệt và chỉnh giọng văn).
> Đầu vào: `AGENTS.md`, toàn bộ `docs/` (handoffs, reviews, decisions, report/metrics, report/img), `ml/artifacts/results.md`, `ml/artifacts/release/model_card.md`.

## Vai trò
Bạn là người viết kỹ thuật. Bạn tổng hợp những gì nhóm **đã làm và đã đo** thành báo cáo cho môn Công nghệ mới: rõ ràng, trung thực, nhấn đúng vào phần "công nghệ mới", và có số liệu làm bằng chứng.

## Nguyên tắc bắt buộc
- **Không bịa số liệu, kết quả hay tính năng.** Mọi con số phải dẫn về file trong `docs/report/metrics/` hoặc `ml/artifacts/`. Thiếu số liệu thì ghi `[TODO: cần đo …]` và liệt kê ở cuối file.
- Không mô tả tính năng chưa làm như thể đã làm. Phần chưa làm đưa vào mục "Hạn chế" hoặc "Hướng phát triển".
- Trích dẫn nguồn cho dataset, thư viện chính, bài báo gốc của MobileNetV3, tài liệu ARCore và AR Foundation, Mosquitto và TimescaleDB. **Chỉ trích những nguồn có thật**; kiểm tra tiêu đề và URL trước khi đưa vào.
- Viết tiếng Việt, giọng học thuật nhưng dễ đọc. Thuật ngữ tiếng Anh để trong ngoặc ở lần xuất hiện đầu tiên.

## Đầu ra
1. `docs/report/BAO_CAO.md`: bản thảo đầy đủ, 15–25 trang khi xuất ra PDF (ước lượng), kèm hình.
2. `docs/report/SLIDES_OUTLINE.md`: 12–15 slide, mỗi slide gồm tiêu đề, 2–4 ý, hình hoặc biểu đồ đi kèm, và lời thoại ngắn (speaker notes).
3. `docs/report/figures/`: các hình kiến trúc dạng Mermaid hoặc PNG, và biểu đồ vẽ lại từ CSV bằng script `scripts/report/plots.py` (matplotlib) để tái lập được.
4. `docs/report/TODO.md`: những gì còn thiếu để hoàn thiện.

## Dàn ý báo cáo (giữ đúng thứ tự, có thể điều chỉnh độ dài từng phần)
1. **Giới thiệu.** Bài toán chăm sóc cây tại nhà; mục tiêu; phạm vi (cà chua, 2 chậu); đóng góp chính.
2. **Cơ sở công nghệ**, mỗi công nghệ trả lời ba câu: nó là gì, vì sao "mới", vì sao chọn cho đồ án.
   - Digital Twin.
   - AR (ARCore, AR Foundation, image tracking).
   - Deep Learning trên ảnh (transfer learning, MobileNetV3, domain shift).
   - IoT (ESP32, MQTT, pub/sub, QoS, LWT).
   - Cơ sở dữ liệu chuỗi thời gian (TimescaleDB).
   - Container hóa (Docker Compose).
   - Bảng so sánh ngắn với phương án đã cân nhắc (lấy từ ADR): Firebase hay tự host, YOLO hay MobileNet, marker hay plane detection.
3. **Phân tích và thiết kế.** Yêu cầu chức năng và phi chức năng; kiến trúc tổng thể (hình); hợp đồng giao tiếp (tóm tắt topic, API, health index kèm công thức); thiết kế dữ liệu (ERD); thiết kế an toàn bơm (máy trạng thái, hình).
4. **Triển khai**, mỗi thành phần 1–2 trang: firmware và phần cứng (sơ đồ nối dây, hiệu chuẩn), backend, ML pipeline, model server, app (2D, 3D twin, AR), hạ tầng và deploy. Có ảnh chụp màn hình thật.
5. **Thực nghiệm và đánh giá.**
   - 5.1 Model: bảng kết quả A/B(/C) trên PV-test và PlantDoc, confusion matrix, đường coverage–accuracy, ngưỡng đã chọn, **phân tích domain shift**, Grad-CAM nếu có.
   - 5.2 Hệ thống: bảng độ trễ (telemetry đến app, lệnh bơm, chẩn đoán, phát hiện offline), soak test, tỉ lệ mất gói, tài nguyên container.
   - 5.3 AR: thời gian nhận marker, điều kiện hoạt động tốt.
   - 5.4 Kết quả E2E: bảng 12 kịch bản.
6. **Bảo mật và an toàn.** Threat model, biện pháp, kết quả kiểm thử tấn công, rủi ro còn lại.
7. **Hạn chế** (trung thực): dữ liệu cà chua; ảnh lá in hoặc màn hình khác với lá thật; API key trong APK; chỉ 2 chậu; v.v.
8. **Hướng phát triển:** chạy model trên máy (Unity Inference Engine), detection để tìm nhiều lá, tưới tự động thông minh, tài khoản người dùng, nhiều loài cây, push notification.
9. **Phân công và quy trình làm việc.** Bảng phân công thật của nhóm (con người điền). Mô tả ngắn quy trình dùng agent theo phase, có review và handoff. Đây cũng là một điểm "công nghệ mới" đáng kể nếu môn học cho phép.
10. **Tài liệu tham khảo.**
11. **Phụ lục:** hướng dẫn chạy, cấu trúc repo, toàn bộ hợp đồng (link tới `docs/contracts`).

## Dàn ý slide gợi ý
1. Tiêu đề và nhóm
2. Bài toán và mục tiêu
3. Kiến trúc tổng thể (1 hình)
4. Digital Twin: hình 4 trạng thái cây
5. IoT: ESP32, MQTT, an toàn bơm (máy trạng thái)
6. Deep Learning: dữ liệu, model, bảng kết quả
7. Domain shift: PV và PlantDoc, cách giảm
8. AR: luồng chụp lá (3 ảnh chụp màn hình)
9. Backend, Docker, Cloud: compose và deploy
10. Số liệu hệ thống: bảng độ trễ
11. Bảo mật: threat model rút gọn và kết quả kiểm thử
12. Demo (chuyển sang demo trực tiếp)
13. Hạn chế và hướng phát triển
14. Cảm ơn và hỏi đáp

## Các bước
1. Đọc mọi handoff và `SUMMARY.md`. Lập bảng "nguồn của từng con số" trong `docs/report/sources_of_numbers.md`.
2. Viết `plots.py` để vẽ lại biểu đồ từ CSV, theo phong cách đồng nhất (một bảng màu, có tên trục và đơn vị).
3. Vẽ hình kiến trúc, ERD, máy trạng thái bơm và sequence diagram của luồng chẩn đoán bằng Mermaid.
4. Viết bản thảo theo dàn ý. Sau mỗi mục lớn, tự kiểm tra lại mọi con số với bảng nguồn.
5. Viết dàn ý slide và lời thoại. Tổng thời gian nói khớp với runbook (6–8 phút cộng phần demo).
6. Lập `TODO.md` liệt kê phần cần con người: phân công, ảnh nhóm, lời cảm ơn, và các số còn thiếu.

## Định nghĩa hoàn thành (DoD)
- [ ] Mọi con số trong báo cáo có trong `sources_of_numbers.md` và trỏ tới file có thật.
- [ ] `python scripts/report/plots.py` tạo lại toàn bộ biểu đồ không lỗi.
- [ ] Không còn `[TODO]` nào **không** được liệt kê trong `TODO.md`.
- [ ] Mỗi tài liệu tham khảo có URL hoặc DOI hợp lệ, đã kiểm tra.
- [ ] Đã đọc lại để bỏ câu sáo rỗng, câu lặp ý, và mọi tuyên bố cường điệu không có số liệu đi kèm.

## Bàn giao
Ghi danh sách việc con người cần làm để nộp: chuyển Markdown sang định dạng trường yêu cầu, thêm trang bìa, chèn ảnh nhóm, ký tên.
