# Review Phase 05 — ML (đang triển khai)

- **KẾT LUẬN CUỐI: PASS WITH NOTES — snapshot `aeac415`, ngày16/10/2026.** Nghiệm thu DoD pipeline train/eval/export và artifact thật; **không chứng nhận model đủ tin cậy ngoài thực địa**. R6/R7/R8 CLOSED; không còn lỗi implementation chặn. Đủ điều kiện tích hợp Phase06 theo quyền người dùng, giữ giới hạn N1/N2 dưới đây.
- ZIPngười dùng `smart-garden-ml-results (1).zip`,97files/236799592bytes, SHA256 `6b337b04e9e7cf314d3e0075dffffd4e148ef08dccefd34dc9a9411420510730`. Reviewer tự chạy lại verifier sau khi implementer dừng; sourcecell/assets/nativeid/splits khớp notebook0ae08c5 đãkiểm. Không thực thi source/pickle không kiểm: checkpoint load weights_only=True. ZIPCRC vàartifactGit so vớiZIP đềuđạt.

## DoD cuối — bằng chứng thật reviewer đã kiểm

|Mục|Kết quả reviewer|
|---|---|
|A/Btrain/eval thật|Logs/checkpoint/history15epoch mỗiA/B/A-repeat,head3+fine12 trênL4; recompute accuracy/F1/confusion/threshold từ predictions cảA/B khớp|
|A|PV1431ảnh: accuracy98,9518%,macroF1 98,3405%; PlantDoc68ảnh: accuracy35,2941%,macroF1 24,0120%|
|B|PVaccuracy98,8819%,macroF1 97,7170%; PlantDocaccuracy35,2941%,macroF1 21,0470%|
|Modelđượcchọn|A theoPlantDocmacroF1; modelversionmnv3l-v1-20261016, modelSHA e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2|
|Repeatcùngseed|A/A-repeat besttensorweight bằng100%, metricdelta0; không train lại full trên laptop|
|ONNXthật|onnx.checker/opset17/input/logits/dynamicbatch[N,3,224,224] đúng. Reviewer chạy200ảnhraw thật đãkiểmSHA: argmax200/200,maxsoftmax1,364946e-5<1e-4|
|Fulltestlocal|Reviewer chạyONNX trên toànPVtest1431/PlantDoctest68: accuracy vàmacroF1 khớpA trênColab|
|Release|ONNX+SHA/10labels/preprocessschema/card/sample20 đủ;20sampletop3/hash khớp, maxprobabilityerror7,153e-7. ONNX ởGitLFS,pointerSHA khớpbytefile, khôngpush|
|Plots|8PNG A/B×PV/PlantDoc×confusion/coverage verifyđược; reviewer xem trực tiếpPlantDocAconfusion vàcoverage, rõtext/giớihạn chấtlượng|
|CPU100runs|Reviewer1thread/10warmup/100runs: PTmedian17,90ms,ORT7,59ms. ColabreleasePT24,01ms,ORT8,83ms; khácmáy nên không so nhưtốcđộbảođảm|
|Code/contract|Các lượt độc lập trước28tests/lint/backend/nativecellsmoke đạt; lầnimport chỉ thêm verifier/artifact, Rufftoolđạt. KhôngCONTRACTCHANGE;labels/preprocess nguyêncontract|

Evidencecuối riêng: `docs/reviews/evidence/PHASE-05-real-colab/{verification.txt,verification.json,artifact-independent.json}`; dữliệudedupe/source/notebook/regression ở cácmục lịch sử bên dưới. Đã đối chiếu handoff/modelcard/results/logs; không lấy synthetic làm kết quả thật. Log vàPNGthật chứngminh nativeColab đã qua Matplotlib nên R8CLOSED runtime.

## Ghi chú bắt buộc mang sang06

