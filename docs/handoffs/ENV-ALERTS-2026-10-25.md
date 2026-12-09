# Handoff — Cảnh báo điều kiện sống cà chua + tưới/ngừng tưới tự động (25/10/2026)

- **Agent:** Claude Code (Claude Opus 5.5), theo yêu cầu user 25/10: kiểm tra mức hoàn thiện phần mềm; thông báo khi điều kiện tự nhiên bất lợi cho cà chua; tra cứu nguồn mới và lưu lại; khi tới ngưỡng nguy hiểm thì thông báo hoặc tác động (tưới, ngừng tưới).
- **Nền:** branch `task/10-12-esp32-security-deploy` @ `c6008f5` + các bản sửa chưa commit của phiên REPAIR/UI-STATE (không đụng tới các file đó).
- **Kết quả:** ✅ phần mềm + kiểm thật trên stack; cảm biến đất/ánh sáng/relay vẫn chờ phần cứng.

## 1. Đã làm

- Tra cứu và lưu tri thức: `docs/knowledge/tomato-growing-conditions.md` (nhiệt độ, ẩm không khí + nguy cơ nấm, ẩm đất + tưới, ánh sáng, bối cảnh nắng nóng VN 2026; 11 nhóm nguồn có link + ngày truy cập) và bản máy đọc `backend/app/kb/tomato_conditions.json`.
- ADR-005 + contract v1.2: enum `alerts.kind` 3 → 11 loại; quy tắc hysteresis/duy trì; ngừng tưới tự động (mặc định bật), chính sách hoãn tưới tự động (mặc định tắt như cũ). Fixture `alerts.environment.json` + invalid `alerts.unknown_kind.json`; OpenAPI xuất lại từ API đang chạy.
- Backend `app/alerts.py` viết lại: luật đọc từ JSON, quyết định thuần (`decide`, `sustained`, `water_decision`, `stop_decision`), chỉ truy vấn cửa sổ thời gian khi bản ghi mới nhất đã vượt ngưỡng; `act()` sau mỗi telemetry; `AUTO_STOP_ENABLED`.
- Unity: không cần sửa UI (banner hiển thị `message`, `kind` là string). Đồng bộ fixture vào `Resources/Fixtures` + test parse.

## 2. Kiểm chứng

```
backend  pytest -m "not integration"            → 187 passed (161 cũ + 26 mới: test_environment_rules.py, test_auto.py)
scripts/validate_contracts.py                     → 20 schemas, 51 valid, 16 invalid, 8 vectors, PASS
unittest discover -s scripts/tests                → 24 passed
Unity EditMode                                    → 134/134 PASS (unity/evidence/environment-alerts-20261025/editmode.xml)
scripts/latency/environment_alerts.py (live, plant-02 simulator identity, api image rebuilt)
  4 °C → chill · 36 °C → heat (chill resolved) · đất 90 % + pump_on → OFF source=auto ·
  25 °C → heat resolved · đất 20 % ×3 → soil_dry, 0 lệnh ON tự động (AUTO_WATER_ENABLED=false) · 45 % → resolved; open_after=[]
  → docs/e2e/phase10/20261025-environment-alerts/{results,events}.json
```

## 3. CONTRACT CHANGE

ADR-005 / contract v1.2: `alerts.kind` thêm `night_heat, cold, chill, humid, blight_risk, dry_air, soil_wet, low_light`; biến `AUTO_STOP_ENABLED=true`. Shape payload, health index (§7), an toàn bơm (§3) không đổi.

## 4. Giới hạn / việc sau

- Bộ thử chỉ có DHT11 ⇒ trên ESP32 thật hiện chỉ có luật nhiệt độ/ẩm không khí hoạt động; luật đất/ánh sáng và tưới tự động chờ cảm biến đất, BH1750, relay.
- `AUTO_WATER_ENABLED` vẫn `false` (chưa có bơm thật); bật bằng `.env` + restart api khi có relay, thử bằng LED trước.
- Thông báo hiện là banner trong app + WS; chưa có push notification Android khi app đóng.
- Ngưỡng cho cà chua thường, chưa theo giống/giai đoạn; `dry_air` nguồn yếu hơn.
