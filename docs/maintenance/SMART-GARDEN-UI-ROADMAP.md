# Lộ trình nâng cấp UI Smart Garden trên điện thoại

## 12/12/2026 · Dáng và kích thước lá 3D · 0.7.38 (45)

Lá trên cây 3D dùng đường viền và tỷ lệ từ ảnh chụp. Kích thước phụ thuộc phần khung hình mà lá chiếm. Xem [cách chụp và giới hạn](../../unity/LEAF-PHOTO-GUIDE.md).

Unity trên PC tách được vùng lá trên 30/30 ảnh mẫu, gồm hai ảnh đốm vòng và mốc sương từng bị bỏ sót. Kết quả này chỉ đếm ảnh tách được, chưa đo độ chính xác từng điểm ảnh. Cần kiểm tra camera thật trên điện thoại. Các đường dẫn APK và ảnh kiểm thử ở những mốc trước chỉ có trên máy lưu kết quả.

## 12/12/2026 · Phân loại ánh sáng trong phòng · 0.7.37 (44)

Cây và AR hiện **Vừa** từ 1.400 ADC trên D35. Mức **Mạnh** chỉ áp dụng khi trung vị 3 mẫu dưới 1.400 ADC. Đèn phòng trước đây có thể giữ mức Mạnh sau khi tắt đèn pin. [Phát lại số đo thật](../../unity/evidence/light-0737/d35-replay.csv) cho thấy ứng dụng bỏ cảnh báo Mạnh khi trung vị đạt 1.471 ADC. Mốc **Yếu** vẫn là 3.600 ADC. Xem [cách đọc và giới hạn](../knowledge/khuyen-cao-ca-chua.md).

Đã cài đè bản 0.7.37 trên POCO F6, giữ dữ liệu. [Cà chua 1 hiện Vừa](../../unity/evidence/light-0737/poco-0737/ca-chua-1-vua.png) khi D35 báo khoảng 2.765 ADC. Giữ nguyên firmware 1.1.0 và quy tắc Firebase.

## 12/12/2026 · Ghép kênh tưới và đổi Wi-Fi · 0.7.36 (43)

**Thêm cây** cho chọn **Tìm cảm biến** hoặc **Ghép sau**. Danh sách có tên mạch, kênh và số đo đất. Chọn kênh rồi bấm **Lưu cây**. Khi sửa, hủy tìm vẫn giữ kênh cũ. Xác nhận tưới hiển thị kênh để phân biệt chậu cùng tên. Xem [các trạng thái trong Unity](../../unity/evidence/channels-0736/ui-first.png).

Đã cài đè trên POCO F6, đối chiếu [chữ ký và mã băm](../../unity/evidence/channels-0736/apk-audit.json). [Cà chua 1 nhận số đo thật](../../unity/evidence/channels-0736/poco-0736/ca-chua-1-live.png). Khi kênh duy nhất đã ghép, app hiện [Quét lại và Ghép sau](../../unity/evidence/channels-0736/poco-0736/tim-cam-bien.png).

Trong **Cài đặt → Đổi Wi-Fi ESP32**, POCO đã tìm thấy `esp32-01` sau khi chủ mạch bật chế độ BLE. Giữ nguyên mạng theo yêu cầu. Chưa thử lưu mạng thật. Đã thử ghép và tưới kênh 2 trong Firebase giả lập, chưa nối phần cứng kênh 2–3. Không kích bơm thật. Xem [hướng dẫn lắp thêm](../../firmware/WIRING.md).

## 12/12/2026 · Cây cà chua tự xoay · 0.7.35 (42)

Đã cài đè [APK](../../unity/SmartGardenAR/Builds/SmartGarden-0.7.35-42.apk) lên POCO F6, giữ dữ liệu. SHA-256 trên máy khớp [gói đã kiểm tra](../../unity/evidence/spin-0735/apk-audit.json). [Hai góc nhìn của Cà chua 1](../../unity/evidence/spin-0735/poco-0735/ca-chua-1.png) cho thấy cây xoay, chậu giữ vị trí, màu lá và số quả đã lưu vẫn hiển thị. Đã kiểm tra xoay trên mã AR trong Unity. Còn thử ngoài vườn với camera POCO.

Màn hình Cây, Xem 3D, cây trên mã AR và cửa sổ Xem cây trong AR xoay mô hình quanh trục đứng với tốc độ 12° mỗi giây. Kéo, thu phóng hoặc đặt lại tạm dừng chuyển động trong 3 giây. Mô hình trong danh sách và bản đồ vườn đứng yên. Sau khi chụp lá, tên bệnh gợi ý hoặc thông báo chưa chắc chắn hiện ngay cả khi máy ảnh không còn thấy mã chậu.

Đã kiểm tra [bốn góc cách nhau 7,5 giây](../../unity/evidence/spin-0735/four-angles.png), [vị trí cây trong AR](../../unity/evidence/spin-0735/ar-preview.png) và [kết quả khi mất rồi nhận lại mã](../../unity/evidence/spin-0735/preview.png). [Một vòng trong Unity](../../unity/evidence/spin-0735/turn/mobile-foundation/turn.txt) mất khoảng 30 giây. [52/52 PlayMode](../../unity/evidence/spin-0735/play-release/results.xml) và [241 EditMode](../../unity/evidence/spin-0735/edit-release/results.xml) đạt. Một ca EditMode bỏ qua vì thiếu ảnh riêng `leaf-user-21oct.jpg`.

## 12/12/2026 · Tự cập nhật lá 3D khi chẩn đoán · 0.7.34 (41)

[Ảnh gốc, lá đã tách và cây 3D](../../unity/evidence/auto-leaf-0734/chup-la-tu-dong.png) · [APK Android](../../unity/SmartGardenAR/Builds/SmartGarden-0.7.34-41.apk) · [Kiểm tra gói](../../unity/evidence/auto-leaf-0734/apk-audit.json). Unity báo 0 lỗi. APK có cùng chứng thư với bản 0.7.33, cả 768 mục đều đạt kiểm tra CRC.

**Chụp lá** dùng một ảnh cho hai việc. Ứng dụng chẩn đoán bằng JPEG gốc và tự tách lá để áp màu, vân lên cây cà chua 3D đã chọn. Đã bỏ bước vẽ viền. Nếu ảnh quá sát, ứng dụng thử lấy phần lá ở giữa khung. Nếu không tách được, [lá cũ được giữ nguyên](../../unity/evidence/auto-leaf-0734/play-final/self-service/PC-MOCK-leaf-extraction-failure-320dp.png) và chẩn đoán vẫn tiếp tục. **Xem ảnh lá** chỉ là tùy chọn sau khi lưu.

Unity trên PC đạt [38/38 PlayMode](../../unity/evidence/auto-leaf-0734/play-final/results.xml) và [241 EditMode](../../unity/evidence/auto-leaf-0734/edit-final/results.xml), bỏ qua một ca thiếu ảnh riêng. [Đối chiếu JPEG](../../unity/evidence/auto-leaf-0734/play-final/self-service/PC-MOCK-leaf-fingerprints.json) xác nhận một lần chụp, một lần chẩn đoán, không cần xác nhận. Đã xem [kết quả ở 320 dp](../../unity/evidence/auto-leaf-0734/leaf3/self-service/PC-auto-real-320dp.png). Cả 20 ảnh mẫu đều tạo được ảnh lá ở ba mức phóng 1×, 1,25× và 1,6×. [Ảnh thường](../../unity/evidence/auto-leaf-0734/leaf3-camera.png) còn dính bóng ở vài mép lá, [ảnh cận](../../unity/evidence/auto-leaf-0734/leaf3-zoom.png) có thể mất vùng nhạt.

Trên [POCO F6](../../unity/evidence/auto-leaf-0734/poco-0734/ar-check.png), Cà chua 1 nhận `pot-01`, cập nhật lá 3D và hiện chẩn đoán sau khi chụp. Lời nhắc quét lại còn hiện dù đã nhận mã. Đã sửa phần thông báo ở 0.7.35.

## 12/12/2026 · Khoảng mất tín hiệu · 0.7.33 (40)

Biểu đồ 24 giờ giữ nguyên vị trí của từng khoảng 15 phút. Đường biểu diễn ngắt khi thiếu số đo, mẫu đứng riêng hiện thành chấm. Khoảng thấp nhất và cao nhất chỉ tính trên các giá trị đã đo.

Đã xem [ảnh Unity ở 320 dp, chữ 130%](../../unity/evidence/fix-0733-1815/play/mobile-foundation/chart-gaps-320dp.png). Hai cột đủ chỗ cho số và đơn vị. Kiểm tra tiếp trên điện thoại sau khi ESP32 mất mạng rồi kết nối lại.

## 12/12/2026 · Khoảng số đo trong 24 giờ qua · 0.7.32 (39)

Mỗi biểu đồ hiện khoảng thấp nhất đến cao nhất của các điểm trung bình 15 phút. Nếu các điểm bằng nhau sau khi làm tròn, ứng dụng chỉ hiện một số. Nếu thiếu một chỉ số, cột đó hiện dấu gạch. Khi cả hai đều trống, thẻ hiện “Chưa có dữ liệu”.

Đã kiểm tra trong Unity với dữ liệu mẫu ở [cỡ chữ thường](../../unity/evidence/recheck-0727/chart32/mobile-foundation/24-gio-qua.png) và [cỡ chữ 130% trên màn hình 320 dp](../../unity/evidence/recheck-0727/chart32/mobile-foundation/chart-large-text.png). Kiểm tra tiếp trên điện thoại khi kết nối lại.

## 12/12/2026 · Khuyến cáo chăm sóc trong bản 0.7.30 (37)

