# Rà soát bổ sung giao diện và đồng bộ dữ liệu — 24/10/2026

Nền kiểm tra: c6008f5 cùng các bản sửa ngày22/10 chưa commit. Reviewer độc lập và implementer đều dùng gpt-6.1-sol, reasoning high. Task05/ML và heartbeat vẫn dừng; không kích bơm thật, flash, public deploy hay push Git.

## Giao diện đã quan sát

Lượt22/10 đã thao tác trực tiếp trong Unity: Vườn, Chi tiết đầu/cuối trang, Cài đặt, chuyển Live→Mock→Live, hộp xác nhận tưới mẫu, cooldown, kết quả chẩn đoán chưa chắc chắn và màn AR không có camera. Cấu hình URL/key/Live đã được trả về ban đầu; khóa trong ảnh được che và trong JSON được redacted.

Có6 ảnh PNG kèm số đo runtime:1080×1920,1440×2960 và480×800. Không có TMP_Text đang bật bị tràn trong các ảnh này; phần Chi tiết ngoài viewport cuộn tới được. Ngày24/10,748 nguồn sau sửa được đối chiếu hash; layout sản phẩm không bị thay đổi trong bản vá. Đây là kiểm Editor, không thay kiểm notch, bàn phím, marker, crop ảnh, bộ nhớ hay hiệu năng trên Honor.

## Lỗi xác nhận và kết quả sửa

| ID | Mức | Vị trí trước sửa | Tái hiện và sửa |
|---|---|---|---|
| UI24-1 | P2 | GardenStore.cs:55/60; AppBootstrap.cs:62; RealtimeClient.cs:89 | GET cũ làm lùi reading, xóa diagnosis mới hoặc ghi đè lịch sử mới.3 ca FAIL trước sửa. Nay chụp revision/thứ tự trước GET, giữ sự kiện phát sinh sau request, merge diagnosis theo ID/thời gian và chặn chart response đến sai thứ tự. Snapshot mới cùng timestamp vẫn cập nhật offline đúng. |
| UI24-2 | P2 | GardenStore.cs:54; PlantTwinController.cs:100 | Xóa cây khỏi snapshot nhưng target tưới của twin vẫn true.1 ca FAIL. Nay thay dữ liệu hoàn chỉnh rồi phát event cho cả ID bị xóa, làm twin ngừng hiệu ứng tưới và chuyển trạng thái thiếu dữ liệu. |
| UI24-3 | P2 | backend/app/alerts.py:53; GardenAppView.cs:274 | Heat36→25 đã giải quyết alert trong DB nhưng không có WS resolution; banner đang mở giữ dữ liệu cũ. Repro ORM thuần độc lập xác nhận resolved=true/events=[]. Nay client định kỳ đối chiếu danh sách alert đang mở, giữ alert mới đến trong lúc GET và bỏ response cũ/đã hủy. Không đổi contract. |
| UI24-4 | P2 | AppBootstrap.cs:89; backend/app/pump_service.py:171 | Sau MQTT_UNAVAILABLE, client không đánh dấu kết quả ON chưa rõ.1 ca FAIL; DEVICE_OFFLINE đối chứng PASS. Nay MQTT_UNAVAILABLE và ON bị hủy được đánh dấu uncertain, giữ nút ON khóa, không tự gửi lại; lỗi definitive vẫn phân biệt. Server guard vẫn hoạt động, đây không phải bypass bơm thật. |
| UI24-5 | P2 công cụ preview | InteractivePreview.cs:30 | Active Android nhưng chọn resolution thuộc Standalone, log portrait trong khi thực tế landscape. Nay dùng active group, tái dùng size có sẵn và chỉ log READY khi target thực là1080×1920. GPU test xác nhận Android đúng kích thước. APK trước đó vẫn đặt portrait. |
| UI24-6 | P2 bằng chứng kiểm thử | NavigationRenderingTests.cs; TwinRuntimeTests.cs | Suite cũ ghi PNG/JSON vào evidence phase08/09 lịch sử. Nay đầu ra mặc định có thư mục UTC+GUID riêng, hoặc SG_TEST_EVIDENCE_DIR chỉ định. Assertions giữ nguyên. Rerun19 ca đạt;10 hash bằng chứng trước/sau lượt cuối không đổi. |

Số lần chạy lặp không được cộng thành số test độc lập. XML trước sửa có6 ca:5 FAIL/1 PASS. Lượt FAIL dừng ở assertion đầu: timestamp rollback và uncertain=false là quan sát thực; ảnh hưởng health/pump/CanStart về sau được đối chiếu nguồn, không gọi là assertions đã chạy ở lượt FAIL.

