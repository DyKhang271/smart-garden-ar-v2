# Handoff — Phase05: đã train Colab thật và kiểm lại artifact, chờ review độc lập

- **Cập nhật ngày16/10/2026:** người dùng gửi `D:/Tailieuhoc/Nam_4/CNM/project/smart-garden-ml-results (1).zip`. Đã xác minh và import artifact thật vào `ml/artifacts/`; không dùng kết quả synthetic làm số liệu.
- **Trạng thái:** đã có train/eval/releasecandidate thật, **CHỜ REVIEW05 ĐỘC LẬP, KHÔNG TỰ NGHIỆM THU hoặc mở06**. Model hiện không đủ tin cậy cho ảnh ngoài lab; không coi99%PV là chất lượng ảnh thực địa.
- Source snapshot train: native notebook tại0ae08c5, native-id `3e8c8eaa7aad7cc2ae7a806adba4ee0e2edce428dcc8376242d3bd9e1767e1b1`. Commit chứa handoff/import mới: `git log -1 -- docs/handoffs/PHASE-05.md`.
- ZIP236799592bytes/97files, CRC toànZIPđạt; SHA256 `6b337b04e9e7cf314d3e0075dffffd4e148ef08dccefd34dc9a9411420510730`.

## Kết quả thật mới nhất

|Run|PV-test Accuracy/F1macro|PlantDoc-test Accuracy/F1macro|Epoch|GPUtrain|
|---|---|---|---|---|
|A baseline|98.9518% /98.3405%|35.2941% /24.0120%|15(best13)|NVIDIA L4,447.28s|
|B robust|98.8819% /97.7170%|35.2941% /21.0470%|15(best14)|NVIDIA L4,1060.42s|
|A-repeat|BestvalF1=0.9757544946693446 giốngA|Khôngchạytestlầnrepeat (chỉkiểm táilập)|15|NVIDIA L4,436.81s|

Dữliệutest PV1431/PlantDoc68; khôngfield. A-repeat bestcheckpoint SHA bằngA, kiểm lại tensorweight tấtcả bằng100%, metricdelta0. Tổngthờigian3lầntrain1944.50s (~32.41phút), không gồm download/eval/export. GPU thực từenvironment.json, khôngsuytừ tênColabmodel.

Chọn **A** theoPlantDocmacroF1. Modelversion `mnv3l-v1-20261016`; ONNX16849378bytes SHA256 `e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2`. Đủ ONNX/SHA/labels/preprocess/modelcard/20samples+predictions/confusion+coveragePNG. ONNX vàPNG/JPG đượcstage quaLFS local; khôngpush/releasepublic. CheckpointsPT chỉ ởZIPgốc/ml/data/colab-import, khôngcommit.

**Ngưỡng chưađạt:** không cóthreshold đạt85%accuracy trên≥10ảnhPlantDocđượcchấpnhận. Giữfallback0.6 với `target_met=false`, chưacalibrate. Tại0.6 nhận21/68ảnh (30.88%), đúng10/21 (47.62%). Khôngđượcđổi cờthànhtrue hoặcclaim confidence làđộchínhxác. Field chưađượcđo. PlantDoc-test đãdùngchọnmodel/ngưỡng nên scorecóselectionbias; khôngphải đánhgiáđộclập sau tune.

## Kiểm chứng thực hiện sau nhận ZIP

```powershell
ml/.venv/Scripts/python -u ml/tools/verify_colab_results.py --zip 'D:/Tailieuhoc/Nam_4/CNM/project/smart-garden-ml-results (1).zip'
#VERIFIED_IMPORT_NEEDS_INDEPENDENT_REVIEW
ml/.venv/Scripts/python -m ruff check ml/tools/verify_colab_results.py
#All checks passed
```

Tool khôngthựcthi source trongZIP; checkpointbest load weights_only=True. Native source/asset/hash/id khớpđúngnotebookđãgiao;5splitCSVbằngbytevớibảnlocalđãkiểmdedup. Recomputeaccuracy/F1/confusion/threshold từpredictions khớp cảA/B. KiểmchecksumweightsA/B/repeat, stageshead3+fine12, modelđượcchọnđúngPlantDocF1, labels/preprocessđúngcontract/schema.

