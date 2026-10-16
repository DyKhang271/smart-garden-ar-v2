# Handoff — Phase 01: Bootstrap và hợp đồng

- **Agent/phiên:** Codex desktop, Task 01 (không có subagent).
- **Ngày:** 2026-10-16.
- **Branch / commit triển khai cuối:** `task/01-bootstrap-contracts` @ `e1dfdabd0eb4d1b5cef066d75aee20635f70c4b2` (sửa R1). Commit riêng sau đó chỉ lưu handoff/bằng chứng; lấy SHA snapshot bằng `git rev-parse HEAD`.
- **Kết quả:** 🟨 Đã sửa R1 sau review FAIL, **chờ review lại độc lập**. Hiện tại 43 valid, 15 invalid, 8 vectors và 15 tests đạt. Chưa tự đánh dấu review PASS; kết luận reviewer cũ được giữ nguyên để reviewer cập nhật.
- **Phạm vi:** chỉ `smart-garden-ar-v2`; chưa chạy Task 02. Không sửa bản cũ, Unity đang mở, ZIP hoặc asset nguồn.

## 1. Đã làm

- Tạo khung 7 thành phần và README, `.gitignore`, `.gitattributes`, Makefile và README gốc tối thiểu.
- Sao chép nguyên nội dung CONTRACTS nguồn sang `docs/contracts/README.md`, thêm đúng dòng nguồn sự thật; giữ nguyên contract mạng.
- Tạo 18 schema Draft 2020-12 (17 payload và `common`), 40 fixtures hợp lệ, 15 fixtures sai, 10 nhãn theo thứ tự gốc và 8 health vectors.
- Validator dùng `jsonschema` cùng registry `$ref` cục bộ, không tải schema qua mạng; kiểm tra format, health, uncertainty, top-k, thời gian bơm, nested identity, demo mapping và chuỗi 96 bucket.
- Mỗi schema payload có fixture hợp lệ. JSON lỗi cú pháp, prefix lạ, `$ref` lỗi và fixture invalid thực ra hợp lệ đều khiến CLI thất bại; không được coi lỗi hạ tầng là bằng chứng negative test đạt.
- Ghi ADR-001 cho EasyAR trên Honor và ADR-002 cho asset cà chua V3 theo override đã được người dùng chốt; chưa triển khai SDK hoặc import asset.
- Khởi tạo Git local trên branch riêng; author từ cấu hình sẵn có `DyKhang271 <duykhanghhh@gmail.com>`. Không đổi config global, không cần danh tính bot. Không có remote; không push hoặc merge.
- Giữ nội dung `TASKS.md` và `task-threads.json` do điều phối quản lý; chỉ đưa bản có sẵn vào commit bootstrap. AGENTS §7 chuyển Phase 01 sang chờ review.

## 2. File chính đã tạo/sửa

| File | Mục đích |
|---|---|
| `docs/contracts/README.md`, `CHANGELOG.md` | Nguồn contract v1 và lịch sử khởi tạo |
| `docs/contracts/schemas/*.json` | Payload MQTT, REST, WS, model và kiểu chung |
| `docs/contracts/fixtures/`, `fixtures/invalid/` | Dữ liệu tổng hợp mới, kèm negative cases |
| `docs/contracts/labels.json`, `health_vectors.json` | 10 nhãn và 8 vectors của hợp đồng |
| `scripts/build_contract_assets.py` | Tái sinh tài sản bootstrap, có ghi đè khi chạy |
| `scripts/validate_contracts.py`, `requirements.txt` | Validator offline, dependency pin |
| `scripts/tests/test_contracts.py` | 12 bài kiểm tra semantic và hành vi lỗi CLI |
| `.gitignore`, `.gitattributes`, `Makefile`, `README.md` | Khung và cách kiểm chứng |
| `docs/decisions/ADR-001-bootstrap.md`, `ADR-002-bootstrap.md` | Quyết định công nghệ/asset đã được phép |
| `docs/handoffs/evidence/PHASE-01-*.txt` | Log chạy mới trong repo v2 |

## 3. Kiểm chứng bootstrap ban đầu (DoD, snapshot d060301)

Các lệnh đã chạy trong `D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2`:

