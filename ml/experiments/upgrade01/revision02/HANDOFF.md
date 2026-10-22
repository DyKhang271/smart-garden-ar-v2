# Revision02 — CODE READY, chưa được chạy model

Ngày19/10/2026. Tiếp tục đúng selection.py đang có sau lượt usage-limit ngắt.
Đã hoàn thiện source/protocol và **32 pure stdlib tests PASS**. Không MLimport,
smokeCPUmodel, GPU/fulltrain, inference hoặc benchmark. Không accuracy mới.
Task09 vẫn giữ tài nguyên; chưa có grant phối hợp, chưa tạo lịchtrain/runner.
User đã cho báo quản lý và quản lý yêu cầu code-only theo
docs/reviews/ML-UPGRADE-01-local-review.md.

Source-id revision02:
`580e274a3eff93db591374b0360089ac707733565ee2809228d7f78ce2d84b82`.
Xem source_manifest.json, runtime_sources.json, pure-checks.log vàcode-ready.json.
Không stage/commit; mọiwrites ởrevision02, không thaynguồn/run/ZIPupgrade01,
baseline/release/threshold/backend/Unity/infra/contract/quảnlý.

## Đã sửa

- selection.py: head khôngeligible; fine resetbest/bad mộtlần, khôngresetlại
  khiresumefine. Best chỉkhiPV-val≥floorcũ; strict tuplePD-select/PV-val,
  exacttie giữcũ+bad. Từeligibleđầu, failguard/khôngcảithiệnđềuđếmbad; chưa
  eligiblekhôngearlystop, đếnfine12thìNO_ELIGIBLE_CANDIDATE.
- runtime.py: identity thêmprotocol; validation mỗi epoch chỉPD-select/PV-val,
  checkpointselection từstate machine. Resume fullmodel/optimizer/scheduler/
  scaler/RNG/Python+NumPy+TorchCPU/CUDA dưới dạngstdlib códigest; historyreplay
  ràngbuộcstage/epoch/besttuple/epoch/SHA/bad với mọi transition đãcommit.
- Best/resume content-addressed vàlatest.json atomiccommit bảo vệepochtrước
  khiinterruption; khôngghiđècheckpointbest đangđượcoldresume thamchiếu.
  HistoryJSONđượcdựng từfullcheckpoint sauresume, khôngtrusthistoryfile đi trước.
  Oldresumefile chỉxóa saupointercommit; chỉfileownđãkiểmSHA, khôngrecursive.
- Noeligible dừngtrướccal/test/export. Completedread-onlyskip xácminhidentity/
  bestbytes. Lock/teststamp chặnnewtrain, teststampthiếulock chặnreselection.
  Lock chỉchọn1eligible bằngVAL, calibrationPD-calonly vàgiữnguyêngrid/target;
  lockreuse kiểmsource/policy/splits/protocol/completes/bestSHA/callogits/SHA,
  khôngfitlại. Khôngtựsửa lock khicrash giữa2file, failclosed.
- compose.py: chỉđọc4sourcev1 vàghép/compileAST, khôngexecheavycells. Các
  data/protocolcell nguyênbyte; transform/modelinit/metric/inferhelpers
  nguyênAST. Policycopy2KB nguyênbyte, khôngcopyraw/cache/checkpoint/metadata
  lớn. Evaluation thêmresource/lock/eligibilitygate vànhãnbenchmark cũ.
- Resource interlock yêu cầu grant source-bound từmanager vàphốihợpngoài
  runtime. Không dùngRAM/VRAMfree mộtlần đểtự cấpquyền cạnh09.

## Kiểm chứng đã chạy

```text
python -B ml/experiments/upgrade01/revision02/compose.py
# CODE_ONLY_NOT_TRAIN_APPROVED; compile4sourcecells; no ML execution
python -B ml/experiments/upgrade01/revision02/tests_pure.py
# 32 tests OK; thời gian ởpure-checks.log
python -B ml/experiments/upgrade01/revision02/write_ready.py
# kiểmmanifest/runtimehash/log/policy/frozenparent; ghi code-ready.json
```

Tests chặn importsTorch/vision/NumPy/ORT/ONNX/PIL/matplotlib/sklearn/imagehash;
warmupcao/fineeligiblethấphơn vẫnchọnfine, guardboundary/exacttie/lexicographic,
failguardpatience/noeligiblemaxfine, head→fine/fineresume, mutationbest/SHA/
epoch/stage/patience/RNG/optimizer/scheduler/history/fullidentity; I/Ointerruption
trướcpointercommit/giữoldbest, pathescape/corruptbytes, complete/noeligible/
lock/source/policymismatch, cal-only/reuseno-refit, PythonRNGcapture/restore
vớistdlibframeworkstubs. Metadataaudit cho splitidentities giốngv1
PV6673/1430/1431, PD460/92/92/test68. Khôngđọcảnh hoặcmodelweights đểinfer.

Đây không phải PyTorch serialization/AMP/CUDA/optimizerresume smoke thực:
tensor/model/loader/optimizer trongtrainloop mới chưathựcthi. Purestubs kiểm
logic/contract, khôngchứngminh deterministic weights ngangrununinterrupted.
Resourcegrant thủtục khôngphải securityboundary. Code-only không có notebook/
driverchạytoànpipeline; cần integrationdriver saucodereview khiđượctrảowner.
Source4cells dùngnative namespace nhưcũ, OUT/SOURCE_ID mới trongrevision02.
NoEligibleCandidate phải đượcorchestrator coilà stop-at-validation hợp lệ,
khôngchạycellcal/test/zipfallback. Chưakiểmmấtđiện thật hoặcI/O trênDrive.

## Gate tiếp theo

Manager review nguồn/protocol/tests này, sauđó phối hợp09 trảquyềntrước khi
smoke smallmodel/train/resume quahead→fine/fineinterruption/ONNX theoDoD.
Khôngtựfulltrain/MLsmoke tronglượthiệntại. Khi đãduyệt mới hoànthiệndriver/
notebook tươngứng vàtrainthật, giữidentity/splits/recipe/LR/seed/calguards.

Test05 cũ chỉdevelopment/regression, khôngblindfield, khôngtuneconfig theo
test. GiữN1/N2 vàqualitygatePVdrop≤1điểm/perclass/coverage/calibration/
parity200/latency100/APIcompatibility vàreviewđộclập trướcđềxuấtrelease.
Lượt01 vẫnQUALITY REJECTED, khônglấylatest/bestcũđitestlại.