- onnx.checker đạt: opset17, input`input`/output`logits`, input[N,3,224,224], dynamicbatch. SHAgraph vàSHAfile khớprelease.
- ColabPyTorch2.11.0+cu130/torchvision0.26.0+cu130/Python3.13.15/NumPy2.1.3/ORT1.23.1. Colabparity thật200/200argmax, maxsoftmax6.8247e-6<1e-4.
- Kiểmlạithật200ảnh trênlocalPyTorch2.7.1+cu118/ORT1.23.1:200/200argmax, maxsoftmax1.364946e-5<1e-4. XácminhSHAraw200ảnh, khôngdùngsynthetic.
- ChạyORTlocal trênTOÀNBỘPVtest1431+PlantDoctest68: Accuracy/F1 giốngbảngColab.20samplehash/top3đúng,probabilityerror<1e-4. Khôngchỉtinparityjson.
- CPUBatch1/1thread/10warmup+100runs: releaseColabORTmedian8.83ms/PT24.01ms; localORT6.95ms/PT14.08ms. Đây làinferenceonly, khôngdecode/network.
- ĐãxemPNGPlantDocconfusion vàcoverage: bốtụcđọcđược; nhiềuclass recall0 vàngưỡngtargetkhôngđạt làgiớihạnthật, khôngphảilỗiđónggói. Khôngbịađộchínhxác hoặcchebằngtestdễ.

Evidence: `ml/artifacts/colab-verification/6b337b04e9e7cf31/{verification.json,local-verification.txt}`, `ml/artifacts/runs/{A,B,A-repeat}`,logs thật,sourceidentity/provenance/reproducibility, `ml/artifacts/release/`. ZIPgốc giữngoàirepo; khôngchép236MBZIPvàoGit.

## DoD05 hiện tại và điểm dừng

|Mục|Bằngchứng|
|---|---|
|A/Btrain+eval2tập thật|Đã có vàkiểm lạimetric/fullONNXtest|
|Confusion/coveragePNG thật|Đã có cảA/B×2tập,đãxemPlantDocA|
|Parity200ảnhthật|Colab+localcùngđạt|
|Releasecandidate đủ, schema/LFS|Đã có; reviewerchưanghiệmthu|
|Same-seedrepeat≤1điểm%|delta0; bestweightstensor100%bằng|
|Nhãn/preprocess/API|Giữnguyên, khôngCONTRACTCHANGE|
|Fieldaccuracy/threshold85%|Chưacófield; threshold85%KHÔNGĐẠT, đãghiđúng|

Ba nhậnxétdomainshift: (1)Agiảm98.95→35.29% khiđổisangPlantDoc; (2)augmentationBkhôngcải thiệnaccuracyvàF1cònthấp hơnA; (3)confidence0.6chưalọcsaiđủ, cầnthêm dữliệuphânphốithực vàđánhgiáđộclập. Gợiýtrongphạmvi05: optionalCthêmPlantDocTRAIN644ảnh và/hoặcảnhfieldtrain, giữnguyênheldouttest; KHÔNGtựtrainthêm hoặcđưaPlantDoctest vàotrain. Người dùngchỉyêucầukiểmZIPởlượtnày, khôngfulltrainlaptop.

Dừngtriểnkhaichờreview05độclập. Khôngsửa3filequảnlý/review hoặcchạm06/Unity/firmware/Docker. Cácphần dưới là lịch sửchuẩnbị/sửalỗi, đượckếtquảmớiởtrênthaythếkhinóicònchờtrain.

---

# Handoff — Phase05: notebook Colab đã chuẩn bị, chờ train thật

- Ngày: 16/10/2026. Đã tiếp tục theo yêu cầu người dùng sau mốc0375400.
- **Trạng thái: 🟨 mã nguồn/notebook sẵn sàng giao; CHƯA hoàn thành hoặc review PASS Phase05.** Không mở06.
- Implementation R6: `877206c`. Snapshot notebook/handoff: commit chứa bản mới nhất của file này (`git log -1 -- docs/handoffs/PHASE-05.md`). Quản lý giữ AGENTS/TASKS/task-threads/docs/reviews; không stage các file đó.

## 1. Kết quả có thể sử dụng

`ml/notebooks/train_colab.ipynb` tự chứa25source files và contract trong ZIP nhúng, SHA256, newlineLF; upload đúng một file lên Colab, chọn GPU, Run all. Không cần upload repo/dataset hoặc token. `ml/README.md` có hướng dẫn; `ml/DATASETS.md` ghi nguồn/license/caveat.

