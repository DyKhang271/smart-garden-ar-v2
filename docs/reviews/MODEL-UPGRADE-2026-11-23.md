# Đối chiếu hai bộ nhận diện ngày 23/11/2026

## Đếm quả

Cùng khung ảnh vuông 512 px, ghép khung theo IoU ≥ 0,5, mỗi quả được ghép tối đa một lần. Sai số đếm là trung bình trị tuyệt đối của chênh lệch số quả mỗi ảnh.

| Bộ ảnh | Phiên bản | Đúng vị trí | Đếm nhầm | Bỏ sót | Sai số đếm mỗi ảnh |
|---|---|---:|---:|---:|---:|
| 74 ảnh AgRob, PlantDoc và PlantVillage, 151 quả | Laboro trong app | 98 | 27 | 53 | 0,51 |
| Cùng 74 ảnh | Laboro đối chiếu ảnh lật | 81 | 16 | 70 | 0,78 |
| Cùng 74 ảnh | Faster R-CNN huấn luyện cho cà chua | 125 | 313 | 26 | 3,93 |
| 100 ảnh Kaggle, 460 quả | Laboro trong app | 77 | 2 | 383 | 3,81 |
| Cùng 100 ảnh | Laboro đối chiếu ảnh lật | 63 | 1 | 397 | 3,96 |
| Cùng 100 ảnh | Faster R-CNN huấn luyện cho cà chua | 203 | 138 | 257 | 2,15 |

Bộ ảnh Kaggle được chọn theo thứ tự SHA-256 tên file trước khi chạy suy luận. Chính sách ảnh lật được chọn trên bộ 74 ảnh, sau đó mới đo trên 100 ảnh Kaggle. Nhánh Faster R-CNN học đầu phân loại và hộp giới hạn trong hai epoch từ 256 ảnh Kaggle khác tên file với 100 ảnh đánh giá. Các ảnh cùng nguồn có thể tương quan. Bộ 74 ảnh từng được dùng để phát triển. Kết quả đo vị trí và số lượng, chưa đánh giá độ chín. Trên 53 ảnh không có quả, Faster R-CNN báo nhầm ở 13 ảnh, so với 3 ảnh của bản app. Giữ bộ dò đang phát hành.

Nguồn ảnh Kaggle [Tomato Detection](https://www.kaggle.com/datasets/andrewmvd/tomato-detection). Mã và kết quả cục bộ nằm trong ml/experiments/fruit20261123. data/calibration-verified/result.json lưu lần hiệu chỉnh, data/external-100.json lưu so sánh ảnh lật và data/roi-01 chứa protocol, trọng số đầu dò, khóa và metrics.json.

## Chẩn đoán bệnh

Bộ phân loại bổ sung học từ 960 đặc trưng của MobileNetV3. Các bước chọn cấu hình và hiệu chỉnh nhiệt độ hoàn thành trước khi mở tập đánh giá. Kết quả tại ngưỡng phục vụ 0,6.

| Bộ ảnh | Phiên bản | Nhãn đầu đúng | Số ảnh vượt ngưỡng | Đúng trong số vượt ngưỡng |
|---|---|---:|---:|---:|
| PlantDoc, 68 ảnh | App | 24 | 20 | 9 |
| PlantDoc, 68 ảnh | Ứng viên | 35 | 26 | 16 |
| PlantVillage, 1.431 ảnh | App | 1.416 | 1.371 | 1.368 |
| PlantVillage, 1.431 ảnh | Ứng viên | 1.417 | 10 | 10 |

Bản ONNX khớp nhãn trên 200/200 ảnh so sánh với bộ phân loại trước khi xuất. Đo trên CPU một luồng, p95 là 7,10 ms qua 100 lần suy luận. Kiểm độc lập bằng Engine của model-server và metadata tạm của ứng viên cho nhãn khớp ở cả 67 ảnh PlantDoc mà API nhận. Một ảnh bị chặn bởi giới hạn kích thước hoặc tỉ lệ ảnh. Tập hiệu chỉnh chưa đạt mục tiêu độ tin cậy, hai tập đánh giá đều là dữ liệu đã biết trong dự án, chưa có tập ảnh điện thoại độc lập hoặc ảnh ngoài phạm vi bệnh có nhãn. Mức bao phủ PlantVillage ở ngưỡng phục vụ giảm mạnh. Chưa thay model phục vụ.

Mã và artifact nằm trong ml/experiments/disease20261123. outputs/run-01 chứa candidate.onnx, locked_selection.json, evaluation.json và dự đoán từng ảnh. SHA-256 của ứng viên là 0278b3d699ca08a80438655254d9d45c69ac707f55a609566092a1fbabc3446a.
