# ML upgrade01 — local train hoàn tất, QUALITY REJECTED

**Cập nhật18/10/2026 lúc13:40giờAsia/Bangkok:** chạy local theo quyền mới của
user đã hoàn tất cả2recipe, selection/calibration/lock/test/ONNX/ZIP. Kết luận
QUALITY REJECTED, không tích hợp: PDtest24/68→36/68 nhưngPVtest1416/1431→1313/1431,
PVguardvalidationfalse vàcalibrationtargetfalse. Giữ baseline/service/config.
Chi tiết RESULTS-LOCAL.md, evidence/local-result-audit.json; ZIP93fileSHA
5bf8745134308dc84659fb79cccd56c867ff68230bd073de1cd9028be96429f5.
Stdlibaudit đã kiểmsource/env/splits/lock/ZIP/checkpointSHA và recompute metrics;
không phải review độc lập chất lượng. Không train/select/tune thêm sau test.
Các phần chuẩn bị/chờColab bên dưới là lịch sử, không phải trạng thái hiện tại.

Ngày18/10/2026. Quyền mới: cải thiện ML bằng dữ liệu công khai trong khi08 tiếp tục build. **Đã chuẩn bị notebook reviewable; chưa train/eval candidate, chưa nghiệm thu accuracy, chưa xin người dùng Run all.** Không mởtask mới hoặc chuyển release.

## Phạm vi và mốc bàn giao

- Chỉ sửa `ml/experiments/upgrade01/`. Không stage/commit/Gitoperation; không sửa AGENTS/TASKS/task-threads/reviews, canonical05/notebook05/configA-B/release/backend/Unity/infra/contracts. Không chạy GPU/inference/fulltrain local, không probe Docker/service/ADB/Unity/network cục bộ.08 giữ sharedresources vàGit.
- Notebook `train_upgrade01_native.ipynb`, source-id `572d6bb9925ed7835670484b39971625ebee9f265b69b07fdfe9be292741e4ec`. Notebook/working-file SHA256 vàkíchthước: `evidence/review_ready.json`; không có commitSHA mới vì cấm commit cạnh08.
- Source: protocol.py(stdlib), data.py(download/hash/read-only cache), model.py(train/val/resume/lock), evaluate_candidate.py(calibratedONNX/tests/plots), policy.json, build_notebook.py. README/PROVENANCE được nhúng vàhash. Metadatazlib1.14MB/notebook~1.65MB chỉ metadata, không sao chép ảnh/archive/weights/checkpoint lớn.
- Baseline bất biến: `mnv3l-v1-20261016`, SHAe2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2. Builder đọc sidecarSHA vàbaseline CSV/predictions, khônginfer/hash lại toànmodel trong lúc08build.

## Protocol thực nghiệm đã định trước

Hai candidate từ ImageNetMobileNetV3Large, giữ10labels/preprocess224/NCHW/ONNXN10opset17. Cùng ảnh/augmentation vừa phải/LRbackbone3e-5,headfine3e-4,head3+fine12,AdamW/cosine/smoothing.1/AMP/seed42/workers0. Chỉ khác naturalshuffle và sampler50/50domain+sqrtclass+expectedrepeatcap20. Không tuyên bốrecipe chắcchắn tăngaccuracy.

BaselineA/B không họcPDtrain, earlystopPV-val. Upgrade dùngPVtrain6673 +PDtrain460, earlystopmacroF1 **PD-select92**; PV-val1430 làmguard. PD-cal92 giữ riêng để fittemperature/grid/ngưỡng. PDtest68/PVtest1431 giữ nguyên path/SHA/label. Toàn bộSHA/pHash≤4/PVleafgroups đượcgộp trước split mới; nhãnxungđộtquarantine, testkhôngbịlọc; metadataauditcho thấy0remove mới (vì dataset05 đãdedup).

Spider-mitesPD2ảnh train-only, khôngcóPDvalidation/cal; PDtargetspot0. PDgroup làduplicatecomponent, không có physicalsubject/farm-ID, khôngclaim subjectdisjoint thực địa. Chưa có ảnhfieldusernhãnxácnhận, không tạo nhãn hoặcblindtest giả. Nhãn nguồn/đườngdẫnmap được kiểm, chưa có expertreview từngảnh. Khôngtự sửa nhãn đểđẹp số.

