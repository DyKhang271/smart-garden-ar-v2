# Checkpoint Phase10 — TẠM DỪNG ĐỂ CLEANUP

- Ngày21/10/2026; Codex, cấu hình được yêu cầu gpt-6.1-sol/high; không subagent.
- Repo `smart-garden-ar-v2`, branch có sẵn `task/04-backend-api`, HEAD `4f6705f3386282069411594a51bda7406ccda629`. Không tạo branch/stage/commit/push/merge.
- **PARTIAL / STOPPED theo chỉ đạo cleanup mới nhất từ user qua manager. Không tự resume, không tự PASS10 hoặc chuyển11.** Đây là checkpoint đang dở, chưa là handoff nghiệm thu ổn định.
- Đã bắt đầu10 theo useroverride chuyển task từ09. P09-1…5 tiếp tục **DEFERRED** tại `PHASE-09-PHYSICAL-CHECKLIST.md`; không coi09 toàn phần PASS. ML05/upgrade/revision02 vẫn DỪNG; baseline giữ nguyên.

## Đã lưu

- Thêm sidecar `--publish-log` ở simulator, ghi device/seq và perf_counter_ns trước/sau publish, không thêm trường MQTT. Không có credential trong sidecar.
- WIP `scripts/latency/`: common, telemetry_to_ws, offline_detection, pump_command_latency, diagnose_latency, soak; regression tại `tests/test_measurements.py`. Chưa coi toàn bộ các script đã được kiểm bằng runtime.
- Đã chạy `python -m pytest scripts/latency/tests simulator/tests -q`: **115 passed / 4.02s** (111 cũ +4 mới). `python scripts/validate_contracts.py`: **20 schemas/50 valid/15 invalid/8 vectors,0failures**. Không chạy lại Unity/ML suites.
- `docs/e2e/phase10/20261021-offline/offline.csv` và `summary.json`: **10lượt** kill host simulator→WS offline, median **0.01461955s**, p95 nearest-rank **0.0300775s**, min0.0127957/max0.0300775s. Mỗi lượt kiểm REST offline/health unknown và POST pump bị503 DEVICE_OFFLINE; không có lệnh được actuator nhận. Đây là socket-close trên PC, không phải AP-loss/blackhole hoặc an toàn relay.
- Soak bắt đầu **16:31:51UTC**, mục tiêu7200s; telemetry interval10s, `esp32-02/drying`, cùng PC với WS collector. Dừng sớm theo user, **KHÔNG ĐẠT soak2giờ**. Raw hiện có `20261021-soak/{publish.jsonl,events.jsonl,containers.csv,progress.json}`; `stop-record.json` ghi lần dừng và số dòng. `progress.json` còn chữ RUNNING là mẫu lịch sử trước dừng, không chứng minh worker còn chạy. Chưa có `summary.json` cuối/đối chiếu DB/mất gói.
- Phép đo telemetry đang nghe cùng publisher bị dừng trước100mẫu; thư mục `20261021-telemetry/` chưa có CSV/kết luận. Các mẫu WS thô đã nằm trong events.jsonl của soak. Không giả đạt n100.
- Chưa chạy pump30lượt, diagnose50ảnh, E7 restartAPI hoặc E11 stopmodel; chưa chạy đủ20phút drying, chưa có E12. Không gửi ON thành công, không flash/ESP32/bơm thật, không thao tác điện thoại/Unity/build/prefs.

## Tài nguyên đã trả để manager cleanup

