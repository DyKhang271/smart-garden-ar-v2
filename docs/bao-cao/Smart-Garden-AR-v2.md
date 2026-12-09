# Smart Garden AR v2

Báo cáo kỹ thuật về giám sát và chăm sóc cây cà chua bằng IoT, thực tế tăng cường và xử lý ảnh

Bản phát hành 0.7.19 (26) · Ngày lập báo cáo 09/12/2026

## 1. Bài toán và phạm vi

Khi đứng trước một chậu cà chua, người chăm cần trả lời ba câu hỏi: đây là cây nào, số đo gần nhất có đáng tin không và thao tác sắp thực hiện sẽ tác động đến chậu nào? Nếu ứng dụng chỉ hiện một biểu đồ chung, một kết quả nhận bệnh hay một nút tưới, người dùng vẫn có thể chọn nhầm cây. Smart Garden AR gắn hồ sơ cây với mã ảnh trên chậu. Camera nhận mã, ứng dụng tìm đúng hồ sơ và đặt mô hình cây minh họa tại vị trí mã. [1, 2]

**Mục tiêu.** Theo dõi nhiệt độ, độ ẩm không khí, độ ẩm đất và ánh sáng; lưu lịch sử theo cây; cảnh báo điều kiện bất lợi; cho phép tưới có xác nhận. Ảnh chụp cung cấp ba chức năng riêng: gợi ý bệnh, đếm quả nhìn thấy và cá nhân hóa lá trên cây 3D. [2–6]

**Phạm vi.** Ứng dụng Android phục vụ một vườn dùng chung, định danh các cây cà chua riêng lẻ. Người có khóa truy cập hợp lệ dùng được các chức năng được backend cung cấp. Thiết bị đo có thể ghép hoặc gỡ khỏi cây. Cây chưa ghép vẫn có hồ sơ và mã nhận diện. [2]

**Kịch bản xuyên suốt.** Người dùng mở Vườn, chọn một cây, xem độ ẩm đất và tuổi số đo. Tại chậu, người dùng quét mã rồi chọn chụp lá để chẩn đoán hoặc chụp chùm quả để đếm. Nếu muốn tưới, người dùng chọn thời lượng và xác nhận. Ứng dụng bám theo ID cây đã chọn trong suốt thao tác, kể cả khi một mã khác lọt vào khung hình. [2, 5, 6]

**Căn cứ.** Báo cáo mô tả nguồn gắn tag v0.7.19 và sử dụng kết quả đã lưu. Các số liệu đánh giá bên dưới ghi riêng nguồn dữ liệu, môi trường thực hiện và giới hạn khi áp dụng ngoài vườn.

## 2. Kiến trúc và đường đi của dữ liệu

| Thành phần | Trách nhiệm | Trao đổi với thành phần khác |
| --- | --- | --- |
| ESP32 và cảm biến | Đọc cảm biến, đóng dấu thời gian, điều khiển đầu ra bơm và phản hồi trạng thái | Gửi telemetry và ACK, nhận lệnh qua MQTT |
| Mosquitto | Chuyển bản tin giữa thiết bị và backend theo topic của từng thiết bị | MQTT giữa ESP32, bộ mô phỏng và backend |
| Backend FastAPI | Ghép thiết bị với cây, quản lý hồ sơ, lưu số đo, tính sức khỏe, cảnh báo và kiểm điều kiện tưới | REST/WebSocket cho app, MQTT cho thiết bị, HTTP nội bộ cho model |
| PostgreSQL/TimescaleDB | Lưu hồ sơ, chuỗi số đo theo thời gian, cảnh báo, lệnh bơm và kết quả chẩn đoán | Backend thực hiện đọc và ghi |
| Dịch vụ model | Nạp ONNX bệnh lá và suy luận trên CPU | Backend gửi ảnh đến `/predict` |
| Unity Android | Hiển thị vườn, đồ thị, cây 3D và AR; xử lý đếm quả, ảnh lá ngay trên máy | REST tải dữ liệu ban đầu và lịch sử; WebSocket cập nhật khi có sự kiện |

