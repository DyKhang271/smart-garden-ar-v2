# Kết quả huấn luyện với dữ liệu bổ sung

## Đếm quả

YOLO11n được tinh chỉnh 8 epoch trên RTX 3050 với 1.319 ảnh train (118 ảnh âm) và 232 ảnh validation. Chọn checkpoint bằng validation. Tập test có 684 dòng và 676 ảnh khác nhau theo SHA-256 nội dung ảnh đã chuẩn hóa. Tám dòng lặp có nhãn giống nhau và chỉ được tính một lần. Kiểm train/val/test theo mã nhóm chụp và SHA không thấy nhóm trùng trong manifest. Các mã nhóm phụ thuộc metadata nguồn, có ảnh thiếu mã cây. Bộ test không đại diện đầy đủ cho ảnh điện thoại người dùng.

Cả hai mô hình nhận cùng phần giữa ảnh được cắt vuông 512 px, ngưỡng điểm 0,45, ngưỡng NMS 0,45. So khung theo IoU tối thiểu 0,5. Đánh giá riêng bộ hồi quy lịch sử.

| Bộ kiểm | Mô hình | Khớp quả | Nhầm | Sót | Sai số đếm trung bình |
|---|---|---:|---:|---:|---:|
| 676 ảnh, 5.011 quả | App | 2.638 | 217 | 2.373 | 3,41 |
| Cùng bộ | YOLO11n mới | 2.189 | 226 | 2.822 | 4,02 |
| 74 ảnh hồi quy, 151 quả | App | 98 | 27 | 53 | 0,51 |
| Cùng bộ | YOLO11n mới | 122 | 91 | 29 | 1,30 |

Trên 63 ảnh ngoài đồng OF-Tomato-BD có 277 quả, bản app khớp 223 quả và bản mới khớp 145. Trên 53 ảnh âm hồi quy, bản app báo có quả ở 3 ảnh và bản mới ở 4 ảnh. Không đưa ứng viên vào Unity. ONNX một lớp đếm quả có kích thước đầu ra 1 × 5 × 5.376. Số phát hiện khớp PyTorch ở 32/32 ảnh đối chiếu trên CPU. Màu độ chín chưa được huấn luyện trong đầu ra này.

Artifacts trong `ml/experiments/fruit20261123/data/training-nov26` gồm `fit/weights/best.pt`, `fit/weights/best.onnx`, `baseline-audit.json`, `candidate-audit.json`, `onnx-parity.json`, `outdoor-example.png`. Manifest trong `data/expanded-01/split.json` của cùng thí nghiệm.

## Nhận diện bệnh

Bộ phân loại bổ sung học từ đặc trưng MobileNetV3 trên 8.272 ảnh, gồm 1.139 ảnh mới ở Bangladesh. Tách 1.522 ảnh chọn cấu hình (92 PlantDoc, 1.430 PlantVillage), 92 ảnh hiệu chỉnh riêng, 1.499 ảnh test lịch sử. Dữ liệu Bangladesh mới có nhãn phù hợp chỉ vào train để tránh chia ảnh cùng đợt chụp giữa train và test. 1.441 ảnh khác bệnh dùng để kiểm tra phản ứng ngoài phạm vi, cùng nguồn với ảnh huấn luyện. Tập Nazirpur bổ sung chỉ dùng sau khi khóa model; 434 ảnh thuộc 3 nhãn phù hợp, 18 ảnh trùng/gần trùng bị loại. [Nguồn Nazirpur v1, CC BY 4.0](https://data.mendeley.com/datasets/74zvtzx9pr/1)

| Bộ kiểm | Top-1 đúng bản app | Top-1 đúng ứng viên | Đúng trong số được ứng viên chấp nhận ở ngưỡng 0,6 |
|---|---:|---:|---:|
| PlantVillage | 1.416/1.431 | 1.416/1.431 | 1.368/1.371 |
| PlantDoc lịch sử | 24/68 | 37/68 | 10/13 |
| Nazirpur khác nguồn | 16/434 | 102/434 | 14/50 |

Trong nhóm sâu vẽ bùa/thiếu magiê, bản app trả nhãn trong phạm vi với điểm từ 0,6 cho 654/1.441 ảnh, ứng viên cho 239/1.441 ảnh. Ở Nazirpur ứng viên vẫn sai 36/50 lần vượt ngưỡng. Chưa thay model chẩn đoán trong app. Bản ONNX khớp nhãn 200/200 ảnh so với trước xuất. Thời gian suy luận CPU p95 7,45 ms trên máy thử.

Artifacts trong `ml/experiments/disease20261123/outputs/expanded-01` gồm `candidate.onnx`, `split.json`, `locked-selection.json`, `result.json`, `nazirpur-split.json` và `nazirpur-result.json`. Hai thư mục artifacts lưu cục bộ. Chưa build APK hay kiểm hiệu năng trên điện thoại.
