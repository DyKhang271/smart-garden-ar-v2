# Handoff — Phase NN: <tên phase>

- **Agent/phiên:** <công cụ + model>
- **Ngày:** YYYY-MM-DD
- **Branch / commit cuối:** `<branch>` @ `<sha>`
- **Kết quả:** ✅ Hoàn thành | 🟨 Hoàn thành một phần | 🟥 Bị chặn

## 1. Đã làm
- <gạch đầu dòng ngắn, mỗi dòng một kết quả kiểm chứng được>

## 2. File chính đã tạo/sửa
| File | Mục đích |
|---|---|
| `path/to/file` | … |

## 3. Kiểm chứng (DoD)
Dán **lệnh đã chạy** và **tóm tắt kết quả** (không dán log dài):
```
$ <lệnh>
<kết quả rút gọn: 24 passed, 0 failed>
```
| Mục DoD | Đạt? | Bằng chứng |
|---|---|---|
| … | ✅/❌ | lệnh / ảnh / file |

## 4. Cách chạy lại phần này
```bash
<lệnh tối thiểu để người khác chạy được>
```

## 5. CONTRACT CHANGE
- Không có. *(hoặc: ADR-NNN — mô tả ngắn, những phase bị ảnh hưởng)*

## 6. BLOCKED — cần con người
- [ ] <việc cụ thể + hướng dẫn từng bước + phase nào đang chờ>

## 7. Rủi ro, nợ kỹ thuật, giả định đã đặt
- <giả định nào đã chọn khi prompt không nói rõ, và tại sao>

## 8. Đề xuất cho phase khác
- Phase NN: <việc nên làm, không tự sửa ở phase này>

## 9. Số liệu cho báo cáo (nếu có)
- <số đo thực tế + file nguồn trong docs/report/>