**Một mẫu cảm biến đi đến màn hình như thế nào?** ESP32 gửi bản tin đến `sg/v1/devices/{device_id}/telemetry`. Backend tra thiết bị đang ghép với cây nào, lưu số đo rồi cập nhật trạng thái và phát sự kiện. App nhận sự kiện và vẽ lại đúng thẻ cây. Khi mở lại hoặc kết nối phục hồi, app lấy lại danh sách từ API. Thời điểm nhận bản tin và thời điểm đo được lưu với ý nghĩa riêng để tránh gán dữ liệu cũ cho cây mới ghép. [2, 3, 7]

**Chiều điều khiển đi ngược lại.** App yêu cầu tưới qua backend. Backend kiểm cây, thiết bị và trạng thái, ghi lệnh rồi gửi qua topic `sg/v1/devices/{device_id}/cmd/pump`. Thiết bị phản hồi qua `/cmd/pump/ack`. Mã lệnh liên kết phản hồi với yêu cầu ban đầu; thông báo HTTP nhận lệnh và phản hồi bơm đã hoàn tất là hai mốc riêng. [3]

## 3. Các bước xây dựng hệ thống

1. **Chốt đơn vị quản lý và hợp đồng dữ liệu.** Tách ID cây, ID thiết bị và ID marker. Định nghĩa JSON Schema cho số đo, trạng thái, cảnh báo, lệnh bơm và chẩn đoán. Các ví dụ hợp lệ và sai định dạng giúp bên viết firmware, API và app thống nhất cách diễn giải giá trị thiếu, lỗi và thời gian. [2, 3]
2. **Xây lớp thiết bị và bộ mô phỏng.** Firmware PlatformIO lấy mẫu theo chu kỳ mặc định 10 giây. Thiết kế dùng ngõ ADC1 GPIO34 cho cảm biến đất, bus I²C cho SHT31 và BH1750, GPIO26 cho tín hiệu điều khiển bơm. Cấu hình thử được ghi nhận với DHT11 trên GPIO4 có thể thiếu số đo đất và ánh sáng. Bộ mô phỏng phát bản tin cùng hợp đồng để phát triển giao diện khi chưa đủ phần cứng. [3, 7]
3. **Tạo dịch vụ và kho dữ liệu.** Docker Compose ghép broker, database, API và model-server. Schema lưu quan hệ giữa cây và thiết bị, số đo theo thời gian và các lần thao tác. Các migration bổ sung chức năng tự quản lý cây, thời điểm backend nhận số đo và thông tin ghép thiết bị của lệnh bơm. Khi xóa hồ sơ, hệ thống lưu trạng thái đã lưu trữ để giữ lịch sử. [1–3]
4. **Làm ứng dụng Unity và AR.** Xây ba scene Bootstrap, Main, AR. Bootstrap đọc cấu hình, chọn Live hoặc dữ liệu mẫu. Main xử lý danh sách và chi tiết. AR đăng ký mã cây đã đồng bộ với EasyAR, tạo mô hình khi nhận diện mã và ràng buộc bảng điều khiển với đúng cây. [1, 2]
5. **Tích hợp ba luồng ảnh.** Tách lời gọi server phục vụ bệnh lá khỏi xử lý quả và tách nền trên điện thoại. Mỗi luồng giữ ID cây trong khi chụp, xử lý, xem trước và lưu. Người dùng duyệt lại dấu quả và viền lá trước khi ghi dữ liệu cục bộ. [4–6]
6. **Hoàn thiện giao diện và phát hành.** Thu gọn thẻ tưới, đặt sau phần xem cây và thông số; tách rõ chưa tải được vườn với vườn rỗng. Chốt package, phiên bản, hash APK, tài nguyên Git LFS và hướng dẫn khởi tạo để có thể lấy lại đúng bản trên máy khác. [1, 2, 8]

## 4. Chức năng và quy tắc giao diện

