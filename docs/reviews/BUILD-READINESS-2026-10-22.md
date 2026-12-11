> Cập nhật sau sửa: xem [review22Oct mới](PROJECT-2026-10-22-recheck.md). Nội dung dưới là audit trước sửa.

# Kiểm tra lại nhu cầu build — 22/10/2026

Source được kiểm: `e835a9a` / triển khai `941df86`. Đây là follow-up của [review tổng thể](PROJECT-2026-10-22-review.md), không phải nghiệm thu hoàn tất10–12.

## Kết luận theo từng phần

| Thành phần | Đã kiểm trực tiếp | Cần làm gì tiếp |
|---|---|---|
| **Android APK** | Builds chỉ có `SmartGarden-v2-phase09.apk` ngày21/10, SHA`2a28fd5b…`. Snapshot142files có `GardenAppView.cs` đã đổi; diff8069f19→HEAD cho thấy thêm fallback nhiệt độ/độ ẩm trong `GardenAppView.cs` và `Presentation.cs`. APK cũ có trước sửa này. | **CẦN BUILD APK MỚI** để điện thoại có UI dữ liệu DHT11 mới. Chạy EditMode/Navigation và LiveEsp32 PlayMode phù hợp trước; sau build kiểm manifest/signature/hash, cài `-r`, đối chiếu installedSHA, test Live trên điện thoại. Giữ APK cũ và evidence riêng. Không coi previewEditor/XML113 là APK mới. |
| **Firmware DHT11 demo** | Đã chạy lại `pio run` với source hiện tại: **SUCCESS**,825264bytes. | Không cần viết thêm firmware tính năng. **Cần nạp đúng bản mới rồi đo E1/E3** vì handoff xác nhận bản sửa WiFi chưa nạp. Không suy file.bin tồn tại thành ESP32 đang chạy đúng bản. |
| **Firmware TLS** | `esp32dev_dht11_tls`: **SUCCESS**,953120bytes. | Không cần build lại ngay khi source/config/CA không đổi. Cần kiểm trên ESP32: TLS8883, trạng thái NTP, `connect_ms/free_heap`; so với plain. Build thành công không chứng minh TLS đã chạy trên thiết bị. |
| **Firmware watchdog self-test** | `esp32dev_dht11_wdtest`: **SUCCESS**,825328bytes. | Cần nạp/chạy kiểm reset khi có lượt hardware được phép; sau đó **khôi phục firmware demo**, không để self-test làm bản cuối. Không kích relay/bơm thật. |
| **Backend/API image** | Source vẫn có **PR22-01: IP limiter chặn OFF**.138unit tests hiện có đạt nhưng thiếu regression cho trường hợp này. | **SỬA TRƯỚC, REBUILD API SAU**. Thêm regression OFF sau bucket đầy; chạy backend tests rồi build image `api`, thay containerAPI giữ nguyên volume/DB. Rebuild source hiện tại chưa chữa lỗi OFF. |
| **Restore DB script** | **PR22-02 vẫn còn**: pg_restore exit9 nhưng restore.sh exit0/in success trong test cô lập. | **CẦN SỬA SCRIPT/TEST**, không có binary để build. Sau sửa kiểm failure-path bằng stub và kiểm restore thật vào scratchDB; không ghi đè DB chính. |
| **Model-server image** | BaselineONNX SHA đúng`e2a20d86…`. Dockerfile pin dependency qua pyproject hiện tại; engine đang tắt nên chưa inspect image thực tế. Windows chặn executablevenv của bộ test này. | **KHÔNG TRAIN LẠI MODEL.** Khi mở Docker, đối chiếu dependency image với pyproject sau vá security22/10; chỉ rebuild model-server nếu image cũ/chưa chứa bản vá. Nếu đã đúng version, không rebuild vô ích. Giải quyết runtime test bị Windows chặn qua quy trình được phép trước khi coi suite đã kiểm. |
| **Simulator image** | Source có thay đổi22/10, Compose profile `sim` build từ source; chưa inspect image khi engine tắt. | Khi cần demo container simulator: dùng `--profile sim build simulator` nếu image chưa khớp source. Chỉ dùng plant-02; không thay ESP32 bằng simulator trong bằng chứng phần cứng. |
| **Compose/LAN/prod config** | Cả2cấu hình `docker compose config --format json` **PASS**, không cần startengine. Localenv đủ28keys. Prod dùng domain/email giả trong childprocess khi parse, không sửa.env. | Không cần tạo thêm stack. LAN: API8002, DBloopback5433, broker1884/8883; model không publish. Prod: chỉCaddy80/443 vàMQTT8883. Parse thành công chưa phải smoke/live security/deployPASS. VPS/cloud vẫn DEFERRED theo ADR004, không yêu cầu mua VPS. |

