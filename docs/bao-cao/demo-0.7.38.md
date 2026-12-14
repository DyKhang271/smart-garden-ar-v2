# Smart Garden AR 0.7.38 · Hướng dẫn demo và minh chứng

Bản Android 45 · Chế độ Firebase · [Mã nguồn v0.7.38](https://github.com/DyKhang271/smart-garden-ar-v2/tree/v0.7.38)

## Mở đầu khi chiếu slide

> Thưa thầy, em xin trình bày Smart Garden AR qua một chậu cà chua. Khi đứng cạnh chậu, em quét mã để xem đúng cây và chụp lá. Khi ở xa, em vẫn xem được số đo và gửi lệnh tưới. ESP32 phụ trách đo và điều khiển, Firebase đồng bộ dữ liệu, còn điện thoại chạy AI và hiển thị cây 3D.

Bản 0.7.38 dùng Firebase trực tiếp. Sơ đồ FastAPI, MQTT và Docker trong báo cáo 0.7.19 mô tả phương án máy chủ riêng. Xem [hướng dẫn cài đặt](../../README.md) trước khi thử.

## 1. Hệ thống hoạt động thế nào?

> ESP32 đọc nhiệt độ, độ ẩm không khí, độ ẩm đất và ánh sáng. Mạch gửi số đo lên Firebase qua Wi-Fi. Điện thoại nhận thay đổi, hiển thị thông số và tính cảnh báo. Khi em quét mã chậu, EasyAR nhận diện ảnh mốc. Unity tra mã đó để biết cây nào cần hiển thị và đặt mô hình 3D lên đúng chậu.

**Vì sao cần mã chậu?** Mã dùng để nhận diện chậu và xác định vị trí hiển thị AR. Liên kết giữa hồ sơ cây và kênh ESP32 mới quyết định số đo và đầu tưới. Quét mã không tự ghép một cảm biến ngẫu nhiên. Ứng dụng dùng EasyAR Sense, không yêu cầu ARCore.

## 2. Có những model AI nào?

| Chức năng | Model đang chạy | Kết quả |
|---|---|---|
| Phân loại một lá | MobileNetV3-Small, bản A | Đốm vi khuẩn, đốm vòng, mốc sương hoặc lá khỏe |
| Đếm quả | YOLO26s, tên tệp TomatoTree.onnx | Vị trí từng quả nhìn thấy và tổng số sau khi lọc trùng |

> Em dùng hai model vì câu hỏi khác nhau. Với lá, em cần biết ảnh thuộc nhóm nào. Với quả, em cần biết từng quả ở đâu để đếm và cho người dùng kiểm tra từng dấu.

**Phiên bản cũ.** Kho còn có MobileNetV3-Large 10 nhãn và LaboroTomato YOLOv8 để đối chiếu. Luồng mặc định trên điện thoại dùng hai model trong bảng. ONNX là định dạng trao đổi mô hình. Unity Inference Engine là công cụ chạy mô hình.

## 3. Tự train hay dùng sẵn? Train ở đâu?

> Dự án dùng kiến trúc và trọng số khởi đầu có sẵn, sau đó huấn luyện tiếp cho bài toán cà chua. Việc huấn luyện diễn ra trên môi trường đám mây. Bản đưa vào app đã xuất sang ONNX. Mỗi lần chụp, điện thoại chỉ chạy dự đoán.

- **Lá.** Gói A/B ghi nhận bản A khởi tạo từ trọng số v1, chạy 5 epoch và chọn checkpoint ở epoch 3 theo tập validation. Danh sách train A có 1.237 ảnh, gồm 570 PlantVillage, 460 Brazil TLID và 207 PlantDoc Web. Theo nhãn có 435 ảnh đốm vi khuẩn, 191 đốm vòng, 200 mốc sương và 411 lá khỏe. Ảnh bổ sung Bangladesh và Đài Loan của nhánh B không được cộng vào A.
- **Quả.** Hồ sơ Kaggle phiên bản 376045640 ghi nhận trọng số `tomato_tree_best.pt`. Metadata của ONNX xác nhận Ultralytics YOLO26s, một lớp `tomato`. Mỗi quả có thể cho một khung riêng dù cùng một lớp.

## 4. Model lưu ở đâu? Dùng ra sao?

> Hai tệp ONNX nằm trong tài nguyên Unity và được Unity đóng gói cùng ứng dụng. Khi em bấm chụp, app nạp model tương ứng, chuẩn hóa ảnh và chạy suy luận ngay trên điện thoại. Firebase lưu dữ liệu của vườn. ESP32 không chạy hai mạng AI này.

| Nội dung cần chỉ | Vị trí trong mã nguồn Unity |
|---|---|
| Trọng số, nhãn và phiên bản lá | `Assets/_Project/Resources/LeafDiagnosis/model.onnx`, cùng thư mục có `labels.json` và `release.json` |
| Model quả và nguồn gốc | `Assets/_Project/Resources/FruitDetector/TomatoTree.onnx` và `tomato-tree-provenance.json` |
| Hàm gọi model | `Assets/_Project/Scripts/Twin/LocalLeafDiagnosis.cs` và `FruitPhotoDetector.cs` |

**Chụp lá.** App dùng JPEG gốc, đổi về RGB 224 × 224, chuẩn hóa và chạy trên CPU. Mô hình trả điểm cho bốn lớp. App hiệu chỉnh điểm, áp dụng softmax rồi chọn lớp cao nhất. Dưới 60% thì báo chưa chắc chắn và ẩn lời khuyên bệnh. 60% là ngưỡng hiển thị, không phải độ chính xác chung.

**Đếm quả.** Ảnh được giữ tỷ lệ, thêm viền cho đủ 640 × 640. App ưu tiên GPU, có thể chạy CPU. Giữ khung có điểm lớn hơn 0,425 và dùng NMS với ngưỡng IoU 0,70 để loại khung trùng. Màu được ước lượng từ pixel gần tâm quả. Người dùng có thể sửa dấu, chỉnh màu rồi xác nhận. Chỉ đếm quả thấy trong ảnh. Lần xác nhận mới thay lần cũ của cây đó.

**Lá 3D.** Một lần chụp dùng cho hai việc. AI phân loại JPEG gốc. Phần đồ họa tự tách nền bằng màu và vùng ảnh liền nhau, lấy đường viền, màu và tỷ lệ để điều chỉnh lá trên khung cây mẫu. Ảnh thiếu vật chuẩn nên kích thước chỉ tương đối. Tách nền thất bại thì giữ lá 3D cũ và vẫn thử chẩn đoán.

## 5. Đưa dữ liệu nào lên cloud? Khi nào?

> Em dùng Firebase Realtime Database. ESP32 và điện thoại xác thực bằng Firebase Authentication rồi đọc ghi qua HTTPS. App nhận thay đổi từ nhánh thiết bị bằng luồng sự kiện SSE. Hai bên có thể dùng hai mạng Internet khác nhau.

| Thời điểm | Dữ liệu và nơi lưu |
|---|---|
| Thêm, sửa hoặc ghép cây | Hồ sơ và mã chậu ở `/plants/{plant_id}`, liên kết kênh ở `/bindings/{device_id}` |
| Khoảng 5 giây/lần khi mạch kết nối | Giá trị mới nhất ở `/devices/{device_id}/latest` và trạng thái ở `/devices/{device_id}/status` |
| Khoảng 5 phút/lần | Thêm một mẫu vào `/history/{device_id}`. Biểu đồ 24 giờ gom mẫu theo khoảng 15 phút |
| Sau khi phân loại lá | App thử ghi kết quả gồm nhãn, điểm, thời gian và phiên bản vào `/diagnoses/{plant_id}`. Không gửi ảnh lá lên Firebase |
| Khi xác nhận tưới hoặc dừng | App ghi `/devices/{device_id}/cmd`. ESP32 đọc lệnh khoảng 2 giây/lần rồi ghi phản hồi vào `/devices/{device_id}/acks/{cmd_id}` |
| Khi lưu lá hoặc xác nhận đếm quả | Ảnh lá tách nền lưu ở `leaf-photos-v1`. Ảnh quả và các dấu lưu ở `fruit-photos-v1` trong vùng dữ liệu riêng của app trên điện thoại |

**Khi mất mạng.** Suy luận AI chạy tại máy khi đã mở được luồng chụp. Khi mất mạng, dữ liệu trực tuyến có thể cũ, lịch sử chẩn đoán có thể không lưu được và lệnh tưới từ xa cần chờ kết nối. Không hứa kết quả chưa tải lên sẽ tự đồng bộ lại.

## 6. Kết nối Docker thế nào? Dữ liệu trong Docker ở đâu?

> Bản em đang trình diễn dùng Firebase trực tiếp nên không cần laptop chạy Docker. Trong phương án máy chủ trước đây, Docker Compose tạo mạng nội bộ cho các dịch vụ. Điện thoại gọi FastAPI, mạch trao đổi qua MQTT với Mosquitto. API ghi dữ liệu vào cơ sở dữ liệu và gọi dịch vụ AI khi cần phân loại lá.

Nếu thầy yêu cầu chỉ cấu hình, mở `infra/docker-compose.yml`. Các cổng bên ngoài có thể cấu hình lại.

| Dịch vụ | Vai trò và vị trí |
|---|---|
| `api` | FastAPI ở cổng 8000 trong container. Máy ngoài dùng IP hoặc tên miền máy chủ và cổng đã công bố |
| `mosquitto` | MQTT cổng 1883 hoặc 8883 với TLS. Dữ liệu broker có volume `mqtt-data` |
| `db` | TimescaleDB trên PostgreSQL 16. Volume `pgdata` gắn vào `/var/lib/postgresql/data` |
| `model-server` | API gọi tên dịch vụ `model-server` ở cổng 8001. Thư mục model được gắn chỉ đọc vào `/models` |
| Ảnh chẩn đoán của phương án máy chủ | Volume `images` gắn vào `/data/images` của API |

Tạo lại container vẫn giữ dữ liệu nếu giữ nguyên volume. Khi demo Firebase, mở Realtime Database để kiểm tra số đo.

## 7. Nếu thầy hỏi sâu

- **Tắt laptop có dùng được không?** Có, khi dùng Firebase, ESP32 vẫn được cấp nguồn và hai thiết bị còn Internet. Wi-Fi 2,4 GHz dùng cho ESP32. Bluetooth dùng khi cài lại Wi-Fi tại chỗ.
- **Bấm tưới đã chắc mạch chạy chưa?** Phải đối chiếu mã lệnh và phản hồi. `accepted` là mạch nhận lệnh, `done` là mạch báo kết thúc. Bộ demo dùng LED thay đầu ra bơm. LED không chứng minh có nước chảy.
- **AI có tự quyết định tưới không?** Trong bản demo, người dùng xác nhận lệnh. Cảnh báo và điểm sức khỏe dựa trên quy tắc. Firmware kiểm tra điều kiện an toàn và giới hạn thời gian.
- **Có dùng nhiều chậu không?** Một ESP32 hỗ trợ tối đa ba kênh nếu có đầu đo đất và đầu ra riêng cho từng chậu. Bản cứng đã thử một kênh. AR được cấu hình theo dõi tối đa bốn mã trong khung. Đây là hai giới hạn khác nhau.
- **Độ chính xác bao nhiêu?** Bản A đạt top-1 95,26% trên 190 ảnh PlantVillage thuộc bốn lớp và 61,43% trên 70 ảnh PlantDoc thuộc bốn lớp, trước khi lọc theo độ tin cậy. Báo cáo bàn giao bộ đếm ghi sai số tuyệt đối trung bình 0,59 quả/ảnh trên 135 ảnh thử, 60,7% ảnh đúng số quả. Chưa có số đo đại diện cho mọi vườn ở Việt Nam.
- **Lời khuyên lấy từ đâu?** App tra nội dung theo nhãn bệnh và xét quy tắc cảm biến. Mốc ánh sáng D35 và độ ẩm đất là tương đối. Khi ADC đất đạt 4095, chỉ báo mốc khô của thang đo, chưa thể khẳng định đất có 0% nước.

## 8. Demo khoảng hai phút

1. **0–20 giây.** Mở slide và nói đoạn mở đầu. Chuyển sang Cà chua 1, chỉ thời gian cập nhật mới nhất. Tắt chế độ **Dữ liệu mẫu** trước khi chứng minh AI và cảm biến thật. Chế độ mẫu trả kết quả bệnh dựng sẵn.
2. **20–40 giây.** Mở Firebase Console, chọn Realtime Database, mục Data. Mở `devices/esp32-01/latest`, đối chiếu `seq` và thời gian rồi mở `history/esp32-01`. Tránh chiếu khóa truy cập, mật khẩu và mã ghép mạng.
3. **40–75 giây.** Quét `pot-01`, chụp một lá có nền tương phản và cuống hướng xuống. Chỉ kết quả bệnh, độ tin cậy và lá trên mô hình 3D. Mở `diagnoses/plant-01` nếu đây là mã cây đã ghép.
4. **75–95 giây.** Chọn **Đếm quả**, chụp một chùm, chỉ từng dấu rồi xác nhận. Giải thích quả bị che có thể bị bỏ sót.
5. **95–120 giây.** Chỉ khi đúng bộ LED thử nghiệm và mạch trực tuyến, vào **Vườn › Xem cây › Tưới nước**, chọn 5 giây và xác nhận. Nút **Tưới thử** trong AR chỉ dành cho dữ liệu mẫu. Chỉ đèn sáng, tắt và phản hồi cùng mã lệnh. Nếu mạch ngoại tuyến, dùng đoạn ghi hình đã chuẩn bị và nói rõ đó là lần thử trước.

## Mã nguồn và dữ liệu tham khảo

- [Hợp đồng dữ liệu Firebase](../../docs/contracts/firebase-rtdb.md) và [quyết định chuyển kiến trúc](../../docs/decisions/ADR-011-firebase-rtdb.md)
- [Docker Compose](../../infra/docker-compose.yml) và [mã gửi kết quả chẩn đoán](../../unity/SmartGardenAR/Assets/_Project/Scripts/Net/Firebase/FirebaseGardenApi.cs)
- [Model lá](../../unity/SmartGardenAR/Assets/_Project/Resources/LeafDiagnosis/release.json) và [model quả](../../unity/SmartGardenAR/Assets/_Project/Resources/FruitDetector/tomato-tree-provenance.json)

## Ảnh minh chứng trong File Explorer

Ảnh chụp cho biết tệp nào được dùng và vị trí trên máy build. APK được tạo sau khi build. Các ảnh thư mục không xác nhận thiết bị hay dịch vụ đang trực tuyến.

| Tiêu chí | Tệp và thư mục |
|---|---|
| Unity 2D và 3D | [06 Giao diện Unity 2D](minh-chung-0.7.38/06-Unity-giao-dien-2D.png) · [07 Cây 3D](minh-chung-0.7.38/07-Unity-cay-3D.png) |
| EasyAR và học sâu | [01 Thư mục model](minh-chung-0.7.38/01-Thu-muc-hai-model.png) · [02 Chẩn đoán lá · MobileNetV3-Small](minh-chung-0.7.38/02-Chan-doan-la-MobileNetV3-Small.png) · [03 Đếm quả · YOLO26s](minh-chung-0.7.38/03-Dem-qua-YOLO26s.png) · [04 Mã gọi model](minh-chung-0.7.38/04-Code-goi-hai-model.png) · [05 Chụp lá và đếm quả](minh-chung-0.7.38/05-AR-chup-la-va-dem-qua.png) |
| Triển khai Android | [08 Android APK 0.7.38](minh-chung-0.7.38/08-Android-APK-0.7.38.png) |
| IoT và Firebase | [09 ESP32](minh-chung-0.7.38/09-ESP32.png) · [10 Firebase](minh-chung-0.7.38/10-Firebase.png) |
| Docker | [11 Docker Compose](minh-chung-0.7.38/11-Docker-Compose.png) · [12 Cơ sở dữ liệu](minh-chung-0.7.38/12-Docker-Database.png) |

## Kiểm tra khi bàn giao

- Sau khi clone, chạy `git lfs pull` rồi `python scripts/transfer/verify_checkout.py` để đối chiếu các model.
- Đối chiếu hai mẫu liên tiếp tại `latest`. Kiểm tra `seq`, `server_ts` và `status/last_seen` thay vì chỉ dựa vào cờ `online`. Dòng `cloud=queued` trên cổng USB chỉ xác nhận việc xếp hàng gửi.
- Nếu thử máy chủ riêng, xem [hướng dẫn Docker](../../README.md#chế-độ-máy-chủ-http-và-mqtt-trước-đây) và [số liệu chạy thử năm 2026](../e2e/phase10/SUMMARY.md). Phải dùng bộ mô phỏng hoặc firmware MQTT tương thích để thử đường truyền này.