```text
python --version
Python 3.12.7

python -m pip install -r scripts/requirements.txt
exit 0; jsonschema[format] 4.26.0, referencing 0.37.0

python scripts/build_contract_assets.py
exit 0; sinh tài sản từ code mới của Task 01

python scripts/validate_contracts.py
Schemas: 18; valid fixtures: 40; invalid fixtures: 15; health vectors: 8
RESULT: PASS (0 failures); exit 0

python -m unittest discover -s scripts/tests -v
Ran 12 tests; OK; exit 0

git init -b task/01-bootstrap-contracts
git lfs install --local
git lfs track
12 mẫu unity/**/*.ext và ml/**/*.ext: fbx, png, jpg, psd, wav, onnx

git check-attr filter -- unity/SmartGardenAR/Assets/Models/tomato.fbx ml/artifacts/release/model.onnx ml/artifacts/curve.png
Cả 3 đường dẫn có filter: lfs

git check-ignore infra/.env infra/mosquitto/passwd firmware/include/secrets.h ml/data/test.jpg ml/artifacts/checkpoints/test.pt model-server/models/model.onnx unity/SmartGardenAR/Library/test unity/SmartGardenAR/Build/test.apk
Cả 8 đường dẫn được ignore

git diff --cached --check
exit 0 trước mỗi commit
```

`Get-Command make -ErrorAction SilentlyContinue` không tìm thấy GNU Make trong PATH. **Chưa chạy `make validate`/`make test`**; đã chạy trực tiếp các lệnh Python trong target. Lần chạy generator đầu tiên có lỗi cú pháp dấu ngoặc; đã sửa trước khi commit và chạy lại đạt. Log nghiệm thu hiện tại được lưu riêng trong `evidence/PHASE-01-validation.txt`, `PHASE-01-tests.txt`, `PHASE-01-audit.txt`.

Audit Python thực tế đã kiểm tra bản sao contract nguyên văn sau heading, đủ 7 README, không có 3 file bí mật cụ thể ở trên, không ignore `ml/artifacts/model_card.md`/release ONNX và không có diff của hai file điều phối so với baseline. Log audit không phải kết quả quét bí mật chuyên dụng.

| Mục DoD | Kết quả thực thi | Bằng chứng |
|---|---|---|
| Validator exit 0; valid được nhận, invalid bị từ chối | Đạt kiểm chứng | 40 accept, 15 reject trong validation log |
| Health demo khớp công thức | Đạt kiểm chứng | Phép tính dưới đây và semantic validator |
| Git sạch, LFS đúng mẫu, file bí mật đã nêu không tồn tại/không track | Kiểm tra trước và sau commit handoff | `git status --porcelain`, `git lfs track`, audit |
| README cho các thành phần | Đạt kiểm chứng | 7 README trong audit |
| Có handoff | Có | File này; chưa thay cho review độc lập |

Kiểm tra tay `plant_list.demo` lúc 03:00 UTC = 10:00 Việt Nam (ban ngày):

- `plant-01`: soil 55 → 1, temp 25 → 1, light 20000 → 1. Tổng `0.5×1 + 0.3×1 + 0.2×1 = 1.000`, `healthy`; không có chẩn đoán, không cap.
- `plant-02`: soil 25 → `1 − (40−25)/20 = 0.25`, temp/light đều 1. Tổng `0.5×0.25 + 0.3×1 + 0.2×1 = 0.625`, `warning`; không có chẩn đoán, không cap.

## 4. Cách chạy lại phần này

```powershell
Set-Location D:\Tailieuhoc\Nam_4\CNM\project\smart-garden-ar-v2
python -m pip install -r scripts/requirements.txt
python scripts/validate_contracts.py
python -m unittest discover -s scripts/tests -v
git status --porcelain
git log -3 --oneline
```

Không cần tái sinh tài sản để kiểm chứng. Reviewer nên chạy trên snapshot commit đã báo, kiểm tra cả negative semantics và không tự chạy phase tiếp theo. `git lfs install` cần trên máy clone mới; máy hiện tại đã cài hook phạm vi repo.

## 5. CONTRACT CHANGE

- Không đổi MQTT, REST, WebSocket, định danh hoặc công thức nguồn. Hai ADR bootstrap ghi nhận lựa chọn SDK/asset do override cho phép.
- Schema và semantic checks hiện thực quy tắc v1. `error.code` và alert `kind` giữ kiểu string vì nguồn không quy định tập enum đóng; `soil_raw` là integer nullable, không tự áp đặt khoảng ADC chưa được chốt.

