# Fruit diagnostic checkpoint — 03/11/2026

> Tiếp04Nov: xem `RESULT-2026-11-04.md`. CamThink CPU40ảnh fixed0,45/0,45 choTP14/FP3/FN6, positiveMAE0,5 nhưng precision giảm0,875→0,824/FP1→3; không promote.34âm vẫn0FP ở cả hai. Metadata candidateAGPL3.0 trái cardMIT, trainprovenance chưa rõ. ActualTakeCapture02zeroNN1/1PASS với25interiorpixelmaxdelta0 trên controlledscreen; không tìm ra lỗi production cụ thể, không gọi đây là tái hiện/khắc phục usercase. ReleaseLaboro/threshold giữ nguyên. Chỉ thêm candidate runner/doc và sửa timing testreference, build-onlyFieldLenswrapper để APK UI mới riêng; chưa chạy APK tại lúc ghi chú.

> Build Field Lens04Nov đã hoàn tất, chưa cài/chạy điện thoại: xem `docs/handoffs/FIELD-LENS-APK-2026-11-04.md`. APK SHA `227ae81a0c382233148bb925ff836440c776a2739a73bedb224c8ea07bb1977d`; build/inspect/signature continuity PASS, 2196 file nguồn và sáu APK cũ giữ nguyên sau restore side effects. Đã trả tài nguyên cho manager; không tự mở lại Unity/inference.

**Chưa sửa model release.** User xác nhận lá/nền bị đếm thành trái khi chạy Unity trên máy tính. Bộ regression đã khóa chưa tái hiện được lỗi đó; không kết luận user dùng APK cũ hoặc lỗi đã hết.

## Đã làm và kết quả

- Source audit không thấy lỗi cụ thể RGB/transpose/class-map. HSV/Hough cũ không còn trong production. Capture dùng frame vuông→512 qua Graphics.Blit→Prepare640; parity canonical PNG không kiểm hết đường capture này.
- Tải AgRob public ZIP136994019bytes, CC-BY4.0, SHA`c35d282373ac76ddc9889a8c300e5fc5b959462bb083fe77adcd7b0729c94766`, md5 khớp nguồn.449XML không exhaustive cho visible-fruit policy; không dùng nguyên XML để tự nhận precision/MAE.14zero-object ảnh nền đã author/reviewer xem từng ảnh.20ảnh lá PV đóng gói sẵn được xem trực tiếp, không chạy nhánh bệnh.
- Khóa40canonical512:34âm (20PVleaf,14AgRobbackground cùng cảnh video),6positivecrop sáng/20fruitreferences.6crop mơ hồ loại trước score. Source/crop/raw/canonical SHA, manual GT và reviewer ở `locked-regression-manifest.json`; canonicaldigest`1b20a24924d0a0603c9390dda6cefb38ecc95cfce726b3956ad30ffe35d4a79f`. **All development,2sourcegroups, không holdout.**
- Pure evaluator/grant tests:23/23PASS. Chặn missing negative output, unsafe paths/IDs, incomplete GT/rights, duplicate/group/origin leakage. Báo IoU0,5 one-to-one,classagnostic, precision/recall, negative FP/image/FAR+WilsonCI,countMAE/bias; không tự threshold/tune.
- CPU ONNX Runtime1.23.2 theo manager grant:40ảnh,10,156s runner/11,13s process,2threads, score0,45/NMS0,45. **Positive6ảnh: TP7/FP1/FN13, precision0,875, recall0,35, MAE2,0 quả/ảnh.** FP1 là box localization/merge trên vùng nhiều quả, không phải lá. Pooled MAE0,30 bị34ảnhâm giảm trung bình nên không dùng nó để nói model tốt.
- **Negative34ảnh:0proposal/0false alarm**, Wilson95upper≈0,1015 theo ảnh; các video frame tương quan cao, không là34capture độc lập hay bằng chứng ngoài vườn. CPU run/tensors/preds immutable ở `runs/baseline-cpu-01/`. Source8file/raw/canonical/modelhash không đổi sau run.
- Unity6000.6/D3D12 strict parity:1/1PASS, actual10CPU+40GPUCompute forwards, fallbacknull.40ảnh cùng proposal count/class/boxes/scores với frozen ONNX CPU (assert coords≤2e-5,score≤2e-4);34âm tiếp tục0proposal. ActualPreparef32 so ONNX input maxabs`3,2782554626464844e-6`, **0/40 bitwise identical**, không gọi exact input parity.
- Unity evidence: `unity/evidence/fruit-quality-20261103/unity-parity-01/` gồm results.xml, tensor-parity-audit.json, runtime/fruit-quality/backend-summary.json, inputf32/marks, source-after-restore.json.43productionCS và28protected files/font/URP/ProjectSettings đều giữ nguyên; không cần restore file nào. Test mới duy nhất `FruitQualityRuntimeTests.cs` và meta.

RAM cap CPU **chưa được xác minh**: monitor chỉ thấy4,38MB trên venv launcherPID22732, không đáng tin cho NN interpreter child. Đã lưu `monitor-validity-audit.json` cạnh run, giữ monitor gốc. Không claim≤1GiB từ số này. Lượt sau cần đo trong actual process hoặc toàn process tree, với source/grant mới. Không rerun để che evidence cũ.

## Còn cần giải quyết

1. Actual desktop `TakeCapture` pixel proof: kiểm source screen/crop/Graphics.Blit màu và có UI/3D lọt vào ảnh không. Chưa chạy, không claim capturePASS từ việc gọi HideCaptureOverlays hay canonical detector parity. Đã gửi plan zero-NN capture test cho manager; không tự mở lại Unity sau trả tài nguyên.
2. Nếu lấy được ảnh lỗi Unity thực, giữ snapshot ảnh/pipeline/tensor/prediction/model/backend trước sửa, review GT tách khỏi score.40regression hiện không thay thế ảnh đó.
3. Có ứng viên ONNX an toàn hơn pickle để đo tiếp: HF AitorConS/tomatoACLv1 pin`a228d44bdf24306cedec6d433da093242c4fb05d`,10814128bytes,upstreamSHA`993908fcb60285115a53a9f5e4a47d0bbe6e1ca312c17ca6e5a493ca3a7514bd`;1class tomato/fromscratch/trainimgsz960,cardMIT nhưng lineage Ultralytics/license dữ liệu cần audit. Chưa tải/chạy weights; không thể thay stage3màu trong app thẳng. CamThink ONNX3ripeness11,7MB có publisher page/link nhưng thiếu train provenance/metrics/hash, chưa chọn. Chi tiết nguồn ở PROTOCOL.md và sources/.
4. Không chọn threshold từ40development, không thêm HSVgate, không đổi release hoặc claim85%fieldaccuracy. Cần candidate measurement trên cùng ảnh và holdout/capturegroups mới trước promotion; giữ recall quả xanh/che khuất.

Tài nguyên CPU/GPU inference đã trả sau50Unityforwards. Không Unity đang chạy, không train/disease/Task05/revision02, APK/ADB/services/hardware/heartbeat/stage/commit/push.
