# Handoff — Phase05: notebook Colab đã chuẩn bị, chờ train thật

- Ngày: 16/10/2026. Đã tiếp tục theo yêu cầu người dùng sau mốc0375400.
- **Trạng thái: 🟨 mã nguồn/notebook sẵn sàng giao; CHƯA hoàn thành hoặc review PASS Phase05.** Không mở06.
- Implementation R6: `877206c`. Snapshot notebook/handoff: commit chứa bản mới nhất của file này (`git log -1 -- docs/handoffs/PHASE-05.md`). Quản lý giữ AGENTS/TASKS/task-threads/docs/reviews; không stage các file đó.

## 1. Kết quả có thể sử dụng

`ml/notebooks/train_colab.ipynb` tự chứa25source files và contract trong ZIP nhúng, SHA256, newlineLF; upload đúng một file lên Colab, chọn GPU, Run all. Không cần upload repo/dataset hoặc token. `ml/README.md` có hướng dẫn; `ml/DATASETS.md` ghi nguồn/license/caveat.

Notebook gọi shell cài venv riêng, tải raw pinned, dedup/split, trainA/B/A-repeat, evalPV/PlantDoc, chọn best/threshold, exportONNX17/parity200ảnh/CPU100runs, ZIP kết quả. Không tự dùng tài khoản hoặc publish. Tùy chọn SAVE_TO_DRIVE=False mặc định; True cần người dùng cấp quyềnDrive trongColab. Drive lưu artifacts/checkpoints theo hashsource; raw/cache ở VM. Không có Drive thì checkpoint mất nếu VM bị xóa.

**Chưa chạy notebook trên Colab thật và chưa train đầy đủ trên laptop.** Người dùng chủ động muốn mang lên Colab. Không coi laptop thiếuGPU: cóRTX3050Laptop4GB; không dùng ESP32 deferred để miễnDoD05.

## 2. Dữ liệu thật đã kiểm

-18160PVcolor +746PlantDoc cà chua, archive/revision/blob/SHA trongprovenance vàmanifest. Không lấymodel/metrics/log bản cũ.
-FilePlantDoc dùngSHA256 toàn bộupstream path làm basename, giữ train/test vàfolderclass; manifest source→local/GitblobSHA1/fileSHA256. Không skip ảnh khó tải. Cachehỏng được tải lại, hash sai sauretry làm dừng.
-pHash64 Hamming≤4 toàn cục TRƯỚC split; gộp cùngPVleaf_id, quarantine xung đột nhãn. Đã sửa chuẩn hóa tênleaf theo loaderupstream (lowercase/bỏUUID/copy/extension). Bản trước đếm0mapped là lỗi triển khai, không dùng sốcũ để nghiệm thu. Bản mới11411/18160ảnhPV cómetadata leaf; ảnh chưa cómetadata chỉ bảo vệ bằngpHash.
-Sau lọc giữ10246ảnh: PVtrain6673/val1430/test1431; PlantDoctrain644/test68; field0. Loại8660ảnh; ảnhhỏng0. PlantDoc giữ membership splitgốc sau dedup. Các lớp thiếu support không tính mẫu sốmacro-F1; dự đoán sang lớp đó vẫn là lỗi.
-Kiểm độc lập bằngNumPy bitwise_count trên MỌI cặp khácsplit: khoảngcáchpHash nhỏnhất6 (>4), khôngleaf_id chung; kiểm lại746SHA/blob/pathmembership. `ml/artifacts/data_verification.json`.
-`data_audit.json`, `data_stats.md`, `provenance.json`, `plantdoc_files.json` commit; raw/download/splits/removed ởml/data gitignored.

## 3. Kiểm chứng đã chạy

```powershell
python ml/build_colab.py
ml/.venv/Scripts/python -m pytest ml/tests -q
#20passed,1warning ONNX legacy exporter;13s (logcuối12.81s)
ml/.venv/Scripts/python -m ruff check ml
#All checks passed
& 'C:/Program Files/Git/usr/bin/bash.exe' -n ml/run_all.sh
#exit0; chỉ syntax, KHÔNG chạy shell install/trainLinux
ml/.venv/Scripts/python -u ml/smoke_pipeline.py
#SMOKE_PASSED_NOT_RELEASE; randomweights +260ảnhsynthetic, workspace ml/data/synthetic-smoke-yyvwm5y9
#head3+fine2 trên20ảnhtrain. Ngắt sauepoch2 và4 rồiresume: modeltensors giống100% lần khôngngắt.
#completed-resume skip, eval2split,export/sample20/parity200synthetic/CPU100runs/package chạy được trongworkspace riêng.
ml/.venv/Scripts/python -m pytest ml/data/portable-check-final/ml/tests -q
#19passed,1skipped,1warning,16.10s; skip testcontainer-notebook vì ZIPsource không nhúng notebook vào chínhnó.
```

