# Review độc lập chất lượng bộ đếm quả — 03/11/2026

- Reviewer: `/root/fruit_quality_review_1103`, gpt-6.1-sol/high. HEAD nền `1e096dc76a9621c05db98872fdd62c10d0ab4979`; nguồn đang ở working tree chưa commit.
- **Kết luận tại checkpoint source/protocol: CODE PASS WITH NOTES; chưa nghiệm thu chất lượng và không promote.** Chưa có inference được reviewer chạy, chưa có manifest exhaustive positive khóa, chưa có positive/negative holdout độc lập. Không khẳng định đã giảm nhận nhầm lá/nền.
- Đã đọc AGENTS, TASKS, task-threads, hợp đồng, prompt90-review, ADR-007 và review yêu cầu03Nov. Chỉ đọc nguồn/ảnh, hash, XML và chạy stdlib pure tests. Không Unity/GPU/NN/train/services/ADB/hardware; không sửa implementation, stage, commit, push hoặc cleanup. Task05/revision02/baseline bệnh không được chạy hay thay đổi.

## Kết quả kiểm độc lập

| Mục | Kiểm chứng | Kết quả |
|---|---|---|
| Evaluator | `python -m unittest -v tests_pure` tại `ml/experiments/fruit20261103` | 19/19 PASS; lượt cuối0,004s. Không import NN. |
| Metric tính tay | 4ảnh, TP1/FP3/FN1; FP trên2ảnhâm là2 | Precision0,25; recall0,5; MAE1; bias0,5; FP/image0,75; FP/negativeimage1; FAR0,5 đúng. |
| Kiểm bất biến độc lập | Đảo thứ tự rows/predictions; phản chiếu Y đồng thời GT/predictions | Các summary giữ nguyên. IoU NaN/±Inf/0/>1 bị từ chối. |
| Tính đầy đủ output | Đọc test và tự chạy | Thiếu ảnh âm với `[]` bị từ chối; box trùng là FP; số đếm khớp nhưng box sai vẫn FP+FN. Precision/recall thiếu mẫu số là null. |
| Model đóng gói | Hash file ONNX thật, đọc provenance/NOTICE/full notices | SHA256 đúng `0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a`. Giữ xung đột cardGPLv3/metadataAGPL3.0 và datasetCC-BY-NC-SA4.0. Không coi HF cardMIT của candidate khác là giải quyết quyền Ultralytics. |
| AgRob archive | Hash và parse toàn449XML bằng stdlib, không chạy code upstream | MD5 `890666716924415720f073b06a9a02a3`; SHA256 `c35d282373ac76ddc9889a8c300e5fc5b959462bb083fe77adcd7b0729c94766`.6084boxes hợp lệ trong1280×720:5594unriped/276breaking/184reddish/30riped;2227occluded=1. |
| 20ảnh lá có sẵn | Xem trực tiếp đủ20raw `ml/artifacts/release/samples/*.jpg` | Không thấy quả; GT[] leaf_only hợp lý cho development regression. Không đánh giá nhãn bệnh. Capturegroup chưa rõ, không là field holdout. |
| 14âm AgRob | Xem từng raw1280×720 `tomate_barroselas_20200806_0142.jpg`…`0155.jpg`, không chỉ montage | Cảnh ngoài nhà kính/cỏ/bụi/đất/trời, không thấy quả nhận diện được; GT[] background regression hợp lý. Cùng cảnh liên tiếp, giữ chung capture/near-duplicate group. |

## Finding và giới hạn phải giữ