## Những việc cần kiểm chứng thay vì build thêm

1. **E1/E3 sau firmware mới**: record trước sửa E1 vẫn26–43s và cótimeout>60s; chưa có thư mục lượt sau sửa. Phải đo lại đúngfirmware, không sửa Markdown thành PASS dựa trên compile.
2. **E12 drying**: lượt trước bị ngắt sau73readings/~12phút, chưa cótimeline/summary. Cần lượt mới đủ cửa sổ; ghi đúng ảnh hưởng diseasecap24h, không đổi threshold hoặc contract để ép trạng thái. Không chẩn đoán/tưới xen vào cửa sổ đo.
3. **LiveEsp32Tests**: opt-in cần `SG_LIVE_API_KEY` trong processUnity và ESP32online/nhiệt độ có giá trị. Thiếu key/offline gây Ignore/Assume, không gọi là PASS. Dữ liệu app phải là Live; không dùng ảnh “Dữ liệu mẫu” làm proof.
4. **DemoLAN có bấm giờ + handoff/checklist**: chưa có bản ghi diễn tập, `SUMMARY.md`, `CHECKLIST.md`, handoff11/12. Đó là hoàn thiện kiểm chứng/tài liệu, không cần code tính năng mới. PhysicalP09 vẫndeferred, video vẫnwaived.
5. **Soak**: user đã cho dừng ở82phút. Giữ nhãn user-shortened/partial, không tự buộc chạy lại2giờ và không ghi đã đo đủ7200s.

## Thứ tự đề nghị để chốt bản demo

1. Implementer sửa PR22-01/OFF và PR22-02/restore, thêm regression, reviewer kiểm lại.
2. RebuildAPI đã sửa; model-server/simulator chỉ rebuild nếu image cũ hoặc muốn tạo bộ image khớp checkpoint sau vá. Giữdata/volumes và baseline.
3. Trong lượthardware riêng, nạp kiểm watchdog→TLS→khôi phụcdemo, đoE1/E3. Không có relay nên chỉ xác nhận GPIO/firmware trong đúng phạm vi.
4. LiveEsp32PlayMode và UI tests đạt → buildAPK mới → cài cập nhật giữappdata → kiểmLive/AR theo scope user còn cho phép.
5. ĐoE12, diễn tậpLAN, hoàn thiện handoff/checklist và khóa artifact/hash. Các mục userdeferred/waived giữ nguyên.

Không tự mở lại05/ML/revision02, không xây OAuth/Cloud/OOD/Phase13 hoặc các tính năng ngoài phạm vi. Nếu chỉ demoLAN thì APKDevelopment hiện hành vẫn là lựa chọn test; bản Release dùng cuối có thể tạo sau khi kiểm xong, phải ghi riêng debug/signature/package/hash.

## Bằng chứng kiểm build trong lượt này

- `python -m platformio test -d firmware -e native` với `C:\Users\DyK\.platformio\packages\toolchain-gccmingw32\bin` trên PATH của **phiên kiểm tra**: **22/22PASS**. Không cần cài compiler; lỗi cũ chỉ do thiếu PATH.
- `python -m platformio run -d firmware -e esp32dev_dht11 -e esp32dev_dht11_tls -e esp32dev_dht11_wdtest`: **3SUCCESS**, lần lượt8.723/7.048/6.431s, tổng22.201s. **Không upload**, không gửi lệnh bơm, không khởi chạy service.
- Artifacthash/config/snapshot: [build-readiness.json](evidence/project-audit-2026-10-22/build-readiness.json).
- Bộ271test trước đó không chạy lặp vì implementation không đổi. Haifindingsource vẫn còn; chưa tự sửaimplementation đểPASS.

## Lưu ý khi chuyển máy sau thay đổi22/10

RepoGit đủsource nhưng firmware cần các fileignored hiện có trên máy này: `firmware/include/secrets.h`, `firmware/include/mqtt_ca.h`; brokerTLS cần `infra/mosquitto/certs/` và.env tương ứng. Gói chuyển máy tạo trước triển khaiTLS/ESP32 không tự bao gồm các file mới này; cần cập nhật gói private khi có yêu cầu bàn giao tiếp. Không đưa plaintextcredential vàoGit/log. Điều này tách biệt với việc build đã thành công trên máy hiện tại.