Notebook gọi shell cài venv riêng, tải raw pinned, dedup/split, trainA/B/A-repeat, evalPV/PlantDoc, chọn best/threshold, exportONNX17/parity200ảnh/CPU100runs, ZIP kết quả. Không tự dùng tài khoản hoặc publish. Tùy chọn SAVE_TO_DRIVE=False mặc định; True cần người dùng cấp quyềnDrive trongColab. Drive lưu artifacts/checkpoints theo hashsource; raw/cache ở VM. Không có Drive thì checkpoint mất nếu VM bị xóa.

**Chưa chạy notebook trên Colab thật và chưa train đầy đủ trên laptop.** Người dùng chủ động muốn mang lên Colab. Không coi laptop thiếuGPU: cóRTX3050Laptop4GB; không dùng ESP32 deferred để miễnDoD05.

## 2. Dữ liệu thật đã kiểm

-18160PVcolor +746PlantDoc cà chua, archive/revision/blob/SHA trongprovenance vàmanifest. Không lấymodel/metrics/log bản cũ.
-FilePlantDoc dùngSHA256 toàn bộupstream path làm basename, giữ train/test vàfolderclass; manifest source→local/GitblobSHA1/fileSHA256. Không skip ảnh khó tải. Cachehỏng được tải lại, hash sai sauretry làm dừng.
-pHash64 Hamming≤4 toàn cục TRƯỚC split; gộp cùngPVleaf_id, quarantine xung đột nhãn. Đã sửa chuẩn hóa tênleaf theo loaderupstream (lowercase/bỏUUID/copy/extension). Bản trước đếm0mapped là lỗi triển khai, không dùng sốcũ để nghiệm thu. Bản mới11411/18160ảnhPV cómetadata leaf; ảnh chưa cómetadata chỉ bảo vệ bằngpHash.
-Sau lọc giữ10246ảnh: PVtrain6673/val1430/test1431; PlantDoctrain644/test68; field0. Loại8660ảnh; ảnhhỏng0. PlantDoc giữ membership splitgốc sau dedup. Các lớp thiếu support không tính mẫu sốmacro-F1; dự đoán sang lớp đó vẫn là lỗi.
-Kiểm độc lập bằngNumPy bitwise_count trên MỌI cặp khácsplit: khoảngcáchpHash nhỏnhất6 (>4), khôngleaf_id chung; kiểm lại746SHA/blob/pathmembership. `ml/artifacts/data_verification.json`.
-`data_audit.json`, `data_stats.md`, `provenance.json`, `plantdoc_files.json` commit; raw/download/splits/removed ởml/data gitignored.

## 3. Kiểm chứng đã chạy

```powershell
python ml/build_colab.py
ml/.venv/Scripts/python -m pytest ml/tests -q
#20passed,1warning ONNX legacy exporter;13s (logcuối12.81s)
ml/.venv/Scripts/python -m ruff check ml
#All checks passed
& 'C:/Program Files/Git/usr/bin/bash.exe' -n ml/run_all.sh
#exit0; chỉ syntax, KHÔNG chạy shell install/trainLinux
ml/.venv/Scripts/python -u ml/smoke_pipeline.py
#SMOKE_PASSED_NOT_RELEASE; randomweights +260ảnhsynthetic, workspace ml/data/synthetic-smoke-yyvwm5y9
#head3+fine2 trên20ảnhtrain. Ngắt sauepoch2 và4 rồiresume: modeltensors giống100% lần khôngngắt.
#completed-resume skip, eval2split,export/sample20/parity200synthetic/CPU100runs/package chạy được trongworkspace riêng.
ml/.venv/Scripts/python -m pytest ml/data/portable-check-final/ml/tests -q
#19passed,1skipped,1warning,16.10s; skip testcontainer-notebook vì ZIPsource không nhúng notebook vào chínhnó.
```

Smoke dùngrandomweights thayImageNet CHỈ bằngmonkeypatch trongsubprocess thử. Toàn bộPNG/model/sample/ZIPsynthetic nằmml/data, KHÔNG đưa vàoartifacts/release thật. `ml/artifacts/smoke.json` vàlog ghi rõSMOKE_ONLY, không xem0.1accuracy tronglog là kết quảML. Exportkiểmsynthetic softmaxdiff7.45e-9/argmax200/200 chỉ chứngminh đườngcode, KHÔNG thay releaseparity200ảnhthật.

Smoke chạysnapshot trước các chỉnhwrapper/sourceallowlist cuối (timestampZIP cốđịnh, bảnđồ nhãn đủ, thôngbáodownload và bảo vệZIPcũ). Train/resume/eval/export không đổi sau smoke. Portabletests cuối kiểm chínhallowlist/sourcehash hiện tại, gồmhai labelmaps.

