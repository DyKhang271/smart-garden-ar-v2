# Bảng ngưỡng tham chiếu cho model bệnh lá A

Số liệu đã ghi nhận ngày 08/12/2026. Phạm vi là 1.073 ảnh khớp hash của bộ kiểm đã khóa, gồm 471 ảnh thuộc bốn lớp và 602 ảnh ngoài bốn lớp. Một ảnh ngoài lớp bị lỗi giải mã. 1.676 ảnh khác trong danh mục chưa có tệp khớp trên máy ở lần đánh giá đó.

| Ngưỡng | Lá trong phạm vi bị từ chối / 471 | Ảnh ngoài lớp được nhận / 602 | Lá khỏe bị nhận thành bệnh / 165 |
| --- | ---: | ---: | ---: |
| 0,60 (bản phục vụ) | 123 | 301 | 26 |
| 0,70 | 189 | 207 | 17 |
| 0,90 | 316 | 35 | 3 |
| 0,97903794 (ngưỡng hiệu chỉnh gốc) | 412 | 4 | 0 |

“Từ chối” trong bảng là quyết định chưa chắc chắn của backend. Dịch vụ vẫn có thể lưu kết quả và trả HTTP 201. Mẫu số ở cột ngoài lớp là toàn bộ nhóm, gồm cả ảnh lỗi giải mã. Nguồn lưu tại máy bàn giao: `docs/reviews/evidence/qa-0718-20261208/disease-decision.md`, `disease/threshold-sweep.json` và `disease/backend-http.json`. Không chạy lại suy luận khi soạn báo cáo.