Màn hình Cây tách từng cảnh báo thành dòng riêng. Bảng AR dùng cùng nội dung. Trên POCO F6, Cà chua 1 hiện đồng thời cảnh báo đất dưới 30% và [ánh sáng yếu](../../unity/evidence/recheck-0727/phone/v30-plant-care.png). Ba mẫu D35 liên tiếp 597, 613 và 619 ADC khi chiếu đèn làm cảnh báo đổi sang [ánh sáng mạnh](../../unity/evidence/recheck-0727/phone/v30-bright-2.png). Không gửi lệnh tưới. Xem [khuyến cáo và giới hạn của cảm biến](../knowledge/khuyen-cao-ca-chua.md).

Đã kiểm tra trên Unity và màn hình Cây của POCO. Cần đối chiếu ngoài vườn trước khi dùng mốc D35 trên bộ khác, kiểm tra thêm cảnh báo trên bảng AR qua camera thật.

## 12/12/2026 · Mở vườn khi đang chờ mạng

Màn hình chính dùng dữ liệu có sẵn trong lúc tải danh sách cây. Bài `MainOpensWhileFirstRosterIsStillPending` xác nhận tab Cài đặt hoạt động khi máy chủ chưa trả lời và danh sách được đồng bộ sau đó. Kiểm tra tài khoản thử không thay phiên đăng nhập đã lưu.

[Kết quả dọc 1080 × 1920](../../unity/evidence/recheck-0727/portrait/results.xml) · [Ảnh chụp lá, lưu PDF và kết nối](../../unity/evidence/recheck-0727/check-portrait.jpg) · [Chụp khung hình trong Editor có đồ họa](../../unity/evidence/recheck-0727/frame/results.xml). Cần kiểm tra khởi động nguội, bàn phím và camera trên Android thật.

## 12/12/2026 · Rút gọn kết quả kiểm tra kết nối · 0.7.27 (34)

Trong **Chỉnh kết nối**, nút kiểm tra hiển thị **Đang kiểm tra…** khi chờ máy chủ. Kết quả chỉ hiện một thông báo căn giữa. Khóa sai chỉ báo **Khóa bị từ chối**. Với Firebase trong hộp thoại Android, người dùng thấy **Lưu để xác thực Firebase** khi dữ liệu mẫu đã tắt và có thông tin tài khoản. Ứng dụng xác thực khi áp dụng cấu hình. Kiểm tra bản nháp vẫn giữ cấu hình và vườn hiện tại.

[6/6 PlayMode](../../unity/evidence/connection-copy-20261212/play/results.xml) · [13 kiểm tra Java về nhận dạng địa chỉ Firebase và phản hồi HTTP](../../unity/evidence/connection-copy-20261212/native-checks.log). Ảnh Unity Editor ở 1080 × 1920 gồm [thành công](../../unity/evidence/connection-copy-20261212/play/mobile-foundation/settings-check-success.png), [khóa bị từ chối](../../unity/evidence/connection-copy-20261212/play/mobile-foundation/settings-check-rejected.png) và [dịch vụ hạn chế](../../unity/evidence/connection-copy-20261212/play/mobile-foundation/settings-draft-degraded-authenticated-empty-1080x1920.png). Cả ba kết quả đều vừa một dòng ở kích thước này. Chưa cài APK lên điện thoại. Bước tiếp theo là kiểm tra hộp thoại Android với bàn phím mở và cỡ chữ lớn trên Honor.

[APK 0.7.27 (34)](../../unity/SmartGardenAR/Builds/SmartGarden-0.7.27-34.apk) · [Kiểm tra chữ ký và 768 mục trong gói](../../unity/evidence/connection-copy-20261212/apk-check.json) · [Đối chiếu nội dung Android](../../unity/evidence/connection-copy-20261212/android-copy.json). Bản này dùng cùng chứng thư với 0.7.26.

## 12/12/2026 · Tự cập nhật lá 3D khi chụp · 0.7.25 (32)

[APK cập nhật](../../unity/SmartGardenAR/Builds/SmartGarden-0.7.25-32.apk) · [Kết quả kiểm gói](../../unity/evidence/auto-leaf-20261212/apk-check.json). Bản phát hành ARM64 có 140.487.330 byte, SHA-256 `17f3b4cbfd4b6def1895963b284781584e4d1477eb9bf8f9dce72ff37831ef75`. Unity báo 0 lỗi, chữ ký và tên gói khớp bản 0.7.24, kiểm CRC đạt 768/768. Chưa cài lên điện thoại.

Sau khi chọn đúng chậu và bấm **Chụp lá** trên camera, ứng dụng tự tách nền và áp ảnh lá lên khung cây cà chua. Không có bước xác nhận hoặc vẽ viền bắt buộc. Chẩn đoán dùng cùng JPEG gốc. Chỉnh ảnh chỉ mở khi người dùng chọn **Chỉnh lá 3D** sau đó và không lặp lại chẩn đoán. Nếu không tách hoặc ghi được ảnh, cây vẫn giữ lá cũ. [Hướng dẫn chụp](../../unity/LEAF-PHOTO-GUIDE.md).

Kiểm trên PC với Unity 6000.6.0f1 đạt [24/24 EditMode](../../unity/evidence/auto-leaf-20261212/edit-release/results.xml) và [41/41 PlayMode](../../unity/evidence/auto-leaf-20261212/play-release/results.xml) trong nhóm kiểm liên quan. Nhóm EditMode không gồm ca cần tệp riêng `leaf-user-21oct.jpg` đang thiếu. Hai lượt PlayMode đầu chạy ở 640 × 480 bị lỗi thao tác. Lượt kiểm cuối dùng `SmartGarden.Editor.InteractivePreview.ConfigurePortrait` để đặt Game View 1080 × 1920. Với camera mô phỏng và máy chủ thử nghiệm cục bộ, [dấu băm ảnh](../../unity/evidence/auto-leaf-20261212/play-release/self-service/PC-MOCK-leaf-fingerprints.json) xác nhận một lần chụp, không bước xác nhận, một yêu cầu chẩn đoán và cùng nội dung ảnh dùng cho cây.

Bộ tách nền tạo được ảnh lá từ [18/20 ảnh mẫu](../../unity/evidence/auto-leaf-20261212/play-release/leaf-matrix/audit.json), gồm 7 ảnh tách theo màu và 4 ảnh có cảnh báo vùng tối. Hai ảnh còn lại có nền phức tạp hoặc bóng đổ. Đây là số ảnh tạo được vùng tách, chưa đo độ khớp viền hay độ chính xác chẩn đoán bệnh. Bước thử trên Honor là chụp lá ngoài vườn, quét lại đúng chậu rồi mở lại ứng dụng để kiểm tra lưu ảnh.

[Khung chụp](../../unity/evidence/auto-leaf-20261212/play-release/self-service/PC-MOCK-leaf-framing.png) · [Thông báo sau khi chụp ở 320 dp](../../unity/evidence/auto-leaf-20261212/play-release/self-service/PC-MOCK-leaf-diagnosis-and-local-result-320dp.png) · [Cây minh họa dùng ảnh mẫu](../../unity/evidence/auto-leaf-20261212/play-release/leaf-photo/PlantTwin_LOD.png)

**Cập nhật 09/12/2026:** đã bàn giao bản chính **0.7.20 (27)**, sửa đường lấy mã đúng vườn và gộp Chụp lá/chẩn đoán/lá 3D. [APK, PNG và kết quả PC](../../unity/evidence/marker-leaf-20261209/README.md). Tester tiếp tục nghiệm thu Honor. Các cập nhật trước đây được giữ bên dưới để đối chiếu lịch sử.

**Cập nhật QA 08/12/2026:** mốc APK hiện tại là 0.7.18 (25). Source đã sửa Vườn/AR phân biệt chưa đồng bộ với vườn rỗng, kiểm trên PC; model/ngưỡng bệnh lá giữ nguyên và lỗi ngoài phạm vi còn mở. Đây là bàn giao mã, chưa build APK mới hoặc nghiệm thu Honor. Xem [hồ sơ QA 0.7.18](../reviews/evidence/qa-0718-20261208/README.md); các mốc giao diện và ảnh lịch sử dưới đây được giữ để đối chiếu.

Ngày 18/11/2026 · Bản thiết kế UI v2 «Vườn kính». Người dùng yêu cầu chuyển toàn bộ phong cách sang kính mờ. Khung v1 đã có trong mã, chờ kiểm trong Unity và trên Android.

Mục tiêu là đọc được tình trạng cây trong vài giây, thêm cây dễ dàng và nhìn thấy camera khi dùng AR. Giao diện cần tận dụng chiều rộng điện thoại, đưa thao tác chính về vùng tay dễ chạm và loại bỏ khoảng trống do bố cục. Giữ bảng điều khiển AR lớn, thuận tiện mở hoặc thu gọn và giữ tỷ lệ cây 3D hiện tại.

## Căn cứ từ bản hiện tại