- **N1 — chất lượng chưa đạt thực địa:** 24/68PlantDoc đúng, confidence≥0,6 nhận21ảnh nhưng chỉ10đúng (47,62%). Không ngưỡng nào đạt85%trên≥10mẫu; `threshold.target_met=false` vàfallback0,6 giữ đúng thực tế.85%là ví dụ chọn ngưỡng trongprompt, không có DoDaccuracyfloor bắtbuộc; không sửa metrics/cờ hoặc bịa threshold đểqua review. Nghiệmthuởđây là tính đúng/tái lập/thànhthật của pipeline+artifact, không phải chấtlượngứngdụng thựcđịa. Tích hợp06 phải giữ danh tính/modelcard/uncertain theocontract và công bốgiớihạn, không tựđộngphunthuốc/tựtrainlại hoặc bỏgiớihạn này.
- **N2 — phạmvi đánhgiá:** PlantDoc chỉ68ảnh sau dedup vàthiếu nhãn; macroF1 tínhnhãn cósupport. Test đã dùng chọnA/ngưỡng theo prompt nên cóselectionbias; chưa cófield/Honoraccuracy. AugmentationB không cải thiện; muốn cải thiện cần thực nghiệm mới được ghi riêng, khôngtrộnheldouttest vàotrain. Đây là ghi chú kếtquả, không phải lỗiimplementation cònmở.
- ColabthậtPython3.13.15/torch2.11.0+cu130/torchvision0.26.0/NumPy2.1.3/ORT1.23.1; userđã yêu cầu nativekernel. Reviewerlocaltorch2.7.1cu118/ORT1.23.1 xácminh parity lạiđạt. Hardware03 vẫnDEFERRED, không dùngMLPASS thay nghiệmthuESP32.

Cácphần PENDING/OPEN bên dưới là **lịch sử review**, được kếtluận cuối này thaythế.

- **R8 fix `0ae08c56706c85f5c9cd858f7eb4810e965f7d3d`: reviewer kiểm local đạt; chờ chạy Colab thật.** Đã đọc diff backend/generator/cells/README/handoff; canonical ML giữ nguyên, AST bỏ CLI/import nội bộ và dùngworkers0 ghi trongconfig/nativeidentity. Setup épAgg trướccellimportMatplotlib. Môi trường dùng torch/torchvision sẵnColab theo yêu cầu user, versions phải đọc từartifact thực; không coi equivalent với lockfile shell cũ.
- Reviewer tự chạy28tests/1ONNXwarning +Ruff PASS; subprocess mới với MPLBACKEND userexact vàinvalidsentinel đều importAgg được; shipped native notebook bằnggenerator,16codecells compile, không cósecret hiện tại. SHA notebook `2ad294d707bbcf7287c42ae8dbae696990696299675cd3f30067899bd84770e3`, nativeid `3e8c8eaa7aad7cc2ae7a806adba4ee0e2edce428dcc8376242d3bd9e1767e1b1`.
- Reviewer chạy **chính16cellcode đãgiao** qua harness: setup/common/definitions/trainA/B/A-repeat/repro/completedresume/eval/export/results trongworkspace riêng,260ảnhsynthetic/20train/head3+fine1/randomweights. Hai lượtA cùngseed tensors bằng100%; ONNX17/parity200synthetic/sample20/CPU100runs/package đạt. Không chạy download/prepare thật trongsmoke; dữliệu thật đãaudit riêng. Final smokejson/log chuyển sang `docs/reviews/evidence/PHASE-05-R8/`, không ghi đè artifact implementer. Các chữ “Kết quả thật/COMPLETED” trong ZIPsmoke là output code thử, **không phải release/nghiệmthu05**, chỉ harness xác nhận SMOKE_NOT_RELEASE.
- R8 giữ OPEN ở mức **PENDING COLAB RUNTIME**, localfixPASS; khi người dùng chạy qua import/plot trênColab thì đóngruntimefinding. Không lặp lại full smoke nếu chỉ chờ userZIP/log. Task05 chờ kết quả Colab,06 chưa mở. Các đoạn “đang sửa/chưa snapshot” bên dưới là lịch sử.

