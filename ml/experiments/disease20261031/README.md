# Chạy candidate disease20261031 sau khi phối hợp tài nguyên

Đọc [PROTOCOL](PROTOCOL.md), [nguồn và giới hạn](SOURCES.md) trước. Theo override31/10 trong AGENTS.md, lúc Unity đang active chỉ source/metadata/puretests; **chưa có grant ML**. Quyền chuẩn bị ứng viên không tự thay release hoặc bật lại revision02. Tất cả code/output nằm riêng ở đây; baseline/upgrade01/revision02 chỉ đọc.

Các lệnh nhẹ đã được phép, không import framework hoặc đọc ảnh/model:

```powershell
python -X utf8 -B ml/experiments/disease20261031/tests_pure.py
python -X utf8 -B ml/experiments/disease20261031/run_local.py source-id
python -X utf8 -B ml/experiments/disease20261031/run_local.py prepare --run-dir ml/experiments/disease20261031/outputs/development
```

`prepare` chỉ đọc zlib metadata hiện có và ghi plan mới, không đọc ảnh. Manifest ảnh mới tùy chọn qua `--extra-manifest`; không tự download ảnh field/PlantWild. Dùng lại raw cache hiện có theo đường dẫn tương đối trong plan. `--data-root` là thư mục mà `data/raw/...` trong plan tồn tại (thường repo `ml`, có thể là root cache restore tương ứng); không copy/tạo lại dữ liệu cũ.

Sau code review và fruit/Unity owner bàn giao, manager cung cấp **file grant thật** bound source-id hiện tại, ví dụ cấu trúc (đây chỉ schema ví dụ, không phải quyền):

```json
{"resource_owner":"disease20261031","source_id":"SOURCE_ID_AFTER_FREEZE","manager_released_resources":true,"other_gpu_jobs_held":true,"approved_by":"manager","allowed_actions":["verify-data","smoke","train","evaluate","export"],"expires_at_utc":"MANAGER_SETS_CURRENT_EXPIRY"}
```

Không tự sinh grant hoặc chờ hết thời gian rồi coi là đã có quyền. Dùng Python của `ml/.venv` sẵn có sau grant; pinned dependencies ở requirements.txt, runner chỉ kiểm phiên bản và báo thiếu, không tự cài/nâng cấp. Pretrained weights còn thiếu cần cờ `--allow-weight-download` sau phối hợp, không có cờ này thì failclosed.

Gói runtime đã có source để chạy theo thứ tự sau **khi có grant**:

```powershell
# Thay <grant.json>, <data-root> bằng file/path đã được manager xác nhận.
ml/.venv/Scripts/python.exe -X utf8 -B -u ml/experiments/disease20261031/run_local.py verify-data --run-dir ml/experiments/disease20261031/outputs/development --data-root <data-root> --grant <grant.json>
ml/.venv/Scripts/python.exe -X utf8 -B -u ml/experiments/disease20261031/run_local.py smoke --run-dir ml/experiments/disease20261031/outputs/development --data-root <data-root> --grant <grant.json> --device cuda --allow-weight-download
```

Smoke dùng ảnh train, optimizerstep/checkpoint+resume/RNG/ONNXbatch1–2, ghi `smoke.json` và `smoke/`; không tạo checkpoint training/khóa calibration/test. Chỉ khi smokePASS và manager review mới chạy cùng source/plan:

Bản sửa D-2 ngày02/11 áp EXIFtranspose trước RGB trong Dataset, khớp API; raw-pHash giữ nguyên. Smoke sẽ ghi thêm `smoke/preprocess-fixtures/parity.json` cho11ảnh tổng hợp EXIF1–8/vuông/ngang/dọc, so tensor Dataset với các helper API thực trước bước optimizer. Chưa chạy kiểm thư viện/model trong giai đoạn source. Source-id mới làm grant/preparation cũ stale; chạy lại metadata `prepare` trên thư mục chưa có checkpoint (hoặc dùng thư mục mới) trước `verify-data`, không resume snapshot khác source.

Smoke source e604 ngày02/11 đã chạy sau grant: verify10246ảnh, EXIF/API11ca exacterror0, RNGrestore và ONNXbatch1/2 đạt riêng; **overall NOT ACCEPTED** vì firstAMPstep bịskip nhưng scheduler/báocáo trước đó vẫn ghiupdate. Failedrun `outputs/smoke-20261102-e604fe08` và exactsource snapshot `evidence/source-snapshots/e604fe08` được giữ nguyên. D-3 dùng observedAdamWcounters+parameterdelta, tối đa8attempt AMPbackoff và schedule sauupdate thật; training zero-update epoch failclosed. Mã mới chỉ puretests, phải chờreview/grant mới rồi dùng thư mục smoke mới; không chạy lại bằng grant e604 đã revoke.

```powershell
ml/.venv/Scripts/python.exe -X utf8 -B -u ml/experiments/disease20261031/run_local.py train --run-dir ml/experiments/disease20261031/outputs/development --data-root <data-root> --grant <grant.json> --max-epochs 1
# Resume cùng lệnh, bỏ --max-epochs để chạy hết budget/earlystop đã khóa.
ml/.venv/Scripts/python.exe -X utf8 -B -u ml/experiments/disease20261031/run_local.py evaluate --run-dir ml/experiments/disease20261031/outputs/development --data-root <data-root> --grant <grant.json>
ml/.venv/Scripts/python.exe -X utf8 -B -u ml/experiments/disease20261031/run_local.py export --run-dir ml/experiments/disease20261031/outputs/development --data-root <data-root> --grant <grant.json>
```

`--max-epochs 1` chỉ giới hạn số epoch thực thi trong lượt đó, không đổi policy/identity. Ctrl+C giữa epoch bỏ phần dở; lần sau xác minh `latest.json` rồi resume model/optimizer/scheduler/scaler/RNG ở cuối epoch đãcommit. Processlock được dọn khi thoát bình thường/Ctrl+C; sau mất điện phải kiểm PID/host thật trước khi manager dọn stale lock, không tự xóa để chạy trùng. Outputs bị gitignore, không ghi đè output cũ. Thiếu eligible thì dừng ở validation; không chạy tiếp evaluate/export fallback.

Artifacts review: plan/preparation/verified-data/env/pretrainedSHA, immutable checkpoints+latest/history/state/complete, calibration predictions+locked selection, per-partition predictions/evaluation với cached PV baseline và optional blind pairedbaseline, candidate.onnx/export/parity/latency. Không có bước tự copy sang release, model-server hoặc dịch vụ. Nhãn **DEVELOPMENT_CANDIDATE_NOT_FIELD_VALIDATED** là kết quả hợp lệ khi thiếu holdout/OOD, không phải bằng chứng đã giải quyết field accuracy.

`selection.py` được copy/adapt từ state machine revision02 đã review (chỉ đổi experiment version); file lịch sử giữ nguyên. Nguồn runtime khác là implementation mới, chưa được kiểm PyTorch/AMP/ORT thật. Puretests và metadataaudit không thay smoke. Handoff/current evidence ở [HANDOFF](HANDOFF.md).