| ID | Mức | File:dòng | Tái hiện / ảnh hưởng | Xử lý cần có |
|---|---|---|---|---|
| FQ-R1 | MAJOR về GT trước benchmark | `ml/experiments/fruit20261103/data/agrob/tomate_barroselas_20200806_0000.jpg.xml:15`; `data/agrob/tomates_2020-08-06-11-35-15_side_0068.jpg.xml:15` | XML0000 chỉ4box, nhưng raw còn quả nhìn thấy quanh pixel(690,466),(715,688). Side0068 XML5box còn thiếu quả che một phần khoảngx350–410,y170–270 và cụm cắtbiên trên/phải x1200–1279,y0–55. Raw có thêm quả nhận diện được theo policy visible-fruit của ADR. Giữ nguyênXML làm exhaustive sẽ biến detection đúng thành FP, sai precision/countMAE và lựa chọn threshold. Đây là audit trước khi xem prediction. | Không tự đánh `exhaustive_reviewed` từ XML. Bổ sung/review toànảnh trướcscore hoặc giữ `upstream_partial` ngoài scalar precision/countMAE/promotion. Contact sheet không đủ xác nhận exhaustivepositive. |
| FQ-R2 | MAJOR nếu gọi holdout; protocol hiện đã chặn | `ml/experiments/fruit20261103/PROTOCOL.md:18` | Record nói hai ngày06/08Aug nhưng cả297prefix`tomate_barroselas_20200806` và152prefix`tomates_2020-08-06-11-35-15_side` đều ghi06Aug. Chưa recover day08/plant identity; video có~60%overlap. Không có chứng cứ hai prefix là hai nhóm cây độc lập. | Protocol hiện bảo thủ allAgRob một groupdevelopment là đúng. Không randomframe split; không dùng14ảnhâm tương quan làm14captuređộc lập hoặc gọi dữ liệu này generalizationtest. |
| FQ-R3 | Điều kiện pipeline trước promotion | `unity/SmartGardenAR/Assets/_Project/Scripts/AR/ArGardenRuntime.cs:615`; `ml/experiments/fruit20261103/PROTOCOL.md:10` | App crop khungvuông, Graphics.Blit về512 rồi detectorPrepare upscale640. RawAgRob1280×720→letterbox640 không trải cùng preprocessing/crop. PIL mô phỏng chưa chứng minh parity Graphics.Blit/color trên Unity. | So baseline/candidate trên cùng canonical512 và GT đã biến đổi tương ứng; kiểm tensorUnity thực/backend/latency sau grant. Rawrun chỉ diagnostic. |

Gap pooled FP/negativeimage đã gửi tác giả và được sửa tại `evaluation.py:131`; reviewer tự tính lại case4ảnh cho1,0 PASS. Không giữ gap đã sửa thành finding mở. Source detector hiện không tìm được lỗi cụ thể transpose/RGB/classmapping/NMS gây lá→quả: RGBNCHW/top-down, padding114, score0,45 và classagnosticNMS0,45 hợp ADR. Điều này chưa loại trừ lỗi runtime hay domain shift.

## Gate tiếp theo

Manifest phải giữ SHA byteảnh, provenance/license/revision, policy full/partialvisible và reviewer; khóa digest trước inference. Validator ngăn SHA/capture/origin/near-duplicate group vượt split, nhưng không tự chứng minh metadata đúng hoặc SHA khớp file thật: runner/reviewer vẫn phải xác minh. Đổi nhãn sau xem score không được dùng lại cùngholdout.

Protocol hiện đăng ký gridscore0,45/0,60/0,75/0,85/NMS0,45, recallguard≤0,02absolute và countMAE không tệ hơn; chỉ calibration khi đủ validation/test độc lập. Small publicregression không đủ promotion, kể cả FAR0. Không HSVgate loại quảxanh, không chọnthreshold chỉ để giảmFP mà bỏrecall, không đổi release/API/disease model.

Checkpoint hash nguồn đã đọc: evaluator`0e55a54b411ec7ab5d41a559f489927415befc7884c685d58e9708d319fffc14`; tests`d3545fe9b28ecb72914169413c02230e75ec76381cf6025114c6e2dc5d599182`; detector`1ed32f67bb22d76a144f2ecb7e48d2e94a6f72420417e4d9e1a6da17702c3b9f`. Protocol vẫn được tác giả bổ sung GT findings; review này chưa là freeze dataset hoặc grantCPUinference.

## Review crop và GT thủ công trước score

Manager giao reviewer kiểm tối đa12crop dương, không inference/tuning. Tác giả tạo8crop150×150 từ raw rồi BILINEAR về512, chọn trướcscore; giữ raw/XML gốc. Reviewer đã xem trực tiếp cả8crop512 và đọc `manual-positive-labels-draft.json`, đối chiếu `canonical-candidates.json`:

| Crop ID | Kết quả độc lập trước score |
|---|---|
| `agrob-positive-unriped-0`, `unriped-1` | Đề nghị loại. Crop tối/cắt qua quả, còn mảnh xanh ở trái khó xác lập đủ extent/identity. Riêngunriped0 cắt vùng quả quanhraw(690,466), không đủ cơ sở gọi draft2box exhaustive. |
| `agrob-positive-breaking-0`, `breaking-1` | Đề nghị loại. Quả tối/che khuất và patch xanh quanh mainfruit dễ không thống nhất1vs2; không gán pseudo-exhaustive để đủquota. |
| `agrob-positive-reddish-0` | Chấp nhận2quả nhìn thấy: quả giữa bị lá che và quả cắt phải. Bboxdraft phù hợp; xMax của box cắt phải phải là512 theo continuousxyxy, thay511. |
| `agrob-positive-reddish-1` | Chấp nhận3quả: giữa, cắt trái, dưới; bboxdraft phù hợp visibleextent. |
| `agrob-positive-riped-0` | Chấp nhận3quả: mảnhđỏ trên bịche, xanh giữa, đỏ/phảicrop; bboxdraft phù hợp. Không suy maturityGT từ ID. |
| `agrob-positive-riped-1` | Chấp nhận6quả, gồm cácquả cắt trái/dưới; bboxdraft phù hợp. yMax của box cắt đáy phải là512 thay511. |

Reviewer dùng stdlib xác minh8rawcopy bằng đúng byte member trongZIP, rawSHA/canonicalSHA đều khớp index, PNG đều512×512, mọi crop vuông nằm trongraw1280×720, box nằm trong512. Chưa kiểm PillowBILINEAR bằng UnityGraphics.Blit; ảnh150→512 không thêm chi tiết, chỉ là diagnosticcrop và không chứng minh phonecameraquality.

Sau sửa ID-path validation và metric poolednegative, reviewer tự chạy lại `python -m unittest discover -s ml/experiments/fruit20261103 -p tests_pure.py -v`: **23/23PASS,0,004s**. Module runner chỉ import stdlib/evaluator khi puretest; không loadNN. Runner kiểm grant owner/model/manifest/expiry trướcNN imports, CPU-only/development-only; reviewer chưa được grant để chạy nó.

Trạng thái: bốn positive sáng/14quả đã được kiểm thị giác ở draft; còn chờ tác giả áp dụng exclude/bboxboundary, tạo manifest+label lock cuối và reviewer xác minh digest. Cáccrop khác nếu thêm phải tiếp tục chọn/review trướcscore.34âm vẫndevelopment; toànAgRob cùnggroup. Không có apppromotion hoặc thresholdcalibration từ bộ này.

### Bổ sung crop xanh trước score

Reviewer tiếp tục xem trực tiếp4crop `agrob-positive-green-supplement-0..3.png` và `manual-green-labels-draft.json`, nâng tổngcropdương đãxem lên12, chưa có inference:

- Chấp nhận supplement0=3quả vàsupplement1=3quả, draftbox phù hợp; supplement1 có2quả cắtđáy được giữ đúngpolicy. Không suy maturityGT từ tên ID.
- Loại supplement2/3 trướcscore. Supplement2 box`[0,246,159,379]` có dấu haiquả bêntrái chồng nhau, clustertrên/phải khó thốngnhất2vs3quả. Supplement3 blobgiữa tại`[111,155,299,335]` có thểgộp haiquả. Reviewer không xác nhận exhaustive cho cáccluster này.
- Stdlib kiểm cả4raw bytecopy==memberZIP, raw/canonicalSHA, PNG512×512, squarecropbounds vàboxbounds PASS.

Kết quả kiểm nhãn đề nghị trướclock:6positive sáng/20quả (2/3/3/6/3/3), loại6crop mơhồ trướcscore;34negative giữdevelopment. Tác giả cần lưu exclusionreason và snapshotdraft, không thaycoords/nhãn theo prediction. Còn chờ manifestcuối để kiểm digest/count/sourcegroups; chưa cấp hoặc sử dụng quyềnNN.

## Khóa manifest cuối — độc lập xác minh trước inference

**LOCK CHECK PASS** cho `ml/experiments/fruit20261103/locked-regression-manifest.json`. Reviewer đã đọc lock/rejected/freeze script và tự tính lại bằng stdlib:

