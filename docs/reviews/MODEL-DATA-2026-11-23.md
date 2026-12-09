# Dữ liệu bổ sung cho bộ đếm quả và phân loại bệnh

Dữ liệu và danh mục từng ảnh nằm trong `ml/data/raw/expansion-20261123`. Tổng số dòng mô tả số ảnh theo nguồn trước lọc. Các ảnh gần nhau trong video hoặc chụp lại cùng cây vẫn có thể tương quan sau khi lọc. Chưa dùng dữ liệu này để cập nhật trọng số.

| Nguồn | Ảnh | Kết quả kiểm kê |
|---|---:|---|
| [Unified Tomato Detection v1.0.0](https://github.com/ParsaVictor/tomato-ripeness-detection/releases/tag/v1.0.0) | 8.497 | 1.673 ứng viên train, 1.484 dành riêng theo split/holdout, 5.336 có dấu hiệu trùng, 4 ảnh nhãn rỗng chờ xem |
| [Greenhouse tomatoes](https://zenodo.org/records/8429227) | 1.474 | 753 chờ chia theo nguồn chụp, 721 loại khỏi pool mới vì gần/trùng nguồn đã xem |
| [OF-Tomato-BD](https://doi.org/10.5281/zenodo.20176021) | 604 | 2.802 khung quả, 480 ảnh ứng viên train, 122 ảnh giữ riêng theo split gốc, 2 ảnh có dấu hiệu trùng |
| [Tomato Leaf Disease Classification Dataset v2](https://data.mendeley.com/datasets/jttrv2w27r/2) | 2.995 | Đối chiếu SHA-256 từng file. 1.139 ảnh thuộc 5 nhãn trong app, 1.441 ảnh sâu vẽ bùa/thiếu magiê thuộc nhóm ngoài phạm vi, 415 ảnh cách ly sau kiểm trùng và nhãn |
| [Tomato Leaf Disease Detection](https://huggingface.co/datasets/Project-AgML/tomato_leaf_disease_detection) | 689 | 2.278 khung vùng bệnh. Giữ nhãn vùng và split gốc. Không chuyển mã số vùng sang nhãn bệnh toàn ảnh. Có ảnh lặp trong nguồn |
| [Tomato Leaf Disease](https://huggingface.co/datasets/Project-AgML/tomato_leaf_disease) | 11.000 | Tất cả trùng byte hoặc mã ảnh gốc với kho lá đã có. Loại cả bộ khỏi pool ảnh mới |

Bộ quả Unified gộp 6 nguồn với cả ảnh băng chuyền. Bộ Greenhouse có cả ảnh từ nguồn AgRob cũ. Nhãn chung “tomato” chỉ dùng cho đếm. Bản lấy lại của OF-Tomato-BD có mã commit 569155d156c444bcbeb39d716e48027c9d46e771 trên Project-AgML. Metadata nguồn và giấy phép đi kèm các tệp đã tải. SHA-256 của Unified là a2db36336cd2bd6ed298f41756659d75419b1e21409d89583a8f19f62ebdcbd4. MD5 công bố của Greenhouse là 1715d4c84304036275a4b6094f1f7dfa.

Danh mục quả `fruit-archive-index.jsonl` có SHA-256, nguồn, nhãn hoặc vị trí record, split gốc và vai trò từng ảnh. Chạy `ml/tools/index_fruit_expansion.py` với Pillow, PyArrow, kho AgRob và ZIP Kaggle của lần kiểm trước để lập lại. Kiểm tên gốc, hash và dHash ngưỡng 3 là sàng lọc bảo thủ. Bộ ảnh trái cùng cây hoặc video vẫn cần xét theo nhóm khi kiểm ngoài thực địa.

Danh mục lá `bangladesh-leaf-index.jsonl` có mã file gốc, tên nhãn, SHA-256 và pHash. Chạy `ml/tools/index_leaf_expansion.py` bằng môi trường Python của ML để đối chiếu với plan bệnh đã khóa. Năm nhóm ảnh ứng viên gồm 445 cháy lá sớm, 305 lá khỏe, 197 xoăn vàng lá, 100 đốm vi khuẩn và 92 cháy lá muộn. Không tạo tập kiểm độc lập bằng cách chia ngẫu nhiên ảnh cùng đợt thu thập. Kho `ml/data/raw` được Git bỏ qua.