- **Log Colab mới: R7 CLOSED ở runtime; R8 BLOCKER OPEN.** Usermessage `01a144b4-eb65-78a1-a60f-3012ddce0196` cho thấy Python3.13 venv cài được, download/prepare chạy xong tới pytest: đủ bằng chứng bootstrap khôngensurepip đã qua trênColab. Tuy nhiên import `evaluate.py:5`→`import matplotlib` ném ValueError vì MPLBACKEND kế thừa `module://matplotlib_inline.backend_inline` không dùng được trong subprocess. `matplotlib.use('Agg')` ở dòng sau import chạy quá muộn. Test collection exit2, pipelineFAILED trước train; ZIPFAILED không phải kết quả model.
- R8: cần ép backend hợp lệ trước importMatplotlib và regression subprocess với đúng MPLBACKEND từ user, không chỉ default local. Task05 đã chủ động nhận sửa. Người dùng yêu cầu **train bằng notebook**, tránh runner.py/shell lỗi nhiều lần; implementer đang đổi notebook chạy trực tiếp từng bước trong kernelColab, bỏ shell/venv riêng. Reviewer phải kiểm lại kiến trúc cell/nguồn nhúng/resume/identity và phụ thuộc, không coi local tests bản shell cũ là đủ cho notebook mới. Không làm trainlogic copy lệch khỏi contract hoặc giấu source identity; vẫn chờ train/eval thực trước06.

- **Notebook cập nhật `a68e889`: lỗi thiếu PROJECT đã được sửa và reviewer kiểm local đạt.** User báo NameError ở cellrunner; implementer chủ động thêm guard khởi tạo đúng bootstrap nhúng khi thiếu state hoặc sourceSHA cũ. Reviewer chạy guard của chính file notebook đã giao với namespace rỗng và sourceSHA stale, kiểm manifest27source khớp workspace;4portabletests+Ruff PASS. Chưa chạy cả cellrunner cài/train trênColab. SHA notebook mới `364dff44568daa08965dde022036f8b271b19501ce2f1673174d8f7db60dcd36`; evidence `docs/reviews/evidence/PHASE-05-project-init/`. R7 vẫn chờ xác nhận runtimeensurepip đã qua, DoDtrain/eval/release thật vẫn PENDING.

- **R7 cập nhật: bản sửa `d830401` đã được reviewer kiểm local đạt, CHỜ xác nhận Colab thật.** Task05 đã tiếp tục sau usage limit, bàn giao rồi idle; không còn ở trạng thái chưa có fix. Reviewer chạy22tests PASS/1ONNXwarning, Ruff PASS, bash-n PASS. Với fault `_setup_pip` luôn ném lỗi, lối with_pip=True thất bại đúng; `bootstrap_env.bootstrap` mới tạo venv khôngensurepip và cài pip25.0.1 thành công bằng pip bên ngoài với --python, prefix tách biệt, giữ marker của venv dở. Không đổi kernel/package host.
- Shipped notebook mới SHA256 `83db11c6eed515511edcde2ba3e546bbf09cdd116a9be5244331f2b9fb63fae1`, payload `3fb47ddc3c2397c6a66c60fb8c7505987489f37d211fadc88dcceb150fec718a`,27source: reviewer compile/extract/bootstrap và đối chiếu toàn bộ manifest/source/hash đạt. Đã đọc diff bootstrap/wrapper/README/handoff; wrapper đóng gói log/setup-error nếu lỗi trước pipeline. Evidence `docs/reviews/evidence/PHASE-05-R7/`. Không lặp full synthetictrain vì train/eval/export không đổi trong fixR7.
- Giới hạn: các kiểm mới chạy WindowsPython3.12, không phải ColabLinux; R7 giữ OPEN/PENDING RUNTIME tới khi người dùng chạy qua bootstrap trênColab. Các dòng “chưa cófix/chạmlimit” bên dưới là lịch sử. Toàn bộ Phase05 vẫn chưaPASS, train/eval/release thật còn chờ.

