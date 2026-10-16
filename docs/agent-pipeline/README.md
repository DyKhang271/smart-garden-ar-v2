# Pipeline agent — Smart Garden AR

Bộ prompt này chia đồ án thành **13 phase**. Mỗi phase là một file `.md` giao cho một phiên agent.

Các phase không làm việc tách rời: chúng ăn khớp với nhau nhờ một **hợp đồng giao tiếp chung** (`CONTRACTS.md`). Sau mỗi phase là một vòng **review độc lập**, và mọi phase kết thúc bằng một **file bàn giao** (handoff) để phiên sau tiếp tục mà không cần nhớ phiên trước.

Dùng được với Claude Code và các agent lập trình khác đọc được file trong repo.

## Thành phần

| File | Dùng để |
|---|---|
| `AGENTS.md` | Bối cảnh chung mọi agent phải đọc: kiến trúc, stack, cấu trúc repo, quy tắc làm việc, bảng trạng thái phase |
| `CONTRACTS.md` | Hợp đồng chi tiết: MQTT, REST, WebSocket, DB, health index (có test vector), nhãn model, biến môi trường. Phase 01 biến file này thành schema và fixtures |
| `prompts/01…13-*.md` | Prompt của từng phase: vai trò, mục tiêu, phạm vi, các bước, **định nghĩa hoàn thành (DoD)**, bàn giao |
| `prompts/90-review.md` | Prompt review chạy sau mỗi phase, trong phiên mới |
| `prompts/99-bugfix.md` | Sửa đúng các lỗi review tìm ra |
| `ORCHESTRATOR.md` | (Tùy chọn) Một agent chính điều phối các agent con |
| `templates/HANDOFF.md`, `templates/ADR.md` | Mẫu bàn giao và mẫu ghi quyết định thay đổi |

## Cài đặt (làm một lần)

```bash
mkdir smart-garden-ar && cd smart-garden-ar && git init && git lfs install
mkdir -p docs/agent-pipeline
cp -r <thư mục giải nén>/* docs/agent-pipeline/
cp docs/agent-pipeline/AGENTS.md ./AGENTS.md
```

1. **Sửa mục 0 trong `AGENTS.md`** (hạn nộp, điện thoại test, cây demo…) trước khi chạy bất kỳ phase nào.
2. **Với Claude Code:** đọc `AGENTS.md` trực tiếp khi repo **không có** `CLAUDE.md`. Nếu nhóm đã có `CLAUDE.md`, thêm dòng `@AGENTS.md` vào file đó để import.
3. **Với agent khác:** nếu agent không tự đọc `AGENTS.md`, dán nội dung file này vào đầu prompt.

## Cách chạy một phase

Mở **phiên agent mới** cho mỗi phase rồi gửi một dòng:

```
Đọc AGENTS.md và docs/agent-pipeline/prompts/04-backend-api.md, thực hiện Phase 04. Kết thúc bằng handoff.
```

Sau đó lặp vòng sau:

```
 làm phase ──► handoff ──► REVIEW (phiên mới) ──► PASS? ──► con người kiểm tra + merge ──► phase kế
                               │                     │
                               └──── FAIL ──► 99-bugfix ──► review lại
```

- **Review phải chạy ở phiên mới**, để agent không tự chấm bài mình.
- Nên làm mỗi phase trên một branch riêng: `phase/04-backend`.
- Phase dài (04, 07, 09) có thể khiến phiên agent quá dài. Khi đó cho agent dừng sau một bước, viết handoff dạng "Hoàn thành một phần", rồi mở phiên mới với câu: "Tiếp tục Phase 04 từ handoff".

## Thứ tự và chạy song song

```
01 ─┬─ 02 ─┬─ 03 (phần cứng)
    │      └─ 04 ─── 06 ─┐
    ├─ 05 (ML, GPU) ─────┤
    └─ 07 ─┬─ 08 ────────┼─ 10 ── 11 ── 12 ── 13
           └─ 09 ────────┘
```

Phase 01 chạy trước và chạy một mình. Sau đó có thể chạy **4 lane song song**:

| Lane | Phase | Gợi ý người phụ trách |
|---|---|---|
| Infra/Backend | 02 → 04 → (11, 12) | Bạn mạnh về backend |
| Phần cứng | 03 | Bạn có ESP32 và linh kiện |
| ML | 05 → 06 | Bạn có GPU hoặc quen Colab |
| Unity | 07 → 08 → 09 | Bạn có máy Android hỗ trợ ARCore |

Phase 10, 11, 12 và 13 làm chung khi các lane đã xong.

Unity không cần chờ Backend: Phase 07 có **chế độ Mock** chạy từ fixtures. Backend không cần chờ phần cứng vì đã có **simulator**. Model server không cần chờ ML vì có **model giả**. Ba cơ chế này là lý do làm Phase 01 kỹ.

## Những việc agent KHÔNG làm thay được

Prompt sẽ cho agent dừng và ghi `BLOCKED` khi gặp các việc sau:

- Nối dây, nạp firmware, hiệu chuẩn cảm biến, cắm bơm (Phase 03, 10).
- Tải dataset từ Kaggle, train trên GPU nếu agent không có GPU (Phase 05).
- Tạo project và bấm menu trong Unity Editor, nếu agent không có công cụ điều khiển Editor (Phase 07–09). Prompt đã thiết kế để agent viết Editor script dựng scene, nên con người chỉ cần bấm một menu.
- Build, cài APK và thao tác AR trên điện thoại.
- Mua VPS và domain (Phase 12).
- Điền phân công và duyệt giọng văn báo cáo (Phase 13).

## Mẹo để agent làm tốt

- **Đừng sửa hợp đồng giữa chừng một cách tùy tiện.** Nếu cần sửa, yêu cầu agent làm theo quy trình ADR trong `AGENTS.md` §5. Hầu hết lỗi tích hợp đến từ việc hai phía hiểu payload khác nhau.
- Khi agent nói "đã xong", mở handoff xem mục **Kiểm chứng (DoD)** có lệnh thật và kết quả thật không.
- Giữ `AGENTS.md` gọn. Ghi chú chi tiết của từng thành phần nên đặt trong README của thư mục đó.
- Số liệu báo cáo (accuracy, độ trễ) phải có file CSV nguồn. Prompt Phase 13 cấm agent bịa số, nên nếu thiếu đo đạc thì báo cáo sẽ có `[TODO]`.

## Ước lượng thời gian (nhóm 4 người, mỗi người khoảng 8–10 giờ/tuần)

| Tuần | Việc |
|---|---|
| 1 | 01; bắt đầu 02, 03, 05, 07 song song |
| 2 | 04, train 05, 07–08, nối dây và nạp 03 |
| 3 | 06, 09, chuẩn bị marker |
| 4 | 10 (tích hợp, đo đạc), 11 |
| 5 | 12 (deploy, diễn tập demo), 13 (báo cáo, slide) |

Thiếu thời gian thì cắt theo thứ tự: bỏ cấu hình C ở Phase 05 → bỏ TLS cho ESP32 ở Phase 11 (giữ auth) → dùng phương án B (LAN) ở Phase 12. **Không cắt** E6 (an toàn bơm) và phần đánh giá domain shift.
