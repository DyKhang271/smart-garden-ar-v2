# ADR-005 — Cảnh báo điều kiện môi trường cho cà chua và hành động tưới/ngừng tưới tự động

- Ngày: 25/10/2026
- Trạng thái: Chấp nhận (user yêu cầu 25/10: "khi đạt ngưỡng nguy hiểm thì thông báo hay có tác động như tưới nước, ngừng tưới")
- Liên quan: contract §4/§5 (alerts, WS `alert`), §3 an toàn bơm, ADR-003; tri thức `docs/knowledge/tomato-growing-conditions.md`

## Bối cảnh

Phase 04 chỉ có 3 cảnh báo (`soil_dry` <30 % × 3 mẫu, `heat` >35 °C, `offline`) và tưới tự động 5 s khi đất khô (mặc định tắt). Không cảnh báo lạnh, đêm nóng, ẩm cao/nguy cơ nấm, đất úng; không có "ngừng tưới khi đủ ẩm". Danh sách `kind` bị khóa bằng enum trong `alerts.json`.

## Quyết định

1. **Tri thức tách khỏi code:** ngưỡng, thời gian duy trì, cửa sổ ngày/đêm và lời khuyên nằm ở `backend/app/kb/tomato_conditions.json`; nguồn tham khảo và ngày truy cập ở `docs/knowledge/tomato-growing-conditions.md`. Sửa số = sửa hai file + test, không sửa logic.
2. **11 loại cảnh báo** (`alerts.json` enum mở rộng, shape không đổi): `heat` (>35 °C ngay), `night_heat` (>24 °C ban đêm ≥2 h), `cold` (<10 °C ≥30 phút), `chill` (≤5 °C ngay), `humid` (>85 % ≥2 h), `blight_risk` (>90 % ≥10 h ở 10–26 °C), `dry_air` (<40 % ≥1 h), `soil_dry` (giữ nguyên Phase 04), `soil_wet` (>85 % ≥30 phút), `low_light` (<5000 lux 09–15 h ≥3 h), `offline`.
3. **Hysteresis + duy trì:** bật ở `on`, tự resolve khi vượt `off` về phía an toàn; giữa hai ngưỡng giữ nguyên trạng thái. Luật có `minutes` cần ≥90 % số bản ghi trong cửa sổ thỏa và cửa sổ phủ ≥90 % thời lượng. Cảm biến null không bật cũng không resolve (bộ thử hiện chưa có đất/ánh sáng).
4. **Thông báo:** dùng kênh có sẵn — bản ghi `alerts` + sự kiện WS `alert` với `message` ≤90 ký tự gồm nguy cơ và việc nên làm; app đã hiển thị banner. Không thêm push notification hệ điều hành trong ADR này.
5. **Ngừng tưới tự động (mới, mặc định BẬT, `AUTO_STOP_ENABLED`):** nếu telemetry báo `pump_on=true` và đất ≥75 % thì backend gửi `OFF` nguồn `auto`. OFF luôn là chiều an toàn và đã bỏ qua busy/cooldown/rate limit theo contract §3.
6. **Tưới tự động (giữ mặc định TẮT, `AUTO_WATER_ENABLED`):** chỉ khi `soil_dry` vừa bật, ON 5 s, chặn 10 phút; **không tưới** khi: không có số đo đất, đất ≥70 %, đang có `humid`/`blight_risk` và đất ≥25 % (giữ lá khô), hoặc 11–15 h đang >35 °C và đất ≥20 % (tránh tưới giữa trưa nắng, theo khuyến cáo trong nước). Firmware vẫn là lớp an toàn cuối (max 30 s, cooldown 60 s).
7. Health index (contract §7) **không đổi**; cảnh báo là lớp riêng.

## Hệ quả

- `responses.AlertResponse.kind`, `alerts.json`, OpenAPI cập nhật; client Unity chỉ hiển thị `message` nên không phải sửa.
- Mỗi telemetry chỉ truy vấn cửa sổ khi bản ghi mới nhất đã vượt `on` (tránh tải DB khi bình thường).
- Rủi ro: ngưỡng là tổng hợp cho cà chua thường, không theo giống/giai đoạn; `dry_air` có độ tin cậy nguồn thấp hơn; tưới tự động chưa kiểm với relay/bơm thật (chưa có phần cứng) — firmware vẫn chặn quá 30 s.
- Hướng phát triển: hồ sơ theo giai đoạn (cây con/ra hoa/quả), dự báo thời tiết, push notification Android, ghi log quyết định tưới bị hoãn.
