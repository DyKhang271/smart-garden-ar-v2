# Handoff — Phase 06: Model server và chẩn đoán qua Backend

- Agent: Codex desktop, chat Task06; không dùng subagent.
- Ngày: 16/10/2026, Asia/Bangkok (+07:00); DB/API giữ UTC.
- Branch kế thừa: `task/04-backend-api`. Base trước06: `aeac415`. Implementation: `7118f94e9450bcabebcf7d77590d3d42917d563e`. Commit bàn giao cuối: xem `git log -1 -- docs/handoffs/PHASE-06.md` (có thêm kiểm hồi quy sau khi DB có chẩn đoán).
- Trạng thái: **đã triển khai và kiểm chứng phần mềm06, CHỜ REVIEW ĐỘC LẬP**. Không tự nghiệm thu hoặc mở07. Hardware03 vẫn DEFERRED theo người dùng; không cần ESP32/điện thoại tại06.

## 1. Kết quả triển khai

- Model server FastAPI/ORT CPU, non-root10002, một worker; nạp một InferenceSession lúc startup, ORT_THREADS=2 mặc định. Kiểm model SHA256, giao diện ONNX, release version và preprocess. Thiếu/hỏng model vẫn chạy HTTP, `/health`503 và log đường dẫn; `/predict`/`model/info`503 khi chưa sẵn sàng.
- Dùng **model thật** `ml/artifacts/release/model.onnx`, version `mnv3l-v1-20261016`, SHA256 `e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2`; không dummy/không skip parity/không retrain. Mount nguyên release read-only vào /models để giữ card/metadata cùng nguồn05.
- PIL EXIF transpose → RGB → resize cạnh ngắn bilinear theo file → center crop → float32/255 → normalize → NCHW. `inference_ms` chỉ đo session.run. Hai route HTTP nội bộ `/predict` (field `file`), `/model/info` đúng schema.
- Backend thay501 bằng POST diagnose, GET diagnoses và GET diseases. Public multipart field **image**; HTTPX10s và thời hạn tổng10s. Validate model response/top3/nhãn/version trước insert; lỗi kết nối/timeout/status/JSON/schema→502 MODEL_UNAVAILABLE. Lưu ảnh JPEG95 đã xoay/bỏEXIF trong YYYY/MM/UUID.jpg, nhưng gửi **byte gốc** tới model để không lệch parity. Lỗi request/DB dọn ảnh; lỗi kho ảnh→503. WS diagnosis chỉ phát sau commit.
- KB tiếng Việt đủ10nhãn, đúng schema, có12URL nguồn chính thức đã GET200; không tên thuốc/liều/nồng độ. Virus không chữa được, nhổ bỏ cây đã xác nhận; TYLCV kiểm soát bọ phấn. ToMV lây cơ học, không gán sai đường lây cho côn trùng. `label_vi`/advice và summary cùng lấy từ KB.
- `uncertain = confidence < CONF_THRESHOLD` (mặc định0.6), uncertain→advice=null. Giới hạn6ảnh hợp lệ/phút/cây trong RAM, tính cả model lỗi;429 có retry_after_s. History limit1–100, mặc định10, mới nhất trước. Summary vẫn cap bởi **bất kỳ** bệnh xác nhận trong24h, kể cả lần mới nhất uncertain/healthy.
- Compose mặc định đủ4service healthy (DB/broker/API/model-server); model chỉ expose8001 nội bộ, không publish host, không nhận env chứa credential không cần thiết. API vẫn1worker/uid10001. Không thay pump/ACK/auto-water/offline logic04.

## 2. Phạm vi file

| File/thư mục | Mục đích |
|---|---|
| `model-server/app/`, Dockerfile, pyproject | Suy luận, config, HTTP, runtime pin |
| `model-server/tests/`, `tools/`, `evidence/` | Parity thật, ảnh lỗi, torchvision oracle, HTTP latency, runtime/DB và bằng chứng |
| `backend/app/{diagnosis_service,images,knowledge}.py`, `kb/diseases.vi.json` | Luồng chẩn đoán, ảnh, model client và tri thức |
| `backend/app/{main,responses,config,runtime,repository}.py` | Route/DTO/lifespan, nối KB vào summary |
| `backend/tests/`, `backend/tools/verify_kb_sources.py` | Unit/contract và tích hợp thật; giữ log04 riêng |
| `infra/{docker-compose.yml,manage.py,audit.py}`, `Makefile` | Service mặc định/private/healthy và target test/lint |

Không sửa ML/artifact/card/schema/fixtures, firmware, Unity hoặc bản cũ. Không sửa/stage AGENTS.md, TASKS.md, task-threads.json, docs/reviews hay evidence của quản lý. Không merge/push/public deploy. Không tạo báo cáo/PPT/Phase13; CSV kỹ thuật nằm ở evidence06.

## 3. Kiểm chứng đã chạy

Lệnh từ root repo v2; không có GNU Make nên dùng lệnh Python tương đương. Backend hostPython3.12.7, model-server venv douv chọnPython3.13.13; container cả haiPython3.12.11. Torchvision oracle dùng môi trườngML sẵn có PyTorch2.7.1cu118/torchvision0.22.1cu118, không train. Runtime versions/source SHA từng file trong `runtime-identity.json`.