| Quan sát | Việc cần xử lý |
| --- | --- |
| Vườn dùng khung 1080 × 1920, `CanvasScaler` theo chiều rộng, lề 48 đơn vị và chừa 158 đơn vị cho thanh điều hướng. Một số cụm lại tự đặt lề hoặc độ cao riêng. | Đo toàn bộ khung trên màn thật. Dùng chung quy tắc cho lề, chiều cao thanh điều hướng và khoảng cuộn. Lề 48 trên bản mẫu tương đương 16 đơn vị thiết kế theo chiều rộng chuẩn, nên cần sửa cả việc cộng lề lồng nhau thay vì quy cả vấn đề cho con số 48. |
| Trong ảnh PlayMode 1080 × 1600, màn Thêm cây có khoảng trống sau phần Cảm biến. Hai nút đặt tại `y = 1280` trong nội dung cuộn. Vùng lỗi cũng luôn có vị trí riêng. | Đặt các trường theo chiều cao nội dung. Khi chưa có lỗi, dòng báo lỗi không chiếm chỗ. Đưa nhóm thao tác ra thanh đáy dùng chung, đo chiều cao thật của thanh và cập nhật vùng cuộn. |
| `SafeArea` đã có cho nội dung chính và điều khiển AR. Nền màn chính kéo toàn canvas, còn nền thanh điều hướng nằm trong vùng an toàn. | Tận dụng thành phần hiện có, đo riêng nền, mép dưới của ứng dụng và mép nút. Dải trống trên Honor vẫn là giả thuyết cần xác nhận bằng kích thước Player và ảnh thật. |
| Bảng AR trong ảnh mô phỏng đặt nhiều thông tin và nút cùng lúc trên một khung lớn. | Giữ chữ và vùng bấm lớn. Cho người dùng mở thêm thông tin khi cần và chừa khung camera khi quan sát. |

