# Review Phase 02 — Docker và simulator

- Reviewer: Codex, chat quản lý độc lập với implementer, ngày 2026-10-16.
- **Kết luận hiện tại: PASS** — Task 02 được nghiệm thu; R2 và R3 đã đóng sau kiểm chứng độc lập.
- Snapshot cuối: `83515996609f05d8f23bd338c7e02cbeff4a27c5`; sửa R2 `504bf3196191cd7e42dfd8a3343a184b4f4a0a45`, sửa R3 `d01a3d59442000311c692f013d434a09750b4dfc`.

## DoD và kiểm chứng cuối

| Mục | Reviewer tự chạy/đối chiếu | Kết quả |
|---|---|---|
| Stack và cấu hình | `python infra/audit.py` sau smoke R3: project v2 riêng, broker/DB healthy, simulator chạy; DB loopback5433/MQTT1884, SQL/ACL đúng contract, password0600/3 users/ignored/untracked, volume DB giữ nguyên | PASS |
| Auth/ACL/telemetry/DB | Chạy lại full live trên image R2; sau R3 chạy lại baseline: anonymous denied, đọc/ghi chéo bị chặn có positive control, retained online, telemetry10.05s, đủ2 seed và readings hypertable2.17.2 | PASS |
| Safety và reconnect/LWT | Reviewer `infra/verify.py --full --multi` trên R2 exit0: accepted/done, busy, cooldown, duration31, dedup, off2 correlation; queued done sau reconnect2.08s; LWT pause21.78s/kill0.34s, offline retained; 2 client hot/night, tưới19.48%/10.02s cap85% | PASS |
| R3 live/image smoke | Sau rebuild R3 và implementer dừng Docker: reviewer chạy 40 cặp fractional duration/cooldown trong container, tất cả đạt. Gửi on3s qua mosquitto_pub: accepted→done/ran_s3, sau đó on bị từ chối cooldown/retry60 | PASS |
| Unit/schema simulator | `python -m pytest simulator/tests -q`: 111 passed, gồm các biên deadline/cooldown, early-stop, precision, publish bị chặn, dedup, outbox và schema | PASS |
| Contract regression | `python scripts/validate_contracts.py`: 18 schema,43 valid,15 invalid,8 vectors PASS; `python -m unittest discover -s scripts/tests -q`: 15 tests OK | PASS |
| R2/R3 độc lập | Đọc diff bản sửa và chạy lại 40 trường hợp fractional gốc từng sai: không còn mismatch; tests R2 xác nhận watering/ran_s/timestamp/cooldown và downstream semantic nhất quán | PASS |
| Phạm vi/bằng chứng | Sau R2/R3 chỉ Pump/Device/tests/README và handoff/logs đổi; contract, adapter/network/libs và phần cứng không đổi. Handoff tách trước/sau sửa; không nhận log của image cũ là image mới | PASS |
| Git | Implementation/handoff đã commit ở snapshot trên; không có diff implementation so với HEAD. Dirty chỉ tài liệu quản lý/review có sẵn; `git diff --check` đạt. Không merge/push hoặc sửa bản cũ | Ghi rõ ngoại lệ quản lý |

Không lặp toàn bộ full/multi sau R3 vì chỉ sửa biểu diễn số giây và so sánh biên cooldown của Pump; adapter/network không đổi. Bản R3 đã được kiểm tra bằng full unit/schema, matrix trong image mới, baseline MQTT/DB thật, ack3s/cooldown thật và audit sau smoke. Không dùng full/multi R2 để tuyên bố đã chạy full/multi R3.

## Đóng findings và giới hạn

