# Upgrade01 local — hoàn tất, không tích hợp ứng viên

Ngày18/10/2026, pipeline hoàn tất13:40:29 giờAsia/Bangkok, khoảng28phút từ
khởi chạy thành công. Hai recipe định trước đều early-stop ởepoch7. Không còn
process training/lock. Không train lại hoặc chọn lại checkpoint sau test.

**Quyết định: QUALITY REJECTED — giữ release hiện tại.** Pipeline/artifact hợp
lệ không đồng nghĩa đạt chất lượng sản phẩm. Chưa có review độc lập chất lượng;
không chạy probe server/Unity vì gate chất lượng đã không đạt.

| Tập cố định | Baseline | Upgrade01 mix_balanced | Macro-F1 trước → sau |
|---|---:|---:|---:|
| PlantVillage1431ảnh |1416đúng,98,9518%|1313đúng,91,7540%|0,98340 →0,83922|
| PlantDoc68ảnh |24đúng,35,2941%|36đúng,52,9412%|0,24012 →0,52233|

PV giảm7,1978điểm phần trăm, vượt giới hạn1điểm đặt trước. Recall early-blight
trênPV giảm33/37 xuống10/37; spider-mites giảm57/61 xuống43/61. Cải thiệnPD
không đồng đều: early-blight giảm6/9 xuống4/9, late-blight7/10 xuống5/10.
PD nhỏ và thiếu2lớp; khoảngWilson95 của accuracy ứng viên41,24–64,33%.
Test cũ đã được dùng chọn model05, không phải bộ blind field mới.

## Validation/calibration đã khóa trước test

| Recipe | Epoch được chọn theo PD-select | PD-select macro-F1 | PV-val macro-F1 |
|---|---:|---:|---:|
|mix_natural|3|0,56009|0,87547|
|mix_balanced|3|0,61122|0,82152|

Cả checkpoint đã chọn đều không đạtPV-val floor0,9457544946693446. Theo protocol,
vẫn export ứng viên để xem xét nhưng pv_validation_guard_passed=false. Không
được lấy checkpoint khác từhistory/latest sau khi đã xemtest để cứu kết quả.

Temperature1,25 được fit duy nhất trênPD-cal92ảnh; threshold0,6 là fallback,
target_met=false. Calibration không đạt accuracy85% cùngsupport/coverage tối
thiểu đã đặt. TrênPDtest, threshold giữ17/68ảnh,15đúng=88,24%, coverage25%,
Wilson95 khoảng65,66–96,71%; không gọi đó là accuracy toàn bộ hoặc bằng chứng
đã đạt calibration. CAL NLL1,46691→1,46023, ECE10 0,10012→0,10730.

## Artifact và kiểm lại

- ZIP93file, SHA256 `5bf8745134308dc84659fb79cccd56c867ff68230bd073de1cd9028be96429f5`.
- ONNX SHA256 `1242b9d6b2ce145408bf9c527803d41aa994ffcc74e92bb20f1b6957a2270749`.
- Notebook/source572d6bb9925ed783 giữ nguyên. Runtime WindowsPython3.12.7,
  Torch2.7.1cu118/vision0.22.1cu118, RTX3050Laptop4GiB; quyềnlocal mới ghi
  local_execution.json, không giả runtimeColab.
- Pipeline thực đã exportONNX17/dynamicbatch, parity200ảnh thật:200/200argmax,
  maxsoftmaxerror1,66893e-6. CPUORT100runs/10warmup:median6,96ms/p957,55ms,
  1thread/batch1, chưa gồmdecode/network. Đây là evidence pipeline, không gọi
  là reviewer đã infer/benchmark lại độc lập.
- audit_local_result.py chạy riêng stdlib, kiểm CRC/93fileZIP khớp output,
  source/env/policy/metadata/baselinehash/splits/testfrozen/groupdisjoint,
  identity/SHA2bestcheckpoints, locktrướctest, recomputeaccuracy/F1/perclass,
  softmax/coverage, fittemperature/thresholdCAL-only,20sampleSHA. KhôngMLimport,
  inference hoặc training thêm. Evidence: evidence/local-result-audit.json.
- Release baseline thực vẫn SHAe2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2.
  Không thay config/threshold/service/backend/Unity hoặc stage/commit.

Kết quả gốc ở
outputs/local/runtime/sg-ml-upgrade01-572d6bb9925ed783/outputs/.
ZIP nằm cùng cấp thư mụcoutputs của runtime đó; không córaw/cache/latest.pt.

## Hướng tiếp theo để review, chưa thực thi

Lịch sửvalidation cho thấy điểmPD-select cao nhất xuất hiện ởheadwarmup trong
cả2recipe, trong khiPV-val hồi phục vềcuối fine-tune. Đây là quan sátvalidation,
chưa chứng minh một recipe mới sẽtốt hơn. Ởlượt mới nên định trước cách ápPVguard
ngay khi chọn checkpoint/earlystop, đánh giá cách giữ kiến thứcPV và khởi tạo từ
baseline; phải tách khỏi thí nghiệm này và review trước khi train. Không âm thầm
đổi warmup/patience/LR/sampler/checkpoint hoặcthreshold trongupgrade01.

Sau khi đã xemtest này, mọi thí nghiệm tiếp tục trêncùngtest phải ghi rõ là
benchmark phát triển, không dùng làmtestblind hoặc bằng chứng tổng quát hóa.
Muốn chứng minh cải thiện thực địa cầnholdout mới cónguồn/nhãn đángtin, tránh
trùng trước khi khóa, và review độc lập. Chưa có nguồn ảnh mới đã kiểm nên chưa
tự download/label/train lượt khác hoặc tích hợp model chưa đạt.
