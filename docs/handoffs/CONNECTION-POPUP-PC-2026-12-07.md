# Bàn giao Smart Garden AR v2 — 07/12/2026

## Kết quả

Đã hoàn tất phần kiểm PC cho popup “Chỉnh kết nối”, sửa lỗi hướng ảnh chụp và tạo APK 0.7.14 (21). APK đã được kiểm độc lập rồi chép vào Builds bằng tên riêng. Chưa thao tác hoặc cài bản mới lên Honor; bản cuối đã xác minh trên Honor vẫn là 0.7.12 (19).

Workspace: `D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2`.

## APK dùng cho bước Honor

- Package: `com.smartgarden.ar.v2`.
- Phiên bản: **0.7.14 (21)**; ARM64; min SDK 26 / target SDK 36.
- File: `D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2\unity\SmartGardenAR\Builds\SmartGarden-v2-garden-dialog-20261207-r2.apk`.
- SHA-256: `43682fb0c939b405df369b60952e79710449aab66b45a89be4f49dbae3463813`.
- Dung lượng: 132.790.060 byte. Unity 6000.6.0f1: Succeeded, 0 lỗi, 282,7425588 giây.
- CRC: 733/733 ZIP entries hợp lệ. Chữ ký v2 một signer, khớp bản 0.7.12 (19) đã xác minh và 0.7.13 (20).
- SHA-256 chứng thư: `f434f3715fb5031df606cfb5abde40b1bbd5f10d841e09a774a8ba2d43f224e0`.

Hash bản đích khớp bản staging đã kiểm. Không ghi đè APK nào: 0.7.13 vẫn có hash `e1ecc125d6b9ba41cdb33106d7bbb57bf31f81bdc819121f42488fec93f2b734`; rollback 0.7.12 vẫn có hash `ab8116719780d939604243efa61cfdecd105573f12c1f53486d70ea450d09bfb`. Báo cáo build cũ cũng giữ nguyên hash.

## Popup và kết nối

Giữ nguyên bản sửa Java và C# theo Palette đã có. Android View thật được render bằng Robolectric 4.14.1, API 34, graphics NATIVE. Đã xem sáng/tối và khung ngắn 280 px đối chiếu với Cài đặt Unity; chữ tiếng Việt, màu, khoảng cách, focus, con trỏ và hai nút đều đạt. Ảnh khung ngắn mô phỏng resize, chưa chạy IME/Laban thật.

Đã tự gõ, dán, sửa giữa chuỗi, xóa, chuyển ô, giữ bản nháp và con trỏ qua resize; khóa được che. Hủy không phát callback; Lưu phát đúng một callback với URL/khóa giả. Không ghi giá trị khóa vào log.

Payload native thực được chuyển qua relay chỉ lưu trong bộ nhớ, rồi replay phần gán trường trong Unity Editor và bấm Lưu thật. Test xác nhận AppConfig lưu đúng giá trị, chọn HttpGardenApi, GET roster 200 và đúng plant-03/pot-03, plant-04/pot-04. Nút Kiểm tra kết nối được bấm riêng, GET /health trả 200. Không có request thay đổi dữ liệu. PlayerPrefs được khôi phục, cache thử được xóa, fixture đã dừng.

Ranh giới còn thiếu: callback JNI vào Android Player chưa được chạy, vì mã đó không biên dịch vào Editor. Chưa gọi đây là toàn luồng APK cài trên Android.

## Lỗi đã sửa

- Tái hiện viewport batchmode 640×480; runner camera dùng Game view thực 1080×1920 và xác nhận API thực.
- Fixture ca chụp thiếu roster/slot identity/generation: dùng ArTestProfile.Bind hiện có.
- Runtime lấy vùng ảnh bị phản chiếu dọc trên nguồn UV có gốc trên: chuyển scale Y âm và offset Y thành 1-yMin trước Blit. Probe bất đối xứng lệch tâm xác nhận đúng nguyên nhân.
- Reference backbuffer trên Vulkan Editor không ổn định: dùng CaptureScreenshotAsTexture cho cả ảnh sạch và ảnh có HUD/twin. Ảnh sạch mới trên Direct3D12 khớp toàn bộ 2.073.600 pixel với reference cũ, nên không che lỗi hướng ảnh.

Chỉ sửa một block runtime và hai block fixture, giữ các thay đổi có trước bằng hash guard. Không hạ 512 hoặc ngưỡng so màu ≤8; không bỏ kiểm HUD/twin, không đổi model/ngưỡng mô hình hay cho chạy neural forward.

