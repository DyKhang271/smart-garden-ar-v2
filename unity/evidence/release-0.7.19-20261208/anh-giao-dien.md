# Ảnh giao diện đối chiếu · Smart Garden AR 0.7.19

Nguồn chính: `D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2\unity\SmartGardenAR`.

Đây là ảnh render Unity Editor trên PC từ các lượt kiểm đã có kết quả hợp lệ, được sao chép nguyên byte để tester đối chiếu. Không phải ảnh mới chụp từ APK hoặc Honor. Mã bố cục Chi tiết giữ nguyên so với bản đã kiểm 0.7.17; mã Vườn/AR khớp bản sửa QA 0.7.18 đã bàn giao. Bản chốt 0.7.19 chỉ thay metadata phát hành so với nguồn QA. Nguồn ảnh, cấu hình và SHA-256 từng tệp nằm trong [image-provenance.json](image-provenance.json); đối chiếu nguồn và APK xem [README](README.md).

## Chi tiết cây: Làm mới gọn, xem cây và thông số trước Tưới

Dữ liệu cố định: Cà chua ban công; đất 24%; nhiệt độ 31,6°C; ẩm không khí 58%; ánh sáng 8.320 lux; tuổi số đo 5 giây. Ảnh 1080 × 1600, theme sáng, chữ 100%, hai hồ sơ mật độ riêng cho 320 và 360 dp.

| Hồ sơ | Vừa mở màn | Cuộn thấy thứ tự | Cuộn thấy toàn thẻ Tưới |
| --- | --- | --- | --- |
| 320 dp | [Đầu màn](images/detail-320-entry.png) | [Xem cây → số đo → Tưới](images/detail-320-order.png) | [Toàn thẻ](images/detail-320-scrolled.png) |
| 360 dp | [Đầu màn](images/detail-360-entry.png) | [Xem cây → số đo → Tưới](images/detail-360-order.png) | [Toàn thẻ](images/detail-360-scrolled.png) |

![Chi tiết 360 dp vừa mở: làm mới gọn, độ ẩm và nhiệt độ](images/detail-360-entry.png)

![Chi tiết 360 dp sau cuộn: xem cây, thông số, rồi đến Tưới](images/detail-360-order.png)

[Ảnh 320 dp, chữ 130%, chưa xác nhận bơm đã tắt và đã cuộn](images/detail-320-stop-uncertain.png) cho thấy Dừng bơm vẫn ở vùng cố định. Đây là mock; không gửi lệnh tới bơm thật. Phép đo của lượt kiểm bố cục: mặt nhìn Làm mới 30 × 30 dp, vùng chạm 48 × 48 dp; Dừng cố định 296 × 48 dp ở 320 dp và 328 × 48 dp ở 360 dp. Thẻ thường cao 137,04 dp và 137,33 dp tương ứng ở chữ 100%; không suy kích thước dp từ riêng số pixel của ảnh.

## Vườn: chưa tải danh sách khác với máy chủ xác nhận rỗng

Các ảnh 1080 × 1920, cùng fixture chỉ đọc. Khi chưa tải được roster, không hiển thị 00 cây hay hướng dẫn như vườn đã được xác nhận rỗng. Khi GET có xác thực trả 200 và danh sách rỗng, vẫn xác nhận đúng vườn rỗng kể cả dịch vụ health ở trạng thái hạn chế.

| Trạng thái | Theme sáng | Theme tối |
| --- | --- | --- |
| Mất kết nối, chưa có roster hợp lệ | [Ảnh](images/garden-unknown-light.png) | [Ảnh](images/garden-unknown-dark.png) |
| Máy chủ xác nhận danh sách rỗng | [Ảnh](images/garden-confirmed-empty-light.png) | [Ảnh](images/garden-confirmed-empty-dark.png) |

![Vườn khi chưa tải được danh sách](images/garden-unknown-light.png)

![Vườn khi máy chủ xác nhận danh sách rỗng](images/garden-confirmed-empty-light.png)

## AR: lời nhắc theo đúng trạng thái danh sách

- [Chưa tải danh sách: hướng dẫn kiểm tra kết nối](images/ar-unknown-dark.png).
- [Máy chủ xác nhận vườn rỗng: hướng dẫn thêm cây](images/ar-confirmed-empty-dark.png).

Khả năng bốn chậu được giữ trong nguồn và đã kiểm bằng hai ca EasyAR native trên Windows với frame tổng hợp: pot-01–04 và pot-03–06. Các JSON gốc nằm ở `unity/evidence/qa-0718-20261208/roster/play-r2/runtime/self-service/native-four-markers.json` và `native-high-contrast-03-06.json`. Cả hai ghi `camera_started=false` và `physical_tracking_verified=false`. Những ảnh giao diện ở trên không phải bằng chứng đã quét bốn marker bằng camera Honor.

### Ảnh bổ sung trong lượt chốt 0.7.19

Ca chụp mới đạt **1/1** ở 1080 × 1920, D3D12: bốn slot/chậu cùng hiển thị, Cà chua 1 đang chọn và ba lựa chọn pot-02/03/04. Marker pose và chậu là dữ liệu mock trong Unity PC, không dùng camera hoặc gửi lệnh bơm. Nguồn runtime được đối chiếu với nguồn chính; profile test riêng và cấu hình staging đã khôi phục sau ca chụp.

![Bốn chậu trong AR mô phỏng trên Unity PC](ar-overview-pc/runtime/self-service/SIMULATED-ar-four-overview-1080x1920.png)

[Thông số và SHA ảnh](ar-overview-pc.json) · [XML ca chụp mới](ar-overview-pc/PlayMode.xml).
