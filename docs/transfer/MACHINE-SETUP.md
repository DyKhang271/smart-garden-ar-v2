# Thiết lập máy nhận

Ưu tiên Windows x64 như máy nguồn. Repo không mang theo toolchain/venv/Docker image cache. Cài Git+Git LFS, Python3.12 (nguồn3.12.7), Docker Desktop Linux/WSL2. Dùng Compose đã pin Mosquitto2.0.22, TimescaleDB2.17.2-pg16 và Python image theo Dockerfile; model server CPU từ baseline không phải chạy lại task05.

## Dịch vụ local — chỉ chạy khi user cho tiếp tục

Sau [khôi phục](PRIVATE-FILES.md), từ repo:

```powershell
python scripts/transfer/verify_checkout.py
python infra/manage.py up
python infra/manage.py ps
# Tùy bài kiểm simulator plant-02, không ESP32/bơm thật:
python infra/manage.py sim
# Dừng và giữ dữ liệu:
python infra/manage.py down
```

`up` build/start broker, DB, API, model-server; `sim` riêng. Không tự start khi chỉ đọc bàn giao. Máy sạch muốn demo với DB mới, không giữ dữ liệu: dùng `python infra/manage.py init` rồi `passwd` trước `up`; không dùng nhánh này với volumes đã restore.

Host ports lấy từ `infra/.env`; nội bộ broker1883, DB5432, API8000, model-server8001 nội bộ. DB bind loopback, MQTT/API tùy LAN. Kiểm cổng trước chạy; cập nhật IP backend trong app và Windows firewall đúng mạng local. Không public deploy. API chỉ1uvicornworker. API key không in console. Endpoint health `/health`; các endpoint dữ liệu cần key theo contract.

## Unity / Android

- Unity Hub cài **6000.6.0f1**, Android Build Support + SDK/NDK/OpenJDK bundled. URP**17.6**, EasyAR**4003.2.0+5332.a9f798278**, native4.11.0.12415. Dùng package lock hiện có.
- SDK ignored phải được copy từ archive vào `unity/SmartGardenAR/Packages/com.easyar.sense`. Không mở Unity trước bước này để tránh import sai SDK. Không đổi sang ARCore/AR Foundation; Honor PTP-AN10 dùng EasyAR theo ADR.
- Mở `unity/SmartGardenAR`. Unity tạo Library mới, lần đầu lâu hơn; các source/scenes/assets đã có trong Git. Không chạy SceneBuilder để tái tạo đè scene đã sửa.
- Package Android `com.smartgarden.ar.v2`, minSDK26/target36, IL2CPP ARM64. Scenes enabled: Bootstrap→Main→AR.
- License private tại `../resources/private/easyar-license-v2.txt` (tính từ repo root) đã nativePASS với packagev2. Tracked EasyARSettings để trống key. Build helper `SmartGarden.Editor.Phase09Build.Build` nạp private file, preflight rồi xóa resource tạm trong finally; không dán key vào tracked asset/log.
- APK cuối có trong private backup, hash ở STATUS. Cài cập nhật bằng `adb install -r <APK>` sau khi kiểm thiết bị authorized; không uninstall/xóa data app. Không giả định điện thoại vẫn kết nối.
- Marker `unity/MARKERS.md`; checklist physical vẫn deferred. Video toàn luồng đã user waive.

## Toolchain còn lại

Firmware: PlatformIO+Arduino, xem `firmware/README.md`; ngày22/10 đã có ESP32+DHT11, E1/TLS/watchdog và kiểm GPIO không tải được audit. Relay/bơm có tải thật và physicalAR vẫn chưa nghiệm thu; xem review22/24Oct hiện tại. Backend/model-server/simulator có requirements và Dockerfile riêng, không copy `.venv` cũ. ML baseline đã đủ chạy model-server; không cài/chạy driver train05 trong phạm vi hiện tại.

Lệnh kiểm chuyển máy an toàn: `python scripts/transfer/verify_checkout.py` (stdlib, không khởi chạy service/Unity/ML). Kiểm contract/test khác chỉ chạy khi có yêu cầu tiếp tục phù hợp, đọc prompt task trước.
