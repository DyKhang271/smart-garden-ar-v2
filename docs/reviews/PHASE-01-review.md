# Review Phase 01 — Bootstrap và hợp đồng

- Reviewer: Codex, phiên quản lý độc lập với implementer; kiểm tra lại ngày 2026-10-16, 14:16 +07:00.
- Snapshot được nghiệm thu: `e2bdcd9b2e179b14b09cd16246876bd37e54af1e`; commit sửa R1: `e1dfdabd0eb4d1b5cef066d75aee20635f70c4b2`.
- **Kết luận hiện tại: PASS** — R1 đã sửa và reviewer tái kiểm chứng độc lập. Task 01 được nghiệm thu.

## Review lại sau sửa R1

| Mục | Kiểm chứng của reviewer | Kết quả |
|---|---|---|
| Diff bản sửa | Đọc `d060301..e1dfdab`: sửa thứ tự xử lý offline trong oracle, 3 fixtures mới, generator và 3 tests; `e1dfdab..e2bdcd9` chỉ handoff/bằng chứng. Schema, contract README, labels và 8 vectors không đổi | PASS |
| Validator | Chạy `python scripts/validate_contracts.py`: 18 schemas; 43 valid được nhận; 15 invalid bị từ chối đúng; 8 vectors; exit 0 | PASS |
| Toàn bộ tests | Chạy `python -m unittest discover -s scripts/tests -v`: 15 tests OK, exit 0 | PASS |
| R1 REST/list/WS | Tự dựng lại payload từ fixture offline cũ rồi đổi cảm biến/components thành null; PlantSummary, PlantList, WS đều được nhận. Đổi lại thành health numeric/healthy khi offline đều bị từ chối | PASS |
| R1 hai đường offline | Probe độc lập 24 tổ hợp: ngày/đêm × 4 kiểu cảm biến (all-null, chỉ light, chỉ soil, đầy đủ) × LWT hoặc stale 46/120 giây. Đều null/unknown. Tests giữ riêng biên 45 giây và online/all-null | PASS |
| Khớp generator | Chặn write trong bộ nhớ, so sánh 78 JSON với dữ liệu commit, tất cả giống nhau; không ghi đè source | PASS |
| DoD còn lại | Kết quả kiểm tra README, phép tính health demo, LFS/ignore và nguồn contract của lần review đầu vẫn áp dụng; các file cấu hình này không đổi trong bản sửa. Đọc handoff và 5 log mới, số lượng khớp lần reviewer chạy | PASS |
| Working tree | Chỉ AGENTS.md, TASKS.md, task-threads.json và file review này dirty trước khi khởi động Task 02; implementation đã commit. Giữ thay đổi điều phối và không tuyên bố toàn repo sạch | Ghi rõ ngoại lệ quản lý |

| ID | Trạng thái | File:dòng tại bản sửa | Kết luận |
|---|---|---|---|
| R1 | CLOSED — FIXED | `scripts/validate_contracts.py:54` | Offline trả null/unknown trước khi kiểm tra mẫu số; components và disease context vẫn được giữ. Không còn BLOCKER mở |

Các giới hạn còn giữ nguyên: online/all-null chưa được contract định nghĩa; thời gian quan sát PlantSummary dùng latest.time trong fixture; advice/model là mock. Đây là giới hạn đã nêu, không phải chứng cứ runtime/phần cứng. Task 02 được phép bắt đầu theo yêu cầu tiếp tục mới của người dùng; không tự chạy các task song song. Nội dung dưới đây là lịch sử review FAIL trước bản sửa, không phải kết luận hiện tại.

# Lịch sử review ban đầu — snapshot d060301

- Reviewer: Codex, phiên quản lý độc lập với implementer; ngày 2026-10-16 (Asia/Bangkok).
- Snapshot: `d0603014465f62270ccf613d88bc801897df8f42`; implementation: `4669dfa`; bootstrap: `9152f45`.
- **Kết luận ban đầu: FAIL** — R1 vi phạm quy tắc offline trong hợp đồng; Task 01 chưa được nghiệm thu.
- Chỉ đọc/chạy kiểm chứng implementation; chỉ cập nhật tài liệu quản lý và review. Không sửa code để làm PASS, không khởi động Task 02, không gửi tin sang chat khác.

## DoD

