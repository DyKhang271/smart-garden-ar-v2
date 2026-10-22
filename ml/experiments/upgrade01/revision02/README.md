# Revision02 — code và protocol để review

Ngày19/10/2026. Được giao chuẩn bị source/pure tests theo
docs/reviews/ML-UPGRADE-01-local-review.md; chưa được chạy model smoke, GPU,
fulltrain, inference hoặc benchmark. Task09 giữ độc quyền Unity/build/GPU/probes.
Không tự tạo grant hoặc lịch train; quản lý phải phối hợp trả tài nguyên trước.

Chỉ sửa selection/earlystop so với source572d6bb9925ed783. Head3epochs không
eligible; khi sangfine reset incumbent/bad một lần. Fine tối đa12epochs; chỉ
lưu checkpoint đạt PV-valF1 floor0,9457544946693446. So strict tuple
(PD-selectF1,PV-valF1); tuple bằng nhau giữ checkpoint trước và tăngbad. Sau
eligible đầu tiên, mọi epoch không cải thiện kể cảfailguard tăngbad; dừng ở4.
Chưaeligible thì không earlystop trước hết12fineepochs. Khôngeligible thì dừng
validation, không calibration/test/export fallback. Các recipe/LR/seed/splits/
sampler/augmentation/calibration/guards khác giữ nguyên byte policy cũ.

selection.py là state machine thuần, kiểmselection/resume/complete vàreplay
history để phát hiện best tuple/epoch/SHA/bad bị đổi. runtime.py là override
train/lock/identity vàI/O dùng trong native namespace, khôngMLimports ởtop-level.
compose.py chỉ đọc nguồn cũ, ghépAST vàcompile4sourcecells đểreview, khôngexec
ML. Các hàm model/dataset/transform/metric nguyênbản được tái dùng; protocol/
data cells giữ nguyên byte, model cell thay3functions vàthêmhelpers, evaluation
cell chỉ thêmcoordination/eligible/pre-existinglock guard vànhãn benchmark.

## Resume và interrupted write

Checkpoint best/resume có đường dẫn content-addressed theoSHA trong thư mục
run mới. latest.json trỏ tới file resume đã viết/flush/fsync xong, cập nhật bằng
atomic replace. Chỉ xóa file resume cũ sau khi latest.json mới đãcommit. Ngắt
trướccommit không phá pointer/file cũ; bestfile mới chưareferenced làorphan,
khôngtự chọn. Giữ bestfile bất biến để old resume không trỏ tới bestbịghiđè.
Sauhoàntất cóaliasbest.pt để reuse evaluation, cùngSHA với immutablebest.

Resume xác minh pointer/SHA trước khi deserialize trustedown fullcheckpoint,
source/policy/candidate/splits/protocol identity, model/optimizer/scaler/
scheduler/RNGdigest/history/stage/epoch/selection. RNG được lưu dạngstdlib
(CPU/CUDA byte lists, NumPy state, Pythonrandom) để checksum và khôi phục;
restore một lần sau model/optimizer setup. Resumehead→fine tạooptimizerfine
mới; resumefine khôi phụcoptimizer/scheduler vàkhôngresetselection lầnnữa.
completedrunskip chỉđọc; bất kỳ new/incompletetrain sau lock/teststamp bịchặn.

Đây mới là source: PyTorchoptimizer/AMP/CUDA/serialization chính xác chưa chạy
thực ởrevision02. Purestubtests không thaymodelsmoke hoặc fulltraining/resume.
I/Oatomic trêncùngvolume; chưakiểm mấtđiện/filesystem corruption hay thực tế
WDDM. Contentaddressedbestfiles cóthể cònorphans saucrash, khôngcopyraw/cache.

## Chạy kiểm thuần

```powershell
python -B ml/experiments/upgrade01/revision02/tests_pure.py
python -B ml/experiments/upgrade01/revision02/compose.py
```

Không importTorch/NumPy/ORT/PIL hoặc download/readảnh/modelweights trongcác
lệnh này. Metadatazlib/splits cũ được đọc chỉ để kiểmđồngnhất, khôngcopyraw.
Tấtcảfileevidence/temp nằmtrongrevision02. Chưa tạo notebook/runnerthực thi:
chỉruntime_sources.json/code + manifest đểreview. SaucodePASS cần phối hợp
owner, kiểm thực smallmodel/optimizer/resume/stageboundary/CUDA/AMP trước
fulltrain. Runner tươnglai phải cung cấp namespacegiốngnativecells, OUT riêng
trongrevision02, SOURCE_ID mới, giữPOLICYvà PARTITIONS từmetadatareadonly.
TRAINING_COORDINATION là grant do quản lý cung cấp khi đãgiữ ownerđộcquyền;
runtime kiểm source_id/resource_owner/manager_released_resources/
other_gpu_build_jobs_held. Đây là interlock thủtục, khôngthay xácminh/phốihợp
ngoài runtime, khôngphải security boundary.

## Chọn/khóa/evaluation

lock_candidate xác minh completeidentity, fineeligible vàbestSHA trước chọn
đúng1candidate theoVAL. Khôngeligible sẽ ghi selection_status.json rồi raise
NoEligibleCandidate trước mọi calibration/modelcall. Driver phải coi đây là
kết thúc chấtlượng tạiVAL. Calibration chỉPD-cal, nhiệtđộ/ngưỡng giữgrid/mục
tiêu cũ. Lockreuse kiểmchecksum/source/protocol/splits/weights/callogits,
khôngfitlại; thiếu locknhưngcóteststamp thìfailclosed. Lockghi2file; nếucrash
giữa lock/SHA thìfailclosed, khôngtự chọn lại hoặc sửa lock.

Test cũ đãxem ở05 vàupgrade01 chỉ là development/regression benchmark, không
blindfield. Không xemtest để chọnconfig/checkpoint/ngưỡng; khônghứaaccuracy.
GiữN1/N2, support/calibration/perclass/PVregression≤1điểm, parity200/latency100,
APIcompatibility/reviewđộclập trước bất kỳ đềxuấtthayrelease. Baseline/source/
ZIP/checkpointupgrade01 bất biến; khôngstage/commit/service/backend/Unity/infra.