- Canonical manifest SHA256: `1b20a24924d0a0603c9390dda6cefb38ecc95cfce726b3956ad30ffe35d4a79f`.
- File manifest SHA256: `7b8eb8d9592dc374951e704d6962ca0cfc61bee8cae756b6c40e0993d50329d6`.
-40ảnh:20leaf_only,14background,6fruit;20GT boxes trên6positive đúng IDs/count2/3/3/6/3/3 đã review; mọi normalizedbox khớp chính xác draft đãduyệt và3boundary511→512.
- Đã xác minh SHA của cả40raw/canonical, PNG512×512; rawAgRob bằng byte memberZIP, rawPV bằng byte một trong20packagedsamples đã xem.6IDrejected không nằm trongmanifest, có reason loại trướcscore.
- Tấtcả split=`development`; chỉ2sourcegroups bảo thủ, toànAgRob cùngcapture/origin/near-duplicate group. Không positive/negative holdout, không tuning/calibration hoặc apppromotion.

FQ-R1 được xử lý cho **đúng6crop/20GT trongmanifest này** bằng manualreview vàloạicropmơhồ; XMLupstream vẫnpartial và nguyênbyte, không coi449ảnh cóexhaustiveGT. FQ-R2 được chặn bằng allAgRobdevelopment. FQ-R3 Unitycapture/backendparity vẫnchưađạt; CPUdiagnostic không thay cổng đó.

Source/label lock đủ để manager xem xét cấp **một lượt baselineCPU fruit-only có giới hạn**, nếu tài nguyên đãđược bàn giao. Reviewer chưa chạyNN, không cấpgrant thaymanager và không dùng source/protocolPASS làmqualityPASS.

## Audit độc lập baseline CPU đã lưu — không inference lại

Manager cấp author chạy `runs/baseline-cpu-01`; reviewer chỉ đọc artifact và tự tính bằng stdlib, không loadNN:

- Runmanifest có cùng nội dung và canonicaldigest đãkhóa; khác byteformatJSON so filegốc do táixuấtJSON là bình thường, khôngđổiGT. Predscanonicaldigest`246784a873d7236978b68f3e7078ec37c5e8f50d4c323ec313aa83c90c462bd6` khớpmetrics.
-8sourceSHA trongsource-lock khớpfilehiện tại, modelSHA khớp`0de233be…`.80NPY (40input/40output) đọc header bằngstdlib: little-endianfloat32,C-order, shape1×3×640×640 và1×10×8400, payloadSHA khớpruntime; mọi float hữu hạn vàinput nằm0–1.
- Reviewer tựdecode cả40rawoutput tensors, chọnscore0,45/classmax, NMSclassagnostic0,45, mapbbox rồi đốichiếu predictionsJSON: count,class,score vàbbox khớp (bboxdifference<1e-12). TựghépIoU0,5 một-một vàtính từngảnh TP/FP/FN/count_error khớpmetrics.

| Metric phát triển | Reviewer tái tính |
|---|---:|
| TP / FP / FN |7 /1 /13|
| Precision / recall |0,875 /0,35|
| Overall40ảnh countMAE / bias |0,3 /−0,3|
| **Positive6ảnh countMAE / bias** |**2,0 /−2,0**|
| Negative34ảnh FP/image / FAR |0 /0|
| Wilson95 FAR theoảnh |[0;0,1015145542]|

**Diễn giải:**34ảnhâm làmoverallMAE nhỏ; không lấyMAE0,3 đểchepositiveMAE2,0 hoặc13/20quả bịsót. NegativeFAR0 chỉ là khôngtáihiện lỗiuser trêndevelopment này; khôngchứngminh antoàn ngoài vườn/desktopcamera. Wilson theoảnh khôngsửa đượctươngquan14framebackground cùngcảnh.

Reviewer đãxem đủ6overlay vàđốichiếuảnhcropđãkhóa. FPduynhất ở`agrob-positive-riped-1`, prediction2, confidence **0,5500710606575012**, bbox`[0,0.5066054344,0.3672513247,0.9334420204]`, bestunmatchedIoU≈0,4333735593. Box phủcụm/quả chồng nhau, làlỗilocalization/merge, **không phải lá/nền bị nhận thànhquả**. KhôngđổiGT hoặcIoU sauxemscore đểbiếnFP thànhTP.