| Mục | Handoff nói | Reviewer kiểm chứng | Kết quả |
|---|---|---|---|
| Validator exit 0; valid được nhận và invalid bị từ chối đúng | 18 schema, 40 valid, 15 invalid, 8 health vectors | Chạy `python scripts/validate_contracts.py`: đúng các số lượng, `RESULT: PASS (0 failures)`, exit 0. Kiểm tra lý do 15 negative: thiếu trường, enum, range, UUID/định danh, UTC/calendar, health, top-k, uncertainty, nhãn và thời gian bơm | Đạt với bộ fixture hiện có; thiếu trường hợp R1 |
| Health demo khớp công thức; có phép tính tay | plant-01 = 1.000; plant-02 = 0.625 | Đọc dữ liệu và tính lại: ngày, plant-01 có ba điểm 1, tổng 1; plant-02 soil `(25-20)/20 = .25`, tổng `.5*.25 + .3*1 + .2*1 = .625`; state healthy/warning đúng | Đạt |
| Git sạch; không có file bí mật; LFS đúng | Sạch tại snapshot, 12 mẫu LFS | HEAD đúng snapshot; implementation không có diff so với snapshot. Khi reviewer vào có AGENTS.md/TASKS.md dirty do điều phối; task-threads.json được chat gốc cập nhật tiếp trong lúc đọc. Không reset các thay đổi này. Kiểm tra 12 mẫu `git lfs track`, 3 đường dẫn mẫu đều `filter: lfs`; 8 đường dẫn cần ignore đều được ignore; model_card/release ONNX không bị ignore | Đạt cấu hình; working tree hiện dirty chỉ tài liệu quản lý/review, không tuyên bố sạch |
| README cho mỗi thành phần | 7 README | Đọc đủ infra, backend, model-server, ml, simulator, firmware, unity/SmartGardenAR: mỗi file 5 dòng, nêu đúng phase và chưa có runtime | Đạt |
| Có handoff | PHASE-01.md và 3 log | Đọc handoff và log; số liệu khớp lần chạy lại. Handoff ghi chờ review, không tự nhận PASS | Đạt |

## Vấn đề

| ID | Mức | File:dòng | Mô tả | Đề xuất sửa |
|---|---|---|---|---|
| R1 | BLOCKER | `scripts/validate_contracts.py:52` (nhánh offline ở dòng 59) | `require(bool(terms))` chạy trước nhánh offline. Với latest có các cảm biến null và thiết bị offline, schema chấp nhận payload có health.value null/state unknown/components null nhưng semantic từ chối với `all health sensors missing: undefined in v1; ADR required`. Tái hiện qua PlantSummary, PlantList, WS reading, cả oracle LWT và last_seen cũ 46 giây. Hợp đồng `docs/contracts/README.md:223` quy định offline trả null/unknown; việc online/all-null chưa được quy định không được dùng để từ chối trường hợp offline đã được quy định. Test hiện tại tại `scripts/tests/test_contracts.py:54` chỉ kiểm tra all-null online, không kết hợp offline. | Task 01 sửa oracle để offline không phụ thuộc vào việc có mẫu số health; giữ quy tắc null/unknown và components phù hợp. Thêm positive fixtures/regression tests cho REST/list/WS và hai cách phát hiện offline; vẫn ghi riêng giới hạn online/all-null. Chạy lại validator + tests và bàn giao SHA mới để review lại. |

BLOCKER ở đây là vi phạm hợp đồng theo quy tắc kết luận của `90-review.md`; chưa phải kết luận có lỗi runtime backend hoặc phần cứng (các phần đó chưa triển khai).

## Tái hiện R1

Chạy từ repo v2, không tạo hay sửa fixture trên đĩa:

```powershell
@'
import sys
from datetime import timedelta
sys.path.insert(0, 'scripts')
import validate_contracts as c
checks = c.validators()
p = c.load(c.CONTRACTS / 'fixtures/plant_summary.offline.json')
for key in ('soil_moisture_pct', 'temp_c', 'humidity_pct', 'light_lux'):
    p['latest'][key] = None
p['health']['components'] = dict.fromkeys(('soil', 'temp', 'light'))
w = {'type': 'reading', 'plant_id': p['id'], 'latest': p['latest'],
     'health': p['health'], 'device_online': False}
for name, payload in [('plant_summary', p), ('plant_list', [p]), ('ws_event', w)]:
    checks[name].validate(payload)
    try:
        c.semantic(name, payload)
        print(name + ': ACCEPT')
    except ValueError as exc:
        print(name + ': schema ACCEPT; semantic REJECT: ' + str(exc))
for label, lwt, age in [('LWT', True, 0), ('stale', False, 46)]:
    now = p['latest']['time']
    seen = (c.instant(now) - timedelta(seconds=age)).isoformat().replace('+00:00', 'Z')
    try:
        print(label, c.health_oracle(p['latest'], now, seen, lwt_offline=lwt))
    except ValueError as exc:
        print(label + ': REJECT: ' + str(exc))
'@ | python -
```

Kết quả đã chạy trên snapshot: cả 3 payload `schema ACCEPT; semantic REJECT`; cả LWT/stale cũng `REJECT`, cùng thông báo all health sensors missing. Kỳ vọng offline có `value: null`, `state: unknown`, không ném lỗi vì thiếu cảm biến.

## Kiểm chứng bổ sung và phạm vi diff

