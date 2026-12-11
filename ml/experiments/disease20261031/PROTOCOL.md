# Protocol ứng viên bệnh lá cà chua — disease20261031

**SOURCE/PROTOCOL ONLY, chưa có model mới được train hoặc kết luận accuracy.** Baseline SHA `e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2`,10nhãn, preprocess256→224/NCHW, threshold0,6/API và dịch vụ giữ nguyên. Không tự promote. Công việc này khác model đếm quả trong Unity.

## Giả thuyết và recipe có giới hạn

Một candidate `convnext_tiny_retention`, ImageNet1K_V1, seed42. Train2head+10fine, AdamW, headLR1e-3, fine backbone1e-5/classifier1e-4, WD0,01, smoothing0,05, cosine chỉfine, patience4 sau eligible đầu tiên. Augment crop0,75–1, ratio0,85–1,15, flip ngang, rotate12°, jitter nhẹ. VAL/CAL/test dùng nguyên preprocessing contract, không augmentation. Không cam kết85–90% thực địa.

**Sửa tương thích D-2 ngày02/11:** đường ảnh vào train/eval phải `ImageOps.exif_transpose(image).convert("RGB")` trước transform, đúng `model-server/app/inference.py:decode`. Đây là sửa hướng ảnh đầu vào API, không đổi recipe/scoring/resize/crop/dependencies. Riêng bước xác minh pHash vẫn tính trên `image.convert("RGB")` nguyên hướng lưu trữ, vì metadata lịch sử được tạo theo cách đó; không xoay lại pHash rồi coi dữ liệu cũ bị sai.

Sampler định trước PV80%/field20%, cân bằng lớp bằng căn nghịch support trong mỗi miền, water-fill cap tối đa12lần lặp kỳ vọng/ảnh/epoch; không dùng50/50 đã gây lệch ởupgrade01. Cap là kỳ vọng, không phải hard cap số lần thực tế. Thiếu miền hoặc capacity không đủ thì fail, không tự đổi sampler. OE nếu có negative train đãreview, không tạo nhãn bệnh giả cho OOD.

## Dữ liệu và không rò giữa các tập

Nguồn hiện có chỉ lấy metadata10246ảnh qua zlib/CSV, không tải raw mới: PVtrain6673, PVval1430, PVtest1431; PlantDoctrain được nhóm và chia460train/92select/92cal, PDoldtest68 giữ nguyên. Chia PDtrain bằng group hash/seed định trước; khác seed upgrade01 nhưng không động vào snapshot cũ. Legacy68ảnh đã dùng chọn A/ngưỡng và nhiều vòng phát triển: **development benchmark**, không phải blind field.

Trước split, gộp SHA trùng, pHash64bit Hamming≤4 và origin-ID; duplicate mâu thuẫn nhãn quarantine, chạm frozen observation thì dừng để audit. Sau đó gộp capture-group (cùng cây/burst/session) để các ảnh liên quan luôn ở một partition, kể cả nhiều nhãn trên cùng cây. Không phân tán từng ảnh của một subject. Nếu component chạm frozen tập, giữ frozen và quarantine phần train; nếu frozen folds chồng nhau thì fail thay vì lọc test. Metadata legacy không có farm/physical-plant-ID đáng tin nên không giả chứng minh plant/farm-disjoint cho legacy.

Manifest bổ sung chỉ nhận domain `field` hoặc `ood`, role tựchia; không được giả thêm PVtest/legacy. Bắt buộc source/version/origin/capture-group, SHA256+pHash, license, người review quyền và nhãn, lineage mới. Tự gắn chuỗi `reviewed` không thay review thực: manager phải kiểm nguồn, mapping nhãn, người xác nhận và mẫu ảnh. Dữ liệu ngoài10nhãn mang `__reject__`, không ép về bệnh gần nhất. Không có subject/capture lineage thì không enroll như blind.

Field mới: group60/15/10/15 cho train/select/cal/blind; ít10group/stratum thì train-only và báo thiếu support. OOD mới:60/20/20 cho exposure-train/cal/test, ít5group thì train-only. Group nhiều nhãn chia theo stratum mixed, có thể không cân đối; không nhìn test để chỉnh split. Blind đủ điều kiện chất lượng cần≥20ảnh và≥3group/lớp của cả10nhãn. **Hiện không có blind/OOD mới**, nên field-ready=false; vẫn được chạy candidate phát triển sau grant. Chuẩn bị metadata không xác minh raw; `verify-data` sau grant mới decode và kiểm SHA/pHash tất cả ảnh trước model import.

## Selection, calibration và evaluation

Head **không eligible**. Bắt đầu fine reset incumbent/bad đúng một lần; fine resume khôi phục nguyên trạng. Mỗi best phải PVval supported-class macroF1≥0,9757544946693446−0,01 ngay lúc save; order strict `(select_macroF1, PVval_macroF1)`. Tie giữ best trước và tăngbad; sau eligible đầu, mọi fine epoch không cải thiện kể cảfailPVguard tăngbad. Không eligible thì chạy hết12epoch rồi **stopVAL, không calibration/test/export fallback**. Không lấy checkpoint khác sau khi xem test.

`macro_f1` luôn **mean trên các lớp có truth-support>0**, đồng nhất baseline; report có supported_class_count/support10lớp, confusion/recall từng lớp. PD thiếu lớp không gọi là benchmark đủ10lớp. Không sửa scoring sau test.