| Chức năng | Người dùng thao tác | Kết quả và tình huống đặc biệt |
| --- | --- | --- |
| Danh sách và bản đồ vườn | Mở Vườn, chọn cây, thêm cây hoặc sửa tên/vị trí | Có thể quản lý nhiều hồ sơ. Chỉ hiển thị vườn rỗng khi backend xác nhận danh sách rỗng. Khi mất mạng, dùng dữ liệu đã đồng bộ của đúng cấu hình nếu có. |
| Mã chậu và thiết bị | Tải marker PNG/PDF, in theo kích thước 80 × 80 mm, ghép thiết bị khả dụng | Marker xác định hồ sơ; khóa API được quản lý riêng. Xóa cây hoặc đổi ghép bị chặn nếu trạng thái bơm chưa an toàn. |
| Chi tiết và lịch sử | Chọn cây, cuộn xem số đo, sức khỏe, biểu đồ và cảnh báo | Phần xem 3D và hàng độ ẩm không khí/ánh sáng nằm trên thẻ Tưới. Dữ liệu thiếu có trạng thái riêng. |
| Tưới thủ công | Chọn thời lượng, xác nhận, theo dõi kết quả hoặc bấm Dừng | Có giới hạn thời gian và thời gian nghỉ. Khi chưa xác nhận đã tắt, đường Dừng vẫn dễ tiếp cận. |
| Quét nhiều chậu | Đưa các mã đã đồng bộ vào camera, chọn một chậu để xem hoặc chụp | Tối đa bốn chậu trong một khung. Số cây đăng ký trong vườn có thể nhiều hơn. Chụp ảnh và lệnh bơm thuộc cây đang chọn. |
| Cài đặt | Chọn giao diện sáng/tối, dùng dữ liệu mẫu hoặc nhập URL và khóa để dùng Live | Nút kiểm kết nối phân biệt máy chủ có phản hồi với khóa được phép đọc danh sách cây. |

![Chi tiết cây sau khi cuộn, bản đối chiếu 360 dp](../../unity/evidence/release-0.7.19-20261208/images/detail-360-order.png)

*Hình 1. Ảnh Unity Editor dùng đối chiếu bản phát hành. Thẻ tưới nằm dưới phần xem cây và hai ô thông số. Số đo trên ảnh là dữ liệu kiểm giao diện. [8]*

## 5. Model nhận bệnh lá cà chua

**Đầu vào và vị trí chạy.** Người dùng chọn chậu rồi chụp một lá rõ nét. Backend nhận JPEG/PNG qua API chẩn đoán, kiểm tra ảnh và gửi byte ảnh gốc đến `/predict`. Dịch vụ model dùng ONNX Runtime trên CPU. Tên phiên bản phục vụ mặc định là `mnv3s-a4-v1-20261204`, kiến trúc MobileNetV3-Small bản A. Bản MobileNetV3-Large mười nhãn trong kho phục vụ đối chiếu lịch sử; Compose chọn bộ bốn nhãn theo mặc định. [4]

**Tiền xử lý.** Dịch vụ xoay ảnh theo EXIF, chuyển RGB và đổi kích thước trực tiếp thành 224 × 224 pixel. Ba kênh được đưa về thang 0–1 rồi chuẩn hóa theo trung bình (0,485; 0,456; 0,406) và độ lệch chuẩn (0,229; 0,224; 0,225). Tensor được sắp theo thứ tự lô–kênh–cao–rộng. Dùng đúng phép đổi kích thước quan trọng vì phiên bản cũ có quy trình cắt giữa ảnh khác. [4]

**Suy luận và hiển thị.** Mạng xuất bốn logit cho đốm vi khuẩn, cháy lá sớm, mốc sương và lá khỏe. Hệ thống chia logit cho nhiệt độ hiệu chỉnh khoảng 1,36978, áp dụng softmax rồi chọn điểm cao nhất. Nếu điểm dưới 0,60, backend đánh dấu `uncertain=true` và ẩn lời khuyên. “Chưa chắc chắn” là trạng thái quyết định sau suy luận. Kết quả có phiên bản model, điểm, thời gian và cây tương ứng; người dùng có thể xem lại lịch sử. [4]

**Ý nghĩa của ngưỡng.** Model chỉ học cách phân biệt bốn nhãn đã định. Khi nhận ảnh ngoài phạm vi, một nhãn vẫn có thể có điểm cao. Hai ảnh ô màu trong hồ sơ QA đã nhận nhãn lá khỏe (0,6938) và đốm vi khuẩn (0,6744); cả hai được backend chấp nhận ở ngưỡng hiện hành. Ảnh thứ hai còn kích hoạt giới hạn điểm sức khỏe của cây thử. Điểm model vì thế phải được đọc cùng chất lượng ảnh và phạm vi bộ nhãn. [9]

