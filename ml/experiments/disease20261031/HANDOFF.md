# Bàn giao source ứng viên bệnh cà chua — 31/10/2026

## Cập nhật D-3 ngày02/11 — smoke thực chưa được chấp nhận

Root cấp grant thật cho verify-data+smoke sourcee604, fruitowner tạm trảUnity/GPU. Lượt runtime khoảng11:35–11:37UTC: existing10246ảnh SHA/pHash verified; officialConvNeXtTinyImageNetweights109MB được tải với cờ rõ; EXIF/API11ca maxinputerror0; checkpoint/reconstruct/RNG và ONNXdynamicbatch1/2 maxprobabilityerror3,203749656677246e-7 được thực thi. Không fulltrain/evaluate/test/release. Đã trảGPU ngay khi runtime kết thúc; root revoke grant và UI lấy lại tài nguyên.

**Overall smoke NOT ACCEPTED (D-3):** audit ZIP/pickletools thuần, khôngunpickle/importML, xác nhận optimizer.state trong checkpointđầu rỗng, scaler65536→32768, schedulerlast_epoch1/_step_count2; firstAMPupdate bịskip nhưng runtimecũ báo `optimizer_step=True`. Không sửa smoke.json/log/checkpoint cũ để biến PASS. Root đã kiểm độc lập cùngfinding. Audit `evidence/smoke-audit-e604-20261102.json`; failedrun `outputs/smoke-20261102-e604fe08` nguyên trạng.

Snapshot đủ14ownfiles e604 ở `evidence/source-snapshots/e604fe08`, tấtcảSHA khớp manifest gốc. Vì runtime.py đã bắt đầu sửa trước yêu cầu snapshot, riêng file đó được phục hồi bằng inverse của đúngD3patch rồi **bắt buộc hashkhớp** SHA `ce0ed0b1ef7bac608948a5bec3732b9c1aff2988cf7caa51000516260b95ea9a`; cácfilekhác copybyte nguyên. Phương pháp ghi trong archive-provenance.json; không giả gọi đó là bản đã copy trước edit.

Source D-3 thêm `optimizer_updates.py`: state-step AdamW trước/sau phân biệt applied/skip (không dựa returnNone), smoke retryAMPbackoff tựnhiên tốiđa8attempt, parameterdelta thật, counterresume và scheduler sauupdate. Bỏ boolean optimizer-success ghi cứng. Training ghi applied/skipped/scales vào history/audit; zero-updateepoch fail trước scheduler/VAL/selection, giữ cosine mộtlần/epoch khi cóupdate. Không đổi recipe/split/scoring/deps/labels/threshold.

**33/33 puretestsPASS**, có simulatedGradScalerskip/scale32768, actualcounterprogress/scheduler khôngadvancekhi0, epochpartialskip, counterresume/regression, bound8 vàsourceguardkhôngliteral-success. Đây chưa phải D3runtimePASS. Source-ready/fingerprint mới chờrootreview; chưa grant mới, không MLimport/probe/rerunsau khiUI lấyGPU. Các mụcD2/31Oct bên dưới là lịch sử; thành công phầnEXIF/ONNX của e604 không thay cổng actualoptimizerstep.

## Cập nhật D-2 ngày02/11/2026

Manager tìm thấy candidate Dataset chưa xử lý EXIForientation trong khi API dùng `ImageOps.exif_transpose(image).convert("RGB")`. Đã sửa riêng nhánh này: helper `preprocess_parity.py:oriented_rgb` transpose trước RGB; Dataset dùng chung đường decode cho cả augmentation train và inference eval. Verify-pHash vẫn rawRGB theo metadata cũ. Không đổi policy/recipe/scoring/deps/10nhãn/threshold hoặc model-server/release/oldruns/revision02.

Đã thêm **source** smokeparity11fixture tổng hợp (PNGsquare/wide/tall, JPEGEXIF1–8 có6/8), tensor thực Dataset so chính helperAPIdecode/preprocess lấy bằng AST và fingerprint; không import Engine/pydantic/servermodule. Chỉ chạy saugrant, maxinputerror≤1e-6; ghi `smoke/preprocess-fixtures/parity.json` vào smoke evidence. Không tính fixture tổng hợp là ảnh bệnh/trainset hay accuracy.

Kiểm thuần mới **27/27PASS**: thêm fake-object orderEXIF→RGB, ASTDataset cảtrain/eval dùnghelper, rawpHash khôngxoay, APIhelper thực/fingerprint khôngEngine/imports; compileall và khôngnạpPIL/Torch/NumPy/ORT. API/tensorparitythực **CHƯA CHẠY**; vẫn chờfruit/Unityowner trảtài nguyên và managergrant. Source-ready được tạo lại với identity mới; snapshotcbef/23tests trước giữ riêng trong evidence. Các đoạn31/10 bên dưới là lịch sử chuẩn bị, không giả smoke/modelPASS.

**SOURCE/PROTOCOL READY FOR INDEPENDENT REVIEW; chưa có grant model, chưa smoke/train/inference mới.** Theo yêu cầu làm rõ “model xịn” là nhận diện bệnh cà chua, chuẩn bị riêng trong `ml/experiments/disease20261031/`. Fruit-count/AR owner vẫn độc quyền Unity/build/GPU. Không chạy GPU probe, importTorch/NumPy/ORT/PIL, tải model/dataset, chạm dịch vụ hoặc sửa baseline/upgrade01/revision02.