- Host sessions **64383** (soak) và **17577** (telemetry observer) đã nhận Ctrl+C, cả hai exit1. Kiểm cục bộ sau đó: **không còn python process khớp scripts/latency/*.py hoặc simulator.sim**. Không còn child simulator của bài offline10lượt.
- Task10 **không tạo/rebuild/start/stop/restart container nào**. Bốn service baseline đã healthy trước phép đo: `smart-garden-ar-v2-{api,db,model-server,mosquitto}-1`. API8002, MQTT1884, DBlocalhost5433, model private8001. Trạng thái này là preflight trước dừng, chưa probe lại sau yêu cầu cleanup. Simulator là host worker, đã dừng; Compose simulator không chạy tại preflight.
- Không có Unity/GPU/ADB/proxy/profiler/server riêng của10. Không listener mới. Manager được quyền cleanup theo chỉ đạo user; Task10 không tự xóa gì.
- Giữ nguyên mọi dirty có trước, APK09 SHA `2a28fd5bf0e05b75a8481d213f18bb9fe5236cc57fa16f8bae5596eb24cf1c6d` và evidence lịch sử. Không gán capture/profile APKaf8 sang bản2a28.

## Còn làm sau khi được resume

1. Kiểm stack còn gì sau cleanup; xác nhận quyền dùng shared resources trước khi đo lại. Không chạy dựa trên trạng thái process/health cũ.
2. Hoàn thiện/review các script WIP; thêm cách dừng có checkpoint tự động vì Ctrl+C của tool đã kết thúc process trước khi tạo summary cuối. Không sửa/xóa raw lượt dừng; lần đo mới dùng thư mục mới.
3. Đo telemetry≥100, pump simulator≥30 với cooldown60s nguyên bản; diagnose≥50ảnh baseline riêng biệt, tôn trọng giới hạn6request/phút. Không inference nhánh ML upgrade. Soak≥7200s thật, đối chiếu publish/WS/DB và CPU/RAM; không coi lượt125s đạt2giờ.
4. E12 ghi đúng giới hạn đã biết04: drying giảm1%/phút,55→35 sau20phút; healthy/warning/critical còn tùy trọng số ngày/đêm/cap bệnh. Không sửa contract để ép healthy→warning→critical trong20phút. Giữ cửa sổ drying riêng, không pump/diagnose làm nhiễu trước khi kết luận.
5. Viết checklist đủE1…E12, issue/metrics summary kỹ thuật dưới `docs/e2e/phase10/`, không báo cáo học phần/PPT/Phase13. E1…E6 hardware và E8…E10 native/marker/lá vẫn DEFERRED cho đến có điều kiện/quyền; **E6 chưa PASS, không cho sang12**. P09 backlog giữ nguyên, không hỏi lặp marker/lá/USB/login khi chưa đổi điều kiện; video toàn luồng đã waived.

## CONTRACT CHANGE

Không có. Chỉ sửa2file simulator để thêm sidecar và thêm scripts/evidence/checkpoint10. Không sửa AGENTS/TASKS/task-threads/reviews thuộc manager. Chưa đủ DoD10, còn chờ triển khai tiếp và review độc lập sau resume.

## Checkpoint 22/10/2026 13:55 — tạm dừng theo user ("tắt xíu về làm")

Tiếp tục theo user 22/10 (ESP32 thật đã có; user cho phép gửi lệnh bơm tới ESP32 không nối relay; Task 10→11→12 "vừa build vừa check"; deploy phương án B — ADR-004). Bằng chứng mới ở `docs/e2e/phase10/20261022-*`, sự cố ở `docs/e2e/phase10/ISSUES.md`.

**Đã có kết quả (22/10):** telemetry simulator n=100 median 22.9 ms/p95 35.3; ESP32 telemetry (WS − serial, cùng đồng hồ PC) n=100 median 42.7/p95 112.2 ms, 0 mẫu âm; bơm simulator n=30 median 128.9/p95 204.7 ms; bơm **ESP32 thật** n=30 median 222.2/p95 515.4 ms (GPIO26 không tải); diagnose n=50 client 70.3/inference 14.7 ms; E4 (5 s và 15 s, 2 khung `pump_on`) + E5 PASS; **E6 PASS** (broker dừng ở giây 5 → `mqtt_lost`, `ran_s=5`, done sau reconnect 13.6 s); E7 (api lại sau 2.5 s, WS reconnect, mất 2/36 QoS0); E11 PASS (502 MODEL_UNAVAILABLE, chức năng khác chạy); soak **PARTIAL_STOPPED_BY_USER** 82 phút (494 publish, WS 494, DB 493, RAM ổn định, ESP32 448 bản ghi/1 lần offline do hotspot).

**Đang dở / còn lại khi resume:**
1. Bật hotspot DyK 2.4 GHz (Power saving OFF), Docker, `bash infra/deploy/demo-lan.sh` (stack đã rebuild bản vá + TLS 8883).
2. **E1 FAIL trước sửa** (26–43 s, mẫu 4 >60 s; `20261022-e1e3-esp32-before-wifi-fix/`). Firmware đã sửa retry WiFi + telemetry ngay khi MQTT nối — **chưa nạp**. Nạp (user giữ BOOT, `chunk_flash.py --app-only`, FW_ENV): (a) `esp32dev_dht11_wdtest` → xác nhận task watchdog reset sau 60 s + log `connect_ms/free_heap` không TLS; (b) `esp32dev_dht11_tls` → log TLS 8883 `connect_ms/free_heap` (hotspot không có Internet ⇒ chờ NTP 15 s, ghi rõ); (c) `esp32dev_dht11` bản demo → chạy lại `esp32_power_cycle.py --n 10` vào `20261022-e1e3-esp32/`.
3. E12 riêng (`drying_e12.py`, 32 phút, không bơm/diagnose) bị dừng do tắt máy → chạy lại. Lưu ý trần bệnh 24 h đến ~23/10 13:10 (diagnose 50 ảnh vào plant-02).
4. Unity PlayMode `LiveEsp32Tests` (cần đóng Unity Editor, env `SG_LIVE_API_KEY`).
5. Viết `docs/e2e/phase10/SUMMARY.md` + `CHECKLIST.md` (E1–E12), handoff PHASE-11/PHASE-12, cập nhật TASKS/AGENTS; review/kiểm lại.
6. E2 (cảm biến đất), E8–E10 (AR marker/lá thật trên điện thoại), relay vật lý: DEFERRED (chưa có phần cứng/thiết bị).

## Handoff 22/10/2026 tối — sau khởi động lại máy và review PROJECT-2026-10-22

Checkpoint 13:55 phía trên đã được làm tiếp. Tổng hợp: [SUMMARY](../e2e/phase10/SUMMARY.md) · [CHECKLIST E1–E12](../e2e/phase10/CHECKLIST.md) · [ISSUES I1–I18](../e2e/phase10/ISSUES.md).

| Mục pending trong checkpoint | Trạng thái |
|---|---|
| E1 sau sửa WiFi | ✅ n=10, bản ghi đầu median 8.0 s / max 9.2 s (giới hạn 15 s); E3 median 22.7 s (45 s) — `20261022-e1e3-esp32/` |
| Watchdog thật | ✅ reset_reason=6 (Phase 11/03) |
| TLS ESP32 + RAM/connect | ✅ 750 ms, heap 199 KB vs 237 KB (Phase 11/03) |
| Unity `LiveEsp32Tests` | ✅ 1/1 PASS: 3 khung WS liên tiếp seq 6→7→8 cách 10 s từ ESP32 thật; key không có trong log — `unity/evidence/live/playmode-live-esp32.xml` |
| E12 riêng | run3 32 phút: `soil_dry` ở 25.4 phút, đất 54.9→22.9 %; state warning suốt do trần bệnh 24 h — PASS một phần (CHECKLIST E12) |
| Handoff 11/12, SUMMARY, CHECKLIST | ✅ |
| Review PR22-01 / PR22-02 | ✅ sửa + hồi quy (PHASE-11 §7), api image build lại, `security-test` 16/16 sau sửa |

**DoD Phase 10:** 12 kịch bản có kết quả (E2/E8/E9/E10 DEFERRED phần cứng/thiết bị); **E6 PASS** (mức firmware, không relay); đủ CSV + SUMMARY; soak **PARTIAL 82 phút** do user dừng — không gọi là đạt 2 h; bản sửa có test hồi quy hoặc đo lại trên phần cứng.

**Không làm:** không flash khi chưa có user giữ BOOT; không gửi ON tới ESP32 ngoài các kịch bản user cho phép (GPIO26 không tải); không chạy/sửa Task05/ML; không sửa TASKS.md/AGENTS.md/task-threads.json/docs/reviews (của chat quản lý).