Candidate/checkpoint chỉ chọn từVAL: PD-selectF1, guardPVvalF1 drop≤.03. Nếu cả2candidate failguard vẫn exportcandidate cóflagfalse đểreview, **không đượcpromote**. Temperature/ngưỡng chỉPD-cal, khôngtest. Target85%acceptedaccuracy trên≥10ảnh và≥20%coverage, khôngđạtgiữfallback0.6/target_met=false. Wilson95/NLL/Brier/ECE ghi rõcalnhỏ.

`locked_selection.json`/SHA tạo mộtlần trước test; xácminhidentity/checkpoint trướclock vàchecksum khireuse. Không trainnew khi đãlock, khôngfitcalagain khireuse. Source/config/split/weightthayđổi sẽfail. Test05 đãdùngchọnA/threshold nên vẫnselectionbias, khônggọi làtestđộclập mới; khôngtiếptụctune theo testlần này.

## Native cell/runtime và artifact

- Notebook chứa codecell hiển thị trực tiếp, khôngvenv/.pyrunner/pytesttrongtrain, khôngexecsource. SetupépMPLBACKENDAgg trướcframeworkimports. Giữtorch/torchvision/NumPy/Pillowkernel; chỉpipgóithiếu; actualversions ghi mỗi candidate. CầnGPUColab, không chạyCPUfulltrain local.
- Tái sử dụng cache/raw từnotebook05 ởsameVM theoSHA, **chỉđọc** cache ngoài; chỉảnhthiếu mới tải vào cache riêng. FreshVMcầnPVarchivepinned2.2GB mộtlần+ảnhPDthiếu, khôngnguồnmới/account/trảphí. KhôngcopyrawlênDrive hoặcGit.
- SAVE_TO_DRIVE=Falsedefault, True cầnusercấpquyền; `MyDrive/SmartGardenAR/ml-upgrade01/<source-id>/outputs`. Latestcheckpoint ởVM/Drive, weightsbestđi kèm ZIPcandidate. Completedrun kiểmidentity/source/splits/SHA; dởresumeoptimizer/scheduler/scaler/RNGcuốiepoch. Khôngloadcheckpointkhôngrõnguồn.
- Temperature nhúng vào logitsONNX trướcsoftmax, không đổiAPI. Kiểmshape/dynamicbatch/input/logits/opset17,200ảnhtestthậtSHA/argmax100%/softmax<1e-4 vàCPU100runs chỉsẽchạytrênColab.20samples+pred/hash,card,source/env/splits/lock,perclass/confusion/errors/coverage/calibration,comparison baseline trênđúngảnh đi vào `smart-garden-ml-upgrade01-<id>-candidate.zip`.
- Baselinecomparison dùngcachedpredictionsA05 đãreview, khônggiả đãinfer baseline mới trênColab. BảngtestnêuPVregression/perclass, khôngchỉaccuracytổng. `auto_promote=false`, numericalgates chỉtài liệu, khôngghi release/service/threshold đangphụcvụ.

## Kiểm chứng local nhẹ đã chạy

```text
python -B ml/experiments/upgrade01/build_notebook.py
# REVIEW_ONLY; build/compile tất cả codecells; metadata/source/contract bundled
python -B ml/experiments/upgrade01/tests_pure.py
# 18 tests OK (xem thời gian/logcuối trong evidence)
python -B ml/experiments/upgrade01/review_ready.py
# WORKING_FILES_READY_FOR_MANAGER_REVIEW_NOT_USER_RUN_APPROVAL
```

