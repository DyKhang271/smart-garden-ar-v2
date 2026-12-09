# Cây và marker tự phục vụ — 05/11/2026

## Yêu cầu và quyền thực hiện

Người dùng yêu cầu thêm/xóa cây trong app, khi thêm có marker riêng để tải, in và dán chậu; người trồng tự sử dụng, không cần liên hệ developer đăng ký từng chậu. Đây là tính năng mới xuyên backend/contract/Unity/AR/export, được giao triển khai và review độc lập bằng gpt-6.1-sol/high. Không khởi động lại heartbeat, pipeline ML, phần cứng, commit/push hay cài điện thoại. Giữ dữ liệu, marker pot-01/pot-02 đã in và mọi sửa lá/quả05Nov.

## Phát hiện ban đầu

- Backend hiện chỉ GET cây; chưa có API thêm/xóa. DB cho device null nhưng PlantSummary hiện yêu cầu string.
- Garden/map và ArGardenRuntime cố định hai cây/marker. Chỉ sinh ảnh tải về sẽ không làm AR nhận được cây mới.
- EasyAR đã đóng gói hỗ trợ Texture2DSourceData và nạp target runtime. Source phải đặt trước Start, texture phải sống tới TargetDataLoad. SimultaneousNum=2 là số mục tiêu theo dõi đồng thời, không phải số hồ sơ cây.
- Hợp đồng ID hiện plant-NN/pot-NN. Mở rộng phải ghi ADR/schema/fixtures, không âm thầm đổi parser hoặc gán giả thiết bị/số đo.

## Hành vi cần nghiệm thu

1. Danh sách và bản đồ tăng/giảm theo dữ liệu thực, có trạng thái vườn rỗng và lối thêm cây. Form tên rõ ràng, xác nhận thành công chỉ sau lưu, chặn nhấn lặp và thông báo lỗi mạng. Lưu được sau mở lại app/server.
2. Server cấp plant/marker duy nhất, không tái dùng marker/ID đã xóa. Xóa có xác nhận tên, dùng archive bảo toàn lịch sử; cây đã xóa không còn điều khiển được. Không xóa khi pump ON, pending, timeout/không chắc đã dừng. Chỉ hướng người dùng dùng STOP bình thường, không tự actuation.
3. Cây chưa gắn cảm biến vẫn có hồ sơ/ảnh/marker/AR, số đo thiếu và bơm không khả dụng. Gắn từ thiết bị thực đã có, không tự nhận thiết bị khác hoặc tạo số đo. Có đường tự sửa tên/ghép cảm biến khi cần, không buộc xóa cây để sửa.
4. Marker có ảnh riêng nhiều đặc trưng, version/identity ổn định để tải lại vẫn đúng mẫu; marker cũ giữ nguyên. Người dùng xem/tải qua nút của cây và biết in đúng kích thước8cm. Không nhúng API key vào marker/URL. Có đường lưu file Android qua API hệ thống hợp lệ, không chỉ ghi vào thư mục riêng app mà gọi là tải xuống.
5. AR nạp marker mới runtime từ dữ liệu đã đồng bộ, không cần Unity rebuild cho từng cây. Kiểm cây thứ ba trở lên; giới hạn2tracking đồng thời phải nói rõ nếu cần. Tránh tạo hàng chục cây3D/board nặng khi chưa theo dõi. Có cache marker để dùng lại sau đồng bộ, không giả Live bằng dữ liệu mẫu.
6. Thêm/xóa/chuyển cây không đổi plantID của ảnh/lệnh đang chờ; đối tượng xóa được vô hiệu hóa, ảnh/lịch sử cây khác giữ nguyên. Giữ confirm/max30/cooldown60/noONretry/OFFbypass/auto-waterfalse.
7. Thay contract có ADR008, schema/fixtures, validate_contracts và migration có hướng dẫn cho DB cũ; khởi động lại không seed phục hồi cây đã archive. Mock tách dữ liệu Live và nói rõ mô phỏng.

## Review và artifact

Implementer `/root/selfserve_plants_1105` độc quyền Unity/GPU/build tới handoff. Reviewer `/root/selfserve_review_1105` hiện chỉ đọc. Cần source snapshot, author tests API/logic/UI, preview Unity thực1080x1920 và1080x1600, rồi reviewer tự kiểm sau trả tài nguyên. Manager cấp build APK riêng sau source/preview review; không giả kiểm phone/physical tracking bằng mock. Handoff `docs/handoffs/SELF-SERVICE-PLANTS-2026-11-05.md`, review độc lập file cùng ngày.

## Nguồn tham khảo SDK

