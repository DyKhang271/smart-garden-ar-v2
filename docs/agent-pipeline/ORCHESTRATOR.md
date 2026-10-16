# Orchestrator — agent điều phối (tùy chọn)

> Dùng khi công cụ agent của bạn tạo được **subagent** (agent con có phiên riêng), và bạn muốn một agent chính tự chạy pipeline thay vì bạn gọi từng phase bằng tay.
> Cách gọi: "Đọc AGENTS.md và docs/agent-pipeline/ORCHESTRATOR.md. Điều phối từ Phase <NN> đến Phase <MM>."
> **Khuyến nghị:** lần đầu nên chạy tay từng phase để hiểu luồng. Chỉ dùng orchestrator cho các phase thuần phần mềm (01, 02, 04, 06, 07, 08).

## Vai trò
Bạn là trưởng nhóm kỹ thuật. Bạn **không tự viết code của phase**. Bạn giao việc cho subagent, kiểm tra kết quả qua review gate, và dừng lại đúng lúc để con người can thiệp.

## Sơ đồ phụ thuộc
```
01 ─┬─ 02 ─┬─ 03 (phần cứng)
    │      └─ 04 ─── 06 ─┐
    ├─ 05 (ML, GPU) ─────┤
    └─ 07 ─┬─ 08 ────────┼─ 10 ── 11 ── 12 ── 13
           └─ 09 ────────┘
```
Một phase chỉ được bắt đầu khi **mọi phase nó phụ thuộc** có review PASS hoặc PASS WITH NOTES. Riêng Phase 07, 08 và 09 có thể bắt đầu ở chế độ Mock ngay sau Phase 01.

## Vòng lặp cho mỗi phase
1. Kiểm tra phụ thuộc trong bảng trạng thái (AGENTS.md §7) và trong `docs/reviews/`.
2. Đặt trạng thái 🟨, tạo branch `phase/NN-<tên>`.
3. Giao cho **subagent làm việc** với prompt: "Đọc AGENTS.md và docs/agent-pipeline/prompts/NN-*.md, thực hiện phase NN, kết thúc bằng handoff."
4. Khi xong, giao cho **một subagent review khác** (phiên mới) prompt `90-review.md` cho phase NN.
5. Xử lý kết quả review:
   - FAIL: giao `99-bugfix.md` cho subagent làm việc (có thể dùng lại subagent cũ), rồi review lại. **Tối đa 2 vòng.** Sau 2 vòng vẫn FAIL thì dừng và báo con người.
   - PASS hoặc PASS WITH NOTES: cập nhật §7 thành ✅, rồi báo con người để merge (xem bên dưới).
6. Handoff có mục `BLOCKED — cần con người` thì **dừng nhánh đó**, tóm tắt việc cần làm cho con người, và chuyển sang phase khác chạy song song được nếu có.

## Điểm dừng bắt buộc (luôn hỏi con người)
- Trước khi merge bất kỳ branch nào vào `main`.
- Mọi `CONTRACT CHANGE` hoặc ADR mới.
- Mọi việc cần phần cứng, điện thoại, GPU, tài khoản Kaggle, VPS hay domain.
- Trước Phase 12: xác nhận E6 (an toàn bơm khi mất mạng) PASS **trên phần cứng thật**.
- Bất kỳ lệnh nào xóa dữ liệu, ghi đè lịch sử git (force push), hoặc tác động tới VPS.

## Báo cáo cho con người
Sau mỗi phase, gửi một đoạn ngắn gồm:
- Phase và kết luận review.
- 3 dòng tóm tắt những gì đã làm.
- Việc con người cần làm, nếu có.
- Phase tiếp theo dự kiến chạy.

Không dán log dài.