Chỉ stdlib, khôngimporttorch/NumPy/ORT; testcóassert điều đó. Kiểm BKTree với brute force, seed/disjointgroups/testfrozen/quarantine/rareclasses/support, sampler50/50+expectedcap, temperaturestable/argmaxinvariant, ngưỡngkhôngcherrypick1ảnh, UTF8mọi textI/O, compile/AST/metadata source/literalshash/10labels/preprocess. Chạy actual lock/resumegate function bằngnamespacefake/stdlibrarystubs, khôngtạo modeltensor: chọn bằngval/cal-only, reusekhôngfitlại, mutationchecksum bịchặn, completedweight/source mismatchfail, lockchặnnewtrain. Đây là **SMOKE_NOT_RELEASE**, không chứngminhGPU/PyTorch/ONNXruntime đãchạy.

Lỗi trước sửa được giữtronglịchsửlượttool: 14testsfailed1 ở tests_pure.py148do cp1252 đọcmodel.py. ĐãsửaUTF8toànbộI/O. Khi mởrộngtests có2lỗiharness: stubthiếusave_predictions, vàtestgrepnhầm chữ“pytest” trongREADME nhúng. ĐãthaybằngASTexecutioncheck vàstubexplicit. Khôngsửaoutcome model giả đểqua test; chưacómetrics thật.

Evidence `metadata_partitions.json` xácnhậnsplits460/92/92 vàfrozenPV1431/PD68; `pure-checks.txt`, `review_ready.json` ghiSHAworkingfiles/notebook/manifest/hash vàgiớihạn runtime. Khôngsinhaccuracy/ONNX/PNG/chạy thưviệnML ởlocal. Không lập báo cáo/PPT.

## Bước tiếp theo

### Cập nhật quyền mới18/10/2026 — local train đang chạy

Notebook source572d6bb9925ed783 đã được manager review CODE/NOTEBOOK PASS WITH
NOTES tại docs/reviews/ML-UPGRADE-01-review.md. Sau đó user yêu cầu agent tự
thực hiện toàn bộ, rồi nói rõ **“chạy trên máy luôn đi”**. Quyền mới thay lựa
chọn Colab-only ở các đoạn chuẩn bị bên trên; không cần hỏi lại.

Đã tạo adapter run_local.py thực thi nguyên13codecells notebook, chỉ cấp
đường dẫn local và nguồn raw cũ chỉ đọc; notebook/policy/source-id giữ nguyên.
Xem LOCAL-RUN.md. Chờ Unity kết thúc trước khi bắt đầu; GPU RTX3050Laptop4GiB,
RAM trống5,94GiB, Torch2.7.1cu118/vision0.22.1cu118; CPU2threads/workers0,
CUDAallocator75%, processBelowNormal. Đã kiểm SHA/pHash10246ảnh và chia đúng
PV6673/1430/1431, PD460/92/92/test68. Không tải lại raw.

Process PID29188, execsession45624 bắt đầu train-mix_natural lúc06:13:05UTC.
Epoch1 hoàn tất73,20s, best.pt/latest.pt/history.json đã ghi. Đây là validation
trong lúc học, chưa test/quality acceptance. Pipeline tự chạy cả2candidate,
selection/calibration/lock rồi test/export/parity/ZIP riêng. Lỗi stdoutcp1252
ở lượt trước được sửa trongadapterUTF8, chưa có training ở lượt lỗi đó.

Trạng thái live: outputs/local/state.json và outputs/local/console.log;
checkpoints trong outputs/local/runtime/sg-ml-upgrade01-572d6bb9925ed783/outputs/.
Thông tin PID/epoch trên là snapshot lúc ghi handoff, cần đọcstate/log mới.
Chưa thay release/service/config/Unity; chưa stage/commit. Không chạy trùng
adapter. Sau kết quả vẫn cần review độc lập/compatibility trước tích hợp.

Quản lý review source/policy/nativecell/split/calibration/lock trước; chưacần userchạy. Nếuđượcduyệt mới gửi notebook này đểuserColabGPU→Runall→gửiZIPcandidate. Kết quả thậtmớiquyếtđịnh cócảithiệnmiềnthựctế haykhông. Chờ08trảsharedprobes ởlượtriêng trướckiểmserver/API vàreview-switchrelease. Giữbaseline rollback vàN1/N2 chođến cóbằngchứngmới; khôngtựclaim85–90% hoặcnghiệmthu ứngdụngfield.