**Đánh đổi đã đo.** Trên 471 ảnh thuộc bốn lớp và 602 ảnh ngoài lớp khớp dữ liệu tham chiếu, tăng ngưỡng từ 0,60 lên 0,70 làm số ảnh ngoài lớp được nhận giảm từ 301 xuống 207. Đổi lại, số ảnh trong phạm vi bị từ chối tăng từ 123 lên 189. Một ảnh ngoài lớp lỗi giải mã. Nhóm giữ ngưỡng 0,60 trong bản 0.7.19 và ghi nhận nhu cầu đánh giá bước nhận biết ảnh ngoài phạm vi. [9]

## 6. Model đếm quả trong một ảnh

**Bài toán phát hiện vật thể.** Một cây có thể mang nhiều quả trong cùng khung hình. Bộ đếm cần xác định từng vị trí để người dùng kiểm lại. App gọi `TomatoTree.onnx` trên điện thoại bằng Unity Inference Engine. Tệp `LaboroTomato.onnx` được giữ cho phép so sánh hồi quy. Luồng mặc định gọi TomatoTree. [5]

**Từ ảnh đến dấu quả.** App lấy ảnh chụp của cây đã chọn, giữ tỷ lệ và thêm vùng đệm để tạo tensor RGB 1 × 3 × 640 × 640. Giá trị đệm là 114/255. Model xuất tensor 1 × 5 × 8.400: mỗi ứng viên gồm tọa độ tâm, rộng, cao và điểm cà chua. App giữ điểm lớn hơn 0,425, loại hộp trùng bằng NMS với ngưỡng IoU 0,70 và đưa hộp còn lại về hệ tọa độ ảnh. Khi thiết bị hỗ trợ, app ưu tiên GPU; nếu GPU không khả dụng, app có đường xử lý CPU. Model chạy khi người dùng chụp một ảnh, nhờ đó phần camera AR vẫn có một tác vụ riêng. [5]

**Từ dấu quả đến dữ liệu cây.** Người dùng xem dấu trên ảnh, thêm quả bị sót, bỏ dấu nhầm hoặc chỉnh nhóm màu. Màu là đề xuất dựa trên pixel vùng tâm hộp. Khi xác nhận, app lưu một lần đếm cho cây, kèm ảnh, vị trí và thông tin model. Chụp góc thứ hai rồi xác nhận sẽ thay lần đếm trước. Quả bị lá che hoàn toàn không có bằng chứng để đếm; vị trí quả trên cây 3D là bố trí minh họa. Một ảnh được xác nhận có 0 quả khác với cây chưa từng được đếm. [5]

| Số liệu đã có | Kết quả | Cách diễn giải |
| --- | --- | --- |
| Bộ 135 ảnh trong bàn giao huấn luyện | Sai số tuyệt đối trung bình 0,59 quả/ảnh; 60,7% ảnh đúng số; 87,4% lệch tối đa một quả | Số liệu do bên huấn luyện báo cáo trên bộ Kaggle |
| Bộ phát triển nội bộ gồm 40 ảnh | 6 ảnh có quả chứa 20 quả: khớp 12, sót 8, có 3 dấu thừa trên các ảnh này | Tỷ lệ tìm được quả là 60%; sai số đếm trung bình riêng 6 ảnh là 1,17 quả/ảnh |
| 34 ảnh nội bộ còn lại | Một ảnh trong 20 ảnh chỉ có lá báo có quả; 14 ảnh nền không có báo nhầm | Mẫu nhỏ, chưa đại diện cho điều kiện chụp ngoài vườn |

Sai số đếm và độ đúng vị trí trả lời hai câu hỏi khác nhau. Ví dụ, nếu sót một quả thật nhưng đánh dấu nhầm một chiếc lá thì tổng số vẫn đúng, còn người dùng thấy hai vị trí sai. Vì vậy giao diện giữ ảnh và dấu để có thể sửa trước khi lưu. [5]

## 7. Cá nhân hóa cây 3D bằng ảnh lá và AR

