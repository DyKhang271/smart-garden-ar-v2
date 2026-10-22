# Marker pot-01 / pot-02

Hai marker 1024 × 1024 được sinh bằng `tools/generate_markers.py`, dùng họa tiết nhiều màu có độ tương phản cao và bố cục khác nhau. Ảnh runtime được lưu trong `SmartGardenAR/Assets/_Project/Resources/Markers/`; EasyAR đăng ký kích thước vật lý 0,08 m và tên target trùng `marker_id`.

In mỗi ảnh ở kích thước vuông **8 cm × 8 cm**, trên giấy mờ, không cán bóng. Trong hộp in, tắt “fit to page” và giữ đúng kích thước thật. Dán phẳng trên que cắm hoặc mặt trước chậu; tránh nếp gấp và vùng phản sáng.

EasyAR không dùng `arcoreimg`; phép đo tracking ở Honor cần được ghi trong handoff với marker, khoảng cách, ánh sáng và tỷ lệ nhận diện thực đã quan sát. Không coi ảnh PNG hoặc kết quả build là nghiệm thu nhận diện ngoài đời.

Sinh lại từ thư mục repo: `python unity/tools/generate_markers.py`. Script dùng seed cố định; không cần dịch vụ ngoài. Unity import marker ở dạng readable, không mipmap và không nén để EasyAR tạo target từ Texture2D. Hai target dùng image tracking đồng thời tối đa 2; không dùng plane detection, AR Foundation hoặc ARCore.

SHA-256 của PNG đã kiểm tra 1024 × 1024:

- pot-01: `a8d6de355f6059c7a5de51e0211556b2bbe111a1b082facc42bd5cea3d229338`
- pot-02: `1960f55c9a5059b586f2c5dd8e5c29d7ffa6a9454ba11a27f1806ac31ab796db`

PNG có metadata 325,12 DPI (12.800 pixel/mét), tương ứng cạnh 8 cm khi in đúng tỷ lệ. Vẫn kiểm tra thước đo và đặt rõ chiều rộng/cao 8 cm trong hộp in vì phần mềm in có thể bỏ qua metadata.

Chưa có kết quả nhận diện thực ở 30–80 cm, góc nghiêng, độ ổn định hoặc 10 lần đo thời gian. Cũng chưa có điểm chất lượng từ công cụ EasyAR. Mốc khởi đầu cho nghiệm thu là ánh sáng phòng đều, marker phẳng và toàn bộ ảnh nằm trong khung hình; đây là điều kiện dự kiến, chưa phải số liệu đã đo.