## Nội dung đã làm

- `policy.json`, `PROTOCOL.md`, `SOURCES.md`:1recipeConvNeXtTinyImageNet, giữ10nhãn/preprocess256→224/threshold0,6; PV80/field20/cap12; VAL-savePVguard; CAL riêng; old68ảnh ghi development; blind/OOD thiếu chặn chất lượng. Nguồn primarypapers/torchvision/authorrepos đã kiểm; PlantWild/PlantSeg không autoenroll vì cần review quyền/taxonomy/lineage, không coi source con trùng ảnh là blind độc lập.
- `data.py`: metadata-only từ zlibCSV đã có; SHA/pHash64 Hamming≤4/origin dedup trướcsplit; conflictquarantine; capturegroup giữcùngfold cảkhinhiềunhãn/cây; frozenfold khôngbịlọcđẹp số. Manifestmới chỉfield/OOD với nhãn/quyền/groupreview; missingblind explicitfalse. Sampling80/20 và cap kỳvọng cócheckcapacity.
- `selection.py`: copy/adapt state machine revision02 đãreview, đổi version thínghiệm; headnevereligible, resetfine1lần, stricttuple/tiekeepold, failguardđếmpatience saueligible, noeligible stopVAL. Không sửa nguồn revision02.
- `protocol.py`:std lib metrics/supported-classF1/support/Wilson/NLL/Brier/ECE, CAL-only fixedthreshold, pairedPVclassregression, atomicI/O/content-addresscheckpoint/pointercheck/processlock/grantsource-action-expiry.
- `run_local.py`, `runtime.py`:CLI resource-aware/lazyframeworkimport, pinneddeps+fullpretrainedSHA boundidentity, actualimagehashverification saugrant, realoptimizer/AMP/RNG/checkpoint/ONNXsmoke source, training/interrupt/resume/end-epoch/historyreplay, immutablelock trướctest, pairedbaseline cho optionalblind, diagnosticcandidateexport/parity200/latency100, khôngauto-promote/copyrelease. Nguồn runtime mới **chưa kiểm API thật**.
- `requirements.txt` được hash trong source-id và versionthực Pillow/NumPy/ORT/ONNX/ImageHash/Torch/vision được kiểm/ghi vào verification+identity/environment, không tựpipupgrade. `.gitignore` giữ outputs/checkpoints/ONNX/temp ngoài sourcecommit.

## Kiểm thuần đã chạy

`python -X utf8 -B ml/experiments/disease20261031/tests_pure.py`: **23/23 PASS**, khoảng0,11s. Kiểm BKTvớibruteforce, group/capture/frozendata/conflicts/splitdeterminism, missingblind/PV-sampler cap, head/fine/PVguard/tie/patience/history/RNGidentity, fault-before-file vàfault-before-pointer giữcheckpointcũ, pointertamper/processlock, grant/action/expiry/requirementsfingerprint, CALtestrefusal/OODmissing vàpairedclassregression; compilemọisource và assert khôngheavyimports. Không gọi nhữngtestnày là modelaccuracy hoặc actualoptimizerresumePASS.

Metadata-only audit10246rows: train7133 (=PV6673+PD460), select92, cal92, PVval1430, PVtest1431, legacyPDtest68, quarantine0; không cóblind/OOD. Frozenpath/label/SHA được đối chiếu với inputCSV; chưa đọc raw. `evidence/metadata-audit.json` và `evidence/source-ready.json` ghi kết quả/hash. Source-id sau khi freeze docs/code/deps nằm trong source-ready; HANDOFF này không nằm trong fingerprint để cập nhật trạng thái không làm stalegrant.

Baseline hiện hành vẫn SHA `e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2`; chỉ đọc sidecar/metadata, không giả đã infer/hash lại toànmodel ở lượt source. BaselinePV1416/1431 vàPD24/68; upgrade01PD36/68 nhưngPV1313/1431 vẫn QUALITYREJECTED, không cứu bằngcheckpoint khác sautest. Tấtcả file lịch sử, ZIP và dirtyfilecũ giữ nguyên; khôngstage/commit/push/heartbeat/hardware/báocáo/PPT.

## Cổng tiếp theo, chưa thực hiện

Manager reviewsource/protocol/puretests trước. Sau fruit/Unity owner trả tài nguyên, cấpgrantboundsource-id/actions/expiry, rồi `verify-data→smoke`. Smoke phải chứng minh actualoptimizer+AMPstep, dựng lại model/optimizer/scaler/scheduler+4RNG, ONNXopset17dynamicbatch1/2 trước fulltrain. Nếu runtime/API fail, sửa source tạoidentity mới vàreview lại, không giảsmokePASS.

Sau smokePASS và review, có thể train1epoch đểđochiphíthực bằng `--max-epochs 1`, resume cùngrecipe đủbudget. Log28phút củaMobileNetupgrade01 không phải dựbáothời gian ConvNeXt. Thiếu eligible dừngVAL, khôngfallbackexport. Sau lock khôngsửa recipe/cal/ngưỡng khi thấytest. Thiếu blind/OOD/calibration thì candidate chỉ development, không modelqualityPASS. Muốn tíchhợp cần review chất lượng/PVperclass/coverage/calibration/OOD/blind/parity/latency/API riêng, giữbaseline cho đến lúc đó.