**Tách phiến lá.** Người dùng chọn Ảnh lá, đặt một lá nguyên vẹn trên nền trơn, cuống hướng xuống rồi chụp. Thuật toán ước lượng màu nền từ viền ảnh, tìm vùng có màu hoặc độ sáng khác nền và chọn thành phần liên thông phù hợp. Nó kiểm diện tích, tỷ lệ và khoảng cách tới mép ảnh trước khi tạo ảnh có kênh trong suốt. Cách này giữ được cả lá nâu khi tương phản nền đủ tốt; bóng đổ có màu hoặc vùng bệnh nhạt gần màu giấy vẫn dễ gây sai. [6]

**Hiệu chỉnh và dựng hình.** Người dùng kiểm viền, có thể chọn viền thủ công hoặc khôi phục vùng nhạt bên trong rồi hoàn tác. Khi xác nhận, app lưu PNG theo ID cây trong bộ nhớ ứng dụng. Unity dùng hình lá làm bề mặt cho các phiến lá trên khung thân, cành và chậu 3D có sẵn; mặt sau cũng dùng ảnh nguồn. Xóa ảnh lá trả cây về hình mặc định. Một ảnh đơn chỉ cung cấp màu và dáng lá nhìn thấy; chiều cao thật, mặt sau thật và vị trí từng cành không được đo. Đây là xử lý ảnh và dựng hình, không có model ONNX thứ ba học cách tái dựng toàn cây. [6]

**Neo cây trong camera.** EasyAR so khớp hình mã chậu với các ảnh đích đã đăng ký. Khi nhận mã, app tìm quan hệ `marker_id` – `plant_id`, tạo mô hình và hiện thanh chọn cây. Bốn mã có thể xuất hiện đồng thời. Khi một mã ra khỏi khung, app quản lý riêng trạng thái nhận diện và chủ sở hữu của phiên chụp hoặc lệnh Dừng. Nhờ vậy kết quả đến muộn không ghi sang cây vừa xuất hiện. Khả năng bắt đủ bốn mã phụ thuộc kích thước trong ảnh, góc nhìn và chuyển động. Hồ sơ đã xác minh bốn ID trong cùng kết quả EasyAR trên PC với khung hình tổng hợp. [2, 8]

**Ba ý nghĩa cần phân biệt khi thuyết trình.** Bệnh lá là dự đoán cho một ảnh gửi tới server. Số quả là kết quả phát hiện trên một ảnh mà người dùng có thể chỉnh. Hình cây 3D là cách thể hiện hồ sơ cây, ảnh lá và lần đếm quả đã xác nhận. Một thay đổi ở hình minh họa không phải kết luận rằng cây vừa bị bệnh hoặc đã tăng trưởng. [4–6]

## 8. Chỉ số sức khỏe, cảnh báo và tưới

**Chỉ số sức khỏe.** Backend tính điểm từ ba thành phần theo hồ sơ cà chua. Đất trong khoảng 40–70% có trọng số 0,5; nhiệt độ 18–30 °C có trọng số 0,3; ánh sáng 5.000–50.000 lux có trọng số 0,2. Trong dải mục tiêu, điểm thành phần bằng 1. Ngoài dải, điểm giảm tuyến tính về 0 với biên tương ứng 20 điểm phần trăm, 8 °C và 4.000 lux. Ánh sáng chỉ tính từ 06:00 đến trước 18:00 theo giờ Việt Nam. Các thành phần thiếu bị bỏ và trọng số còn lại được chuẩn hóa. Thiết bị ngoại tuyến hoặc không có thành phần hợp lệ cho trạng thái chưa biết. [3, 10]

**Ví dụ tính.** Ban ngày, đất 30%, nhiệt độ 25 °C và ánh sáng 10.000 lux cho ba điểm 0,5; 1; 1. Điểm tổng là 0,5 × 0,5 + 0,3 × 1 + 0,2 × 1 = 0,75, tương ứng 75/100. Nếu có chẩn đoán bệnh được chấp nhận trong 24 giờ qua, backend giới hạn điểm ở 0,60. Điểm sức khỏe là quy tắc tổng hợp của ứng dụng; độ ẩm không khí dùng trong cảnh báo riêng. [10]

