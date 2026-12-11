> Cập nhật sau sửa: xem [review22Oct mới](PROJECT-2026-10-22-recheck.md). Nội dung dưới là audit trước sửa.

# Review tổng thể sau triển khai Task10–12 — 22/10/2026

- Reviewer: chat quản lý, độc lập với commit triển khai.
- Snapshot: `e835a9a` (triển khai chính `941df86`), worktree sạch trước audit.
- **Kết luận: CHƯA ĐỦ ĐIỀU KIỆN NGHIỆM THU TOÀN BỘ.** Đã có source tới12, không còn là trạng thái “11/12 chưa triển khai”. Tuy nhiên có regression OFF, lỗi báo thành công restore và các kiểm chứng còn thiếu được chính checkpoint ghi nhận.
- Phạm vi: đọc source/diff/contract/ADR004, chạy tests offline, tái tính CSV và hai ca tái hiện cô lập. Không start Docker/Unity, không flash/serial/pump, không resume05/ML, không merge/push/automation. Không sửa implementation để tự PASS.

## Kiểm chứng độc lập

| Kiểm tra | Kết quả |
|---|---|
| Backend `.venv/Scripts/python -m pytest tests -m 'not integration' -q` | **138 passed**,4integration deselected,12deprecation warnings |
| `python -m pytest simulator/tests scripts/latency/tests scripts/tests -q` | **133 passed** |
| `python scripts/validate_contracts.py` | **20schemas,50valid,15invalid,8vectors;0failures** |
| Tái tính CSV telemetry | Simulator100mẫu median22.91425/p9535.2619ms; ESP32100mẫu WS-minus-serial median42.6709/p95112.2446ms, **không gọi đây là latency một chiều** |
| Tái tính CSV pump | Simulator30mẫu median128.90575/p95204.6756ms; ESP32GPIO không tải30mẫu median222.21615/p95515.4299ms |
| Tái tính CSV diagnose | 50mẫu PC loopback baseline, median70.33955/p95311.3835ms; không chứng minh camera/phone hoặc accuracy thực địa |
| Model-server suite | **Không chạy được**: Windows Application Control chặn `model-server/.venv/Scripts/python.exe`; không bypass/chạy lại executable bị chặn |
| Firmware native suite | Lần đầu thiếu GCC trong PATH; follow-up đã thêm **toolchain PlatformIO có sẵn** vào PATH của phiên kiểm tra: **22/22 PASS**. Cả3build DHT11/TLS/watchdog cũng SUCCESS, không flash. Xem BUILD-READINESS-2026-10-22.md |
| Unity | Đọc XML113/113EditMode do implementer lưu; **chưa rerun độc lập**. LiveEsp32Tests còn nằm trong danh sách pending |
| Live Docker/security/TLS/restore | Docker Desktop đang tắt, không boot lại trong audit;16security tests và restore counts trong hồ sơ là bằng chứng implementer, không phải lần chạy mới của reviewer |

Số đo tính lại: [independent-metrics.json](evidence/project-audit-2026-10-22/independent-metrics.json).

## Findings đã tái hiện

| ID | Mức | File:dòng | Hiện tượng / cách tái hiện | Cần sửa |
|---|---|---|---|---|
| PR22-01 | **BLOCKER — an toàn/contract** | `backend/app/ip_limit.py:38`,`:46`; contract`:10` | Tạo app với `rate_limit_per_min=1`. Gửi GET `/api/v1/plants` không key →401 nhưng chiếm bucket. Sau đó POST `/api/v1/plants/plant-01/pump` với **key hợp lệ**, body `{"action":"off"}` → **429 RATE_LIMITED/retry_after_s60**. ASGITransport in-process, runtime giả chỉ có settings, không có network/actuator. Middleware chặn trước khi OFF tới pump service. Bản mặc định120 cũng cùng đường đi khi bucket đầy. | Bảo toàn auth/validation nhưng cho OFF hợp lệ bỏ qua limiter theo contract; giữ limit cho ON/route khác. Thêm regression OFF sau khi bucket IP đầy. Không nới giới hạn bơm để chữa. |
| PR22-02 | **MAJOR — tính đúng đắn restore** | `infra/backup/restore.sh:27`–`:32` | Trong Git Bash chỉ thay `docker()` bằng shell function: nhánh chứa `pg_restore` đọc stdin rồi `return9`; các nhánh khác đọc stdin và `return0`. Chạy `bash infra/backup/restore.sh /dev/null audit_scratch` → **exit0**, vẫn in `restored ...`. Không gọi Docker thật/DB thật. `|| echo` nuốt mọi lỗi pg_restore, kể cả lỗi đọc dump/khôi phục dữ liệu. | Propagate lỗi fatal; không in success cho restore thất bại. Nếu cần chấp nhận một loại cảnh báo phải phân loại rõ, chạy kiểm tra và giữ exit status đúng. `verify_restore.sh` riêng có so count nhưng không sửa hành vi sai của restore.sh standalone. |

