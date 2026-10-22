# Review ML upgrade01 local và protocol revision02

Ngày18/10/2026, reviewer Codex manager. User chat05 đã cho phép train local thay lựa chọn Colab trước đó; authorization được handoff rõ, không cần user chuyển ZIP.

## Quyết định chất lượng

**QUALITY REJECTED — không thay release.** Reviewer tự dùng stdlib kiểm93file ZIP/CRC/hash so với output, notebook SHA và4sourcecells/hash, baseline ONNX SHA, lock SHA/timestamp trước test; tự tính lại accuracy/macroF1 từ predictions của đúng1431PV và68PD ảnh. Evidence độc lập: `docs/reviews/evidence/ML-UPGRADE-01/local-independent-audit.json`. ZIP SHA `5bf8745134308dc84659fb79cccd56c867ff68230bd073de1cd9028be96429f5`.

| Bộ cố định | Baseline | Ứng viên | MacroF1 trước→sau |
|---|---|---|---|
| PV1431 |1416/1431=98,9518%|1313/1431=91,7540%|.983405→.839221 (10 lớp)|
| PD68 |24/68=35,2941%|36/68=52,9412%|.240120→.522328 (8 lớp có support)|

PV giảm7,1978 điểm, vượt cổng1điểm đặt trước. `pv_validation_guard_passed=false`, calibration `target_met=false`. 15/17PD accepted đúng không đại diện accuracy toàn68ảnh; coverage25%. Giữ N1/N2/selection bias, chưa blindfield/OOD. Baseline thực `e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2` không đổi. Không chạy parity/latency/inference độc lập vì quality gate đã fail, không tranh probes09; số200/200parity và100latency là pipeline evidence chưa reviewer rerun.

## Protocol revision02 — CHO PHÉP CHUẨN BỊ CODE/TEST THUẦN

Reviewer đọc `model.py`: score PD-select được so best xuyên head/fine; PVguard chỉ lọc hai checkpoint cuối. Quan sátvalidation đã có cho thấy checkpoint warmup thắng nhưng failPVguard. Đây là lý do hợp lệ để sửa selection trong lượt mới; chưa chứng minh accuracy lượt mới tốt hơn. Không lấy checkpoint muộn của lượt01 để test lại sau khi đã xem kết quả test.

Chấp nhận phạm vi hẹp của `ml/experiments/upgrade01/REVISION-PROPOSAL.md`, với cổng sau:

1. Mọi source/run mới trong `ml/experiments/upgrade01/revision02/`; giữ nguyên toàn bộ source-id/notebook/ZIP/output lượt01, canonical05 và release hiện hành. Không copy raw/cache/checkpoint không cần thiết.
2. Khóa protocol/source-id/splits/seed/recipe/LR/sampler/augmentation/guard cũ. Head3/fine tối đa12, patience4; thay duy nhất selection/earlystop như đề xuất. Head không eligible, reset incumbent/bad khi vào fine; chỉ lưu best fine nếu PVval macroF1 đạt floor cũ. So PDselect trước, PVval làm tie-break; định rõ strict improvement/tie và tính patience. Sau khi có eligible đầu tiên, mọi epoch không cải thiện (kể cả failguard) đếm bad. Chưa eligible thì không earlystop trước maxfine12. Khôngeligible thì dừngVAL, khôngcal/test/export fallback.
3. Resume phải lưu/check identity, stage/epoch, eligible best tuple/epoch/SHA, bad/patience, RNG/optimizer/scheduler, và không reset fine lần nữa khi resume ởfine. Run đã lock/test không được train tiếp. Có tests warmup cao nhưng failguard, eligiblefine thấp hơnwarmup, tie, failguard sau eligible, noeligible/maxfine, interruptedresume/boundary và lock/source mismatch.
4. Chọn đúng một candidate trênVAL; fit temperature/ngưỡng trênPDcal và khóa trước test. Các test cũ chỉ là development/regression benchmark sau khi đã xem, không blindholdout. Không dùng kết quả test để chọn checkpoint/config/ngưỡng. Không nới mục tiêu calibration/PVguard để lấy PASS.
5. Hiện chỉ được viết source/protocol và chạy tests thuần không importML. **Chưa fulltrain hoặc smokeGPU/CPUmodel trong khi09 active**. Sau code/test handoff, manager review source/policy rồi phối hợp09 trả quyền GPU/CPU/build/probes trước smoke/fulltrain. KiểmRAM/VRAM một lần lúc bắt đầu không đủ để bảo vệ09 có thể dùng tài nguyên sau đó; phải có owner phối hợp rõ ràng.
6. User đã cho localtraining/integration nếu đạt, nhưng chỉ xem xét release sau quality/perclass/coverage/calibration/PVregression≤1điểm/parity200/latency100/APIcompatibility review. Không stage/commit/backend/Unity/infra/contract hoặc tự tích hợp. Không hứa accuracy thực địa.

Review này chốt protocol và chuẩn bịcode, không nghiệm thu source revision02 chưa viết, không cấp quyền train song song09, không mở phase mới. manager.current_phase vẫn9.