| ID | Mức ban đầu | Trạng thái | Bằng chứng |
|---|---|---|---|
| R2 | MAJOR | CLOSED — FIXED | Clock logic thống nhất giữa scheduled finish/ran_s/watering/cooldown; tests cả tick trễ và off/disconnect sau deadline; không ghi giảm overrun của relay thật |
| R3 | MINOR | CLOSED — FIXED | Completion dùng duration nguyên đã hẹn, early stop vẫn floor; precision/cooldown/nextafter/Device tests và 40 cặp reviewer trong image đều đạt |
| N1 | MINOR — rủi ro dependency đã ghi nhận | Ghi chú chấp nhận | aiomqtt2.4.0 có thể log callback Bad file descriptor dưới stress pause/unpause; kết quả live reviewer xác nhận reconnect, queued done và LWT tiếp tục đạt. Không có bằng chứng mất chức năng trong DoD. Giữ log gốc trong handoff, không che cảnh báo hoặc tự thay dependency |

Không có BLOCKER/MAJOR mở. Simulator dùng actuator ảo theo deadline; firmware Task03 phải đo thời điểm relay thực sự tắt và chứng minh safety bằng phần cứng. RAM outbox/dedup không tồn tại sau process kill/reset; QoS0 và blackhole detection có giới hạn đã công khai. Chưa có kiểm chứng relay/WiFi/watchdog thật trong Task02.

Task03 được phép bắt đầu theo chỉ đạo người dùng sau PASS này; không mở Task04. Lịch sử phát hiện/sửa và số liệu của các snapshot trước được giữ dưới đây, không thay kết luận hiện tại.

# Lịch sử review Phase 02 trước nghiệm thu

- Reviewer: Codex, chat quản lý độc lập với implementer, ngày 2026-10-16.
- Snapshot đang review: `008beef95c6f0d6f54e0e50fba51814393cea0e7`; implementation `295802654f3f28977bafcb3d31a05c37db59cdf5`.
- **Kết luận tạm thời: chờ sửa R3 MINOR và kiểm chứng cuối; chưa mở Task 03.** R2 đã sửa ở 504bf31, snapshot mới 8f7dc19; reviewer chạy lại 51 simulator tests, validator và 15 contract tests đều đạt. Probe bổ sung phát hiện lỗi thời gian số lẻ R3 bên dưới; live probe reviewer đang chạy trên image R2.

## DoD đã kiểm tra

| Mục | Reviewer chạy lại | Kết quả |
|---|---|---|
| Simulator/tests và validate payload | `python -m pytest simulator/tests -q` | 45 passed |
| Regression contract | `python scripts/validate_contracts.py`; `python -m unittest discover -s scripts/tests -v` | 43 valid/15 invalid/8 vectors PASS; 15 tests OK |
| Broker/DB healthy | `python infra/manage.py ps`; Docker version | v2 broker/DB healthy; simulator running; client/server 29.8.2 |
| Auth/ACL, telemetry, DB, quyền secrets | `python infra/verify.py --full --multi` đã chạy tuần tự sau khi implementer dừng Docker | Các phần baseline đã đạt: anonymous denied; chặn đọc/ghi chéo có positive control; retained online; telemetry 10.05s; 2 cây đúng seed; readings hypertable/Timescale 2.17.2; password mosquitto:mosquitto 0600 |
| Chuỗi pump trực tiếp | Cùng live probe | accepted→done 2s; dedup UUID hoa/thường; busy/cooldown/invalid_duration; off có 2 correlation; disconnect giữ done qua reconnect 2.08s đều đạt |
| LWT và multi-device | Live probe reviewer exit0: pause22.31s, kill0.36s, retained offline; 2 client hot/night; tưới +19.35%/10s, cap85%, done25s | PASS |

## Vấn đề

| ID | Mức | File:dòng | Mô tả | Yêu cầu |
|---|---|---|---|---|
| R2 | MAJOR | `simulator/pump.py:34`, `simulator/pump.py:44`; liên quan `simulator/device.py:41` | Tick bị trễ làm kết quả bơm của simulator không nhất quán: on 3s ở monotonic 100, tick ở 110 phát done/completed với ran_s=10; nhưng Device.advance chỉ tưới 3s (test hiện có xác nhận soil 55→61). Khi dùng ran_s đó trong PumpCommandStatus cùng duration_s=3, semantic validator hiện tại từ chối `ran_s exceeds requested duration`. Đây là lỗi metadata/thời gian của bản tham chiếu sẽ dùng ở Task03, không phải bằng chứng bơm thật chạy quá hạn. | Task02 tái hiện rồi sửa nhất quán thời gian hoàn thành, lượng tưới, ran_s và cooldown khi tick đến trễ. Không che vi phạm safety phần cứng bằng cách chỉ clamp số liệu. Thêm regression ở Pump và Device, kiểm tra kết quả downstream cùng validator. Chạy toàn bộ tests/DoD và bàn giao SHA mới trước review lại |