RuntimeghiCPUExecutionProvider,ORT1.23.2,10,156s đo trongrunner; parentwall~11,13s theoauthor. Reviewer xácminhfile/source, khôngtựđo lạiNNlatency. `monitor-validity-audit.json` côngnhận peak4,38MB chỉ làvenvlauncherPID, khôngđo interpreterNN thực: **≤1GiB peakRAM chưađược kiểm chứng**, khônggọimemorycapPASS. KhôngchạyNNlại chỉ đểthaylabelbằngchứng.

Unitytest-only source banđầu`FruitQualityRuntimeTests.cs` đượcđọc trướclaunch:forceCPU vàrequireGPU+assertbackend/noFallback đúng;6positive+2background+2leaf=10CPU,40GPU, đúngcap50; normalizedY/one-to-onecomparehợp lý. Reviewer đãyêucầupin predictionsartifacthash ởchỗđọcexpectedJSON vàđốichiếuf32Prepare vớiORTinputs trướckhigọitensorparityPASS. Fileđangđượcauthorbổsungpixelcaptureproof; chưareviewnguồncuối/chưachạyUnityđộclập. CanonicalPNGparity khácchứngminhactualTakeCapture+HUD/3Dclean, vàkhácqualitycandidatepromotion.

Sourcefollow-up: author đãthêm`ExpectedPredictionsFileSha` vàassert trướcparse expectedJSON; reviewer tựhashactualpredictionsfile được`83488c689da943d1123b102238fbeb3159b263a6a5f9047e9c509b24e34d104d`, khớpconstant. Gapfreezeexpectedtargetđãđóng. Canonicalparitytestsource hiệnchưa cófindingblocker; runtime/tensorparity vàactualcaptureproof vẫnchờrun/evidence, không lấysourceinspection thayPASSruntime.

## Unity canonical parity — audit artifact độc lập

Author hoàn tất run`unity/evidence/fruit-quality-20261103/unity-parity-01`; reviewer chỉđọcfile, khôngchạyUnity/GPU/NN. ĐãtựparseXML/backendsummary, đọc40f32Prepare và40ORTinputNPYpayload, so từngfloat, kiểmSHA, rồi tựghép50JSONoutput một-một theo class/score/bbox vớiORTbaseline:

| Kiểm độc lập | Kết quả |
|---|---|
| `results.xml` |1/1PASS,0FAIL; methodđúngcanonicalparity; test-case23,725072s, tổngtest-run23,7799502s. |
| Backend thực tế |10CPU,40GPUCompute;40GPUfallbacknull. Đúng50forwards tronggrant. NVIDIA RTX3050LaptopGPU/Direct3D12 đượcghi trongsummary; khôngsuyHonorefficiency. |
|40Prepare tensors | MọiSHA/f32length vàper-imagechanged-floatcount khớptensor-parity-audit. Maxabsdelta **3,2782554626464844×10⁻⁶**; **0/40bitwiseexact**. Đây lànumericalparity, khônggọi identicalinputbitwise. |
|50CPU/GPU outputJSON soORT | Count/classkhớp, one-to-onebbox/score trongtolerance; reviewer tínhmaxbboxdelta **2,1484912104963172×10⁻⁷**, maxscoredelta **2,161363220176682×10⁻⁶**. |
| Production/protected source | Tựhash43productionCS và28protectedfiles tạiworkingtree, tấtcảkhớpbefore snapshots; model/manifest/PNGhash khớp. |

**Kết luận canonical backend numerical parity PASS trên40ảnhdevelopment đãkhóa**, dựatrênauthorrun vàreviewerfileaudit. Không phải reviewer tựchạyUnity, không phảichấtlượngcandidatePASS. Backendsummary vẫnghi`capture_resize_parity_proven=false` đúngphạmvi: LoadImagePNG→actualPrepare→CPU/GPU kháclivecamera/screenframe→HideCaptureOverlays→EndOfFrame→ReadPixels→Graphics.Blit512. TestactualTakeCapture/ảnhHUD/3Dsentinel đangđượcauthorchuẩnbị theo grantzero-NN riêng; chưacóbằngchứng đểđóngcổngactualcapture.
