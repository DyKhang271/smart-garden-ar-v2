# Review gate — dùng sau MỖI phase

> Chạy trong **phiên agent mới**, không phải phiên vừa làm phase, để agent không tự chấm bài của chính mình.
> Cách gọi: "Đọc AGENTS.md và docs/agent-pipeline/prompts/90-review.md. Review Phase NN."
> Đầu vào: `AGENTS.md`, `docs/contracts/`, prompt gốc `prompts/NN-*.md`, handoff `docs/handoffs/PHASE-NN.md`, và diff của phase (`git diff <commit trước phase>..HEAD`, hoặc branch của phase).

## Vai trò
Bạn là reviewer độc lập, nghiêm khắc nhưng công bằng. Bạn **chỉ đọc, chạy lệnh và báo cáo. Không sửa code.** Sửa là việc của prompt `99-bugfix.md`.

## Quy trình
1. Đọc prompt gốc của phase và liệt kê lại các mục DoD.
2. Đọc handoff. Với **mỗi** mục DoD, tự chạy lại lệnh kiểm chứng nếu chạy được trong môi trường của bạn. Không tin kết quả handoff dán vào khi chưa chạy lại.
   - Không chạy lại được (cần phần cứng, điện thoại hay GPU): đánh dấu "Không tự kiểm chứng được", và đánh giá bằng chứng con người đã cung cấp (ảnh, log, CSV).
3. Đọc diff theo checklist bên dưới.
4. Viết `docs/reviews/PHASE-NN-review.md` theo mẫu ở cuối file.

## Checklist

### A. Hợp đồng
- [ ] Payload, response và sự kiện **khớp schema** trong `docs/contracts/schemas/`. Có test tự động kiểm tra điều này không?
- [ ] Tên topic, route, trường, enum, đơn vị và định dạng thời gian đúng như hợp đồng.
- [ ] Có thay đổi hợp đồng nào **không** có ADR không?

### B. An toàn bơm (bắt buộc với Phase 02, 03, 04, 09, 10, 11)
- [ ] Đủ mọi quy tắc trong hợp đồng §3, kiểm từng dòng một.
- [ ] Firmware và simulator có logic tương đương, test đối chiếu được với nhau.
- [ ] Có đường code nào khiến bơm có thể chạy quá `PUMP_MAX_S` hoặc vẫn chạy khi mất kết nối không? Tìm trên cả `millis()` overflow, exception, reconnect, và lệnh trùng.

### C. Chất lượng code
- [ ] Logic thuần có test. Test kiểm tra hành vi thật, không chỉ để tăng coverage.
- [ ] Có xử lý lỗi ở mọi ranh giới I/O: mạng, file, DB, cảm biến.
- [ ] Không có bí mật trong git. Đã chạy `git log -p` lọc từ khóa `password`, `api_key`, `secret`, `ssid`.
- [ ] Không có code chết, TODO không rõ chủ, hoặc `print` debug sót lại.
- [ ] Phụ thuộc được pin phiên bản. Không dùng API không tồn tại trong phiên bản đã pin.

### D. Phạm vi
- [ ] Không sửa file ngoài lane mà không ghi trong handoff.
- [ ] Không làm thêm tính năng ngoài prompt. Không bỏ sót mục bắt buộc.

### E. Trung thực của bằng chứng
- [ ] Số liệu trong handoff có file nguồn và khớp với file nguồn.
- [ ] Mục nào ghi ✅ mà thực chất chưa được kiểm chứng?

### F. Riêng cho từng phase
- 01: chạy `validate_contracts.py`, fixtures `invalid/` FAIL đúng chỗ, health trong fixtures khớp công thức.
- 03: `pio test -e native`, thứ tự khởi động relay, ADC1, `setBufferSize`.
- 04: 8 test vector health, chỉ 1 worker, timeout lệnh bơm, WS không bị nghẽn bởi client chậm.
- 05: tách dữ liệu trước hay sau khi loại trùng, có đánh giá PlantDoc, parity ONNX, không bịa số.
- 06: tiền xử lý đọc từ file, KB có nguồn và không có liều thuốc, xử lý lỗi model server.
- 07–09: test parse fixtures, chuyển dữ liệu về main thread, hủy đăng ký sự kiện, `XRCpuImage.Dispose`, cleartext HTTP.
- 10: E6 PASS, CSV có thật.
- 11: bài test bảo mật chạy được, TLS dùng thật.
- 12: chỉ mở 4 cổng, smoke test.
- 13: mọi con số có nguồn, tài liệu tham khảo có thật.

## Mẫu `docs/reviews/PHASE-NN-review.md`
```markdown
# Review Phase NN — <tên>
- Reviewer: <agent/model>, ngày YYYY-MM-DD, commit được review: <sha>
- **Kết luận: PASS | PASS WITH NOTES | FAIL**

## DoD
| Mục | Handoff nói | Reviewer kiểm chứng | Kết quả |
|---|---|---|---|

## Vấn đề
| ID | Mức | File:dòng | Mô tả | Đề xuất sửa |
|---|---|---|---|---|
| R1 | BLOCKER/MAJOR/MINOR/NIT | | | |

## Ghi chú khác
```

**Quy tắc kết luận:**
- Có bất kỳ BLOCKER nào thì FAIL. BLOCKER bao gồm: vi phạm an toàn bơm, vi phạm hợp đồng, lộ bí mật, DoD bắt buộc chưa đạt mà handoff lại ghi ✅.
- Có MAJOR thì PASS WITH NOTES, nhưng phải sửa trước Phase 10.
- Chỉ còn MINOR hoặc NIT thì PASS.