**Cảnh báo và điều khiển.** Backend có luật cho đất khô/ướt, nóng, nóng ban đêm, lạnh, ẩm cao, khí khô, thiếu sáng, rủi ro mốc sương và mất liên lạc. Ví dụ, ba mẫu đất dưới 30% kích hoạt cảnh báo khô, khi vượt 40% mới đóng cảnh báo. Hai ngưỡng giúp tránh bật/tắt liên tục khi số đo dao động. Cảnh báo nguy cơ bệnh do môi trường và kết quả phân loại ảnh lá là hai nguồn thông tin độc lập. [3, 10]

**Bơm.** Khi người dùng xác nhận tưới, backend kiểm trạng thái lệnh, thiết bị, thời gian nghỉ và quan hệ ghép trước khi gửi MQTT. Firmware giới hạn thời gian bật tối đa 30 giây và thời gian nghỉ 60 giây. Lệnh Dừng có đường xử lý riêng. Mất phản hồi được biểu diễn là chưa xác nhận để giao diện vẫn cho người dùng tìm thấy nút Dừng. Theo cấu hình mặc định, tự bật tưới bị tắt; tự dừng khi bơm đang chạy và đất đạt ít nhất 75% được bật. Những con số này mô tả cài đặt phần mềm của dự án. [3, 10]

## 9. Triển khai từ một máy mới

1. **Lấy đúng phiên bản.** Cài Git, Git LFS và Python 3.12. Dùng tài khoản có quyền truy cập repo riêng. Tag `v0.7.19` cố định mã đối chiếu; `git lfs pull` tải nội dung model và tài nguyên lớn. [1]

```powershell
git lfs install
git clone --branch v0.7.19 https://github.com/DyKhang271/smart-garden-ar-v2.git
cd smart-garden-ar-v2
git lfs pull
python scripts/transfer/verify_checkout.py
```

2. **Khởi tạo máy chủ.** Mở Docker Desktop ở chế độ Linux containers. Với cơ sở dữ liệu mới, chạy các lệnh bên dưới từ gốc repo. Tệp `infra/.env` được tạo với thông tin đăng nhập riêng. Dữ liệu cây và ảnh hiện có chỉ có thể mang sang nếu phục hồi bản sao lưu đúng bộ. [1]

```powershell
python infra/manage.py init
python infra/manage.py passwd
python infra/manage.py up
python infra/manage.py ps
```

3. **Chạy trên điện thoại.** Tải APK đã ký ở GitHub Release v0.7.19. Bản có package `com.smartgarden.ar.v2`, `versionCode=26`. Cập nhật cùng chữ ký bằng `adb install -r` giữ thư mục dữ liệu ứng dụng. Trong Live, điền URL của máy mới và khóa API của môi trường đó. Cổng mẫu là 8000; cấu hình có thể chọn 8002. Khi thử qua Wi-Fi, điện thoại phải truy cập được địa chỉ LAN và cổng API. [1]
4. **Mở nguồn Unity để phát triển.** Dùng Unity 6000.6.0f1 với Android Build Support, SDK/NDK và OpenJDK. Khôi phục SDK EasyAR 4003.2.0 vào `unity/SmartGardenAR/Packages/com.easyar.sense/` và license tương thích vào thư mục `resources/private/` nằm cạnh repo. Mở project rồi chọn **SmartGarden → Build Current Android Release**. Để cài đúng từng byte bản đã phát hành, dùng APK tải ở Release. [1]

## 10. Kết quả, giới hạn và hướng phát triển

**Kết quả đã ghi nhận.** Hồ sơ phát hành ghi 187/187 EditMode, 122/122 ca PlayMode duy nhất và một ca chụp mới minh họa AR bốn chậu trên PC. Các bộ QA trước đó được dùng lại sau khi đối chiếu mã runtime. Lượt kiểm bản clone từ GitHub ghi Git LFS đầy đủ, 36 bài model-server đạt, 244 bài backend đã chọn đạt và 6 bài không thuộc lượt chạy. Docker với database riêng trả trạng thái khỏe, MQTT kết nối và API trả hai cây mẫu. Các số này đo hành vi phần mềm trong điều kiện nêu trên. Độ đúng chẩn đoán và đếm quả được trình bày riêng tại mục 5–6. [1, 8]

