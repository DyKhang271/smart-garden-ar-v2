# Dữ liệu Task05

Script tải public, không dùng tài khoản hoặc dịch vụ trả phí. Chỉ dùng ảnh cà chua màu gốc, không dùng dataset đã augmentation.

|Dataset|Nguồn pinned|Giấy phép upstream|Ảnh raw cà chua|
|---|---|---|---|
|PlantVillage color|[Hugging Face của tác giả](https://huggingface.co/datasets/mohanty/PlantVillage/tree/9e97599868962bd0079b8db4b7f1efa9185fa1e7), data.zip|CC-BY-SA-3.0 theo dataset card|18160|
|PlantDoc classification|[Repo tác giả](https://github.com/pratikkayal/PlantDoc-Dataset/tree/5467f6012d78d1c446145d5f582da6096f852ae8)|CC-BY-4.0 theo LICENSE.txt; ảnh thu thập internet cần kiểm quyền ảnh trước khi phân phối public|746|

PV archive SHA256 `fba30c6a7965e49be94b47a62f8aff6cfb1c35c27f475f22092b56db41745e84`.
Metadata nhóm lá từ [leaf-map.json](https://github.com/spMohanty/PlantVillage-Dataset/blob/7f7ecc7e1eaca78107e3affe7cb5abd9427e139a/leaf_grouping/leaf-map.json); chuẩn hóa tên theo loader upstream: bỏ UUID prefix, suffix mask/copy/extension, lowercase. Nhóm cùng leaf_id gộp trước split; không gộp mọi ảnh thiếu metadata thành cùng một nhóm.

Manifest `artifacts/plantdoc_files.json` giữ path nguồn, path lưu an toàn (SHA256 toàn bộ path), Git blob SHA1 và file SHA256. Tên có query/ký tự cấm Windows không bị bỏ, không gây collision khi strip query. Membership train/test gốc giữ nguyên sau loại trùng. Cache hỏng được tải lại, blob hỏng sau retry làm dừng pipeline.

Dedup pHash64 Hamming≤4 toàn cục trước split và gộp cùng PV leaf_id; nhóm xung đột nhãn bị quarantine. Trong nhóm có PlantDoc-test, chỉ giữ đại diện test và bỏ bản train trùng. Mọi ảnh loại ghi trong `data/splits/removed.json`. PV sau dedup chia stratified70/15/15seed42. PlantDoc giữ membership gốc; không chia lại và không đưa test vào train.

PlantDoc không có target_spot. Có lớp chỉ xuất hiện train; metric macro-F1 test chỉ tính các lớp có true support. Sai sang lớp không support vẫn là lỗi; không renormalize softmax theo tập nhãn nhỏ hơn.

Không có ảnh field tự chụp của nhóm, không claim accuracy thực địa. Citation: Mohanty, Hughes & Salathé (2016), DOI10.3389/fpls.2016.01419; Singh et al., [PlantDoc](https://arxiv.org/abs/1911.10317), CODS-COMAD2020.
