# Fruit quality — review độc lập 04/11/2026

**Artifact audit PASS; CamThink không đạt gate thay model. Chưa tái hiện hoặc chứng minh giảm lỗi lá/nền của user.** Reviewer chỉ đọc source/artifact, chạy Python stdlib/pure tests và SDKaapt2/apksigner kiểm APK saugrant. Không chạy NN, Unity, GPU, ADB, hardware hay services; không sửa implementation, baseline, nhãn, threshold hoặc release. Author `/root/finish_fruit_1104` xác nhận run `camthink-cpu-01` đã hoàn tất, exit0 và ổn định trước audit.

Đã đọc AGENTS, TASKS, task-threads, contracts, ADR007 và các review fruit/Field Lens03Nov. Field Lens13/13 independentPASS là kiểm phần mềm/UI trước đó, không nghiệm thu detector hay mỹ thuật thay user. Reviewer không tự build; sau authorhandoff và managergrant đã kiểm APKread-only tại phần cuối. Author giữ Unity tuần tự theo managergrant.

## Bằng chứng tự kiểm, không inference lại

Lệnh `python -B docs/reviews/evidence/fruit-quality-20261104-independent/audit_candidate.py` đọc NPY bằng `ast`, `struct`, `array` và đọc metadata protobuf trực tiếp từ byte ONNX; không import NumPy/ORT/PIL hoặc code runner. Kết quả lưu ở [candidate-artifact-audit.json](evidence/fruit-quality-20261104-independent/candidate-artifact-audit.json).

- Model12267397bytes, SHA256 `2e5bb52ed7e7d7bc06da624f9cd9f5c188e7604a7f89b3c38c9077fa5db333eb` khớp nguồn, plan và embedded metadata; ba sourceSHA trong run lock khớp file hiện tại.
- Run manifest có cùng nội dung với label lock03Nov, canonicalSHA `1b20a24924d0a0603c9390dda6cefb38ecc95cfce726b3956ad30ffe35d4a79f`. Cả40canonicalPNG có SHA đúng và512×512;20lá/14background/6positive với20GT. Tất cả là **development**, không holdout. Quan hệ train của candidate với các nguồn này chưa biết.
- Đọc40outputNPY `<f4`, C-order, shape1×7×8400 và40baselineinputNPY1×3×640×640: header/length/payloadSHA đúng, hữu hạn, input0–1. Candidate runtime ghi chính xác inputpayloadSHA baseline cho cả40ảnh; source runner còn assert `np.array_equal` trước mỗi forward.
- Reviewer tự decode ba scoreclass, threshold0,45, NMS class-agnostic0,45 ở tọa độ chưa clip, clip/map về normalizedbox. Mọi class/score/bbox/count khớp chính xác predictionsJSON; predictionscanonicalSHA `4727d2346b72535e769505b43ff86b5d3e825f8aa3ff785f8b0066cdb600bb2e`.
- Reviewer tự ghép IoU≥0,5 một-một theo score, đối chiếu TP/FP/FN/count_error từngảnh đều đúng. `python -B -m unittest discover -s ml/experiments/fruit20261103 -p tests_pure.py -v`: **23/23PASS,0,007s**; không loadNN.

## Chất lượng trên bộ development đã khóa

| Chỉ số | Laboro baseline đã review03Nov | CamThink, reviewer tái tính04Nov |
|---|---:|---:|
| TP / FP / FN |7 /1 /13|14 /3 /6|
| Precision |0,875|0,823529|
| Recall |0,35|0,70|
| CountMAE trên6positive |2,0|0,5|
| Signedbias trên6positive |−2,0|−0,5|
| CountMAE gộp40ảnh |0,30|0,075|
| FP trên34negative / FAR |0 /0|0 /0|

Candidate cải thiện recall và positiveMAE, nhưng FP tăng1→3 và precision giảm khoảng0,05147absolute. Gate trước run tại `ml/experiments/fruit20261103/run_camthink_diagnostic.py:65` ghi reject khi FP tăng; do đó **không promote**, không chỉnh threshold sau score để lách gate. OverallMAE nhỏ bị34âm làm loãng; positiveMAE0,5 cũng không có nghĩa localization đúng: haiảnh đếm khớp vẫn mỗiảnh có1FP+1FN.

Reviewer xem trực tiếp ba canonicalcrop có unmatchedprediction và đối chiếu bbox:

| Ảnh / prediction index | Confidence | BestGT IoU | Diễn giải thị giác |
|---|---:|---:|---|
| `green-supplement-0`,2 |0,871917|0,435588|Box lấy phần dưới của quả xanh bịche bêntrái, extent quá nhỏ |
| `reddish-0`,0 |0,899583|0,242393|Box lấy phần dưới của quả giữa bị lá/cành che, extent quá nhỏ |
| `reddish-1`,1 |0,620348|0,368529|Box lấy phần trên của quả xanh dưới ảnh, extent quá nhỏ |