Lệnh tái hiện đã chạy, không sửa source:

```python
from simulator.pump import Pump
p = Pump()
p.handle({'cmd_id': '11111111-2222-4333-8444-555555555555',
          'action': 'on', 'duration_s': 3}, 100, 1000)
p.pending.clear()
p.tick(110, 1010)
print(list(p.pending))
# done, ran_s: 10, stop_reason: completed, ts: 1010
```

Test `simulator/tests/test_device.py:34` kiểm tra lượng tưới khi tick trễ, nhưng chưa đối chiếu ack của cùng lệnh. Reviewer dựng PumpCommandStatus từ fixture done, đổi duration_s=3/ran_s=10: validator từ chối đúng với thông báo trên.

## Ghi chú và điều phối

- Đã đọc prompt 02, contracts, handoff, code hạ tầng/simulator/tests và diff scope. Không sửa implementation; Task02 sửa lỗi theo 99-bugfix.
- Lỗi callback aiomqtt `add_writer`/Bad file descriptor khi pause/unpause đã được handoff ghi rõ. Cần xem lại khả năng reconnect trong lượt probe reviewer trước khi chốt mức ảnh hưởng.
- Docker daemon từng ngừng rồi được implementer khôi phục. Reviewer đã xác nhận hiện tại chạy được; không coi lần gián đoạn đó là lỗi code khi chưa có bằng chứng nguyên nhân.
- Người dùng cho phép theo dõi, yêu cầu sửa và chuyển Task03 khi Task02 đạt review. Heartbeat mỗi 5 phút được thiết lập cho nhiệm vụ này; không mở Task04, không thao tác phần cứng, không merge/push.
- Task03 giữ chờ trong khi R2 đang mở. Live probe trên bản trước sửa đã hoàn tất PASS; đã giải phóng Docker cho implementer kiểm tra bản sửa.

## Review lại R2 và biên số lẻ

- Snapshot mới `8f7dc19522785b235e33d13e027cb88b75dceed6`, bản sửa `504bf3196191cd7e42dfd8a3343a184b4f4a0a45`. Diff chỉ Pump/Device/tests/README và handoff; contract không đổi.
- R2 gốc đã khớp logical deadline, lượng tưới và cooldown. Reviewer chạy lại 51 simulator tests, validator 43/15/8 và 15 bootstrap tests đều đạt.
- **R3 MINOR mở:** `simulator/pump.py:38` (`ran = max(0, int(now - self.started))`). Khi logical start/deadline là số thực, sai số nhị phân làm duration nguyên bị truncate thiếu 1 giây. Ví dụ start=1.1, duration=3, tick=14.1: done ran_s=2; start=1048575.9, duration=30: done ran_s=29. Probe 40 cặp start/duration có 10 trường hợp thiếu 1 giây. Các test R2 mới dùng mốc start=100 nguyên nên chưa bắt.
- Yêu cầu Task02: tái hiện và sửa số giây ở nhánh scheduled completion mà vẫn giữ floor đối với off/disconnect sớm thật sự chưa đủ giây; thêm test start số lẻ và vượt biên độ chính xác clock. Không sửa contract/validator hay clamp overrun phần cứng. Kiểm tra Pump/Device/ack/schema/cooldown, toàn bộ test và image regression sau rebuild.
- Live probe đang chạy trên image R2: implementer chưa được thao tác Docker đến khi reviewer giải phóng. Task03 giữ chờ theo yêu cầu người dùng sửa lỗi trước khi chuyển.