**Giới hạn nghiệm thu.** Bố cục Chi tiết có ảnh đối chiếu Unity Editor ở 320 và 360 dp. Hồ sơ được dùng cho báo cáo chưa có cặp ảnh đầu màn và sau cuộn từ chính APK 0.7.19 trên Honor. Quét bốn mã Camera Honor, độ trễ khi thao tác trên điện thoại và vận hành bơm vật lý vẫn cần bằng chứng riêng. Việc backend chấp nhận lệnh chưa đủ chứng minh nước đã chảy; kết quả mock không thay thế quan sát phần cứng. [8]

**Ưu tiên cải thiện.** Với bệnh lá, cần bộ ảnh độc lập chụp bằng điện thoại, có lá thuộc bốn lớp, bệnh ngoài nhãn và ảnh không có lá; đánh giá đồng thời ảnh sai được nhận và lá thật bị từ chối. Với đếm quả, cần tăng ảnh quả xanh, tán dày và khu vực che khuất, chấm cả sai số số lượng lẫn vị trí. Với ảnh lá 3D, nên đánh giá viền, vùng bệnh nhạt và bóng đổ cạnh ảnh gốc. Cả ba hướng đều có thể đo lại theo cùng mẫu trước khi quyết định thay thuật toán. [4–6, 9]

**Kết luận.** Điểm mạnh của Smart Garden AR là liên kết ba loại bằng chứng với đúng cây: số đo theo thời gian, ảnh do người dùng chụp và mã vật lý ở chậu. Sự phân tách giữa dữ liệu đo, dự đoán và hình minh họa cho phép người chăm hiểu mình đang quan sát điều gì và khi nào cần kiểm tra lại tại vườn.

## Tài liệu và bằng chứng đối chiếu

[1] [Mã nguồn, hướng dẫn chuyển máy và phát hành v0.7.19](https://github.com/DyKhang271/smart-garden-ar-v2/tree/v0.7.19). APK đã ký nằm trong mục Releases của cùng repo.

[2] [Quản lý cây, marker và ràng buộc thiết bị, ADR-008](../../docs/decisions/ADR-008-self-service-plants.md). Mã AR nằm tại `unity/SmartGardenAR/Assets/_Project/Scripts/AR/`.

[3] [Hợp đồng API, MQTT, WebSocket và quy tắc lệnh](../../docs/contracts/README.md). Schema dữ liệu và ví dụ đi kèm trong `docs/contracts/`.

[4] [Dịch vụ chẩn đoán và model mặc định](../../model-server/README.md). Metadata, chuẩn hóa đầu vào và model ONNX nằm trong `ml/artifacts/disease-mobile-a/`. Quyết định lưu và gắn cờ ở `backend/app/diagnosis_service.py`.

[5] [Đếm quả trong một ảnh, ADR-007](../../docs/decisions/ADR-007-visible-fruit-photo-count.md). Tham số, nguồn trọng số và kết quả bàn giao 135 ảnh nằm trong `unity/SmartGardenAR/Assets/_Project/Resources/FruitDetector/tomato-tree-provenance.json`.

[6] [Dựng cây minh họa từ ảnh lá, ADR-006](../../docs/decisions/ADR-006-local-leaf-photo-plant.md). Mã tách nền, sửa ảnh và áp bề mặt nằm trong `unity/SmartGardenAR/Assets/_Project/Scripts/Twin/`.

[7] [Cấu hình và giới hạn phần cứng ESP32](../../firmware/WIRING.md). `firmware/CALIBRATION.md` mô tả hiệu chuẩn đất. Các giá trị ADC khô/ướt ban đầu là tham số ví dụ.

[8] [Ảnh đối chiếu bản Android 0.7.19](../../unity/evidence/release-0.7.19-20261208/anh-giao-dien.md). Bản ghi APK là `unity/evidence/release-0.7.19-20261208/apk-promotion.json`. Biên bản chi tiết các lượt QA ở workspace bàn giao.

[9] [Bảng ngưỡng bệnh lá dùng trong báo cáo](benh-la-so-lieu.md). Trích kết quả từ biên bản nội bộ `docs/reviews/evidence/qa-0718-20261208/disease-decision.md` và hồ sơ HTTP đi kèm.

[10] [Quy tắc điểm sức khỏe](../../backend/app/health_index.py) và [cảnh báo, tự tưới, tự dừng, ADR-005](../../docs/decisions/ADR-005-environmental-alerts-auto-actions.md).