Đây là FP theo policy bboxIoU đã khóa, tại vị trí quả; **không phải bằng chứng lá/nền thuần bị gọi là quả**. Không đổiGT/IoU sau prediction. BaselineFP cũng là localization/merge trên ảnhpositive. Cảhai model đều0FP trên34âm nên bộ này chưa tái hiện caseUnitydesktop user và không đo được giảm lỗi đó. Wilson95upperFAR theoảnh≈0,1015;14background là một cảnhvideo tươngquan, CI theoảnh không tạo thêm capturegroup độc lập. Sáucrop150→512 không chứng minh quality ảnh camera/điện thoại.

## Provenance, license và tương thích

[Trang publisher CamThink](https://www.camthink.ai/developer-center/models/yolov8-tomato-detection/) được reviewer mở lại04Nov: YOLOv8n, input640, ba nhãn Fully-ripe/Semi-ripe/Unripe, ONNX11,7MB, cardMIT. Source snapshot và downloadURL/finalcontentaddress/SHA lưu tại `docs/reviews/evidence/fruit-quality-20261103-sources/camthink-source-summary.json`.

Metadata đọc trực tiếp từ đúngONNX khớp `runs/camthink-cpu-01/model-audit.json:10`: **AGPL-3.0**, Ultralytics8.4.115; tên trainingdata chỉ là `/content/dataset/data.yaml`, chưa có dataset/license/revision/split tái dựng. MITcard không giải quyết xungđột license hoặc trainingprovenance. Đây là điều kiện chặn redistribution/promotion hiện tại, không kết luận pháp lý về mọi cách dùng. Model vẫn nằm evidence, không resource release.

Classmap embedded tại `model-audit.json:16` là0Fully-ripe/1Semi-ripe/2Unripe, phù hợp thứ tự màu đỏ/vàng/xanh của app ở mức tên nhãn. Runner chỉ pad ba channel−1 để dùng decoder baseline (`run_camthink_diagnostic.py:97`), không giả sáuclass hoặc maturityGT. Dataset khóa không có nhãn maturity nên **chưa đánh giá đúng màu/cỡ**, và không suy độ chín sinh học từ tênclass/crop. Production `FruitPhotoDetector.cs:61` vẫn đòi output10channels và dùng model Laboro; candidate7channels không thể thay file thẳng. Chưa có Unity importer/backend/parity/cancel/latency/memory regression cho candidate, không dùng parityLaboro03Nov thay candidatePASS.

Preprocess comparison dùng cùng canonical512→floatbilinearRGB/NCHW640, không đổi crop hoặc input để thiên vị candidate. Diagnostic này chỉ kiểm điều kiện input chung; không chứng minh pipeline training của publisher hoặc runtime camera đã tươngđương.

Runtime author ghi CPUExecutionProvider,ORT1.23.2,40forwards,2threads,6,828s trong runner, peakworking-set169721856bytes của **actual interpreter**. Reviewer kiểm source `memory()` gọi GetCurrentProcess và artifact, không tự đo NN. Không so6,828s với baseline10,156s thành camkết tốcđộ vì khác lượt đo; không suy GPU/Honor performance.

## Cổng actual capture và bước tiếp

Source test `FruitQualityRuntimeTests.cs:95` dùng TakeCapture thực, WaitForEndOfFrame/ReadPixels/Graphics.Blit, sentinelHUD/3D và scene token precancelled. `FruitPhotoDetector.cs:27` throw khi token hủy trước Prepare/ModelLoader/Worker; source đủ cơ sở zeroNN cho diagnostic này. Pixel kiểm25vịtrí của controlledscene là kiểm màu/hình học có giới hạn, không fullimagebitwiseparity hoặc phonecamera.

Lượt01 tại `unity/evidence/fruit-quality-20261103/actual-capture-01/results.xml:43` là **0PASS/1FAIL** vì helperScreenPixels đọc framebuffer ngoài drawingframe. Giữ nguyên lỗi thật; tác giả chỉ thêm hai `WaitForEndOfFrame` cho ảnh thamchiếu trong test, không sửa TakeCaptureproduction.

**ActualCapture02 controlled-scene artifact audit PASS.** Author chạy nonbatch Unity6000.6/D3D12/Gamma và bàn giao `actual-capture-02`: XML1/1PASS, process exit0. Reviewer chỉ chạy `python -B docs/reviews/evidence/fruit-quality-20261104-independent/audit_capture.py`, tự giải mã PNG bằngstdlib, xác minh CRC/filter và sample tọađộ, đồng thời xem ảnhvisible/captured:

- Screen1080×1920, actualcrop(x230,y650,620×620)→productionBlit512. Tự đếm ảnhvisible có32400magentaHUD/69120cyan3D; ảnhcapture512 không còn pixel thuộc hai sentinel theo cùng tiêu chí. Cảhai sentinel hiện rõ trong vùngcrop trước chụp.
- Tự đọc25sample RGB từ clean-screen và capturedPNG theo crop/toạđộbottom-up: tấtcả khớp, maxbyteDelta0, đúng JSON. Không giả đây là kiểm mọi pixel hoặc BILINEARbitwiseparity; vùngpatch phẳng có giới hạn.
- Sourcehash hiện tại **74/75CS** khớp snapshot và **28/28protected** khớp. SoleCS thay sau capture là `Phase09Build.cs`; authorrestoration ghi75/75đúng tại lúc kếtthúc trước khi thêm wrapper. Reviewer đã loại đúng blockBuildFieldLens mới khỏi currentbyte và tái tính SHA `eadf715ce72d42f114aba86a927a5a313cb7cbd95d800805a1085c1170292446`, khớp before; không gộp thayđổi sau run vào lời khẳngđịnh75/75current.
- [capture-artifact-audit.json](evidence/fruit-quality-20261104-independent/capture-artifact-audit.json) lưu XML/hash/pixelcounts độclập. Reviewer không tự chạyUnity hoặc NN. Đây là chứngcứ actualTakeCapture trêncontrolledscene, không là physicalcamera/fieldquality và không tái hiện caseuser.

## Review wrapper build-only sau capture

Manager yêu cầu review trước cấp build. `unity/SmartGardenAR/Assets/_Project/Editor/AR/Phase09Build.cs:28` chỉ thêm `BuildFieldLens()` gọi BuildTo cũ với APK `Builds/SmartGarden-v2-field-lens-20261104.apk` và evidencefolder riêng. Kiểm byte-reconstruction ở trên chứng minh ngoài đúng wrapper này không có thayđổi so snapshotcapture. Licenseguard, expected Bootstrap/Main/AR scenes, Android Development build và cleanupresource tạm vẫn nguyênbyte. Không thấy blocker source/scope mới; kếtluận này chưa là build/signature/packagePASS. Root điều phối build riêng, reviewer không tự khởi chạy hoặc cấp quyền thaymanager.

Để đánh giá đúng yêu cầu user, cần ảnh gốc/capture thực tái hiện lá/nền bị nhận nhầm trong Unity, cộng positivequảxanh/chekhuất và negativeđất/nền đa cảnh có exhaustiveGT, grouping/split riêng trước score. Một ứng viên tốt hơn trên development vẫn cần provenance/license rõ, holdout độc lập, nhãn màu, Unity/backend/capture parity và performance trước release. Không tự mở training/modelbệnh/Task05 hoặc hạ gate bằng sample nhỏ.

## APK Field Lens — audit độc lập sau build

Manager cấp reviewartifact khi author buildxong. Reviewer tự chạy `unity/tools/inspect_apk.py` đã đọcsource, dùng aapt2/apksigner SDK36.0.0, với evidencefolderriêng `docs/reviews/evidence/fruit-quality-20261104-independent` và buildreport author; không ghi đè evidenceauthor. Tiếp đó chạy `audit_apk.py` trong folderreview để tự tính hash, kiểm ZIPCRC, source/currentbytes, sixoldAPKs và chứngthư:

- **PASS artifact/package/signature** cho `unity/SmartGardenAR/Builds/SmartGarden-v2-field-lens-20261104.apk`:139132782bytes, SHA256 **`227ae81a0c382233148bb925ff836440c776a2739a73bedb224c8ea07bb1977d`**. BuildreportSucceeded/0errors/148,7279501s là authorrun, không phải reviewerbuild.
- Manifestpackage `com.smartgarden.ar.v2`, ARM64-only/IL2CPP,minSDK26/targetSDK36, INTERNET+CAMERA; không yêu cầu ARCore, không phone-state/legacy-storage permission. **Development/debuggable=true, cleartexttraffic=true**; giữ đây là builddemo, không gọi productionhardened hoặc hiệu năngrelease.
- Reviewer tự `apksigner verify --verbose --print-certs`: v2signatureverified; certificateSHA256 `f434f3715fb5031df606cfb5abde40b1bbd5f10d841e09a774a8ba2d43f224e0`, khớp cả APKleaf-photo-r2 và fruit-count02Nov do reviewer tự verify lại. Signaturecontinuity cho phép đánh giá packageartifact; không có thao tác install hoặc chứng minh dữliệu trên điệnthoại đãbảotoàn.
- **2196/2196** hashsource/assets/packages/settings khớp snapshottrướcbuild sauauthorrestoration; tựhash **6/6APKcũ** vẫn đúng beforelock, không ghiđè. Privategeneratedresource cùngmeta không còn ởsource. Không đọc/in giátrịlicense; licensebuild/logaudit chỉ đối chiếu boolean tác giả, không tuyên bố độc lập táiquét secret.
- Modelrelease source vẫn LaboroSHA **`0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a`**; candidateCamThink không được promote. Không tìm thấy entryAPK mang tênCamThink; Unityserializeasset đổi tên nên không lấy kiểmfilename thay bằng chứng sourcehash. Không khẳng định packedserializedmodel byteidentical với fileONNXgốc.
- [apk-inspection.json](evidence/fruit-quality-20261104-independent/apk-inspection.json) và [apk-artifact-audit.json](evidence/fruit-quality-20261104-independent/apk-artifact-audit.json) là evidenceđộclập. Không ADB, không cài/mở Honor, không đo nativecamera/tracking/FPS/physicalAR/bơm. APKmới mang FieldLensUI, **không có chấtlượngđếmquảmới được chứngminh**.
