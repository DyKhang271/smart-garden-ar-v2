> **Cập nhật24/10:** Bản vá đồng bộ Unity đã qua review độc lập132 EditMode và19 PlayMode; APK mới `SmartGarden-v2-ui-state-24oct.apk`, SHA4ad6439a…, chưa cài Honor. Xem [review24Oct](../reviews/PROJECT-2026-10-24-review.md). Các thay đổi24/10 chưa commit/push và không mặc nhiên có trong archive bàn giao22/10; cần đồng bộ source/APK khi bàn giao lần tới. ML05 và heartbeat giữ dừng.

> **Bổ sung22/10 sau review/sửa:** User đã cho phép recheck/repairlocal bằng6.1sol/high. API đã cập nhật, APKmới6e60d70f buildđạt/chưacài. Task03 đã có ESP32+DHT11/E1/TLS/watchdog evidence;10–12đã có implementation, không còn trạng thái chưabắtđầu. Xem [review hiện tại](../reviews/PROJECT-2026-10-22-recheck.md) và [handoff sửa](../handoffs/REPAIR-2026-10-22.md) để tiếp tục. Bảng dưới giữ mốc bàn giao trước sửa; physical/cloud/soakđủ2giờ vẫn chưafullPASS. Task05ML và heartbeat giữdừng.

# Trạng thái bàn giao 22/10/2026

**Tất cả hoạt động triển khai và heartbeat PAUSED theo user ngày21/10.** Chỉ chuẩn bị Git/bàn giao được mở lại ngày22/10. Task05/ML có lệnh dừng riêng, không tự tiếp tục khi mở lại Task10.

| Task | Kết quả hiện có | Còn thiếu / bước tiếp |
|---|---|---|
| 01 | PASS e2bdcd9 | Contract hiện hành ở `docs/contracts/` |
| 02 | PASS 8351599 | Docker/simulator hoạt động đã kiểm; volumes cần khôi phục trên máy mới |
| 03 | Software PASS ed6cff6 | Hardware DEFERRED: chưa có ESP32; không flash hay kích bơm thật |
| 04 | PASS 3db47fb | Backend/health/WebSocket; đọc ADR-003 về timeout/cooldown |
| 05 | Baseline PASS WITH NOTES aeac415 | ML upgrade và revision02 DỪNG, xem giới hạn bên dưới |
| 06 | PASS WITH NOTES 82b974d | Model server/API hiện dùng baseline |
| 07 | PASS WITH NOTES 414833c | R9/R10 closed; UI đã duyệt |
| 08 | PASS WITH NOTES 4f6705f | R11 closed; N5 minor đếm placeholder offline vẫn còn |
| 09 | Đã có AR/UI; user duyệt xoay 3D; KHÔNG full PASS | P09-1..5 được user cho DEFERRED để chuyển10; video toàn luồng WAIVED |
| 10 | Đang làm dở rồi PAUSED | E2E, latency, soak; chưa có review PASS |
| 11 | Chưa bắt đầu | Chờ review10 |
| 12 | Chưa bắt đầu | Chờ11; không làm13/báo cáo/PPT |

Hồ sơ chi tiết: [review09](../reviews/PHASE-09-review.md), [checklist physical](../handoffs/PHASE-09-PHYSICAL-CHECKLIST.md), [handoff10](../handoffs/PHASE-10.md), [các review](../reviews/).

## Artifact Unity

APK hiện giữ trong gói riêng: `unity/SmartGardenAR/Builds/SmartGarden-v2-phase09.apk`, SHA256:
`2a28fd5bf0e05b75a8481d213f18bb9fe5236cc57fa16f8bae5596eb24cf1c6d`.
User đã duyệt xoay cây tự do. Sửa mới gồm smoothing pose, ánh sáng/kích thước cây, panel trái, footer SafeArea, xoay quaternion theo tâm và khóa tương tác khi mất tracking.

Manager đã audit142 hash/source và APK mới; kiểm runtime độc lập của thay đổi cuối vẫn pending. Kết quả103 EditMode/12 Navigation PlayMode và60.245FPS thuộc APK **af8fc7fa… cũ**, không gán sang2a28fd5b. Profiler `no_player_frames` không chứng minh heap/texture ổn định. Các XML mới là bằng chứng implementer, đọc đúng scope trong review.

Physical deferred gồm marker in8cm ở30–80cm/10lần detect, lá thật healthy/disease/uncertain và crop/orientation, 10latency E2E, Mock AR kết thúc tự nhiên/timeout không retry ON, heap/texture/performance/capture/WS reconnect theo checklist. Không dùng mock để tuyên bố tracking/hardware đã đạt.

## Tiếp tục10 khi được yêu cầu

- Đọc `docs/handoffs/PHASE-10.md`, prompt10, review90 và contract. Source latency/simulator còn WIP, được giữ nguyên trong commit bàn giao.
- Implementer ghi115 simulator tests PASS (111cũ+4mới), validator20schemas/50valid/15invalid/8vectors; đó là lịch sử, không phải kiểm chứng mới trên máy nhận.
- Offline có10mẫu socket-close trênPC (median0.01461955s/p950.0300775s), không phải WiFi-loss/ESP32 thật.
- Soak21/10 bị dừng sau khoảng125s bởi yêu cầu cleanup; **chưa đạt2giờ**. `progress.json` ghi RUNNING là snapshot cũ; `stop-record.json` ghi dừng. Worker hiện đã dừng.
- Telemetry100mẫu chưa xong; pump30mẫu, diagnose50mẫu và E7 API restart/E11 model stop/E12 drying20phút còn thiếu. Không chỉnh contract để ép kịch bản drying thành critical.
- Sau handoff ổn định: review độc lập, ghi lỗi file:dòng+tái hiện, giao sửa đúng task, kiểm lại rồi mới mở11.

## Giới hạn ML giữ nguyên

Baseline ONNX SHA256 `e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2`, threshold0.6, 10nhãn. PV1416/1431=98.95% nhưng PD24/68=35.29%;21accepted chỉ10correct, target chưa đạt. Chưa calibration/OOD/field validation; không hứa85–90% thực địa.

Upgrade01 đã train local thật: PD36/68=52.94%, macroF1≈0.522328 nhưng PV1313/1431=91.75%, giảm7.1978 điểm vượt guard1điểm ⇒ **QUALITY REJECTED**, chưa thay release. Revision02 mới code/pure-tests, chưa smoke/train; có ghi nhận khả năng hash drift chưa điều tra. Không điều tra/sửa/chạy lại05 khi user chưa cho riêng. File run/ZIP/source01 giữ nguyên.

## An toàn và điều phối

Pump ON phải xác nhận, tối đa30s, cooldown60s, không retry ON khi timeout; OFF bypass busy/cooldown; auto-water=false. Chỉ mock/simulator, không real actuation. License EasyARv2 đã nativePASS; không đổi package hay bỏ validation. Mọi agent triển khai/repair/resume dùng `gpt-6.1-sol/high`, không fallback. Chat UUID trong `task-threads.json` là tham chiếu máy cũ, không phải tài nguyên Git có thể restore.