Logs mới `ml/artifacts/logs/colab-ready-*.txt`; logs local-* cũ giữlịch sử, không thay logcuối. Notebook JSON/cellcompile/extract/sourcehash/shellLF kiểmđược; `colab_notebook_check.json` ghi SHA256file vàpayload. File68KB, SHA256 `3d90d3b988be737fa1caf8c8ae61b942af7301332d1af56abd47dd6b403bcd35`.

## 4. DoD05 và việc còn chờ

|DoD|Trạng thái|
|---|---|
|A/Btrain thật +metricPVtest/PlantDoctest|CHƯA CHẠY; người dùng chạyColab|
|Confusion/coveragePNG thật|CHƯA CÓ; chỉsmoke riêng cóPNGsynthetic|
|Repeat cùngseed ≤1điểm% metric thật|CHƯA CÓ; syntheticresume đã kiểm|
|ONNX17/dynamic/input/logits/parity200ảnhthật|CHƯA CÓ; exportlogic smoke đã kiểm|
|Release ONNX/SHA/labels/preprocess/card/20sample thật|CHƯA PHÁT HÀNH; LFS cósẵn patterns, khôngpush/public|
|CPUlatency100runs của modelthật|CHƯA CÓ; code timing smoke đã kiểm|
|Threshold/model_version/domainshift thật|CHƯA CHỌN; chờevalColab, không bịa số|

Bước người dùng: uploadnotebook →chọnGPU(T4/L4/GPUđược cấp)→Runall→tải `smart-garden-ml-results.zip`→gửi vềchat05. Không cầnđiệnthoại/ESP32 lúc này. Colab phải cóPython3.10–3.13 choPyTorch2.7.1; nếu runtime mới hơn, dùng phiênbảnruntime phùhợp. Notebook không tự nâng/hạkernel.

Tái chạy cùngsource/config/splits: checkpointcuốiepoch; completedrun kiểmconfig+hashsplits+hashbestweights. Không dùngcheckpointngoài do torch.load(weights_only=False) chỉ dànhartifacttựtạo. Nếu pipeline lỗi, giữlog/ZIPfailed và gửi về, không tuyênbốtrainxong.

## 5. Sửa sau review R6

|ID|Trạng tháiimplementation|Commit/evidence|
|---|---|---|
|R6MAJOR|FIXED, CHỜREVIEWER đóngfinding|`877206c` +safe basename/manifest đã cócheckpoint07065cb; táihiệnOSError22 ởlocal-plantdoc-download.txt; regressionquery/kýtựcấm/reserved/collision/membership/cache +download746đủ/hashes; reviewfile giữOPEN|

Cần reviewer chạy90-review.md trước nghiệmthu. Đã dừng tests/sharedstate, không cófulltrainbackground. KhôngchạmDocker/Unity/firmware/06/assetV3/bảncũ, khôngreset/stagefilequảnlý.

## 6. CONTRACT CHANGE và giới hạn

Không có. Giữ10nhãn đúngthứtự vàpreprocess256→224RGB/ImageNet/NCHW. Chọnbest theoPlantDoc-test vàthreshold85%trên≥10ảnh theo prompt; cóselectionbias, ghi rõ trongcard. Khôngđạt85% thìfallback0.6 với target_met=false, khôngclaim antoàn/đạt85%. Khôngfieldtựchụp, khôngaccuracyHonor.

Benchmarklaptop cũ trước dedup: A81.56s/B140.84s epoch12712ảnh, batch24workers0,40steps/warmup. Ướctính1.5–2.5giờ lúc trước là trước khi gộpleafđúng; splitmới train6673 nên ítảnhhơn, chưa đo lạithermal hoặcColab và khôngcamkết thời gianGPUđượccấp. Khôngchạybenchmarklại để tiếtkiệm việc khôngcần thiết.


## Sửa sau lỗi Colab thật — R7 BLOCKER

