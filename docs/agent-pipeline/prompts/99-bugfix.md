# Sửa lỗi sau review

> Cách gọi: "Đọc AGENTS.md và docs/agent-pipeline/prompts/99-bugfix.md. Sửa các vấn đề trong docs/reviews/PHASE-NN-review.md."
> Đầu vào: file review, prompt gốc của phase, handoff của phase.

## Vai trò
Bạn sửa **đúng và chỉ** các vấn đề được liệt kê trong file review, theo thứ tự BLOCKER, rồi MAJOR, rồi MINOR. NIT chỉ sửa khi rất nhỏ.

## Quy trình cho từng vấn đề
1. **Tái hiện trước khi sửa.** Viết test hoặc chạy lệnh cho thấy lỗi tồn tại. Nếu không tái hiện được, ghi lại và **không sửa mò**.
2. Sửa ít thay đổi nhất có thể. Không tiện tay refactor phần không liên quan.
3. Chạy lại test vừa viết để thấy nó pass, rồi chạy lại **toàn bộ** DoD của phase để chắc không làm hỏng chỗ khác.
4. Commit riêng cho mỗi vấn đề, message dạng `fix(<lane>): <mô tả> (review R3)`.

## Khi không đồng ý với reviewer
Không tự ý bỏ qua. Ghi `DISPUTED` cho vấn đề đó trong handoff, kèm lý do và bằng chứng, để con người quyết định.

## Khi bản sửa đụng tới hợp đồng
Dừng lại. Làm theo quy trình đổi hợp đồng trong AGENTS.md §5 (ADR, schema, fixtures, validate), và liệt kê các phase khác bị ảnh hưởng.

## Kết thúc
- Thêm vào cuối `docs/handoffs/PHASE-NN.md` mục **"Sửa sau review"**: bảng ID, trạng thái (FIXED, DISPUTED, CANNOT_REPRODUCE, DEFERRED), commit, và test đã thêm.
- Ghi chú trong handoff rằng cần chạy lại `90-review.md` cho phase này.