## 6. BLOCKED — cần con người

- Không có blocker cho bootstrap. Phiên review độc lập cần đánh giá kết quả trước khi điều phối cho phép Task 02.
- GNU Make chưa có trong PATH: nếu muốn dùng alias `make`, cài GNU Make; Python trực tiếp đã đủ chạy kiểm chứng Task 01.

## 7. Rủi ro, nợ kỹ thuật, giả định đã đặt

- Tất cả fixtures/model metadata/advice là **tổng hợp**, không phải dữ liệu phần cứng hoặc inference. `dummy: true`; thời gian và model version minh họa theo pipeline, không phải ngày thực hiện. Không dùng fixture hoặc test/log của bản cũ.
- `example.org/fixture-only` là nguồn placeholder hiển thị rõ; Phase 06 phải thay bằng tri thức và nguồn được duyệt, không dùng advice mock làm khuyến nghị thật.
- V1 chưa quy định trường hợp **online và mọi thành phần health đều null**; oracle báo lỗi rõ thay vì tự đặt số điểm. Offline qua LWT hoặc last_seen cũ hơn 45 giây luôn trả `value: null`, `state: unknown` kể cả all-null (đã sửa R1). Phase 04 cần đề xuất ADR nếu bổ sung hành vi online/all-null. Trường hợp chưa có `latest` được fixture biểu diễn `health.value: null`, `state: unknown`.
- Vector 8 nguồn chỉ quy định bản ghi cũ 120 giây, `value: null`, `state: unknown`. Fixture chọn các cảm biến tốt làm input và giữ components môi trường để minh họa; chưa có ràng buộc nguồn về components khi offline.
- Validator dùng `latest.time` làm thời điểm quan sát cho PlantSummary fixture vì payload không mang giờ server; `device_online` là cờ có thẩm quyền. Kiểm tra ngưỡng 45 giây riêng qua vectors và boundary tests; không mô phỏng đồng hồ/clock skew của backend.
- WS reading không mang chẩn đoán nên chỉ kiểm tra công thức theo `disease_capped` đã gửi; chưa thể kiểm tra tính hợp lệ của chẩn đoán nền từ event này. PlantSummary và health vectors có đủ context để kiểm tra cap.
- Schema pump status biểu diễn `duration_s: null` cho `off`, các trường kết quả chưa có là null, dựa trên hình dạng status v1; các phase triển khai cần giữ nhất quán. Không kiểm tra được timeout/chuỗi ACK qua một payload đơn lẻ; thuộc runtime các phase sau.
- Tests dùng offset Việt Nam +07:00 để oracle chạy được trên Windows không cần database timezone; nhãn timezone vector vẫn là `Asia/Ho_Chi_Minh`.

## 8. Đề xuất cho phase khác

- **Backend (04/06):** dùng toàn bộ fixtures, `labels.json`, `health_vectors.json`; triển khai runtime riêng và đối chiếu 8 vector, không import oracle bootstrap thành business logic. Xử lý online/all-null bằng ADR trước khi đổi contract; offline/all-null đã có quy tắc null/unknown trong v1.
- **Unity (07):** dùng `plant_list.demo`, `plant_summary.*`, `readings.*`, `diagnosis.*`, `ws_event.*` cho mock. Preview giao diện riêng; fixtures đạt không chứng minh UI đạt.
- **Simulator (02):** dùng `telemetry.*`, `pump_ack.*`, cùng schema status/pump command. Chưa có broker hoặc simulator runtime trong task này.
- **Firmware (03):** dùng schema/fixtures pump và telemetry làm test dữ liệu; an toàn bơm vẫn do firmware quyết định cuối cùng.
- **ML/model server (05/06):** giữ thứ tự 10 labels và hợp đồng preprocess; chưa có model thật. Thay nguồn mock advice bằng tri thức đã duyệt.
- **Unity (07–09):** thực hiện ADR-001/002 đúng phase; dùng marker pot-01/pot-02 với EasyAR, dùng asset cà chua V3 và preview trực tiếp. Chưa đụng asset hoặc Unity đang mở.

## 9. Số liệu cho báo cáo (nếu có)

Không áp dụng; người dùng loại báo cáo và PowerPoint khỏi phạm vi. Các log trên chỉ phục vụ kiểm chứng và bàn giao kỹ thuật.