Reproducer OFF có thể dùng cùng fixture `Settings`/`SimpleNamespace` như `backend/tests/test_ip_limit.py`, `httpx.ASGITransport(create_app(settings))`, API key lấy bằng `.get_secret_value()`. Các giá trị key trong ca này chỉ là chuỗi giả trong memory.

## Bằng chứng mới có giá trị và giới hạn

- ESP32+DHT11 thật đã bring-up; E4/E5 và E6 firmware có records. E6 ghi `mqtt_lost`,ran_s5 sau broker stop, **không có relay/LED/scope để chứng minh thời gian cắt tải vật lý**. Không quay về nói “chưa có ESP32”.
- E7 restart API có reconnect và mất2/36QoS0; E11 model outage có502 rồi phục hồi, không giấu packet loss.
- Soak mới82phút/4914.516s,494publish/494WS/493DB,58bản ghi nulltemperature và một đợt offline. User đã cho dừng và chấp nhận thời lượng này theo summary: ghi **user-shortened/partial**, không yêu cầu tự chạy lại2giờ và không đổi thành đo đủ7200s.
- P09physical và video: P09-1..5 vẫn DEFERRED, videoWAIVED theo user. Runbook`:27` lại nhắc quay video: chỉ là nội dung cũ cần sửa, **không được mở lại cổng video**.
- ADR004 user chọn demoLAN/hotspot; VPS/cloud checks là **DEFERRED theo phạm vi đã chọn**, không phải yêu cầu mua VPS. Caddy/prod scripts mới là source chuẩn bị, chưa phải production deployment đã kiểm.
- Baseline ML giữ nguyên; không xem xét/train/test revision02. Giới hạn PV/PD và calibration/OOD từ review trước còn hiệu lực.

## Các việc chưa đủ bằng chứng hoàn tất

1. **E1 sau sửa WiFi chưa đo lại**: `PHASE-10.md:45` nói firmware đã sửa nhưng chưa nạp; thư mục `20261022-e1e3-esp32/` không có. Record trước sửa ghi26–43s, một mẫu timeout>60s. Câu “Re-measured after flashing” trong RESULT trước sửa đang trỏ tới bằng chứng chưa tồn tại.
2. **E12 bị ngắt**: `20261022-e12-drying/INTERRUPTED.txt` ghi73readings/~12phút; không timeline/summary. Không suy warning đang disease-capped thành đã đạt toàn scenario.
3. **Watchdog thực, TLS ESP32 và RAM/connect-time so sánh** còn nằm trong checkpoint pending. Broker TLS test không thay ESP32 TLS/NTP verification. Risk không kiểm certificate-date của Arduino2.0.17 đã được threat-model thừa nhận, không tự tuyên bố đã giải quyết.
4. **LiveEsp32 PlayMode và bản APK cập nhật sau sửa UI**: mới có test source và EditModeXML; Builds chỉ giữ APK09 ngày21/10. Không gán test113 mới hoặc số đo PC sang APK09 cũ.
5. **Handoff/chốt checklist**: chưa có `docs/handoffs/PHASE-11.md`, `PHASE-12.md`, `docs/e2e/phase10/SUMMARY.md`, `CHECKLIST.md`. Runbook`:54` xác nhận chưa diễn tập có bấm giờ. `TASKS.md`/JSON cũ chưa phản ánh triển khai22/10.

## Trạng thái chốt audit

- 01/02/04: giữ kết luận PASS lịch sử; các phần liên quan được regression offline bên trên.
- 03/05/06/07/08: giữ kết luận cũ trong đúng phạm vi;03 nay có thêm bằng chứng benchESP32, chưa relay;05 vẫn dừng riêng.
- 09: giữ physicalDEFERRED/videoWAIVED; không fullPASS.
- 10: triển khai và metrics có thật, còn pending E1/E12/watchdog/TLS/LivePlayMode/checklist.
- 11: có code/security evidence, **review FAIL hiện tại do PR22-01**, PR22-02 cũng cần sửa.
- 12: có demoLAN/deploy files/runbook theo ADR004, còn pending diễn tập/handoff/kiểm nghiệm cuối; cloudDEFERRED. Chưa chốt toàn bộ dự án hoàn thành.

Audit này không tự tiếp tục feature task hoặc bật heartbeat đã dừng. Không sửa source để tự nghiệm thu.
