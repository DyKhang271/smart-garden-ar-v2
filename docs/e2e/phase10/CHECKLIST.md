# Phase 10 — E2E checklist E1–E12 (22/10/2026)

Mạng: hotspot `DyK` 2.4 GHz, laptop `192.168.137.1`. `plant-01` = ESP32 thật (DHT11, GPIO26 không tải, không relay/bơm), `plant-02` = simulator host. App: Unity PC Live (`SmartGarden/Live`), điện thoại chưa chạy lại trong phiên này.

| # | Kịch bản | Kỳ vọng | Thực tế | Kết quả | Bằng chứng |
|---|---|---|---|---|---|
| E1 | ESP32 khởi động | ≤15 s app thấy plant-01 online + số liệu thật | Trước sửa: 26–43 s, mẫu 4 >60 s (I14). Sau sửa retry WiFi + telemetry ngay khi MQTT nối: n=10: WS online median 7.9 s (max 9.0), bản ghi đầu median **8.0 s** (max 9.2) | **PASS** (sau sửa I14) | `20261022-e1e3-esp32-before-wifi-fix/`, `20261022-e1e3-esp32/` |
| E2 | Nhúng/khô cảm biến đất | Độ ẩm đất trên app đổi, twin đổi | Chưa có cảm biến đất (bộ thử chỉ DHT11) | DEFERRED (phần cứng) | `firmware/WIRING.md` |
| E3 | Rút điện ESP32 | <45 s offline, twin xám, nút tưới khóa | Giữ EN thấp qua USB (= mất nguồn với mạng): n=10: WS offline median **22.7 s** (min 14.6, max 23.0); mỗi lượt REST `device_online=false`, health `unknown`, POST pump → 503 `DEVICE_OFFLINE` | **PASS** | `20261022-e1e3-esp32/` |
| E4 | Tưới 5 s | Relay ~5 s, `accepted`→`done`, telemetry `pump_on:true` | ESP32 thật: accepted 182 ms, done sau 4.95 s, `ran_s=5 completed`; lượt 15 s: 2 khung `pump_on:true`. Không có relay/bơm vật lý | PASS (firmware/GPIO không tải) | `20261022-e4e5-esp32/`, `20261022-e4-15s-esp32/` |
| E5 | Tưới lại ngay | Cooldown + số giây | 409 `PUMP_COOLDOWN`, `retry_after_s=60` | PASS | 〃 |
| E6 | Tưới 20 s, mất mạng ở giây 5 | Bơm dừng ≤1 s; có mạng lại nhận `done` `wifi_lost`/`mqtt_lost` | Dừng container Mosquitto ở giây 5.0: `ran_s=5`, `stop_reason=mqtt_lost`, `done` nhận 13.6 s sau khi broker chạy lại. `ran_s=floor` ⇒ output tắt trong cùng giây với lúc ngắt; chưa đo relay bằng LED/scope | **PASS** (mức firmware) | `20261022-e6-esp32/` |
| E7 | Restart `api` | App/WS nối lại, ghi rõ mất dữ liệu | api healthy 2.5 s sau restart, WS nối lại (2 kết nối), mất 2/36 telemetry QoS0 trong cửa sổ restart; ESP32 tiếp tục gửi | PASS + hạn chế đã biết | `20261022-e7/` |
| E8 | AR `pot-01` | Panel đúng cây, số liệu trực tiếp | Cần điện thoại + marker in | DEFERRED (P09 physical) | `docs/handoffs/PHASE-09-PHYSICAL-CHECKLIST.md` |
| E9 | AR chụp lá bệnh in | Bệnh, lời khuyên, health ≤0.6, twin đốm | Cần điện thoại + ảnh in. API path đã đo (diagnose 50 ảnh) | DEFERRED (thiết bị) | `20261022-diagnose/` |
| E10 | AR chụp vật không phải lá | Phần lớn "Chưa chắc chắn" | Cần điện thoại | DEFERRED (thiết bị) | — |
| E11 | Tắt model-server rồi chụp | Lỗi dễ hiểu, chức năng khác chạy | 502 `MODEL_UNAVAILABLE` "Dịch vụ chẩn đoán chưa sẵn sàng." sau 4.0 s; `/plants` và plant-01 200; bật lại → 201 | PASS (API; màn app chưa chụp) | `20261022-e11/` |
| E12 | Simulator `drying` 20 phút | healthy→warning→critical, cảnh báo `soil_dry` | run3 32 phút liền, không bơm/diagnose: đất 54.9 → 22.9 % (~1 %/phút); **`soil_dry` ở 1526 s (25.4 phút)**; state **warning suốt** (value 0.6, `disease_capped=true` — trần 24 h contract §7 do diagnose 40 ảnh bệnh vào plant-02 lúc 13:00; soil/temp/light chưa kéo value xuống ngưỡng critical). Không sửa contract để ép healthy→critical. run2 crash script (I16) nhưng DB có `soil_dry` 10:52:21 UTC | PASS một phần: `soil_dry` ✅; chuỗi healthy→warning→critical **không quan sát được** trong cửa sổ (giới hạn contract/trần bệnh) | `20261022-e12-drying-run3/`, `-run2/PARTIAL.txt`, soak |

## DoD Phase 10

- [x] 12 kịch bản đều có kết quả hoặc DEFERRED có lý do (E2, E8–E10 cần phần cứng/thiết bị).
- [x] **E6 PASS** (mức firmware trên ESP32 thật; relay vật lý chưa có).
- [x] CSV cho telemetry (sim + ESP32), pump (sim + ESP32), diagnose, offline + `SUMMARY.md`.
- [ ] Soak ≥2 giờ: **PARTIAL 82 phút** — user dừng (22/10 13:36).
- [x] Bản sửa có test hồi quy: script đo (`scripts/latency/tests`), Unity EditMode (card fallback), firmware native 22/22; sửa retry WiFi/TLS kiểm trên phần cứng (E1, TLS log).