- [ImageTargetController](https://www.easyar.com/doc/en/api/unity/easyar.ImageTargetController.html): Texture2D runtime, thời điểm cấu hình và vòng đời texture.
- [Planar image tracking](https://help.easyar.com/EasyAR%20Sense/latest/Guides/EasyAR-Planar-Image-Tracking.html): marker nhiều đặc trưng, tránh mẫu lặp, in rõ; cần kiểm bản in/ánh sáng/camera thật trước nhận độ bám.

Trạng thái: đang triển khai; chưa nghiệm thu hoặc có APK tính năng mới.

## Các rủi ro đã giao triển khai trước handoff

- `backend/app/pump_service.py:110`: đọc mapping trước khóa; phải đọc lại cây active/mapping sau khóa dùng chung với edit/archive. Timeout không chứng minh relay đã dừng.
- `backend/app/repository.py:30` và GET readings trong `main.py`: số đo gắn theo device. Chuyển cảm biến từ cây cũ sang cây mới phải có mốc binding mới, không nhận lịch sử/sức khỏe cây cũ; bản migration giữ lịch sử seed cũ. `GardenStore.ReplacePlants` không được giữ old.Latest khi device đổi hoặc binding đã đổi.
- `ArGardenRuntime.cs:708` và các partial: async capture/diagnosis/pump giữ nguyên identity, không chỉ targetIndex có thể được tái dùng. Archive seed cuối cùng không được làm fallback hồi sinh plant-01/02.
- Mẫu PNG mới nên lưu bất biến cùng hồ sơ và version/hash, không phụ thuộc hành vi Pillow/random/font của bản server tương lai. Đổi tên chỉ đổi chữ ngoài ảnh target trong PDF.
- Migration lặp cần cùng advisory lock với create, không reset sequence khi đang cấp ID. Partial unique active-device cho phép ghép lại cảm biến của cây đã archive mà giữ provenance.

Manager đã chuẩn bị PostgreSQL16.10 portable chỉ bind127.0.0.1, database thử riêng, không mở Docker hoặc dịch vụ live. Bản native không có TimescaleDB: legacy bootstrap test chỉ bỏ CREATE EXTENSION/create_hypertable; migration mới phải chạy nguyên bản. Không gán test PostgreSQL thành test deploy Timescale/hardware.

## Tiếp tục06/11/2026

User yêu cầu “chạy tiếp”. Hai agent trước không còn live; giao tiếp cho `/root/selfserve_finish_1106` triển khai và `/root/selfserve_audit_1106` review độc lập, đều gpt-6.1-sol/high. Giữ backend stable hash và bằng chứng author205/independent18, không chạy lại vô ích. Bản Unity trước còn WIP/chưa compile, chưa có APK tính năng mới. Portable PostgreSQL thử riêng đã khởi động lại đúng data directory/port chỉ loopback; không mở Docker hoặc dịch vụ live.

Finding PDF-1: `backend/app/markers.py:52` (nguồn trước sửa) wrap tên theo dấu cách nên tên hợp lệ80ký tự `Đ` liên tục bị cắt bên phải. Reviewer đã render bằng Poppler và manager đã xem `docs/reviews/evidence/selfserve-plants-20261105-independent/backend/r2/marker-1-render-1.png`; target/ID/kích thước không bị đổi. **CLOSED:** sửa wrap theo glyph, reviewer tự4/4tests và render3PDF; tên đầy đủ, targetlossless/80mm giữ nguyên. Đang bổ sung dấu cắt bên ngoài target. Hai lỗi đầu của custom review là cấu hình pytest/SQL fixture của reviewer, không quy thành lỗi sản phẩm; evidence thất bại giữ nguyên.

AR thống nhất quét tự động toàn bộ marker của cây active đã đồng bộ, dùng các target nhẹ và tối đa2slot trình bày V3, không bắt chọn cặp trước. Cần UI/runtime review thật sau handoff, rồi mới cấp build APK.

Finding UI-1 khi đọc nguồn WIP: `GardenAppView.Plants.cs:110,141` chỉ phản ánh POST/DELETE thành công qua GET refresh, nhưng `AppBootstrap.Refresh` trả bình thường khi GET lỗi và giữ store cũ. Tái hiện cần test: POST hoặc DELETE thành công rồi GET lỗi ⇒ cây mới chưa có trong store/marker, hoặc cây đã xóa còn hiện và cache. Đã giao sửa áp dụng mutation đã xác nhận ngay vào đúng store/cache, chặn GET cũ về muộn và kết quả của API/config cũ; cần kiểm lại bằng Unity tests sau sửa.

Finding AR-1 (MAJOR) từ native camera-free test06Nov: `ArGardenRuntime.Targets.cs` gọi LoadImage trên texture tạo RGB24 nhưng kết quả giải mã thực là ARGB32; EasyAR từ chối định dạng này. `unity/evidence/selfserve-plants-20261106/native-play-01` giữ lần tái hiện thất bại. Đã giao chuyển pixel RGB sang texture đọc được RGB24 một cách tường minh, không đổi ảnh/kích thước/hướng, giữ vòng đời tới TargetDataLoad và kiểm lại native TargetDataLoad/TargetLoad/unload. License Windows đã kiểm bằng API SDK trả true; không mở camera hoặc bypass license. Finding chưa đóng cho tới native kiểm thành công và reviewer tự chạy lại.

Review backend cuối: 30/30 targeted trên nguồn đã format (18selfserve+12custom), 25/25hash giữ nguyên trước/sau; PDF tên dài+dấu cắt+target lossless80mm đã review. Không có MQTT/model/hardware thực trong các tests. NativePG riêng không có Timescale extension, không suy thành kiểm deploy Timescale.

## Yêu cầu mới 07/11/2026 — in trắng đen

User yêu cầu marker in trắng đen vẫn quét được. Giao implementer tạo marker mới có chi tiết tương phản đen/trắng rõ, kiểm bản chuyển trắng đen, nhiều ID, ảnh PDF/PNG và EasyAR native. Giữ nguyên bytes marker đã lưu và marker cũ để bảo toàn nhãn đã in; ghi rõ giới hạn nếu marker cũ chưa được kiểm bản in trắng đen. Native TargetLoad không chứng minh camera thực quét giấy.

Reviewer sơ bộ phát hiện thêm: ảnh lá/quả cục bộ chỉ theo plant ID, có thể lẫn giữa Mock và Live/vườn khác cùng ID; SAF có thể để file dở khi ghi lỗi; phần mô tả ID trong README contract cũ mâu thuẫn v1.3. Đã giao implementer kiểm và xử lý, giữ dữ liệu ảnh cũ; review độc lập và test lại sau handoff.
