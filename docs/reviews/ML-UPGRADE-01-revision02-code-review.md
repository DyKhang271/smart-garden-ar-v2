# Review revision02 — CODE PASS WITH NOTES, chưa cấp tài nguyên model

Reviewer Codex manager, ngày19/10/2026. Source-id `580e274a3eff93db591374b0360089ac707733565ee2809228d7f78ce2d84b82`, phạm vi `ml/experiments/upgrade01/revision02/`. Đầu vào: handoff/source/runtime/compose/selection/tests và protocol review `ML-UPGRADE-01-local-review.md`.

**Kết luận: CODE PASS WITH NOTES. Không phải model/accuracy PASS; chưa cấp quyền smoke/fulltrain.** Không có finding chặn chuẩn bị integration driver/smoke sau khi phối hợp tài nguyên. Snapshot đã review cần giữ để đối chiếu các bổ sung tiếp theo.

## Reviewer kiểm độc lập

- Tự đọc `selection.py`, `runtime.py`, `compose.py` và test contracts. Head không eligible; fine reset một lần; tuplePDselect/PVval strict; exacttie giữbest cũ và tăngbad; PVguard áp lúcsave; failguard saueligible đếmpatience; noeligible chạy hếtmaxfine rồi stopVAL. Resume/history replay đối chiếu epoch/stage/selection/SHA/bad/RNG; checkpoint content-addressed và latest pointer atomic, giữoldtarget nếu commitngắt.
- Tự chạy `python -B ml/experiments/upgrade01/revision02/tests_pure.py`: **32/32 PASS**, 5,446s; log riêng `docs/reviews/evidence/ML-UPGRADE-01/revision02-pure-independent.log`. Import hook chặn frameworksML. Test chỉ dùng stdlib/stubs/tempfiles; không gọi đây là model training/inference hay actualoptimizer serialization.
- Tự tính SHA của5ownsourcefiles,4runtimecells vàsource-id manifest: tất cả khớp. Frozenparent source/notebook, policy/split identities được tests đối chiếu; không copydataset hoặc sửabaseline.
- Gate runtime kiểm manager resourcecoordination trước train/cal/eval; lockreuse xác minhchecksum/source/protocol/splits/completes/weights/callogits; missinglock sau teststamp failclosed. Noeligible không chạycal/model/test/export. Thời điểmreusecomplete chỉskipread-only không làm train.

## Notes / cổng còn lại

1. Chưa driver/notebookthựcthi cho revision02. Khi bổ sung phải đặt OUT và SOURCE_ID mới đúngmanifest, nạp policy/splits nguyên bản, driver xử lý `NoEligibleCandidate` thành stopVAL hợp lệ và khôngchạy các cells phía sau. Không sửasource01 hoặc chọncheckpoint01sautest.
2. Chưa PyTorch/optimizer/scaler/CUDA/RNGserialization thật, AMP, stage-boundary weights/metrics tươngđươnguninterrupted, interruptionbefore/afterpointercommit. Các stubtests không thay thế các smoke này. Source codepass là điều kiện trước smoke, không phải bằng chứng runtimeđãđạt.
3.09 vẫn active và độcquyềnGPU/Unity/build/ADB/network/profiler. **Chưa có TRAINING_COORDINATION grant**. KhôngimportML/modelsmokeCPU/GPU/fulltrain/inference chỉ vìRAM/VRAMrảnh hoặc đơnthuần CODEPASS. Sau khi09trảowner, managerphốihợp grantsource-bound, reviewdriver/dry orchestration, rồi smoke nhỏ cónhãnSMOKE_NOT_RELEASE trước fulltrain.
4. Mọi sửa source/driver tạoidentitymanifest mới, ghi cụthể delta và reviewtrước runtime. Giữbaseline/release/API/threshold vàN1/N2. Test05/01 đãxem làdevelopment/regressionkhôngblindfield; khônghứaaccuracy85–90%.
5. Qualitygate cũ giữ nguyên: PVregression≤1điểm, perclass/coverage/calibration, parity200/latency100/APIcompatibility và reviewđộc lập trước release. Ứngviên01 vẫn QUALITY REJECTED; không retroactively chọnweights khác đểcứutest.

Không phát sinh sourcefindingcầnsửa ngay trong phạm vi code-only đãgiao. Manager sẽ tiếp tục cổng runtime khi trảtài nguyên; khôngstage/commit/merge/push hay thay implementationđểtựPASS.