- User báo lỗi lần chạyColab đầu: venv gọi ensurepip --upgrade --default-pip exit1, trước train; không có ZIP vì lỗi trước khi vào run_pipeline. Đây là bằng chứng runtimeColab thật, nguyên nhân chi tiết bên trong ensurepip chưa có log đầyđủ.
- FIXED ở implementation, CHỜ REVIEW R7 và chạy lại trênColab. Không tự đóngfinding hoặc nghiệmthu05. Bản cũ d5caeea có20tests; bản sửaR7 có22tests.
- Tái hiện cơ chế trước sửa: ép venv.EnvBuilder._setup_pip ném SIMULATED_COLAB_ENSUREPIP_FAILURE thì with_pip=True thấtbại. Regression kiểm cùngfault nhưng create_without_pip tạo interpreter dùngđược; thêm kiểm sửa venv dở không xóa marker.
- `ml/bootstrap_env.py`: venv with_pip=False/system_site_packages=False, khônggọi ensurepip. Pipruntime (>=22.3) dùng --python vào đúngvenv để càipip25.0.1, sau đó cài dependencies bằngvenvpython. Không pipinstall vào kernelColab, khôngapt/sudo, khôngrestart, khôngxóa dữliệu/checkpoint.
- Lệnh thật: `python ml/bootstrap_env.py --destination ml/data/r7-bootstrap-smoke` thànhcông; riêngfaultsmoke monkeypatch _setup_pip luônnẻmlỗi rồi bootstrap ml/data/r7-ensurepip-disabled vẫn càipip25.0.1/dùngđược. Hai môi trường thửisolated WindowsPython3.12, không phải LinuxColab. Logs `ml/artifacts/logs/R7-{bootstrap,fault-smoke}.txt`.
- `ml/.venv/Scripts/python -m pytest ml/tests -q`:22passed/1ONNXdeprecationwarning/7.99s. Ruff PASS; bash -n exit0; generatednotebook/sourceSHA/manifest/embeddedbootstrap khớp. Logs R7-tests.txt/R7-lint.txt; metadata cuối trongcolab_notebook_check.json thaySHA notebook cũ ở mục3.
- Notebook đã regenerate toàn bộsourceZIP+manifest thật; sourcehash mới tạo thưmục/runtimeDrive khác, khôngváfilecũ/cheidentity. Nếu càiđặt lỗi trước run_pipeline, wrapper giờ đónggói console+manifest vào smart-garden-ml-setup-error.zip để dễ lấylog.
- Người dùng: giữ phiên GPU hiện tại, upload lại notebook đãsửa rồiRunall; không cần ngắt/xóa runtime. Lỗi xảy ra trướctrain nên không cócheckpoint huấnluyện đểmất. SAVE_TO_DRIVE là tùychọn cần tựchọn/cấpquyền nhưtrước. Không tự chuyển/checkpoint source cũ sangsource mới.
- Không fulltrainlaptop, không rerun smoke train/eval nặng vì thayđổi chỉbootstrap/wrapper; train/eval/export giữnguyên. Chưa chạy shellinstall/modeltraining trênColab thực saufix; cần người dùng chạy lại vàgửiZIP. DoDaccuracy/releaseparity/metric thật vẫn CHƯA CÓ. Cần90-review độc lập.


## Sửa lỗi Colab thiếu PROJECT

User báo NameError tại dòng console=PROJECT sau R7: cellrunner thiếu state bootstrap. Không suy đoán người dùng chạy sai; lỗi cho thấy wrapper phụ thuộc cell trước hoặc kernelstate chưa có. Bản sửa guard ở cellrunner tự chạy đúng bootstrap nhúng nếu thiếuPROJECT/SAVE_TO_DRIVE/sourceSHA hoặcscript khôngcòn; sourcekhác khôngđược dùngnhầm. SAVE_TO_DRIVE đãchọn đượcgiữ nguyên. Khôngpatch path/manifest cũ hoặc tạo sourcegiả.

Regression chạy đoạnkhởi tạo của chínhcellrunner trong namespace rỗng, xácnhận PROJECT/sourcehash/manifest vàkhôi phục khi SOURCE_SHA stale. Toàn23tests PASS/1ONNXwarning/7.60s, Ruff PASS. Logs project-init-tests.txt/project-init-lint.txt; notebookđãregenerate, hashcuối ởcolab_notebook_check.json. Khôngtrainlocal/khôngColabthực, chưa nghiệmthu05. Cách khắcphục ngay notebookcũ: chạycellkhởi tạo trêntrước rồicellrunner; dùngnotebookmới thìcellrunner cóthể tựkhởi tạo. Cần reviewđộc lập nhưtrước.


## R8 — backend Colab và chuyển sang notebook trực tiếp theo yêu cầu người dùng

