# Review ML upgrade01 — notebook ứng viên

- Reviewer: Codex manager,18/10/2026. Không có commitML mới; snapshot source-id **572d6bb9925ed7835670484b39971625ebee9f265b69b07fdfe9be292741e4ec**.
- Notebook SHA256 **ce5273eaf8fb863acb9cb9e3f072066daa4e0743d3b0bd375213a2d5e704b2f7**,1647021byte.
- **Kết luận: CODE/NOTEBOOK PASS WITH NOTES — cho phép user thử Run all trên Colab GPU. Chưa có train thật/accuracy ứng viên, CHƯA cho thay release.**

## Kiểm chứng độc lập

| Mục | Kết quả |
|---|---|
| Native cells/source identity |13codecells compile/AST vàhash nguồn/bundle đúng; notebook trực tiếp định nghĩa và chạy cell, không .pyrunner/venv. Đối chiếu14workingfiles ở source-verification.json |
| Protocol/test leakage | Tự chạy18puretests PASS. Đọc thuật toán BKTree/uniongroup/quarantine/testpriority/rareclass. PVtrain6673,val1430,test1431; PD460train/92select/92cal và68test. SHA/pHash/leafgroup kiểm trước split; testpath/SHA/label không đổi |
| Selection/calibration |2recipe cố định; checkpoint chọn PD-select macroF1, PV-val guard. Temp vàthreshold chỉPD-cal, lock exclusive trước test/checksum/weights/source/splits validated khi reuse; khôngtrain sau lock. Fallback0,6flagfalse nếu targetaccuracy/coverage/support không đạt |
| Runtime nhỏ thực | runtime_smoke.py chạy đúng4definitioncells đã giao, setup-import names cung cấp trước để bỏ pip/cache/Drive. MobileNetV3Large thực khôngpretraineddownload, CPU1thread,1optimizerstep/batch2; transform2ảnhsynthetic RGB portrait/landscape, infer/metrics/plot/checkpoint weights_only=True đạt. ONNX17 thực,ORTdynamicbatch1/2 argmaxkhớp/maxprobdelta0.0 |
| Tách release | Đọc vàhash thật model đang phục vụ16849378byte, e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2 không đổi; candidate-folder riêng, auto_promote=false, không sửa service/API/threshold |

Evidence trong docs/reviews/evidence/ML-UPGRADE-01/: pure-checks.txt, source-verification.json, runtime-smoke.json vàharness. Smoke **SMOKE_NOT_RELEASE**, không accuracy/ColabGPU/AMP/optimizerresume toàntraining/parity200real/CPU100benchmark. Model/ảnh/ONNX/plot tạm trong TemporaryDirectory đã tự dọn; không tải dataset/pretrained hoặc fulltrainPC. Lượt harness đầu thiếu importos do bỏ setupcell; sửa harness cung cấp names setup, giữ nguyên notebook/source. Không phải lỗi notebook.

## Notes và cổng tiếp theo

1. GPUColab thực chưa chạy. User mở đúng notebook, chọn GPU rồi Run all; ZIPcandidate thật mới cho phép review quality. SAVE_TO_DRIVE mặc địnhFalse; bậtTrue trước run nếu muốn giữ checkpoint qua phiên, cần quyền Drive. Thư viện core giữ kernel; chỉ thiếu mới pipdependency, environment thực đi vào ZIP. Smoke máy này Torch2.7.1/torchvision0.22.1/ORT1.23.1 không chứng minh mọi kernelColab.
2. PDthiếu targetspot, spider-mites chỉ2nhómtrain không cóselect/cal; duplicate-componentdisjoint không chứng minh khác cây/nông trại. Nhãn upstream chưaexpertreview từngảnh. TestPD68 cũ đã dùng chọnA05 nên vẫnselectionbias; chưablindtest/ảnhfielduser, khôngclaim85–90% thực địa.
3. Temperature+ngưỡng fit cùng92ảnhcal nhỏ; báoWilson95/coverage/support/NLL/Brier/ECE, chỉ empiricaltarget trêncal. Chỉtăngthreshold không đồng nghĩa accuracy toànbộ cao hơn. Không đổi flag để làm đẹp số.
4. SauZIP: review source/env/split/lock/checkpoint, baseline cùngảnh, accuracy+macroF1/perclass/confusion/errors/PVregression, coverage/calibration, ONNX200real/latency100 vàAPIcompatibility riêng trước khi đề xuất thayrelease. Giữ baseline rollback vàN1/N2 hiện tại cho đến cóbằngchứng chấpnhận.

Không phát hiện finding chặn thử Colab ở snapshot này. Không commit/stage hay sửa implementation; không nghiệm thu chất lượng ML chỉ bằng18tests/smoke.