## Kiểm chứng sau sửa

- Implementer:132/132 EditMode và19/19 PlayMode (15 Navigation+4 Twin),0 bỏ qua. Navigation/Twin chạy lại sau sửa output paths vẫn19/19 đạt.
- Reviewer độc lập chạy lại toàn bộ EditMode với GPU:132/132 PASS,0 FAIL,0 SKIP,7.5034687 giây, process exit0. Bao gồm19 ca hồi quy UI.
- Manifest cuối:748 file, SHA256 d41d4cca84091b5391406f3157d3b5caf200b86c6219655c55b4f9604897d721. Reviewer kiểm trước/sau748/748 file và8 file trọng tâm đều khớp;10 bằng chứng lịch sử không đổi qua lượt kiểm cuối.
- Các test chỉ dùng mock/in-memory và endpoint loopback cố ý không khả dụng; không kiểm bơm thật hay train/model upgrade. Không cần thay backend/API để sửa client.

Evidence: `evidence/ui-audit-2026-10-24/after-independent.xml`, `after-independent-audit.json`, `source-and-tests-audit.json`; handoff tại `../handoffs/UI-STATE-REPAIR-2026-10-24.md`.

## Bảo toàn ảnh lịch sử

Lượt PlayMode trước khi sửa đường dẫn đã ghi lại2 PNG vốn dirty từ trước. Ảnh mới được giữ riêng. Manager khôi phục cặp LFS cache ngày22/10 (e7155ae4…/b544d01f…), đúng khung giờ lượt Navigation trước đó. Không có hash working tree ngay trước lần chạy24/10, nên không khẳng định đã chứng minh byte-for-byte bản dirty trước đó. Giới hạn và hash đầy đủ nằm trong `unity/evidence/ui-state-repair-20261024/historical-image-provenance.json`.8 file phase08 ban đầu clean được trả về nội dung HEAD/local LFS. Không reset toàn repo.

## Giới hạn và candidate

Alert đối chiếu khoảng5 giây khi GET nhanh; với2 cây, một lượt có thể khoảng25 giây khi mỗi GET timeout10 giây, chưa tính scheduling. Khi API lỗi, giữ trạng thái cảnh báo cuối đến khi GET thành công; không suy resolved từ telemetry.

HTTP200 JSONnull vẫn là candidate source-only, chưa tái hiện và chưa tính vào lỗi đã xác nhận. Warning font ellipsis chưa cho thấy tràn/cắt chữ trong các ảnh đã đo, nên không sửa mò. Physical AR/camera/relay, cloud VPS, diễn tập và soak đủ2 giờ vẫn chưa được nghiệm thu. Video đã được user miễn. Không tuyên bố toàn bộ12 task full PASS.

## APK

Đang build riêng APK mới từ nguồn đã qua review. Chưa cài/chưa kiểm trên điện thoại; không gán kết quả FPS của APK cũ sang bản mới. Kết quả build cuối sẽ được bổ sung bên dưới.

## Kết quả cuối

Các finding đã tái hiện ở trên đã sửa và qua kiểm độc lập. APK mới `unity/SmartGardenAR/Builds/SmartGarden-v2-ui-state-24oct.apk` build Succeeded,0 lỗi, exit0,292.737 giây. SHA256 **4ad6439a97204652192976a857181f38b7b5928dfb35846a2273254454f9ee53**,79.105.699 byte; package com.smartgarden.ar.v2,ARM64 IL2CPP,minSDK26/target36,chữ kýv2 hợp lệ.

Manager đối chiếu hash APK/ZIP ABI độc lập, kiểm748/748 nguồn sau build khớp,3 legacy outputs khớp hash byte trước build, APK6e60d70f cũ nguyên vẹn. Quét credential API/DB/backendMQTT đã biết trong APK:0 entry khớp; license EasyAR runtime cần thiết không thuộc kiểm tra này. License resource tạm/.meta đã xóa; log audit không chứa key. Không có commit/push trong lượt này.

**Chưa cài hoặc nghiệm thu APK mới trên Honor.** Không gán FPS/ảnh phone cũ sang artifact này. ML05/heartbeat tiếp tục dừng; các giới hạn physical/cloud/soak và provenance2PNG nêu trên giữ nguyên. Các dòng đang build trước mục kết quả cuối là diễn biến, không phải trạng thái còn chạy.