```powershell
python infra/manage.py up
backend/.venv/Scripts/python -m pytest -c backend/pyproject.toml backend/tests -m 'not integration' -q
model-server/.venv/Scripts/python -m pytest -c model-server/pyproject.toml model-server/tests -q
backend/.venv/Scripts/python -m ruff check backend
model-server/.venv/Scripts/python -m ruff check model-server
backend/.venv/Scripts/python scripts/validate_contracts.py
backend/.venv/Scripts/python -m unittest discover -s scripts/tests -q
python -m pytest simulator/tests -q
ml/.venv/Scripts/python model-server/tools/verify_torchvision.py
backend/.venv/Scripts/python model-server/tools/verify_http.py
backend/.venv/Scripts/python backend/tools/verify_kb_sources.py
$env:INTEGRATION_EVIDENCE_DIR='model-server/evidence/regression04'
backend/.venv/Scripts/python -m pytest -c backend/pyproject.toml backend/tests/test_integration.py backend/tests/test_live_protocol.py -q
backend/.venv/Scripts/python -m pytest -c backend/pyproject.toml backend/tests/test_diagnosis_live.py -q
backend/.venv/Scripts/python model-server/tools/verify_runtime.py
python infra/audit.py
```

| Mục DoD/kiểm tra | Bằng chứng thực thi trong `model-server/evidence/` |
|---|---|
| Backend unit/contract, an toàn04 | **135passed/4integration deselected**,12warning phụ thuộc Starlette/Uvicorn đã có. `backend-unit.txt`; diagnosis riêng30tests gồm threshold0.59/0.6/0.98, response lỗi/timeout/status, cleanup commit failure, kho ảnh lỗi/collision, rate, KB |
| Model server thật | **34passed**,1warning Starlette;20parity khôngskip, single-session, grayscale/RGBA/EXIF, rỗng/corrupt/truncated/MIME mismatch/GIF/5MiB/bounds/dimensions, model thiếu/LFS chưahydrate. `model-unit.txt` |
| Tiền xử lý so torchvision | **21trường hợp**, tensor maxabs=**0.0**, nhiều tỉ lệ/kích thước lẻ/ảnh nhỏ/3EXIF orientations. `torchvision.json` |
| HTTP nội bộ/model thật | **20/20top1**, maxprobabilityerror **7.152557e-7 <1e-3**, model/info schema đúng/version thật/dummy=false. `http-parity-latency.json` |
| Compose/runtime |4service healthy, model private8001, uid10001/10002, app/KB source SHA trùng workspace, modelSHA đúng. `compose-state.txt`, `runtime-identity.json`, `infra-audit.txt` |
| Luồng06 thật | **1passed/15.75s**: synthetic MQTT esp32-01→DB→REST/WS,2ảnh thật→201, certain và uncertain/null advice, history/schema/10KB/404/422/upload errors; health cap0.6 dù latest uncertain. `backend-integration06.txt`, `live-diagnosis.json` |
| DB và ảnh |Probe trong API process đọc lại đúng2UUID của lần live đạt, image_path/date/UUID, JPEG/RGB/EXIF trống và modelversion. `runtime-identity.json` |
| Model down |Stop riêngmodel-server v2→diagnose502; `/health`backend200 đúng3field, plants/KB/history sống, không thêm diagnosis lỗi; start lạihealthy. `live-diagnosis.json` |
| Model thiếu |Uvicorn thật ởloopback8003 bên trong container v2, MODEL_DIR cố ý thiếu→HTTP503 vàlogđường dẫn. Dừng process thử sauprobe. `runtime-identity.json` |
| KB URL |**12/12HTTP GET200**, timestamp/finalURL/bytes. `kb-sources.json`, `kb-check.txt` |
| Hồi quy tích hợp04 |**3passed/149.03s**, DB/MQTT/REST/WS/simulator thật, pump chỉsimulator/synthetic. `backend-integration04.txt`, `regression04/`. Chạy lại2ca bị ảnh hưởng bởi context chẩn đoán sau khi DB córecords: **2passed/85.90s**, `regression04-after-diagnosis.txt`, `regression04-after-diagnosis/` |
| Hồi quy khác/lint |111simulator tests,15bootstrap tests,20schemas/50valid/15invalid/8vectors; cả2Ruff sạch. `simulator.txt`, `bootstrap.txt`, `contracts.txt`, `ruff-*.txt` |

### Số đo100request

`model_server_latency.csv`:100request tuần tự, vòng qua20ảnhrelease sau20request warmup/parity, từAPIcontainer tới model-server quaHTTP trongnetworkv2, ORT2threads. p95 nearest-rank `sorted[94]`.

- HTTP median **8.5741ms**, p95 **9.3972ms** (decode/preprocess/inference/HTTP).
- Chỉ session.run median **4.4451ms**, p95 **4.9641ms**.
- Hai request backend diagnose thành công mất **41.0853ms/22.6071ms** từhost; đây chỉ2mẫu, không phải benchmark100request end-to-end. Chưa đo latency Honor/WiFi/ảnhcamera448px; không bảo đảm số này trênthiếtbị khác.