Runtime: `D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2\unity\SmartGardenAR\Assets\_Project\Scripts\AR\ArGardenRuntime.cs`.
SHA-256: `9892adef1ad246587c419cf00280977229196219bbce5d103855317aaa0e3997`.

Test: `D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2\unity\SmartGardenAR\Assets\_Project\Tests\PlayMode\FruitQualityRuntimeTests.cs`.
SHA-256: `c5fc6a6dae8706cdcbd7836e0f23cdc6650b2d7b8024d729720fc0fbca53f3d3`.

## Test đạt, trượt và chưa chạy

| Nhóm | Kết quả và phạm vi |
| --- | --- |
| Popup native | 8/8 đạt |
| Native callback chuyển sang relay | 1/1 đạt; thực thi lại thao tác Lưu để nối payload |
| Unity lưu cấu hình + HTTP fixture | 1/1 đạt |
| Ca chụp trên source/fixture cuối | Direct3D12 1/1, Vulkan 1/1; đều 1080×1920, output 512×512, 25/25 điểm RGB khớp, max delta 0 |
| HUD/twin trong ca chụp | Trước chụp: 32.400/69.120 pixel sentinel. Trong ảnh: 0/0. Token hủy ngăn neural forward |
| Probe lệch tâm sau sửa | 1/1 đạt, max delta 0 |
| Unity EditMode đã có | 187/187, không chạy lại |
| Unity PlayMode toàn bộ đã có | 95/96 trước sửa; ca lỗi đã chạy lại đạt trên hai API. Chưa chạy lại toàn bộ 96, không ghi thành full-suite 96/96 |
| Backend đã có | 246 đạt; 4 Docker integration bỏ chọn |
| Model-server đã có | 36 đạt |
| Scripts/simulator đã có | 148 đạt và 30 subtests đạt; không cộng lại simulator 111 ca |
| Firmware native đã có | 22 đạt |
| API/MQTT contracts đã có | 22 schemas, 55 valid, 19 invalid, 8 vectors; 0 lỗi |

Những XML lỗi chẩn đoán ban đầu được giữ nguyên: viewport 480 px, thiếu binding, vùng ảnh đảo dọc và hai lượt dùng reference backbuffer Vulkan chưa đầy đủ. Các lượt chốt cuối ở trên đều đạt. Không cộng lại nhóm auth/WS 21 ca đã nằm trong backend.

Bốn Docker integration chưa chạy: test_real_model_diagnosis_and_outage, test_simulator_rest_ws_pump_offline, test_accelerated_drying_and_ack_boundaries, test_null_sensors_off_correlations_and_offline_watcher. Chưa kiểm broker/hardware thật hoặc đánh giá mô hình mới.

## Bằng chứng và ảnh

Báo cáo chi tiết, source diff, XML/PNG, kiểm độc lập và biên bản chép APK:
`D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2\unity\evidence\connection-popup-20261207\pc-verification\README.md`.

BuildReport và log APK mới:
`D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2\unity\evidence\connection-popup-20261207\capture-orientation-0.7.14`.

Ảnh sáng: `D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2\unity\evidence\connection-popup-20261207\pc-verification\native\popup-light.png`.
Ảnh tối: `D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2\unity\evidence\connection-popup-20261207\pc-verification\native\popup-dark.png`.
Khung ngắn sáng: `D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2\unity\evidence\connection-popup-20261207\pc-verification\native\popup-light-short.png`.
Khung ngắn tối: `D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2\unity\evidence\connection-popup-20261207\pc-verification\native\popup-dark-short.png`.

Harness được giữ trong thư mục bằng chứng. Entry point build staging 0.7.14 được lưu trước khi khôi phục bản 0.7.13 tại staging; không chạy trực tiếp entry point canonical có version/output cũ để tạo lại bản này. Không ghi đè r2 nếu cần build tiếp; dùng version/code và output riêng.

## Bước tiếp theo cần Honor

Cắm Honor và cho phép USB nếu máy hỏi. Agent tự cài APK đã kiểm, nhập URL/khóa giả, kiểm Hủy/Lưu và kết nối qua JNI/HTTP trên thiết bị. Kiểm riêng bàn phím Laban, con trỏ, nhập giữa chuỗi và resize cửa sổ thực. Đến phần camera, người dùng chỉ cần đưa marker trước máy khi được yêu cầu; kiểm hướng ảnh và loại HUD/twin trên backend mà Honor thực sự chọn.

Unity đã đóng, các probe/test tạm và tài nguyên license tạm ở staging đã được dọn; bằng chứng và harness vẫn giữ. Không reset, stage, commit, push, bật bơm, flash ESP32, đổi model/ngưỡng hoặc mở lại Task05/revision02.