- **Cập nhật lỗi Colab thực: R7 BLOCKER OPEN**, trước train. User gửi log trong chat05 (message `01a144a7-cbcf-7a73-b8a9-548fb91e9bc7`): Python `/content/.../ml/.venv/bin/python3 -m ensurepip --upgrade --default-pip` exit1; shell tạo môi trường thất bại, chưa có ZIP. `ml/run_all.sh:9` gọi `python3 -m venv --system-site-packages ml/.venv` phụ thuộc ensurepip. Các kiểm bootstrap trước chỉ extract/compile/bash syntax trên máy local, không chứng minh môi trường Colab chạy được. Bản notebook d5caeea hiện có lỗi triển khai thật, cần sửa trước dùng tiếp.
- Yêu cầu R7 theo99-bugfix: tạo môi trường/cài pip không phụ thuộc ensurepip của Colab (không làm hỏng kernel đang chạy), kiểm bằng regression mô phỏng ensurepip thất bại và smoke môi trường riêng; cập nhật shell, notebook payload/sourcehash, README/handoff và lệnh sửa phiên Colab đang mở. Không phá manifest/source identity hoặc lấy runtime đã sửa lẻ làm kết quả source nguyên bản. Không tự fulltrain laptop. Chờ kiểm độc lập và xác nhận người dùng chạy qua bootstrap thực.
- Task05 đã nhận lỗi và mới tái hiện trước sửa; lượt `01a144a7-cb72-7df2-9742-ab7804737f41` failed do giới hạn sử dụng tài khoản. Tại lúc kiểm HEAD vẫn d5caeea, chưa có bản sửa implementation. Không suy systemError/completed là sửa xong, không mở06.

- **Kết luận cập nhật: CHỜ TRAIN/EVAL THẬT, chưa nghiệm thu Phase05 và không mở06.** Snapshot code/notebook `d5caeeaf2bd79d3b623e9209fa842cd56d54dcfd`; bản sửa R6 `877206c`.
- **R6 CLOSED** sau kiểm độc lập: 20 tests PASS, Ruff PASS, validator20schemas/50valid/15invalid/8vectors PASS; regression tên query/ký tự cấm/reserved/collision/membership và cache corrupt chạy lại đạt. Đối chiếu API tree đúng revision PlantDoc với toàn bộ746file local: GitblobSHA1/fileSHA256/pathmembership/basenamehash đều khớp, không trùng tên local.
- Notebook thực đã giao: SHA256 `3d90d3b988be737fa1caf8c8ae61b942af7301332d1af56abd47dd6b403bcd35`; payload `dcd06dbf8af72c4bd2edaabcb3b980c6aacb841d69bd3312050b3d9b81b536db`, 25source files. Reviewer compile cả hai codecell, chạy bootstrap thực trong thư mục thử, kiểm manifest/hash/nội dung khớp workspace, shellLF và bash-n đạt; quét45blob thay đổi cùng payload không thấy secret hiện tại. Không chạy install/fulltrain trên laptop hoặc truy cập tài khoản Colab/Drive.
- Reviewer kiểm10cặp split bằng NumPy bitwise_count độc lập với BKTree: pHash tối thiểu6 (>4), không path/SHA/leaf_id chung. Audit có11411ảnhPV map leaf (thay0 ở bản cũ), split mới PV6673/1430/1431, PlantDoc644/68, field0. Đã đọc code dedup toàn cục trước split, ưu tiên heldouttest và quarantine xung đột nhãn.
- Evidence reviewer: `docs/reviews/evidence/PHASE-05-notebook/{tests,lint,contracts}.txt`, `data-independent.json`, `notebook-independent.json`. Kiểm này chấp nhận bản sửa R6 và phần đóng gói/bootstrap đã nêu; **chưa xác minh Colab runtime thực hoặc chất lượng model**.
- Reviewer chạy lại smoke độc lập trên snapshot cuối trong workspace synthetic riêng: head3+fine2, ngắt sauepoch2/4 rồi tiếp tục, tensor bằng100% lần liền mạch, completed-resume, eval/ONNX/parity200synthetic/sample20/CPU100runs/package đều đạt. Evidence `synthetic-smoke.json` và `synthetic-smoke-retry.txt`; đầu ra thử chỉ ởml/data, không ghi đè smoke implementer hoặc release thật. Sai lệch softmax7,45e-9 chỉ là smoke logic. Lượt thử đầu do reviewer ép CUDA_VISIBLE_DEVICES rỗng bị runtime local báo invalid device; đã bỏ override của harness và chạy lại đạt trên môi trường GPU bình thường, không coi lỗi override này là finding implementation.

## Cổng còn thiếu trước nghiệm thu05