Chọn best xong mới fit temperature trên CAL-positive bằng NLL, lướiT trongpolicy. Ngưỡng serving **giữ0,6**, không tune trêntest. CAL report NLL/Brier/ECE10, coverage và Wilson95 accepted accuracy. Cổng:≥30accepted, coverage≥20%, Wilson lower≥85%; OOD-CAL phải có và Wilson upper false-accept≤5%. Thiếu/nhỏ thì flagfalse, không gọi tỷ lệ cao của vài ảnh là thành công.

`locked_selection.json` khóa source/policy/dependencies/split/bestSHA/T trước bất kỳ test inference. Sau lock/teststamp không train, không fit lại CAL. Nếu bị ngắt evaluation chỉ có thể chạy lại đúng khóa; sửa khóa sautest bị chặn. Tests chỉ đo, không dẫn ngược về recipe/sampler/selection/threshold.

PVtest cũ là regression guard: accuracy giảm≤1điểm và recall từng lớp support≥20 giảm≤10điểm so cached baseline trên **đúng path/nhãn**; report baseline cached không giả infer lại. Blind mới nếu có sẽ infer baseline ONNX nguyênbyte ở CPU saulock và so cùng ảnh; predeclared macroF1 gain≥0,05, support đủ10lớp. OOD-test Wilson upperfalseaccept≤5%. Thiếu blind/OOD hoặc calibration fail thì chỉ development candidate; PVfail thành QUALITY_REJECTED. Không ghi accuracy mới khi chưa có inference thực.

## Checkpoint, runtime và review trước release

Pointer `latest.json` trỏ file checkpoint content-addressed SHA; ghi/flush/fsync xong mới atomic replace pointer cùngvolume, không xóa target trước. Save đầy đủ model/optimizer/scaler/scheduler/Python+NumPy+TorchCPU+CUDA RNG, checksumRNG/history/stage/selection. Resume checksum trước `torch.load(weights_only=True)`, source/deps/policy/splits/labels/pretrainedSHA và replayhistory; setup model/optimizer xong mới restoreRNG một lần. Ctrl+C bỏ epoch dở và resume cuối epoch đãcommit; không hứa resume midbatch. Orphan files sau mất điện không tự được chọn. Lockprocess độc quyền, không tự cướp stale lock.

Runner không install pip, không tải dataset. Weights chỉ được tải với cờ explicit sau managergrant; cache kiểm hash-prefix URL, fullSHA ghi provenance. Grant có source-id/action/expiry/owner/approved_by và resource-release; CLI kiểm trước heavy imports, rồi từ chối khi thấy Unity/UnityShaderCompiler mới hoạt động. Thay requirements cũng đổi source-id và bị resume/grant chặn. Không dừng process khác.

Sau grant trước fulltrain, smoke phải có một optimizer+AMPstep thật, atomic checkpoint, dựng lại model/optimizer/scheduler/scaler và bước tiếp, kiểm khôi phục cả4RNG, exportONNXopset17 và parity batch1/2 trên ảnh **train**, không gọi là accuracy/modelPASS. Sau trainingeligible/export: calibratedlogits N×10, dynamicbatch, parity200ảnh thật argmax100%/maxprobabilityerror<1e-4; CPUORT1thread/10warmup/100runs, p95≤250ms mục tiêu mới cần đo. Cổng chất lượng+parity+latency và review độc lập/APIcompatibility mới được bàn chuyện tích hợp; baseline vẫn giữ nguyên.

Smoke còn bắt buộc input-preprocess parity D-2: tạo11fixture tổng hợp trong outputs/smoke, gồm PNG vuông/ngang/dọc và JPEG bất đối xứng EXIFOrientation1–8 (có6/8). So tensor thực từ **Dataset của candidate** với chính hàm `decode/preprocess` API hiện hành lấy bằng AST, không import server Engine/pydantic/session; helper fingerprint đã khóa để API thay đổi cần review lại. ShapeNCHW1×3×224×224, maxabsoluteerror≤1e-6. Fixture chỉ kiểm hướng ảnh/resize/crop/normalize, không thêm dataset/train/test bệnh hoặc accuracy mới. Source/puretests không import thư viện ảnh hay thực thi phép so tensor này; phải đợi grant để smoke thực.

**Sửa D-3 sau smoke ngày02/11:** `GradScaler.step()` có thể bỏ qua update do overflow và vẫn trả `None`, nên gọi hàm không chứng minh optimizer đã cập nhật. Đếm tổng state-step AdamW trước/sau; skip phải giữ nguyên counter. Smoke giữ nguyên GradScaler mặc định và chỉ retry backoff tự nhiên tối đa8lần cho mỗi update cần chứng minh. Phải có counter tăng **và** classifier-weight delta thật trước khi scheduler tiến; không đổi điều kiện bằng cách ghi cứng boolean thành công. Checkpoint đầu phải có optimizer-state đã cập nhật, reconstruct phải khôi phục counter đó và thực hiện thêm update thật. Ghi mọi attempt, scale trước/sau, counter và parameter-delta; hết8lần mà khôngupdate thì fail.

Training giữ nguyên accumulation/recipe/cosine theo epoch; đếm/log applied/skipped updates và scale mỗi epoch. Chỉ advance epoch scheduler sau≥1update thật. Epoch zero-update fail trước scheduler/validation/selection/checkpoint commit; audit riêng `epoch-update-audit/NN.json` giữ bằng chứng thất bại. Một số batch skip nhưng có update vẫn chỉ tiến scheduler một lần/epoch. Smoke/future training của source sửa D-3 phải được review/grant mới; kết quả e604 trước đó không được sửa thành PASS.
