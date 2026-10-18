# Bằng chứng Honor — Phase08

Artifact cuối: SHA256 `7e09edefb110c08633150a436e6ecc05bb307c1853a5fb19e06434f6a5169677`,78.520.923byte. `preflight.json` đối chiếu SHA APK installed; `garden-context.json` và `detail-context.json` gắn hai capture với artifact này. Bản `initial-eba164d2-*` chỉ giữ lịch sử chẩn đoán counter legacy trả0, không thay bằng chứng artifact cuối.

Mỗi lượt warmup10s/capture60s, app foreground. JSON gốc gzip lossless; `profile-archive-manifest.json` giữ SHA cả JSON và gzip. Có thể tái tạo summary trên PC, không cần thiết bị:

```powershell
backend/.venv/Scripts/python.exe unity/tools/summarize_twin_profile.py unity/evidence/phase08/phone/garden-profile.json.gz --output garden-summary.json
backend/.venv/Scripts/python.exe unity/tools/summarize_twin_profile.py unity/evidence/phase08/phone/detail-profile.json.gz --output detail-summary.json
```

FPS lấy khoảng cách callback monotonic. Draw dùng tên counter native chính xác; không dùng legacy0 hoặc suy từ mesh. CPU render lấy FrameTiming vì Render Thread recorder không khả dụng. Giới hạn và số đo đầy đủ ở `docs/handoffs/PHASE-08.md`.

Ảnh trong `raw/` chỉ lưu local ignored, không commit/export; `local-capture-manifest.json` giữ định danh/hash. Ảnh12/13 là warmup;14–21 kiểm tương tác;23–28 kiểm pump mock/FX/recovery/cooldown, không gửi lệnh bơm thật. Ảnh31 ghi lỗi đổi nguồn R11;32 chỉ là startup sau restart, không chứng minh trạng thái UI sau load hoặc lỗi đã được sửa. `runtime-summary.json` ghi kết quả, trả cấu hình và giới hạn này.

Reviewer đã tự tính lại raw FPS/drawcalls. Toàn08 chưa nghiệm thu khi R11 còn mở; manager điều phối sửa UI07. Chốt bàn giao và trả shared probes, không chạy thêm Unity/build/ADB/profiler/network trong lượt này.