Nguồn hiện trạng: [khung màn chính](../../unity/SmartGardenAR/Assets/_Project/Scripts/UI/GardenAppView.cs#L44), [form và marker](../../unity/SmartGardenAR/Assets/_Project/Scripts/UI/GardenAppView.Plants.cs#L33), [SafeArea](../../unity/SmartGardenAR/Assets/_Project/Scripts/UI/SafeArea.cs), [bảng AR](../../unity/SmartGardenAR/Assets/_Project/Scripts/AR/ArGardenRuntime.Modern.cs), [tham chiếu ảnh và lịch sử APK](../handoffs/SELF-SERVICE-PLANTS-2026-11-13-CLAUDE.md). Ảnh Unity là mốc so bố cục. Đo lề và vùng bấm Android trên thiết bị ở giai đoạn kiểm cuối.

Ảnh đối chiếu PlayMode trước thay đổi: [Vườn 1080 × 1600](../../unity/evidence/selfserve-plants-20261113-claude-review/PlayMode-artifacts/self-service/garden-three-1600.png), [Thêm cây 1080 × 1600](../../unity/evidence/selfserve-plants-20261113-claude-review/PlayMode-artifacts/self-service/create-form-1600.png), [Marker 1080 × 1920](../../unity/evidence/selfserve-plants-20261113-claude-review/PlayMode-artifacts/self-service/marker-live-1920.png) và [AR mô phỏng 1080 × 1600](../../unity/evidence/selfserve-plants-20261113-claude-review/PlayMode-artifacts/self-service/SIMULATED-ar-third-marker-1600.png). Các ảnh này ghi lại giao diện cũ, dùng để so trước/sau.

## Chuẩn chung cần giữ giữa các lần sửa

### Khung màn hình và khoảng cách

- Duy trì một quy ước kích thước cho Vườn, Chi tiết, Thêm cây, Marker, Cài đặt và HUD AR. Với mốc thiết kế rộng 360, một đơn vị thiết kế bằng 3 đơn vị canvas ở mốc 1080 rộng. Đây là quy ước bố cục. Với vùng chạm, kiểm riêng kích thước hiển thị theo mật độ Android và hệ số scale thực tế.
- Dùng nhịp `4 / 8 / 12 / 16 / 24 / 32`. Lề ngang mục tiêu `12` cho chiều rộng nội dung dưới `360`, `16` cho `360–419` và `20` từ `420`. Phân nhóm theo chiều rộng vùng hiển thị khả dụng quy đổi bằng mật độ Android hoặc hồ sơ giả lập, trước khi scale canvas. Dùng `12` giữa các thẻ, `16–24` giữa các nhóm. Một lớp sở hữu lề màn. Thẻ chỉ thêm khoảng đệm cho nội dung bên trong.
- Nền chính và nền thanh đáy nối liền tới mép vùng Unity có thể vẽ. Nút, chữ và vùng kéo nằm trong vùng chạm an toàn. Dùng inset từ hệ điều hành đúng một lần trên mỗi cạnh, tránh cộng lại khi lồng màn hoặc mở modal. Đối chiếu `Screen.safeArea` với inset hệ thống trên Honor. Chỉ bổ sung cách đọc inset Android nếu đo được Unity còn thiếu thông tin cần cho bố cục.
- Thanh điều hướng bám đáy, khoảng đệm thiết kế dưới nhóm nút `0–8` ngoài inset hệ thống. Thanh hành động của form có khoảng đệm `8–12` ngoài inset, một cụm lưu/hủy sát vùng tay dễ chạm. Cuộn tới phần tử cuối sao cho khoảng cách với mép trên thanh là `8–16` khi nội dung dài. Với nội dung ngắn, nhóm thao tác vẫn bám đáy, nội dung giữ nhịp tự nhiên và bề mặt nền kéo liên tục. Không thêm khối rỗng để kéo dài màn.
- Tính chiều cao vùng cuộn từ header và footer thực. Với form, bàn phím cập nhật vùng khả dụng theo cách Android Player đang hoạt động. Kiểm tránh trừ chiều cao bàn phím lần hai nếu Player đã resize, giữ trường đang nhập trong tầm nhìn, có đường tới thao tác Lưu khi cuộn hoặc khi đóng bàn phím. Danh sách dài giữ vị trí khi trở từ Chi tiết nếu cây vẫn tồn tại.
- Một cột cho profile hẹp nếu thẻ hai cột không đủ chiều rộng nội dung. Hai cột trên profile phổ thông nếu tên cây, ảnh và số đo vẫn đọc được. Điều kiện đổi cột dựa vào bề rộng thẻ sau khi trừ lề và gap, với bề rộng tối thiểu đề xuất `152` đơn vị thiết kế, rồi chốt bằng ảnh thử. Các dòng nút cũng đổi sang xếp dọc nếu nhãn tiếng Việt không vừa.
- Mục tiêu vùng bấm tối thiểu `48 × 48 dp` trên Android, gồm nút mở/thu bảng AR. Đúng vùng chạm quan trọng hơn kích cỡ icon. Bố cục chịu được màn có lỗ camera, thanh cử chỉ, thanh ba nút và khi đổi giữa các trạng thái này.

### Phong cách Vườn kính

- Nền chuyển từ xanh rừng sẫm `#0B1D18` sang xanh ngọc `#163C32`, có quầng sáng xanh dịu dưới thẻ cây. Dùng lớp kính có sắc xanh, viền mảnh và đỉnh sáng. Chữ đề xuất `#F1FAF4`, chữ phụ `#B9D6C9`, nút chính bạc hà `#C4F6D4` với chữ tối. Màu cảnh báo vàng ấm, xóa đỏ, trạng thái luôn có chữ nhận biết được cùng màu. Mục tiêu chữ thường từ `4.5:1` trên mặt kính đã trộn nền, đo lại với ảnh Unity và camera sáng/tối. Bảng màu cuối nằm trong theme chung của Unity.
- Vườn lấy một thẻ cây có ảnh 3D làm điểm nhìn chính, các cây còn lại dùng thẻ ít chiếm chỗ hơn. Form gom nhập tên và cảm biến trên cùng một bề mặt, giữ Lưu/Hủy ngay chân màn. AR dành vùng trên cho camera, đặt số đo và thao tác trên mặt kính đậm có độ đọc ổn định. Nền mờ trong mockup trình duyệt chỉ là hướng thị giác. Trong Unity, ưu tiên làm kính bằng lớp màu, chuyển sắc và mép sáng. Nếu bổ sung blur lấy hình camera, kiểm FPS và bộ nhớ trên Honor trước khi bật mặc định.
- Thử tiếp font có sẵn trong dự án, ưu tiên Noto Sans nếu đủ glyph tiếng Việt. Tên màn `24–28`, tiêu đề nhóm `18–20`, nội dung `14–16`, nhãn phụ `12–13`, số đo nổi bật `24–32` theo đơn vị thiết kế. Dùng chung độ nặng và nhịp chữ. Tên cây dài được xuống dòng hoặc rút gọn theo cùng quy tắc, tên đầy đủ xem trong chi tiết.
- Tái dùng các thành phần dễ gặp nhất: nút chính/phụ/xóa, thẻ cây, dòng số đo, nhãn trạng thái, thanh điều hướng, thanh hành động đáy, form, thông báo và hộp thoại. Chốt các trạng thái thường, bấm, chọn, chờ, vô hiệu hóa và lỗi. Thẻ bo vừa, icon cùng họ và cùng trọng lượng nét, bớt đường viền trang trí. Dùng hình cây đang có hoặc ảnh thật của cây khi tính năng hỗ trợ và phù hợp.
- Hiệu ứng ngắn có tác dụng báo trạng thái, như khi mở bảng, bấm hoặc lưu xong. Chuỗi bấm liên tiếp phải phản hồi đúng. AR cho phép giảm chuyển động, ưu tiên camera mượt và nút ổn định trong các lần cập nhật cảm biến.

### Điều chỉnh 19/11 · Điều hướng và chế độ sáng tối

- Thanh chính dùng bốn hình có đường nét riêng và giữ nhãn: mầm trong chậu cho **Vườn**, lá với gân cho **Cây**, khung quét và máy ảnh cho **AR**, bánh răng cho **Cài đặt**. Cùng độ dày nét và kích thước, vùng chạm vẫn ≥48 dp trên Android. Tab đang chọn có bề mặt riêng và giữ nhãn đọc được ở hai theme.
- Dùng nút tròn kính với mũi tên trái cho các đường **Quay về** cần chỉnh. Bảng AR dùng chevron đi cùng nhãn **Thu gọn/Mở bảng**. Mở bảng hiển thị các thao tác và số đo hiện có. Bản thu gọn giữ chậu, trạng thái marker và thông báo quan trọng, cùng vùng truy cập Dừng bơm nếu lệnh còn hoạt động hoặc chưa rõ. Giữ nút quay về trên vùng an toàn, không thay đường điều hướng.
- Thêm lựa chọn **Cài đặt → Giao diện → Sáng/Tối**. Tối là phong cách đã có, Sáng dùng kính bạc hà nhạt và chữ xanh rừng. Dùng hai bảng màu theo cùng vai trò, đọc và lưu lựa chọn riêng khỏi cấu hình kết nối. Khi đổi theme, giữ cây đang xem và dữ liệu nhập chưa lưu. Giữ nền chữ AR đủ đậm/đủ sáng để đọc trên camera. Kiểm đổi hai chiều, mở lại, điều hướng sang AR và sự kiện dựng thẻ mới.

### Điều chỉnh 21/11 · Chuyển động thanh điều hướng

- Vùng chọn kính trượt theo vị trí tab trong 360 ms. Khi đổi hướng giữa chừng, chuyển động bắt đầu từ vị trí hiện tại. Vườn, Cây và Cài đặt giữ vùng cuộn riêng, nội dung vào màn theo hướng tương ứng.
- Khi bấm AR, vùng chọn đến tab AR trước khi mở scene camera. Có thể bấm tab khác trong lúc chờ. Khi rời AR, vùng chọn trượt từ vị trí AR về tab đích.
- Ca PlayMode `MobileTabIndicatorSlidesBothWaysAndCancelsPendingAr` kiểm vị trí đầu, giữa, cuối, đổi hướng và bấm hủy chuyển AR trên khung 1080 × 1600. Đạt 1/1 trên Unity 6000.6.0f1 ngày 21/11, trong bản sao dùng dữ liệu mẫu. Mã Runtime Editor và Android biên dịch đạt.

### Điều chỉnh 21/11 · Nền liền mạch ở đầu màn Vườn

Dải nền thanh điều hướng được neo đáy ngay khi tạo, kể cả khi chiều cao ban đầu đã đúng. Phần thương hiệu và tiêu đề Khu vườn cùng dùng nền chuyển sắc toàn màn. PlayMode đạt 1/1 tại 1080 × 1920, kiểm chênh màu qua mép tiêu đề và nền tới đáy ở cả Sáng và Tối.

### Điều chỉnh 21/11 · Điều khiển kính lỏng

Nút bấm, công tắc, ô nhập và thanh kéo dùng cùng viền bắt sáng, sắc độ theo theme và phản hồi chạm. Nút dừng và nút xóa giữ màu cảnh báo. Hai thanh thời lượng tưới ở Chi tiết và AR dùng chung rãnh, phần tô và núm tròn. Chạm vùng rãnh hoặc kéo đều chọn đúng giá trị 1–30 giây. Nhãn số trên ảnh quả có màu theo trạng thái và viền chọn riêng khi chỉnh. Unity 6000.6.0f1 đạt 4/4 PlayMode cho thanh kéo 1–30 giây, đổi giao diện giữ bản nháp, tưới thử AR và điểm chạm trong ảnh nhiều quả. Ảnh Sáng/Tối được kiểm ở 1080 × 1920.

### Điều chỉnh 21/11 · Chữ trong xác nhận tưới AR

Ẩn bảng thông tin trong lúc xác nhận tưới và dùng nền kính đặc cho hộp thoại để chữ phía sau không xuyên qua. Tên cây tự co trong khung. Unity đạt 2/2 PlayMode, gồm tên tiếng Việt 80 ký tự, thao tác tưới/dừng bằng Dữ liệu mẫu và đổi Sáng/Tối tại Cài đặt.

### Điều chỉnh 21/11 · Hiệu ứng tưới cây

Khi tưới, vòi nối ở hông chậu xuất hiện và đưa nước từ trên xuống phía trước tán. Giọt lớn hơn và tạo gợn nhỏ trên mặt đất. Vòi biến mất khi dừng tưới. Màn Chi tiết, Vườn và AR dùng cùng hiệu ứng mô hình. Hiệu ứng 2D được dành cho cây đang thiếu hiệu ứng từ bản xem 3D, tránh vẽ đè hai lớp. Unity 6000.6.0f1 đạt 4/4 PlayMode cho ảnh tưới, cô lập theo cây, luồng xác nhận/dừng bằng Dữ liệu mẫu và dừng hiệu ứng khi mất kết nối.

### Điều chỉnh 23/11 · Xem cây 3D

Chạm vào mô hình ở Chi tiết hoặc nút **Xem 3D** để mở màn riêng. Kéo để xoay, chụm hai ngón hoặc dùng nút thu phóng. **Đặt lại** khôi phục góc và cỡ ban đầu. Quay lại giữ đúng cây đang xem. Màn 3D dùng cùng mô hình, trạng thái cảm biến và dữ liệu ảnh lá/quả đã lưu trên cây.

Chậu sứ xanh có thân gân, miệng bo và chân đế. Tán lá rộng hơn và các nhánh lệch tự nhiên hơn. Góc xem thấy được mặt đất và miệng chậu. Vòi tưới thu gọn ở hông chậu, hiện cùng dòng nước hướng xuống mặt đất khi cây đang tưới.

Unity 6000.6.0f1 đạt 7/7 ca PlayMode theo phạm vi thay đổi. Đã kiểm vùng chạm và thao tác mở, xoay, thu phóng, đặt lại, quay về, bố cục 1080 × 1920 và 960 × 1920, cùng luồng tưới bằng Dữ liệu mẫu. Kết quả lấy từ Unity trên máy tính. Kiểm chụm hai ngón và hiệu năng trên Android còn chờ thiết bị.

### Điều chỉnh 23/11 · Mô hình cà chua từ GLB của người dùng

Màn Vườn, Chi tiết và Xem 3D dùng thân, tán, chậu, cọc và cảm biến từ `SmartGarden_TomatoPlant_Realistic_PBR.glb`. AR dùng bản giảm lưới. Ảnh một lá chét được căn theo trục cuống–chóp và hợp vào bề mặt cong có sẵn. Số quả vẫn hiển thị theo lần đếm đã lưu. Sau khi xóa ảnh lá, tán trở về chất liệu GLB.

File gốc nằm trong `Assets/_Project/Art/TomatoRealistic/`. Trong Unity, **SmartGarden → Twin → Import Realistic Tomato GLB** tái tạo hai prefab từ file nguồn.

Bản chi tiết có 143 lá chét và 39.704 tam giác. Bản AR có 94 lá chét và 14.912 tam giác tĩnh. Unity 6000.6.0f1 đạt 13/13 ca PlayMode, có ảnh render từ ảnh lá mẫu và kiểm chiều cuống–chóp, lỗ trên lá, lưu/mở lại/xóa theo từng cây, vòng đời texture, mô hình AR mô phỏng và tưới thử. Camera, tracking và hiệu năng của phiên bản này trên Android còn chờ kiểm trên thiết bị.

### Điều chỉnh 23/11 · Quả bám theo chùm trong GLB

Hai bản mô hình dùng lại 16 dáng quả, đài xanh và điểm nối cuống của bốn chùm trong GLB. App chọn quả theo từng chùm, áp màu đã lưu và thu nhỏ quả xanh từ điểm nối cuống. Số đếm của ảnh giữ đầy đủ. Khi ảnh có hơn 16 quả, mô hình hiển thị 16 vị trí có sẵn và ghi rõ giới hạn trong Xem 3D và AR.

Unity 6000.6.0f1 đạt 8/8 PlayMode. Kiểm hình quả, đài và vị trí từ GLB, 0/6/16/129/512 quả, ghép ảnh lá, xoay và xem AR mô phỏng. Đã kiểm ảnh Unity của bản 16 quả ở hai góc và bản 6 quả. Các ảnh dùng số lượng mẫu. Android còn chờ kiểm trên thiết bị.

### Rà soát 23/11 · Ảnh lá, gợi ý đếm và chẩn đoán

Texture lá loại màu của pixel trong suốt khi nội suy ở viền và lỗ lá. Gợi ý đếm bỏ tâm nằm trên phần đệm nhân tạo và gộp hộp trùng theo phần thực sự thấy được trong ảnh. Thử quét thêm bốn vùng chồng lấp trên bộ 40 ảnh phát triển vẫn cho 7 khớp, 1 gợi ý thừa, 13 bỏ sót, nên giữ một lượt chạy theo khung ảnh.

Backend từ chối ảnh chẩn đoán gần như một màu trước khi gọi model, lưu ảnh hoặc tạo kết quả. Màn AR hiển thị lời nhắc chụp lại từ API. Chấm lại model hiện hành đạt 24/68 PlantDoc và 1.416/1.431 PlantVillage. Hai bộ này là đánh giá phát triển. Trọng số và ngưỡng hiện hành giữ theo release.

Kiểm hồi quy đạt 20/20 EditMode, 11/11 PlayMode, 33/33 bài API chẩn đoán và 34/34 bài model server. PlayMode chạy nhận diện quả với ảnh mẫu trong Unity và kiểm luồng chụp lại, lưu theo cây và render lá 3D. Android và ảnh chụp mới ngoài vườn còn chờ xác minh.

## Thứ tự triển khai

| Bước | Làm gì | Mốc hoàn thành |
| --- | --- | --- |
| **0 · Đo bản hiện tại** | Chụp các màn Vườn, Chi tiết, Thêm cây, Marker và AR. Lưu ảnh cùng cỡ màn, cấu hình inset, mode dữ liệu và mã build hoặc snapshot nguồn. Đo mép nền, lề nội dung, thanh đáy và khoảng trắng ở form trước/sau khi mở bàn phím. | Có ảnh mốc đối chiếu. Ghi rõ đâu là Unity mô phỏng, đâu là Android thật. Phân biệt khoảng do Player, system bar và khoảng do layout. |
| **1 · Sửa khung trước** | Chuẩn hóa nền toàn màn, root an toàn, vùng cuộn và thanh đáy. Thử trên Vườn và Thêm cây trước. Rà `SafeArea.cs`, `GardenAppView.cs`, `GardenAppView.Plants.cs` và các phần layout đang tính độ cao riêng. | Hết dải nền bị đứt ở chân; bấm được nút dưới với cử chỉ/ba nút; cuộn tới dòng cuối và thấy lỗi form đúng chỗ. |
| **2 · Dựng mẫu Vườn và AR** | Dựng concept hai màn theo màu/chữ chung rồi hiện thực vào Unity uGUI. Vườn có tiêu đề gọn, trạng thái kết nối rõ, ưu tiên cây cần chú ý khi có dữ liệu, ảnh cây và hành động Thêm cây. AR có camera toàn khung, bảng dưới mở/thu, số đo dễ đọc và cụm hành động rõ. Bản thu gọn thử khoảng một phần ba chiều cao vùng an toàn, bản mở cuộn bên trong và thử giới hạn khoảng 80%, điều chỉnh theo thiết bị. | Có ảnh Unity thật để đối chiếu phong cách và lề. Bảng thu vẫn đọc tên cây và trạng thái; bảng mở vẫn chừa phần camera, chạm được nút và không làm cây 3D lớn lên. |
| **3 · Đồng bộ các màn còn lại** | Áp thành phần đã chốt cho Chi tiết, Cài đặt, Thêm/Sửa/Xóa cây, Marker, chụp lá và kiểm số quả. Nhóm cảm biến theo nội dung; xếp hành động Lưu PDF/PNG phù hợp bề rộng, trình bày marker đúng hình vuông. Nút Lưu dạng chờ dùng chung để tránh bấm lặp. | Các màn dùng cùng lề, kiểu chữ, icon và nút. Hiển thị đúng trạng thái đang tải, trống, mất kết nối, lỗi và dữ liệu mẫu. Luồng quay lại giữ đúng cây. |
| **4 · Kiểm hồi quy và bản Android** | Tái sử dụng các test Navigation/SelfService/FieldLens/LeafFruit. Bổ sung ca đo hình học khi bộ test hiện tại chưa bắt được lỗi lề/đáy. So ảnh trước/sau ở cùng profile và kiểm APK trên Honor. | Các tiêu chí bên dưới đạt hoặc được ghi rõ còn thiếu bằng chứng. APK chỉ gắn với kết quả kiểm của chính bản đó. |

Trong mọi bước, giữ liên kết giữa UI và đúng `plantId`, khả năng thêm/sửa/xóa, file marker đã cấp, tỷ lệ in 8 × 8 cm, quy tắc chụp/crop và trạng thái xác nhận/dừng bơm. Kiểm lệnh tưới bằng Mock/dry run. Sửa UI dựa vào bề mặt hiện có, chia theo màn nhỏ để có thể kiểm và đối chiếu riêng.

## Kiểm chứng trước khi chốt một lượt UI

| Nhóm | Cách kiểm và tiêu chí |
| --- | --- |
| Màn hình | Ảnh Unity ở `1080 × 1600`, `1080 × 1920`, `1080 × 2400` và một profile hẹp tương đương `320 × 640` đơn vị tham chiếu mobile. Giả lập vùng an toàn có mép trên/dưới khác 0. Trên Honor, thử điều hướng cử chỉ, ba nút và bàn phím. |
| Lề, đáy và cuộn | Kiểm rect thực sau khi layout: các vùng chạm thiết yếu nằm trong vùng an toàn, nội dung nằm trong lề theo profile, thanh đáy không lấn mép, cuộn hết thấy toàn bộ phần tử cuối. So ảnh quanh chân màn để thấy nền app khớp với phần nền dưới thanh. Ngưỡng lề và khoảng trống theo bảng chuẩn trên. |
| Tên và dữ liệu | Tên tiếng Việt dài 80 ký tự, tên ngắn, 0/1/3/nhiều cây. Kiểm trạng thái mất kết nối, dữ liệu cũ và chưa ghép cảm biến, loading/lỗi lưu. Kiểm nhãn, số đo và nút quan trọng không bị cắt. Đối chiếu với dữ liệu thật được phép dùng hoặc mẫu cố định. |
| Luồng chính | Vườn ↔ Chi tiết ↔ AR, thêm/sửa/xóa cây, xuất PDF/PNG, mở/thu bảng AR, mất marker/quét lại, chụp/hủy/chuyển cây và xác nhận/dừng tưới bằng Mock. Android kiểm bàn phím, nút Back, picker và vùng dưới thanh hệ thống. |
| So sánh hình ảnh | Dùng ảnh đã duyệt cùng snapshot, hồ sơ thiết bị, dữ liệu mẫu, font và theme. Kiểm vùng quan trọng bằng ràng buộc layout rồi xem ảnh. Với AR, cố định ảnh nền camera trong lần so giao diện; camera thật được kiểm riêng. Chỉ đổi ảnh chuẩn khi khác biệt là chủ ý và đã ghi lý do. Kiểm hiệu năng AR trên cùng máy và kịch bản trước/sau khi thay cách bố trí. |

## Tiếp tục công việc mà giữ cùng một thiết kế

1. **Mở tài liệu này trước.** Đọc trạng thái dưới đây, ảnh chuẩn cuối cùng, phiên bản thiết kế và trạng thái `git status`. Repo hiện có công việc chưa commit, nên mã commit một mình chưa đủ để nhận diện ảnh hoặc APK. Khi có snapshot thử, ghi thêm manifest/hash nguồn liên quan và mã APK tương ứng.
2. **Một nguồn giá trị trong Unity.** Khi triển khai bước 1–2, tập trung lề, chữ, màu, bo góc và quy tắc thanh đáy vào theme/helper dùng chung, ưu tiên mở rộng `Palette`, `SurfaceGraphic` và factory hiện có. Tài liệu này mô tả ý đồ và tiêu chí. Nếu chốt giá trị khác sau khi xem ảnh, cập nhật theme và tài liệu cùng lượt. Màn mới phải dùng thành phần chung trước khi tạo biến thể.
3. **Mỗi lượt chốt một phần có thể kiểm.** Ghi màn bị ảnh hưởng, thứ gì thay có chủ ý, ảnh đối chiếu và ca kiểm. Khi thay theme/chrome dùng chung, chụp lại tối thiểu Vườn, Thêm cây, Marker và AR để phát hiện thay đổi dây chuyền.
4. **Cuối lượt cập nhật trạng thái ngay tại đây.** Ghi bước vừa xong, ảnh hoặc test, profile đã kiểm, chỗ còn thiếu, phiên bản giao diện và hành động kế tiếp. Phân biệt `đã triển khai`, `đã kiểm Unity` và `đã kiểm Android`. Giữ một ảnh chuẩn đã duyệt cho mỗi màn và không lấy ảnh giữa chừng làm mốc lần sau.

| Bước | Trạng thái |
| --- | --- |
| 0 | Lượt mới khóa nguồn/ảnh 0.7.16, chụp 40 cặp trước/sau cùng dữ liệu trên PC và thêm hai ảnh sau sửa để thấy thứ tự Chi tiết. Đo pixel theo mật độ mô phỏng 320/360 dp, 1080×1600/1920, hai theme và chữ 100%/130%. Chưa đo phần hệ thống và thao tác vật lý trên Honor. |
| 1 | Khung, vùng cuộn, thanh đáy và form đã qua cổng PlayMode. Làm mới có mặt nhìn 30 dp, vùng chạm 48 dp; Dừng và chân Lưu/Hủy giữ ưu tiên thao tác. Popup native có kiểm ô nhập, con trỏ và toàn bộ lỗi trong khung cao 280 px. |
| 2–3 | Vườn ưu tiên cây cần chăm sóc và giữ vị trí khi telemetry đổi; thẻ phụ gọn. Chi tiết giữ số đo chính/cảnh báo đầu màn, tiếp đến xem cây và số đo còn lại, rồi mới thẻ tưới gọn. Dừng cố định trên thanh điều hướng khi bơm cần chú ý, vẫn bấm được sau cuộn. AR giữ nút Dừng đúng cây ngoài bảng, Thu gọn đủ chữ và thanh chọn quả cố định. Các luồng khác giữ bằng chứng/giới hạn của 0.7.16. |
| 4 | Nguồn cuối 0.7.17 đạt 187/187 EditMode, 113/113 PlayMode và 8/8 kiểm tập trung. Native 17/17 là kết quả 0.7.16, không chạy lại; Java/bridge/palette giữ nguyên hash. Đã review độc lập nguồn, ảnh, thao tác và ảnh chụp 512 px; APK 0.7.17 (24) qua package/chữ ký/CRC/hash và đã chép vào Builds dưới tên riêng. JNI, Laban, camera và vùng chạm vật lý Honor còn ở cổng thiết bị riêng. |

Bảng trạng thái trên ghi mốc bố cục 0.7.17 ngày 08/12/2026. Các ghi chép dưới đây giữ lịch sử từng bản; [hồ sơ 0.7.17](../../unity/evidence/detail-watering-20261208/README.md) được giữ nguyên. QA trạng thái Vườn/AR mới nhất trên nền 0.7.18 ở [hồ sơ QA 0.7.18](../reviews/evidence/qa-0718-20261208/README.md).

Kiểm chứng lượt 19/11: mã Runtime Editor, Runtime Android và PlayModeTests đều biên dịch đạt. Các test mới bao phủ lưu chế độ, giữ nội dung Cài đặt đang nhập, nút quay về, trạng thái thu/mở bảng AR và đường Dừng của đúng chậu. Chờ license Unity để chạy test và chụp UI thật. [Chi tiết kiểm chứng](../../unity/evidence/mobile-controls-20261119/SUMMARY.md).

Điểm tiếp tục ngày 18/11: Roslyn biên dịch thành công mã Vườn kính cho Editor, Android và PlayModeTests. Lượt Unity Editor `6000.6.0f1` gần nhất dừng trước import với mã `198` vì thiếu quyền dùng Editor. Khôi phục Unity Hub/giấy phép, chạy các ca `MobileFoundation*`, điều hướng, marker và AR capture, chụp lại mọi màn có dùng theme chung. Kiểm riêng bàn phím, chân màn và bảng AR trước nền camera sáng trên Honor. Giao diện Unity hiện dùng chuyển sắc và lớp màu kính, chưa lấy hình camera để blur trực tiếp. Kiểm ảnh mẫu riêng với ảnh Unity thật sau khi chạy được. [Mã khung](../../unity/SmartGardenAR/Assets/_Project/Scripts/UI/GardenAppView.MobileLayout.cs) · [Ca PlayMode](../../unity/SmartGardenAR/Assets/_Project/Tests/PlayMode/MobileFoundationTests.cs) · [Kết quả biên dịch](../../unity/evidence/mobile-glass-20261118/results.json) · [Log Unity](../../unity/evidence/mobile-ui-20261118/mobile-play.log).

### Kiểm chứng 07/12 · Chỉnh kết nối và ảnh chụp

Giữ popup Android hiện có trong `ConnectionEditor.java` và `GardenAppView.AndroidConnection.cs`: EditText native, màu theo Palette, hai theme, nút Hủy/Lưu và form cuộn. Đã render chính Android View bằng Robolectric API 34/NATIVE; 8/8 kiểm đạt, gồm sáng/tối, khung ngắn 280 px, nhập/dán/sửa giữa chuỗi, chuyển ô, che khóa, giữ bản nháp và callback. [Ảnh sáng](../../unity/evidence/connection-popup-20261207/pc-verification/native/popup-light.png), [ảnh tối](../../unity/evidence/connection-popup-20261207/pc-verification/native/popup-dark.png) và [review bố cục](../../unity/evidence/connection-popup-20261207/pc-verification/native-visual-review.md).

Payload Lưu native được chuyển nguyên giá trị giả tới Unity Editor để kiểm SaveSettings thật. PlayMode bridge đạt 1/1; fixture chỉ đọc trả GET /health 200 và đúng `pot-03`, `pot-04`, không có yêu cầu ghi. JNI trong Android Player và bàn phím/resize thực vẫn cần Honor.

Ca chụp từng lỗi ở 640×480 được chạy đúng Game view 1080×1920. Đã sửa fixture roster/binding, phép chuyển tọa độ crop ở runtime cho nguồn UV có gốc trên, và cách lấy ảnh tham chiếu trong test trên Vulkan. Ca gốc đạt 1/1 trên từng backend Direct3D12 và Vulkan: ảnh 512×512, 25/25 điểm màu khớp hoàn toàn, HUD/twin có trước chụp và không có trong ảnh. Giữ toàn bộ ngưỡng và điều kiện hủy trước suy luận; không đổi model/ngưỡng mô hình.

APK 0.7.14 (21) đã build thành công ở staging, 0 lỗi; package/chữ ký/CRC/hash đã được kiểm độc lập trước khi chép sang `unity/SmartGardenAR/Builds/SmartGarden-v2-garden-dialog-20261207-r2.apk`. SHA-256 `43682fb0c939b405df369b60952e79710449aab66b45a89be4f49dbae3463813`. Bản 0.7.13 (20), rollback 0.7.12 (19) và báo cáo cũ giữ nguyên hash. Chưa cài lên Honor trong lượt PC. Bước kế tiếp cần Honor để kiểm Laban/resize thật, callback Android tới Unity, kết nối fixture từ APK và camera/marker thật. [Bằng chứng PC và giới hạn](../../unity/evidence/connection-popup-20261207/pc-verification/README.md).

### Kiểm chứng tiếp · Chỉnh kết nối và an toàn thao tác 0.7.15

Mốc 0.7.14 và 8 ca native ở trên được giữ để đối chiếu. Bộ 8 ca cũ chưa kiểm nút Kiểm tra kết nối từ Android đang hiển thị hoặc toàn bộ thông báo sau Lưu sai; vì vậy không chứng minh hai lỗi này đã hết. Lượt này tái hiện lỗi nguồn cũ 2/2 và sửa đúng thao tác người dùng.

Giữ EditText native và nhận diện Smart Garden. Thêm **Kiểm tra kết nối** ngay trong popup, dùng bản nháp URL/khóa: GET health công khai rồi GET roster có xác thực. Kiểm không lưu cấu hình hay đổi vườn; health 200 không thay thế kiểm khóa, roster rỗng 200 vẫn hợp lệ. Có tiến trình/lỗi/timeout, chống bấm lặp và chặn phản hồi cũ khi sửa/Hủy/đổi phiên. Hủy không lưu; Lưu có mã phiên và chỉ xử lý một lần. Lưu ngoại tuyến ghi rõ chưa kết nối.

Form và kết quả cuộn, Hủy/Lưu cố định ở chân popup. Sau Lưu sai, đúng ô cùng toàn bộ lỗi tự vào vùng nhìn và giữ qua IME resize. Không thu nhỏ chữ hoặc dựng lại form theo từng ký tự. Native API 34/Robolectric NATIVE đạt **14/14**, gồm chạm qua Android View, URL sai/khóa trống ở 320 dp × 280 px, font 200%, vùng chạm ít nhất 48 dp, nhập/dán/sửa giữa chuỗi, con trỏ, Next/Done, hủy và phản hồi HTTP trả muộn. [Ảnh Sáng/Tối và trước/sau](../../unity/evidence/connection-ux-20261207/native/README.md).

Rà Vườn/Chi tiết/Cài đặt/AR/lá/quả/cảm biến/bơm đã sửa kết quả bị thanh đáy che, dữ liệu trả muộn từ vườn cũ, cây đang xem bị xóa, JSON null bị hiểu là roster hợp lệ, chụp hoặc xử lý khi marker đổi, thoát khi đang chẩn đoán/đếm, thông báo quyền camera và đường Dừng đúng cây. ON vẫn cần xác nhận, tối đa 30 giây, nghỉ ít nhất 60 giây, không tự gửi lại; HTTP 202 chỉ là đã gửi, DONE mới là xác nhận. Chỉ dùng mock/API giả lập để kiểm lệnh.

Source cuối đạt **187/187 EditMode**, **104/104 PlayMode** tại Direct3D12 1080×1920, gồm đúng 96 ca baseline + 8 hồi quy. Ảnh chụp 512×512, 25 mẫu màu khớp, 0 HUD/twin trong ảnh; giữ model/ngưỡng và bất biến capture. Hai gate riêng RealBackend/LiveEsp32 cần môi trường thật chưa hoàn tất, không nằm trong bộ ứng dụng baseline. [Kết quả và ma trận phạm vi](../../unity/evidence/connection-ux-20261207/README.md).

APK **0.7.15 (22)** build Succeeded/0 lỗi, đã kiểm độc lập package/chữ ký/CRC/manifest nguồn và tạo mới `unity/SmartGardenAR/Builds/SmartGarden-v2-connection-ux-20261207.apk`. SHA-256 `13e2976fe7593f0964c3192434cd40fc763c3fa2b418375fcea2650bafede693`. Giữ nguyên APK 0.7.14 và rollback. Chưa cài lên Honor; tiếp theo chỉ cần thiết bị để kiểm Laban/resize/Back, JNI Java → Unity Player, nhập và kiểm kết nối từ APK, quyền camera và marker pot-03/pot-04 thật. Không bật bơm thật.

### Kiểm chứng 08/12 · Ưu tiên số đo và thao tác ngoài vườn

Mốc trước là nguồn 0.7.15 (22), khớp từng byte với manifest đã kiểm. Màn Chi tiết đưa độ ẩm, nhiệt độ và tuổi số đo lên đầu; preview 3D ngắn hơn và Xem 3D vẫn riêng. Làm mới dùng biểu tượng 30×30 dp nhưng vùng chạm 48×48 dp, có tên trợ năng, phản hồi tải và chống gửi lặp. Khi bơm đang chạy hoặc chưa chắc đã tắt, Dừng thành thao tác chính; AR giữ đầy đủ tên/mã cây cần dừng kể cả khi nhận marker cây khác.

Thẻ Vườn phụ giảm trang trí/khoảng trống, chuyển một cột khi hẹp. Cây cần chú ý được đưa lên đầu ở dữ liệu đầu, sau đó giữ vị trí. Bản đồ giữ đối tượng/ID khi chỉ đổi thẻ nổi bật và có nhãn hàng/cột khi xếp dọc. Bảng AR hiển thị đủ Thu gọn. Chỉnh quả có Quả x / n, Trước/Sau, chọn điểm gần và Thêm quả cho một lần chạm; ảnh dày dùng chấm phụ theo diện tích còn lại, giữ nổi quả đang chọn. Không đổi số đếm, mô hình hay ngưỡng nhận diện để lấy kết quả đẹp hơn.

Đã sửa trạng thái HTTP đồng bộ bị kênh tức thời ghi đè và health 200/degraded bị hiểu là sẵn sàng. Cấu hình đã lưu, khóa hợp lệ và dịch vụ sẵn sàng là ba thông tin riêng. Native 17/17 dùng Android View thật, fixture GET chỉ đọc, khóa giả, khung thấp và chữ 200%; callback qua stub, chưa JNI trong Android Player.

Cổng nguồn cuối **187/187 EditMode, 112/112 PlayMode**, đúng discovery thực (111 ca ứng dụng + một ca chụp bổ sung) và giữ đủ 104 ca PlayMode mốc. Có ảnh Vườn/Chi tiết ở 16 hồ sơ và AR ở 8 hồ sơ bao phủ 320/360 dp, 1080×1600/1920, Sáng/Tối và chữ lớn. Ảnh chụp sạch vẫn 512×512, 25/25 điểm màu khớp và 0 HUD/twin; toàn bộ kiểm và ngưỡng giữ nguyên. Lỗi scene/camera của fixture Twin đã tái hiện, cô lập và thêm hậu điều kiện dọn scene; không sửa model production. Hai ca backend/ESP32 thật chưa chạy.

APK 0.7.16 (23) đã build ở staging, qua kiểm package `com.smartgarden.ar.v2`, chữ ký khớp bản trước, CRC và review độc lập; đã chép sang `unity/SmartGardenAR/Builds/SmartGarden-v2-readable-garden-20261208.apk` mà không ghi đè bản cũ. SHA-256 `9f7d95ddfce56e41ef72951c02634936e6bf3eeb6a1e7b66a642b3f7bd3171ff`. Chưa cài hoặc thao tác trên Honor. [Biên bản APK](../../unity/evidence/garden-readability-20261208/release-0.7.16/independent-apk-review.json).

[Ảnh trước/sau và số đo](../../unity/evidence/garden-readability-20261208/README.md) · [Review độc lập](../../unity/evidence/garden-readability-20261208/release-harness/final-gate-review.md) · [XML nguồn cuối](../../unity/evidence/garden-readability-20261208/final-suite-r4/PlayMode.xml) · [Phạm vi các luồng](../../unity/evidence/garden-readability-20261208/coverage-notes.md).

Bước tiếp theo trên thiết bị thật: JNI/nhập và kiểm kết nối từ APK, Laban/Back/resize, TalkBack, vùng chạm thực và độ đọc ngoài trời, quyền camera và marker pot-03/pot-04. Chưa yêu cầu cắm Honor trong lượt PC; không bật bơm thật.

### Kiểm chứng 08/12 · Thứ tự Chi tiết và thẻ tưới 0.7.17

Mốc trước là 0.7.16 (23), đủ 2.292 tệp khớp manifest và có ảnh cùng dữ liệu trước sửa. Chi tiết nay đặt xem cây và toàn bộ số đo hiện tại trước thẻ Tưới nước, cách hàng thông số 8 dp. Thẻ bỏ câu hướng dẫn lặp và giảm khoảng đệm, không giảm chữ hoặc vùng chạm. Ở 1080×1600, chiều cao thẻ thường giảm từ 173,07 xuống 137,04 dp tại 320 dp/chữ 100%; 265,22 xuống 196,67 dp tại 320 dp/chữ 130%; 173,67 xuống 137,33 dp và 209,67 xuống 143,00 dp ở hai cỡ chữ tương ứng tại 360 dp. Làm mới vẫn nhìn 30×30 dp và chạm 48×48 dp.

Khi bơm đang chạy, đang chờ hoặc chưa chắc đã tắt, cùng nút Dừng và trạng thái chuyển ra vùng cố định trên thanh điều hướng; nội dung cuộn chừa chỗ, không thêm đường gửi lệnh. Vùng chạm Dừng là 296×48 dp tại 320 dp và 328×48 dp tại 360 dp, giữ vị trí sau cuộn. Đã bấm qua UI bằng mock, kiểm đúng cây, chống OFF lặp khi đang chờ, phản hồi trả muộn, Hủy xác nhận và modal chặn chạm xuyên. Xác nhận bật, tối đa 30 giây, nghỉ 60 giây, không tự gửi lại ON và model/ngưỡng giữ nguyên.

Nguồn cuối đạt **187/187 EditMode, 113/113 PlayMode**, kiểm tập trung **8/8**. Bộ chụp có 40 cặp ảnh/JSON ở 320/360 dp, 1080×1600/1920, Sáng/Tối, chữ 100%/130%, thêm hai góc cuộn sau sửa để nhìn thứ tự. Đo vùng chạm theo pixel/mật độ, không dùng canvas làm dp. Giữ ảnh chụp 512×512, 25/25 điểm màu khớp và 0 HUD/twin. Native 17/17 là bằng chứng 0.7.16 trên Java/bridge/palette không đổi, chưa chạy lại. Hai ca backend/ESP32 thật chưa chạy.

APK **0.7.17 (24)** build Succeeded/0 lỗi, kiểm độc lập đạt package `com.smartgarden.ar.v2`, chứng thư khớp năm APK trước, 733/733 CRC và hash; đã tạo mới `unity/SmartGardenAR/Builds/SmartGarden-v2-detail-watering-20261208.apk`. SHA-256 `340f1427d99fee3f2f1c9b0070d3e79247533dad77d3ac91a2efc087cfd22a18`. Bản 0.7.16 và rollback được giữ nguyên. Không cài hoặc thao tác trên Honor; không bật bơm thật/flash. Chưa yêu cầu cắm máy.

[Ảnh và phép đo trước/sau](../../unity/evidence/detail-watering-20261208/README.md) · [Review nguồn cuối](../../unity/evidence/detail-watering-20261208/review/final-gate-review.json) · [Review APK](../../unity/evidence/detail-watering-20261208/release-0.7.17/independent-apk-review.json) · [Biên bản chép APK](../../unity/evidence/detail-watering-20261208/release-0.7.17/apk-promotion.json).

### QA 08/12 · Trạng thái danh sách cây trên nền 0.7.18

Mốc source khớp đủ 2.296 tệp của bản quét bốn chậu 0.7.18 (25). Vườn/AR nay dùng trạng thái roster riêng: chưa tải/lỗi tải không hiện 00 cây hoặc hướng dẫn thêm marker; GET có xác thực trả 200 `[]` mới xác nhận vườn rỗng. Cache có cây được giữ khi mạng lỗi; cache hỏng không bị viết lại; phản hồi cũ và phiên cấu hình cũ bị chặn. Health degraded, WebSocket ngắt và local-delete không tự xác nhận một vườn rỗng. Khi roster rỗng hợp lệ hủy chụp AR, lời nhắc được cập nhật sau khi dọn target.

Kiểm mã cuối: **187/187 EditMode; 122/122 ca PlayMode duy nhất qua hai lượt 108 + 14**, giữ đủ 117 ca mốc và thêm đúng 5 ca roster; kiểm tập trung 16/16. Ảnh trước/sau cùng 1080 × 1920 có Vườn và AR, sáng/tối, chưa tải và rỗng được xác nhận. Lượt 390 × 844 và lỗi bộ lọc dấu nháy được giữ nguyên log; cấu hình chạy lại đã sửa, không hạ assertion. Ảnh chụp vẫn 512 × 512, 25 điểm màu khớp, 0 HUD/twin. Quét bốn slot/ID, chủ phiên chụp và chủ lệnh Dừng giữ nguyên; kiểm marker native Windows dùng ảnh tổng hợp, không camera thật.

Nhánh bệnh lá xác nhận hai fixture tổng hợp được backend chấp nhận ở ngưỡng 0,60. Đã đo 1.073 ảnh khớp locked test (471 trong bốn lớp, 602 ngoài lớp); tăng 0,70 loại thêm 66 lá trong phạm vi, gồm 40 ảnh đoán đúng. Giữ model/ngưỡng; lỗi chất lượng còn mở và còn 1.676 ảnh chưa đo. Không build/cài APK, thao tác Honor hoặc bơm thật; RealBackend/LiveEsp32 và kiểm thiết bị do tester thực hiện riêng. [Mã, số liệu, ảnh, lệnh tái hiện và giới hạn](../reviews/evidence/qa-0718-20261208/README.md).

### Tài liệu tham chiếu

- [Android Edge-to-edge](https://developer.android.com/design/ui/mobile/guides/layout-and-content/edge-to-edge) và [vùng chạm, tương phản Android](https://developer.android.com/guide/topics/ui/accessibility/apps).
- [Unity Screen.safeArea](https://docs.unity3d.com/6000.6/Documentation/ScriptReference/Screen-safeArea.html) và [Canvas Scaler](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/script-CanvasScaler.html).
- [Unity uGUI skill](https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/skills/ui-ugui/SKILL.md), [Impeccable](https://github.com/pbakaus/impeccable/blob/main/.agents/skills/impeccable/SKILL.md) và [better-ui](https://github.com/jakubkrehel/skills/blob/main/skills/better-ui/SKILL.md). Dùng nguyên tắc bố cục và chi tiết thị giác với uGUI, kiểm ảnh bằng Unity/Android.


### Chốt nguồn chính và APK 0.7.19 (26) · 08/12/2026

Nguồn chính duy nhất là `unity/SmartGardenAR`. Đã đối chiếu đủ 2.298 tệp với mã QA 0.7.18 đã bàn giao, giữ giao diện Chi tiết theo thứ tự xem cây/thông số trước Tưới, Làm mới gọn, bốn slot AR và bản sửa phân biệt chưa đồng bộ/mất kết nối với roster rỗng có xác thực. Nguồn chính đã lưu version 0.7.19/code 26; chỉ ba trường ProjectSettings đổi so với QA: bundleVersion, AndroidBundleVersionCode và insecureHttpOption.

Review APK đầu phát hiện cờ HTTP bị tắt, khác bản 0.7.18. Đã giữ riêng candidate bị loại, đặt AlwaysAllowed vào nguồn chính và build lại bằng cache. Bản cuối có `usesCleartextTraffic=true`, package `com.smartgarden.ar.v2`, chứng thư ký v2 khớp 0.7.18, BuildReport Succeeded/0 lỗi và 730/730 mục ZIP qua CRC. Đã chép tạo mới vào Builds dưới tên `SmartGarden-v2-main-0.7.19-20261208.apk`; SHA-256 `5f3da96474887b0bed772e0bbea058dd5c38adc091afa124c6995d6ac11a6a32`. Giữ nguyên hash của 19 APK cũ.

Bản build dùng một bản sao riêng được kiểm hash từ nguồn chính để bảo toàn phiên Unity đang mở; `.utmp/honor-pot04-20261207-201101` chỉ dùng cho ca thử PC, không cung cấp đầu vào APK. Mã runtime giữ đúng bản QA: 187/187 EditMode, 122/122 PlayMode duy nhất qua hai XML 108+14. Lượt này chạy thêm ca chụp AR mock 1/1 ở 1080×1920, thấy bốn chậu và ba nút chọn chậu còn lại. Có 13 ảnh đối chiếu đã giữ nguyên byte và một ảnh AR mới; không gọi đây là kiểm camera Honor.

[Handoff bản chính và đường dẫn APK duy nhất](../../unity/evidence/release-0.7.19-20261208/README.md) · [Ảnh giao diện](../../unity/evidence/release-0.7.19-20261208/anh-giao-dien.md) · [Review APK độc lập](../../unity/evidence/release-0.7.19-20261208/review/independent-apk-review.json).

Các tiến trình build/test đã kết thúc; helper tạm gỡ khỏi nguồn, cấu hình staging thử được khôi phục nguyên byte, phiên xem trước có sẵn giữ mở. Chưa cài hay điều khiển Honor. Tester còn kiểm cập nhật giữ dữ liệu, JNI/IME và camera/quét marker vật lý. Không đổi model/ngưỡng; vấn đề chẩn đoán ảnh ngoài bốn lớp vẫn mở theo QA. Không reset, stage, commit, push, deploy, flash hoặc dùng bơm thật.


## Bàn giao 09/12/2026 — 0.7.20 (27), đúng mã vườn và một lần Chụp lá

Mốc 0.7.19/code 26 được giữ nguyên. Nguồn chính vẫn là `unity/SmartGardenAR`; sửa AR để người dùng mở **Mã chậu trong vườn**, xem tên/mã/chế độ, lấy đúng PNG và phân biệt chưa nhận hình với tải/nạp mã thất bại. Không đổi ảnh đã cấp, không tự biến pot-04 của Live thành mã trong Dữ liệu mẫu. Hai mã màu mẫu 01/02 vẫn được giữ; bốn slot AR không giảm. PNG xuất và RGB đăng ký EasyAR được đối chiếu native Windows, giữ hash qua tiến trình mới.

Luồng lá chỉ còn **Chụp lá → Xác nhận** một lần. Một JPEG phục vụ chẩn đoán và tách/lưu lá 3D của cùng cây; sửa lá tùy chọn nằm trong cùng màn xem lại. Tách/ghi ảnh lỗi giữ ảnh cũ; mạng lỗi báo trạng thái chẩn đoán riêng và vẫn lưu lá cục bộ nếu đạt. Hủy, đổi cây/vườn/nguồn và phản hồi muộn không ghi nhầm. Đã sửa footer/công cụ mới đạt vùng chạm 48 dp ở profile 320/360 dp; kiểm Dừng mock sau mất marker vẫn chạm đúng cây. Giữ thứ tự Xem cây/thông số trước Tưới, Làm mới gọn và phân biệt roster chưa đồng bộ/rỗng.

Source cuối đạt 187/187 EditMode và 132/132 PlayMode ứng dụng (123 ca mốc + 9 mới). XML nguyên bản có 134 ca: 132 đạt, một ca backend thật trượt tiền điều kiện khóa/harness, một ESP32 thật bỏ qua vì thiếu khóa; không gọi tất cả 134 PASS. Ảnh chụp vẫn 512×512, giữ kiểm pixel/HUD/twin. Ảnh UI là Unity PC, HTTP loopback dùng camera/kết quả tổng hợp; chưa nghiệm thu Android hoặc độ đúng bệnh lá.

APK mới `SmartGarden-v2-main-0.7.20-20261209.apk`, version 0.7.20/code 27, SHA-256 `6deeb9e5eaf1fb71c1b63204465b6d0b66b21e73090a307dafb3c1d8ac6841c8`. Package/chữ ký khớp bản trước, CRC 730/730, release/ARM64 và giữ HTTP LAN. Build dùng bản sao đã đối chiếu hash với 2.306 tệp nguồn chính; giữ 20 APK cũ và mọi WIP. Không thay model/ngưỡng, không thao tác Honor, bơm thật/ESP32 hoặc git history.

[Bàn giao và APK](../../unity/evidence/marker-leaf-20261209/README.md) · [PNG kèm tên/chế độ](../../unity/evidence/marker-leaf-20261209/markers/README.md) · [Hồ sơ kiểm độc lập](../../unity/evidence/marker-leaf-20261209/review/independent-final-app-suite.json). Tester tiếp tục kiểm cập nhật giữ dữ liệu, camera/khởi động lại Android, quét bốn mã đúng vườn và các nhánh Chụp lá trên Honor.


## Bàn giao 10/12/2026 — 0.7.21 (28), mã đen trắng và PDF ngoại tuyến

Nguồn chính vẫn là `unity/SmartGardenAR`. Hai mã mặc định pot-01/pot-02 đổi sang hai hoa văn đen trắng riêng, giữ ID cây; PNG đóng gói, cache mới, ảnh EasyAR và tệp in dùng cùng byte. Giữ mã 03/04 đã cấp, roster/ảnh lá và dữ liệu cũ. Bộ hình thử trước từng thiếu pot-04 khi khởi động lạnh; bộ hình phối hợp cuối được chọn sau đối chứng và qua lại đầy đủ Mock/Live, nhận bốn mã, từ chối nhãn màu cũ và đọc cache qua tiến trình mới. Không hạ ngưỡng hay đổi tracking sản xuất để lấy PASS.

Lưu PDF từ Chi tiết cây hoạt động cả Dữ liệu mẫu ngoại tuyến và Live: A4, tên/mã/chế độ đúng, ảnh đầy đủ 80 × 80 mm, chữ tiếng Việt và dấu cắt ngoài viền. Đã kiểm lưu/mở lại/hủy bằng DocumentsUI Android API 34 trên PC với Activity sản xuất và callback harness; chưa gọi đây là toàn luồng Unity JNI trên Honor.

Camera AR bỏ hẳn nút danh sách mã. Trạng thái ngắn nằm cạnh Quay về, các nút đổi chậu ở hàng sau. Ảnh đối chiếu cùng dữ liệu/profile, đo 320/360 dp, 1080×1600/1920, sáng/tối và chữ 100/130/200%; Quay về/Dừng giữ vùng chạm ít nhất 48 dp. Giữ Dừng đúng cây sau mất mã, một lần Chụp lá cho chẩn đoán và lá 3D, bốn chậu, thứ tự Xem cây/thông số trước Tưới, Làm mới gọn và phân biệt vườn rỗng/chưa đồng bộ.

Nguồn cuối 2.313 tệp, manifest `0d2ec3880d84b9f9bef22e76b9bf53efd1e29fd2de358ddc19a52510ac24fa54`: 187/187 EditMode, 136/136 tên ca PlayMode ứng dụng trên năm nhóm cùng nguồn; backend cô lập 46/46, Java/Robolectric 7/7, PDF 7/7. Giữ riêng hai điều kiện ngoại vi: một backend thật thiếu khóa trượt trước khi tạo client, một ESP32 thiếu khóa bỏ qua; không coi đã kiểm phần cứng. Các lượt thất bại lịch sử và sửa thứ tự dọn tài nguyên fixture native vẫn có trong hồ sơ.

APK `SmartGarden-v2-main-0.7.21-20261209.apk`, 0.7.21/code 28, 133.629.192 byte, SHA-256 `348f0d9e93a38ca21b4715f16969e40a966bf75abae35ac1abc9e45ec14a3156`; package/chữ ký khớp bản trước, CRC 733/733, release ARM64 và HTTP LAN giữ nguyên. Kiểm trực tiếp APK xác nhận hai Issued PNG và font PDF khớp nguồn, Activity/DEX/callback có trong gói. Đã chép tạo mới vào Builds và băm lại; 21 APK cũ giữ nguyên. Build/test đã kết thúc, không còn Unity/Gradle của lượt này. Backend mới chưa deploy; cập nhật app và thay nhãn 01/02 trước khi operator cập nhật riêng API. Không đổi model/ngưỡng, không dùng Honor/bơm thật/flash hay stage/commit/push/deploy.

[Bàn giao chính, APK và tệp in](../../unity/evidence/marker-pdf-ar-20261209/README.md) · [Ảnh trước/sau AR](../../unity/evidence/marker-pdf-ar-20261209/handoff-0.7.21/images/ar-camera-before-after.png) · [Ảnh trước/sau marker](../../unity/evidence/marker-pdf-ar-20261209/handoff-0.7.21/images/markers-before-after.png) · [Kiểm định độc lập](../../unity/evidence/marker-pdf-ar-20261209/INDEPENDENT-QA.md). Tester kiểm tiếp cập nhật giữ dữ liệu, quét/in mã đúng chế độ, camera/khởi động lại, JNI/bộ chọn tệp và Chụp lá trên Honor.