## Sửa sau review

Ngày 2026-10-16, theo `99-bugfix.md` và `docs/reviews/PHASE-01-review.md`. **Cần reviewer độc lập chạy lại `90-review.md`**; trạng thái FIXED dưới đây chỉ nói về bản sửa implementation, chưa phải review PASS. Không chạy Task 02.

| ID | Trạng thái implementation | Commit | Test đã thêm |
|---|---|---|---|
| R1 | FIXED — chờ review lại | `e1dfdabd0eb4d1b5cef066d75aee20635f70c4b2` | `test_offline_all_null_oracle_lwt_and_stale`, `test_offline_all_null_rest_list_and_ws`, `test_offline_all_null_preserves_disease_context` |

Nguyên nhân: kiểm tra mẫu số health trước khi áp dụng quy tắc offline. Bản sửa tính components/cờ disease như trước, rồi trả null/unknown ngay khi LWT hoặc last_seen cũ hơn 45 giây; chỉ nhánh online mới yêu cầu có thành phần để chuẩn hóa. Giữ biên đúng 45 giây là online khi không có LWT. Không thay schema, contract mạng, 10 nhãn hoặc 8 vectors; không cần ADR cho việc sửa sai lệch implementation này.

Thêm ba fixtures tổng hợp vào generator và repository:

- `plant_summary.offline_all_null.json`: latest có bốn trường cảm biến null, health components null, offline null/unknown.
- `plant_list.offline_all_null.json`: cây offline/all-null cùng cây thứ hai warning, giữ mapping seed.
- `ws_event.reading_offline_all_null.json`: event reading của cùng cây offline/all-null.

Lệnh **đã chạy**, theo thứ tự tái hiện trước và kiểm tra sau sửa:

```text
python -m unittest discover -s scripts/tests -p test_contracts.py -k offline_all_null -v
TRƯỚC sửa: Ran 3 tests, FAILED (errors=8), exit 1
SAU sửa: Ran 3 tests, OK, exit 0

python scripts/build_contract_assets.py
exit 0; thêm 3 fixture, các JSON đã có giữ nguyên nội dung

python scripts/validate_contracts.py
Schemas: 18; valid fixtures: 43; invalid fixtures: 15; health vectors: 8
RESULT: PASS (0 failures); exit 0

python -m unittest discover -s scripts/tests -v
Ran 15 tests, OK; exit 0

git lfs track
git check-attr filter -- unity/SmartGardenAR/Assets/Models/tomato.fbx ml/artifacts/release/model.onnx ml/artifacts/curve.png
git check-ignore infra/.env infra/mosquitto/passwd firmware/include/secrets.h ml/data/test.jpg ml/artifacts/checkpoints/test.pt model-server/models/model.onnx unity/SmartGardenAR/Library/test unity/SmartGardenAR/Build/test.apk
12 mẫu LFS, 3 filter:lfs, 8 đường dẫn được ignore; không đổi cấu hình

git diff --cached --check
exit 0 trước commit implementation và handoff
```

Bằng chứng mới nằm ở `docs/handoffs/evidence/PHASE-01-R1-{before,after,validation,tests,audit}.txt`. Các log bootstrap cũ được giữ để phân biệt lịch sử; không dùng chúng thay kết quả mới.

Audit DoD mới xác nhận contract README nguyên văn sau heading, schemas/labels/vectors không đổi, đủ 7 README thành phần, các file bí mật cụ thể không tồn tại/không track, model_card và release ONNX không bị ignore. GNU Make vẫn chưa có trong PATH, đã chạy lệnh Python trực tiếp tương ứng Makefile. Phép tính demo ở mục 3 giữ nguyên và được validator kiểm tra lại.

Working tree có thay đổi quản lý/review đã có từ chat điều phối: `AGENTS.md`, `TASKS.md`, `task-threads.json`, `docs/reviews/PHASE-01-review.md`. Không sửa, reset, stage hay commit các file đó trong lượt bugfix; không tuyên bố toàn repository sạch. Commit R1 chỉ gồm validator, generator, tests và ba fixtures; commit tiếp theo chỉ gồm handoff cùng bằng chứng. Reviewer cần kiểm tra lại snapshot mới trước khi cập nhật kết luận hoặc cho task tiếp theo chạy.
