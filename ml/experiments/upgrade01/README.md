> **Checkpoint22/10:** Tài liệu bên dưới giữ bối cảnh lúc viết. Trạng thái hiện hành và cách chuyển máy: [START-HERE](../../../../docs/transfer/START-HERE.md). Tất cả feature work PAUSED;05/ML dừng riêng. Upgrade01 đã train local và QUALITY REJECTED do PV regression; baseline không đổi. Revision02 chưa chạy ML thực. Không thực thi lệnh train trong tài liệu này.

# ML upgrade01 — ứng viên riêng, chờ quản lý review notebook

Ngày18/10/2026. Phạm vi được cho phép: chỉ thư mục này. **Chưa train/eval ứng viên trên Colab, chưa có số accuracy mới; không tự chạy local hoặc thay release.** Task08 đang sở hữu Unity/build/ADB/network/profiler và Git. Không stage/commit/merge/push ở lượt chuẩn bị này.

## Điều đang thử

Baseline chỉ học PV, earlystop PV-val. Giữ MobileNetV3-Large/ImageNetV1, 10nhãn, RGB/resize256→crop224/ImageNet/NCHW, ONNX input`input`/output`logits`[N,10], opset17. Hai ứng viên cố định trước khi test:

|Ứng viên|Ảnh train|Sampling|Augmentation|
|---|---|---|---|
|mix_natural|PV-train + phần PD-train mới|Shuffle tự nhiên|Crop0.7–1,flip,rotation±15°,jitter0.2|
|mix_balanced|Cùng ảnh|50/50PV/PD, sqrt cân bằng lớp, expected-repeat cap20/ảnh/epoch|Giống hệt mix_natural|

Giữ head3epoch, fine tối đa12epoch/AdamW/cosine/smoothing0.1/AMP/seed42/workers0. Fine dùng LRbackbone3e-5/classifier3e-4. Earlystop bằng macro-F1 **PD-select**, không dùng test; tie/PVguard được chốt trong policy.json. Đây là giả thuyết thực nghiệm, không bảo đảm tăng accuracy.

## Dữ liệu và chống leakage

Dùng đúng nguồn công khai pinned và curation đã review05. Không có ảnh field riêng được người dùng xác nhận nhãn. Không thêm dataset mới hoặc ảnh tự gán nhãn. Bundle chỉ chứa metadata/splits/predictions baseline vàhash, **không chứa rawảnh/weights/archive**.

PV-test1431 và PD-test68 giữ nguyên từngpath/SHA/label. Trước khi tách PD-train, gộp nhóm SHA/pHash≤4/PVleaf_id; quarantine nhãn xung đột, nhóm đụng test bỏ mọi non-testmember, không lọc test để làm số đẹp. Nếu test gốc tự xung đột/trùng nhóm sẽ dừng để kiểm, không tự sửa test. PD-train644 chia theo label/group khoảng70/15/15 thành học/**PD-select**/**PD-cal** seed20261018. Nhãn chỉ có2nhóm spider-mites giữ train-only, ghi rõ không có validation/calibration miềnPD cho nhãn đó; target_spot không có PD. Không giả đủ support10lớp.

PD không có physical-leaf/source-farm ID đáng tin, nên group-disjoint ở đây là duplicate-component disjoint, không chứng minh ảnh khác cây/nông trại. Ảnh internet/nhãn upstream có thể nhiễu; có SHA/source mapping, không auto sửa nhãn. PV-val gốc giữ cho regressionguard; không đưa PV-val/test hoặc PD-select/cal/test vào train.

Chọn checkpoint/candidate bằng PD-select với guardPV-val không giảm macroF1 quá0.03 so với baselineval. Sau đó fit temperature (grid cố định) và ngưỡng trên **PD-cal** riêng. `locked_selection.json`/SHA được tạo một lần trước test, không train hoặc sửa lock sau khi xem test. Temperature được nhúng bằng chia logits trong ONNX, không đổi API/labels/preprocess.