- `python -m unittest discover -s scripts/tests -v`: 12 tests OK, exit 0. Có các biên 06:00/18:00, 45/46 giây, 24 giờ, confidence 0.6, null renormalization, top-k, UTC Z, nested plant identity, pump status và lỗi CLI. Bộ test đạt không bao phủ R1.
- Probe độc lập 12 trường hợp duration cho pump_request/pump_command: 1 và 30 được nhận; 0, 31, 1.5 và boolean true bị từ chối ở cả hai schema.
- Đọc diff bootstrap, diff `9152f45..d060301`, generator, validator, tests, schema/fixtures/labels/vectors và ADR. Đối chiếu generator trong bộ nhớ, chặn hàm ghi file: cả 75 JSON sinh ra giống dữ liệu commit, không tái sinh hay ghi đè implementation.
- Contract README giống nguyên văn nguồn sau dòng heading bổ sung. Không thấy thay đổi contract mạng không có ADR. ADR-001/002 ghi đúng override EasyAR/Honor và asset cà chua V3; chưa chứng minh SDK, model hoặc hình ảnh đã hoạt động.
- Lọc `git log -p --all` theo password/api_key/secret/ssid, đọc các vị trí khớp: placeholder `change-me`, tên biến, đường dẫn, hướng dẫn; không phát hiện credential thật trong phạm vi kiểm tra. Ba file bí mật được nêu trong DoD đều không tồn tại/không được track. Đây là kiểm tra từ khóa và đọc nguồn, không phải máy quét bí mật chuyên dụng.
- Dependency thực tế: Python 3.12.7, jsonschema 4.26.0, referencing 0.37.0, khớp requirements pin. GNU Make chưa có trong PATH nên không chạy alias make; đã chạy trực tiếp hai lệnh Python đúng Makefile.
- Lần probe/audit đầu bị lỗi in tiếng Việt qua cp1252 sau khi đã probe được R1 và duration; đã chạy lại audit với stdout UTF-8. Đây là lỗi hiển thị của lệnh reviewer, không tính là lỗi implementation.
- Không có backend/firmware/Unity/ML runtime trong Task 01. Fixtures/model/advice là mock, nguồn advice example.org đã ghi rõ placeholder; các kiểm chứng thiết bị, chất lượng UI/model và EasyAR phải thực hiện ở phase tương ứng.

## Trạng thái 12 chat được kiểm tra bằng app

Thời điểm đối chiếu: 2026-10-16 khoảng 14:10 +07:00. `list_threads` và nội dung `read_thread` của đủ 12 ID trong task-threads.json đều truy cập được. Không suy diễn từ trạng thái lượt chat completed.

| Task | Trạng thái app | Bằng chứng nội dung và repo | Trạng thái công việc |
|---|---|---|---|
| 01 | idle | Handoff, implementation 4669dfa, snapshot d060301; tự xác nhận chờ review | Đã triển khai; review FAIL R1; chờ sửa |
| 02 | idle | Chỉ đọc AGENTS/TASKS; xác nhận chưa sửa file/tạo branch/chạy dịch vụ | Chưa triển khai; chờ 01 sửa và review PASS |
| 03 | idle | Chỉ xác nhận chờ 02; chưa triển khai | Chờ 02 |
| 04 | idle | Chỉ xác nhận chờ 03; chưa triển khai | Chờ 03 |
| 05 | idle | Chỉ xác nhận chờ 04; chưa triển khai | Chờ 04 |
| 06 | idle | Chỉ xác nhận chờ 05; chưa triển khai | Chờ 05 |
| 07 | idle | Chỉ xác nhận chờ 06; chưa chạy Unity | Chờ 06; cần preview UI khi triển khai |
| 08 | idle | Chỉ xác nhận chờ 07; chưa triển khai | Chờ 07; cần preview model V3 trong Unity |
| 09 | idle | Chỉ xác nhận chờ 08; chưa triển khai | Chờ 08; EasyAR trên Honor theo override |
| 10 | idle | Chỉ xác nhận chờ 09; chưa triển khai | Chờ 09; chưa có APK/E2E/phần cứng thật |
| 11 | idle | Chỉ xác nhận chờ 10; chưa triển khai | Chờ 10 |
| 12 | idle | Chỉ xác nhận chờ 11; chưa triển khai | Chờ 11 |

## Ghi chú điều phối

Giữ thứ tự 01→12. Việc tiếp theo là Task 01 sửa R1 và bàn giao kiểm chứng mới, sau đó review lại độc lập. Task 02 chưa sẵn sàng qua cổng nghiệm thu và chưa được khởi động. Các cập nhật quản lý sẵn có, gồm mục manager trong task-threads.json do chat gốc bổ sung, được giữ nguyên. Không commit/merge/push, không thao tác bản cũ, không tạo automation hay báo cáo/PPT.