## 4. Các điểm phải hiểu khi review/chạy lại

- Contract thắng prompt: backend fieldimage, model fieldfile; healthbackend giữstatus/db/mqtt theo schema, không tự thêm model_server/model_version. Dùng healthcheck/modelinfo của service nội bộ để xem model. Không tạo dummy vì05đã có artifact thật. CSV chuyển từdocs/report sangevidence06 theo yêu cầu người dùng. Release mount thẳngthư mụcML thaycopy vào models/ đểtránh lệchdanh tính.
- Lượt live06 đầu bắt được giới hạn của **fixture oracle**: `check_plant` chỉ thấy last_diagnosis và lấy latest.time làmgiờ quan sát, không biết bệnh trước đó hoặc chẩn đoán xảyra sau telemetry. Backend cap đúng§7.3, nhưng oracle đứng riêng dự đoánfalse. Giữ schema và oraclefixture nguyên; live06 cung cấp thời gian thật cùng diagnosis đã xácnhận cho `health_oracle`, rồi so đầy đủscore/state/components/cap. Log lỗi banđầu ở`integration06-fixture-oracle-context.txt`. Helper hồi quy04 đọc lịch sử cóthật (tối đa100records) để kiểm ngữ cảnh; không bỏ kiểm công thức để qua test.
- ProbeHTTP banđầu có403 ở một số nguồnUMN/UMass/USU. Đã thay bằng NCState/UMaryland/UC/UConn/UFIFAS; KB cuối12URL đều200. `kb-initial-probe.json` là lịch sử, khôngnhầm với`kb-sources.json`cuối.
- Chẩn đoán test được giữ trong DBv2/volumeimages, gồmrecords của lượt thử trước. Không xóa DB/volume để làmtest sạch; test06 dùngplant01 synthetic, hạonlinefalse trongfinally. Simulatorplant02 được khởi động lại. Không cóESP32thật; không sửdụng model để điều khiển bơm. Không tácđộng stackngoàiv2.
- Build/compose logs chỉ trim trailing whitespace đểgitdiffcheck sạch; không sửa thôngbáo/kếtquả. Selective staging và scan theo giá trịsecretlocal đạt, không insecret.

## 5. CONTRACT CHANGE

**Không có.** Nhãn/thứ tự/preprocess/REST/WS/DB và ADR003 giữ nguyên. Giới hạn ảnh vận hành:≤8192/cạnh,≤20triệu pixel,tỉ lệ≤32:1; PNG/JPEG được kiểm cả MIME và nội dung. Rate6/phút/cây, historylimit1–100 là lựa chọn triển khai06 trong phạmvi lỗi429/limit đã có.

## 6. Giới hạn bắt buộc N1/N2

ModelA đạtPV98.9518% nhưng chỉ **24/68PlantDoc=35.2941%**. Vớiconfidence≥0.6 có21ảnhđượcnhận, chỉ10đúng (**47.62%**). `threshold.target_met=false`, ngưỡng0.6 làfallback chưa được xácnhận; không có ngưỡng đạt85% trên≥10mẫu. Không sửa cờ/ngưỡng/metrics hoặc giả accuracy để nghiệmthu.

PlantDoc chỉ68ảnh, thiếunhãn, macroF1 tínhnhãn cósupport; test đã dùng chọnA/ngưỡng nên cóselectionbias. Confidence chưacalibration; chưa cófield/Honoraccuracy. Parity/HTTP/testPASS chỉchứngminh triểnkhai đúngartifact, **không chứngnhận model đủtin cậy thựcđịa**. Modelcard/metadata05 nguyênvẹn; không tựretrain, không dùng kếtquả để tựđộng dùng thuốc. KB là tri thức tĩnh theo nhãn, không thay xácnhận bệnh ngoài thực tế.

## 7. Điểm nối Phase07/09 và phần còn chờ

- UI cần hiểnthị kếtquả là gợiý, giữ cảnhbáo chấtlượng model nói trên. Khiuncertain, yêucầu chụp lại và không hiểnthịadvice. Gợiý ảnhmộtlá rõnét, cạnhngắn≥448px, JPEGquality85; xửlý401/400/413/415/429/502 và timeout, historylimit tốiđa100.
- Không càiUnity/SDK/importasset/điềukhiểnHonor trong06. Tiếp tục Unity6000.6/URP17.6/EasyAR4003.2/Honor/V3 khi đếnđúngtask; không mở07 ởphiênnày.
- Không cóblocker môi trường phầnmềm06. **Chờ reviewer mới theo90-review.md**; không có kếtluậnPASS doimplementer. Hardware03 vẫnDEFERRED; người dùng sẽbáo khi cóESP32, không yêu cầu cắm lại.
- Đã dừng mọi test/inference/probe củaTask06 sau bàn giao; giữ4servicev2healthy vàsimulator đểreviewer sởhữu sharedstate. Các file quảnlý/review dirty giữ nguyên, khôngđưa vào commit06.