Smoke dùngrandomweights thayImageNet CHỈ bằngmonkeypatch trongsubprocess thử. Toàn bộPNG/model/sample/ZIPsynthetic nằmml/data, KHÔNG đưa vàoartifacts/release thật. `ml/artifacts/smoke.json` vàlog ghi rõSMOKE_ONLY, không xem0.1accuracy tronglog là kết quảML. Exportkiểmsynthetic softmaxdiff7.45e-9/argmax200/200 chỉ chứngminh đườngcode, KHÔNG thay releaseparity200ảnhthật.

Smoke chạysnapshot trước các chỉnhwrapper/sourceallowlist cuối (timestampZIP cốđịnh, bảnđồ nhãn đủ, thôngbáodownload và bảo vệZIPcũ). Train/resume/eval/export không đổi sau smoke. Portabletests cuối kiểm chínhallowlist/sourcehash hiện tại, gồmhai labelmaps.

Logs mới `ml/artifacts/logs/colab-ready-*.txt`; logs local-* cũ giữlịch sử, không thay logcuối. Notebook JSON/cellcompile/extract/sourcehash/shellLF kiểmđược; `colab_notebook_check.json` ghi SHA256file vàpayload. File68KB, SHA256 `3d90d3b988be737fa1caf8c8ae61b942af7301332d1af56abd47dd6b403bcd35`.

## 4. DoD05 và việc còn chờ

|DoD|Trạng thái|
|---|---|
|A/Btrain thật +metricPVtest/PlantDoctest|CHƯA CHẠY; người dùng chạyColab|
|Confusion/coveragePNG thật|CHƯA CÓ; chỉsmoke riêng cóPNGsynthetic|
|Repeat cùngseed ≤1điểm% metric thật|CHƯA CÓ; syntheticresume đã kiểm|
|ONNX17/dynamic/input/logits/parity200ảnhthật|CHƯA CÓ; exportlogic smoke đã kiểm|
|Release ONNX/SHA/labels/preprocess/card/20sample thật|CHƯA PHÁT HÀNH; LFS cósẵn patterns, khôngpush/public|
|CPUlatency100runs của modelthật|CHƯA CÓ; code timing smoke đã kiểm|
|Threshold/model_version/domainshift thật|CHƯA CHỌN; chờevalColab, không bịa số|

Bước người dùng: uploadnotebook →chọnGPU(T4/L4/GPUđược cấp)→Runall→tải `smart-garden-ml-results.zip`→gửi vềchat05. Không cầnđiệnthoại/ESP32 lúc này. Colab phải cóPython3.10–3.13 choPyTorch2.7.1; nếu runtime mới hơn, dùng phiênbảnruntime phùhợp. Notebook không tự nâng/hạkernel.

Tái chạy cùngsource/config/splits: checkpointcuốiepoch; completedrun kiểmconfig+hashsplits+hashbestweights. Không dùngcheckpointngoài do torch.load(weights_only=False) chỉ dànhartifacttựtạo. Nếu pipeline lỗi, giữlog/ZIPfailed và gửi về, không tuyênbốtrainxong.

## 5. Sửa sau review R6

|ID|Trạng tháiimplementation|Commit/evidence|
|---|---|---|
|R6MAJOR|FIXED, CHỜREVIEWER đóngfinding|`877206c` +safe basename/manifest đã cócheckpoint07065cb; táihiệnOSError22 ởlocal-plantdoc-download.txt; regressionquery/kýtựcấm/reserved/collision/membership/cache +download746đủ/hashes; reviewfile giữOPEN|

Cần reviewer chạy90-review.md trước nghiệmthu. Đã dừng tests/sharedstate, không cófulltrainbackground. KhôngchạmDocker/Unity/firmware/06/assetV3/bảncũ, khôngreset/stagefilequảnlý.

## 6. CONTRACT CHANGE và giới hạn

Không có. Giữ10nhãn đúngthứtự vàpreprocess256→224RGB/ImageNet/NCHW. Chọnbest theoPlantDoc-test vàthreshold85%trên≥10ảnh theo prompt; cóselectionbias, ghi rõ trongcard. Khôngđạt85% thìfallback0.6 với target_met=false, khôngclaim antoàn/đạt85%. Khôngfieldtựchụp, khôngaccuracyHonor.

Benchmarklaptop cũ trước dedup: A81.56s/B140.84s epoch12712ảnh, batch24workers0,40steps/warmup. Ướctính1.5–2.5giờ lúc trước là trước khi gộpleafđúng; splitmới train6673 nên ítảnhhơn, chưa đo lạithermal hoặcColab và khôngcamkết thời gianGPUđượccấp. Khôngchạybenchmarklại để tiếtkiệm việc khôngcần thiết.