Ngưỡng cần≥85% accepted accuracy trên ít nhất10ảnh và20%coverage của PD-cal. Không đạt thì fallback0.6 vớitarget_met=false, không gán success hoặc cam kết85%. Wilson95/NLL/Brier/ECE và coverage được ghi kèm; cal nhỏ nên confidence vẫn chưa được bảo đảm thực địa.

PD-test đã được dùng chọn model/ngưỡng05 nên vẫn có selection bias, **không phải blindtest mới**. Lần này chỉ đánh giá candidate đã khóa và so baseline trên đúng ảnh cũ; không tune tiếp dựa trên kết quả đó. Chưa có nguồn mới chưa học để lập blind field test.

## Khi quản lý đã review notebook xong

Upload **`train_upgrade01_native.ipynb`** lên Colab, chọn GPU rồi Run all từ cell đầu. Mã train/eval/export hiển thị trực tiếp trong cell; không venv/shell/wrapper.py/pytest trong đường train. Không cài lại torch/torchvision/NumPy/Pillow của kernel; chỉ bổ sung package thiếu, ghi versions thực.

Mặc định checkpoint/output ở VM. Đặt SAVE_TO_DRIVE=True trước Run all để lưu output trong `MyDrive/SmartGardenAR/ml-upgrade01/<source-id>/outputs`; người dùng cấp quyền Drive. Raw/archive luôn ở localcache, khôngcopy lênDrive. Tự dò cache raw/ZIP của notebook05 trong cùng VM, chỉ đọc và kiểmSHA; nếu thiếu chỉ tải nguồn pinned cần thiết. FreshVM cần archivePV2.2GB một lần, không tải fullgray/segmented/nguồnkhác. Không copy dataset/checkpoint lớn sang repo.

Nếu ngắt, chạy lại cùngnotebook/source/config, hoàn tất candidate đượcskip; candidate dở nối cuốiepoch với optimizer/scheduler/scaler/RNG. Source/config/split khác bị từ chối. Sau khi lock, không được khởi động train mới. Chỉ load latest.pt do chính notebook này tạo (trusted), không load checkpoint ngoài. ZIP kết quả chứa bestweights cần review, không chứalatest/cache/raw; resume qua Drive/VM, không từZIPbestonly.

Kết thúc tải `smart-garden-ml-upgrade01-<source-id>-candidate.zip`: modelcandidate+SHA/labels/preprocess/card/20samples, env/source/split/lock, modelselectionval/calibration, testcomparison baseline, perclass/confusion/errors/coverage/NLL/Brier/ECE, parity200ảnhthật/CPU100runs. Baselinecomparison dùng predictions05 đãreview trên đúng ảnh, ghi rõ là **archived**, không giả đã chạybaseline inference mới trênColab. Không tự động thay model đang phục vụ.

Gửi ZIP về chat05/quản lý; chỉ sau review thật và sharedprobes riêng khi08 trả quyền mới cân nhắc thayrelease. N1/N2 còn hiệu lực. Baseline SHA `e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2` bất biến; không sửa backend/Unity/infra/contract/canonical05.

## Kiểm nhẹ cho reviewer

`python -B ml/experiments/upgrade01/build_notebook.py` tái tạo notebook/bundle từsource vàmetadata baselinechỉđọc. `python -B ml/experiments/upgrade01/tests_pure.py` chỉ stdlib: protocolgrouping/sampler/calibration/lockcontracts/cellcompile/sourceidentity, không importtorch/onnx/image hoặc truy cập network, không train/inference. Local không chạy runtime/smokeGPU trong lúc08build.

Nguồn: [PROVENANCE.md](PROVENANCE.md), snapshot/sourcehash trong `source_manifest.json`. Notebook chỉ reviewablecandidate; không phải kết quả thực nghiệm hoặc giấy phép chuyển task.