|DoD|Reviewer hiện có|Kết luận|
|---|---|---|
|TrainA/B và đánh giáPV/PlantDoc thật|Chỉ code + fixture, chưa nhận ZIP kết quảColab|CHỜ|
|Confusion/coverage PNG thật và threshold/domainshift|Chưa có kết quả model thật|CHỜ|
|A-repeat cùngseed và metric≤1điểm%|Chưa train thật|CHỜ|
|ONNX17/dynamic/parity200ảnh model thật|Unit export tensor chạy đạt; chưa có release thật|CHỜ|
|Release ONNX/SHA/labels/preprocess/card/sample20 và CPU100runs|Chưa nhận artifact thật; schema/logic được đọc và test|CHỜ|

Người dùng đã được task05 hướng dẫn chọnGPU→Runall→trả ZIP/log. Khi có ZIP phải kiểm bằng chứng thật; không dùng smoke ngẫu nhiên/benchmark hoặc ngoại lệ ESP32 để mở06. Các đoạn OPEN/chưa handoff bên dưới là lịch sử, được kết luận cập nhật này thay thế.

## Lịch sử review

- Reviewer: chat quản lý độc lập, ngày 16/10/2026.
- **Chưa có kết luận nghiệm thu**: Task05 active, chưa có handoff/snapshot ổn định, chưa có train/eval hoặc parity release được reviewer kiểm chứng. Task06 vẫn chờ.
- Hướng người dùng mới trong chat05: đo thời gian local và chuẩn bị notebook Colab Run all; benchmark không phải kết quả huấn luyện.
- Người dùng đã yêu cầu tiếp tục ở chat quản lý sau mốc tắt máy; tiếp tục từ0375400/07065cb và handoff05, cùng heartbeat ACTIVE trở lại. Handoff là mốc chưa hoàn thành: cần notebook, lint/resume/cache/packaging/smoke và train/eval/parity thật. R6 giữ OPEN cho tới kiểm chứng độc lập bản sửa ổn định. Phần PAUSED bên dưới là lịch sử.

## Finding sớm trong lúc theo dõi

| ID | Mức | File:dòng | Bằng chứng / yêu cầu sửa |
|---|---|---|---|
| R6 | MAJOR, CLOSED ở d5caeea | `ml/download_data.py:62` ở bản cũ (lưu nguyên tên ảnh từ archive; `out.open` tại66) | `ml/plantdoc-download.log` báo OSError22 trên Windows khi ghi `Tomato Early blight leaf/1058_0.jpeg?itok=OQkdtxgv.jpg` từ luồng tải ảnh riêng. Yêu cầu safe deterministic naming/manifest/collision/completion audit đã kiểm lại ở phần cập nhật trên. |

Finding được gửi task triển khai sửa theo99-bugfix; reviewer không sửa implementation hoặc chạy cạnh tranh quá trình chuẩn bị/train đang hoạt động. Sẽ kiểm lại trên snapshot bàn giao, chưa đánh dấu CLOSED.

## Theo dõi sau tiếp tục

Implementer tự phát hiện lookup nhóm cùng lá PV sai chuẩn hóa hoa/thường, đang sửa `leaf_identity` và tạo lại splits. Reviewer xác nhận artifact mốc cũ `data_audit.json` có `pv_leaf_mapping_count: 0`, nên chưa thể dùng mốc đó chứng minh đã gộp cùng lá. Khi bàn giao bản cuối phải kiểm mapping thực, nhóm lá không giao nhau giữa splits và audit/hash mới đồng bộ, ngoài dedup pHash≤4. Đây là việc sửa đã được implementer chủ động nhận; không chạy prepare/train cạnh tranh hoặc lấy worktree đang đổi làm snapshot nghiệm thu.

## Mốc dừng theo yêu cầu người dùng

Lượt theo dõi10:16UTC thấy user message trực tiếp trong Task05 yêu cầu tìm lúc dừng để tắt máy; implementer đang lưu mốc, chưa train, notebook chưa hoàn thiện. Reviewer đọc bản sửa R6 đang làm: tên ảnh hash SHA256 của path nguồn, manifest source/local và đối chiếu Git blob; đã có regression nhưng chưa chạy độc lập trên snapshot ổn định, nên giữ R6 OPEN. Không chạy prepare/train/export/tests nặng lúc dừng; không gán PASS cho benchmark hoặc test tensor synthetic. Lịch quản lý PAUSED theo yêu cầu mới của người dùng, không phải do thiếu ESP32 hoặc hoàn tất05.