- User gửi log thật: download/prepare thành công, pytest collection dừng khi importMatplotlib đọc MPLBACKEND=module://matplotlib_inline.backend_inline; gọimatplotlib.use(Agg) sauimport khôngcứuđược lỗi xảyra trongimport. Chưa train. Đây cũng là bằng chứng R7 đã qua bootstrap trênColab, kếtluận đóngfinding do quảnlý.
- Người dùng yêu cầu “train bằng notebook đi làm file .py lỗi hoài”, rồi chọn tự chạyColab để tôi sửa/kiểmkếtquả. Yêu cầu này ưu tiên prompt05 notebookwrapper: bản mới **ml/notebooks/train_colab_native.ipynb** dùng codecell thực thi trực tiếp, khôngvenv/shell/subprocess.py/pytest trong đườngtrain.
- R8 implementation FIXED, chờreview/Colabthật. evaluate.py đặt MPLBACKEND=Agg TRƯỚC importmatplotlib; shell/subprocess cũ cũng épAgg để regression. Subprocess kiểm đúng envmodule://matplotlib_inline.backend_inline vàinvalidsentinel. LocalMatplotlib3.10 chấpnhậnmodule:// lazily nên khôngtáihiện nguyênvăn lỗi importColab; giữtrungthực: userlog là beforethật, sentinel gây ValueError trướcfix, after cả2envimport/plotAgg đạt. Bằngchứng native_backend_check.json.
- Generator build_native_colab.py sinh các cell hiểnthị từ6canonicalsource(common/download/prepare/train/evaluate/export), bằngAST bỏimportnộibộ/CLI/ROOTfile, đổi main thành train_notebook(config,run,resume) vàexport_notebook(runs). Khôngexec source hoặc gọifile.py đểtrain. NotebookCell dùngnum_workers=0, configghi0; đây là thayđổi thực để tránhspawn/pickle notebookfunctions, khôngche sauworker2.
- Giữ nguyên MobileNetV3LargeImageNetV1/head3+fine12/AdamW/cosine/smoothing.1/AMP/seed42/earlystop/schema/orderlabels/preprocess/dedup/PlantDocmembership. Giữ PyTorch/torchvision/NumPy/Pillow sẵnColab, chỉpipcài package thiếu; khônghạkernel. Ghi versions thực vào native_identity.json. Reproducibility phải kiểm lại trênenvColab thực, không coi versions khácmôi trườngcũ là pinnedtươngđương.
- Native_id gồmSHA generator/canonicalcellsource/assets; dữliệu/cache dùnglại từwrappercũ cókiểmhash, khôngdùng metrics/checkpoint/splits cũ. Thưmục mới /content/smart-garden-native-<id>/ml; Drive tùychọn MyDrive/SmartGardenAR/phase05-native/<id>/artifacts. Native source/asset/versions đượcđónggói trongZIP, khôngvámanifest source cũ. Codecell càiđặttrước, sauđócommon,data,trainA/B/repeat,eval,export,results; người dùngRunall từđầu.
- Đã compilemọicell, regression noCLI/không.pytraining/allworkers0 vàPNG native; 28tests PASS/1ONNXwarning/29.30s. RuffPASS. Logs native-tests-final.txt/native-lint-final.txt.
- Smoke bằng CHÍNHcodecells native đãgiao, không lấy smoke shell làm bằngchứng: setup/common/definitions/trainingA/B/A-repeat/repro/completedresume/eval2split/exportONNX17/parity200synthetic/sample20/CPU100runs/package. Fixture260ảnhsynthetic,20train,head3+fine1,randomweights; canonicalmodelpretrained chỉbypass bằngharness ngoàinotebook. Khôngchạydownload/prepare thật trongsmoke, raw thật đãkiểmtrước. Kếtquả isolated ml/data/native-smoke-*; artifact model/card/results của smoke không ởrelease thật. native_smoke.json ghiSMOKE_NOT_RELEASE/nguồn/sourceid/tensorrepeat bằng100%, khôngclaim metrics hoặcparityreal200. Logs native-smoke-delivered.txt.
- Native notebookchưa chạy trênColab thực; cầnngười dùngupload bản native →GPU→Runall→gửi smart-garden-ml-results.zip. Nếu lỗi, notebookstep lưutraceback/statusFAILED vàcố đónggóiZIP. Khôngtựtraintaptopfull/mở06;Phase05 vẫn CHỜTRAIN/EVAL/REVIEWTHẬT.
- Các phần wrapper trong handofftrước là lịch sử, bảnnative là hướnggiao hiện tại. Metadatahash/codecellcount cuối ởnative_notebook_check.json. Không sửaTASKS/AGENTS/task-threads/reviewfile.
