# Fruit-only false-positive audit — 03/11/2026

Phạm vi user xác nhận: giảm nhận lá/nền thành trái cà chua. Chưa tái hiện được ảnh lỗi cụ thể của user. Không đổi Task05, model bệnh, API, package hay asset release; không gọi số0 âm thầm khi lỗi. Unity/GPU thuộc UI owner đến manager handoff. Source, metadata, dữ liệu công khai ≤150 MB và pure tests được cấp; **chưa inference/train**.

## Chẩn đoán hiện có

- Detector production là NN Laboro YOLOv8 ONNX SHA `0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a`, input RGB float32 NCHW640, letterbox114, output10×8400, score0,45/NMSIoU0,45 không phân lớp. Review source hiện chưa tìm thấy lỗi transpose/RGB/mapclass cụ thể gây lá→quả. Không coi việc chưa tìm thấy là chứng minh không có lỗi runtime.
- Evidence cũ có2ảnh **positive development** Laboro, có thể trùng train; ghép tâm rộng5,5%chiềungang không tương đương IoU bbox và không có ảnh âm. 6/24proposal không trả lời câu hỏi false-alarm trên lá/nền. Box ngoài22reference ở IMG1246 có mảnh quả cắt biên; cần chính sách nhãn, không tự gán cả2là lá.
- Domain/camera/background shift và thiếu negative coverage là giả thuyết cần đo, chưa phải nguyên nhân kết luận. Dataset Laboro upstream có2camera cùng farm; số model card không là độ đúng điện thoại.
- Capture app lấy **khung vuông** từ màn hình, Graphics.Blit về512×512 rồi Prepare upscale640. Inference raw1280×720→letterbox640 chỉ là model-domain diagnostic. Muốn promote thay đổi phải dùng cùng canonical crop512 cho baseline/candidate và kiểm tensor Unity thực. PIL resize không tự chứng minh Graphics.Blit parity.

## Dữ liệu và khóa

1. Giữ raw, source metadata/license/revision/downloadtime/SHA và annotation nguyên trạng, tạo file mới bằng exclusive-create. Không thay snapshot cũ sau khi thấy score. Acquisition chỉ tải metadata và data; không tải/chạy `.pt`, `.pth`, notebook hoặc code upstream.
2.20ảnh lá PlantVillage đóng gói sẵn được xem trực tiếp để xác nhận không có quả, giữ byte/hash/sourcepath. Đây là **leaf-only development regression**, không holdout và không thực địa: ảnh lá rời nền tương đối đơn giản, capturegroup chưa rõ. Không sử dụng prediction nhãn bệnh, không chạy pipeline bệnh. Revision nguồn9e97599868962bd0079b8db4b7f1efa9185fa1e7 từ provenance đóng gói; snapshot nguồn riêng trong source-snapshots.
3. AgRobTomato Zenodo5596799:449ảnh1280×720,2ngày06/08Aug2020, robot ZED video mỗi3giây, khoảng60%overlap; PascalVOC4ripeness. API xác nhận CC-BY4.0, ZIP136994019bytes,md5`890666716924415720f073b06a9a02a3`. Tải bounded trong≤150MB; dữ liệu positive không được giả thành ảnh âm vì thiếu nhãn. Chỉ negative toànảnh sau kiểm thị giác trực tiếp, nhãn exhaustive và reviewer.
4. Các trường bắt buộc: id/path/SHA/source/source_revision/license/annotation_reviewer/annotation_status, capture_group/origin_group/near_duplicate_group/split/kind/boxes. Boxes normalized top-leftxyxy. Mọi quả nhìn thấy đủ nhận diện được phải được bao, kể cả che khuất/cắt biên; trường hợp không chắc được ghi và loại khỏi scalar benchmark trước xem score. Không suy nhãn maturity nếu không có GT.
5. Mọi ảnh cùng SHA/capturesequence/original-frame/crop-origin/near-duplicate group phải cùng split. Recover day/sequence trước chia; nếu không recover được thì **all AgRob là một group development**, không chia random hay gọi holdout độc lập. ZIP thực có297filename`tomate_barroselas_20200806_*` và152filename`tomates_2020-08-06-11-35-15_side_*`: cả2prefix ghi06Aug, không suy152ảnhlà08Aug từ mô tảrecord. Chưa chứng minh2sequence khác cây: bảo thủ gộpallAgRobdevelopment. Sau kiểm near-duplicate/contact-sheet, freeze toànmanifest canonical SHA **trước inference/tune**. Test holdout không mở score trong lượt chọn candidate. Nếu chỉ đủ regression thì không tune hoặc claim generalization.
6. Mục tiêu coverage ban đầu20ảnhâm và20ảnhquả đa màu/che khuất là mục tiêu diagnostic, không phải lý do ép quota. Sau visualreview,40ảnh được khóa gồm20PVleaf+14AgRobbackground và6positivecrops/20referencefruit;6positivecandidates tối/ambiguous bị loại **trước score**. Không có standalone soil-only, không có20positiveimages độc lập và không có phonefielddata.14backgroundvideo gần nhau chỉ là1cảnh liên tiếp. Giữ thiếucoverage trong kết quả. Nếu có holdout riêng: frozenmanifest và preds ở run riêng, chỉ mở một lần sau candidate/config freeze. Đổi policy sau đó cần bộ holdout mới.

Lock hiện tại: `locked-regression-manifest.json`, canonicalSHA `1b20a24924d0a0603c9390dda6cefb38ecc95cfce726b3956ad30ffe35d4a79f`. Rawcopy,sourcecoords,canonical512SHA và annotationreviewer nằm từngrow;6crops bịloại ở locked-regression-rejected.json. `resource-request.json` **authorized=false**, chưa làgrant. Allsplitdevelopment,2sourcegroup; không chọnngưỡng/promote từbộnày.

## Đo và chọn candidate

`evaluation.py` thuần stdlib, không import NN. Bắt buộc đủ prediction entry kể cả `[]` cho mọi ảnh. IoU≥0,5, score-descending greedy one-to-one,classagnostic; box trùng là FP. Threshold/NMS nằm ở configrun và freeze trước; evaluator không tự threshold/sửa nhãn/tối ưu tổngđếm.

Báo TP/FP/FN, precision/recall, FP/image, negativeFP/negativeimage, negative false-alarm rate, Wilson95 interval, countMAE và signedbias; breakdown leaf-only/plant-no-fruit/soil/background và positive. Không có prediction thì precision=null; không có GTpositive thì recall=null. CountMAE=0 vẫn có thể FP=FN>0 nên không dùng sốđếm khớp thay localization. CI chỉ mô tả ảnh, không chữa tương quan sequence/source; luôn ghi sốgroup độc lập. Phân loại FP lá/nền/duplicate do người xem box, không tự suy từ nhãn model.

Ứng viên theo thứ tự evidence:

| Option | Lý do/điều kiện | Tài nguyên đề xuất, chưa cấp |
|---|---|---|
| Baseline pinned, canonical512 parity audit | Phân biệt lỗi pipeline với model trước thayweights | CPU ONNX Runtime2threads, sequential≤10phút/≤1GBRAM,≤60ảnh; chưaUnity/GPU |
| Calibrate cấu hình trên validation có positive+negative | Chỉ thử nếu đủ split độc lập; không chỉ tăngthreshold mù. Mọi giảmFP phải kèm recall/countMAE và Pareto plot. Không HSVgate loại quảxanh | CPU2threads, rawoutputs dùnglại, fixedgrid score0,45/0,60/0,75/0,85 và NMS0,45; test vẫnkhóa. Không auto promote |
| Train fruit-only với hard negatives/đa domain | Khi baseline xác nhận FP đáng kể và calibration làm mấtrecall; cần data/split/weightslicense, boundedplan riêng. Leaf/soil/background negatives và đủ green/occluded positives; cân sourcegroups | **Chưa đề nghị start GPU**; cần biết dataset/model architecture/VRAM, capepoch/time và stopcriteria sau baseline. Không load untrustedpickle |
| Public YOLO11s candidate | HF `afeefaazam/tomato-ripeness-detector` pin318c3e91578a748fa7020da80cbef00a357002e3; publisher chỉ có19,3MB`.pt`, khôngONNX/safetensors, cardMIT không tự giải quyết licenseUltralytics. Chưa đủ an toàn/provenance/parity nên khôngchọn ngay | Không tải weights/không loadpickle; cần publisherONNX và auditlicense trước |
| Public ONNX YOLO11n candidate | [AitorConS/tomatoACLv1](https://huggingface.co/AitorConS/tomatoACLv1/tree/a228d44bdf24306cedec6d433da093242c4fb05d): ONNX10814128bytes, upstreamLFSSHA993908fcb60285115a53a9f5e4a47d0bbe6e1ca312c17ca6e5a493ca3a7514bd. Publisherargs ghi fromscratch,trainimgsz960,1classtomato, Kaggleandrewmvd dataset; MITcard chưa giải quyết Ultralytics/data license. Không cómaturityclasses nên khôngđược thayappthẳng/giảstage | Chỉmetadata đãsnapshot, chưaweights/inference. Nếu baselineFP đángkể, rootchoONNXdownload≤60MB vàshape/licenseaudit trước đềxuấtcomparisonrun trênsamecanonicalimages; nodataqualitypromotion |
| Public ONNX YOLOv8n candidate | [CamThink publisher](https://www.camthink.ai/developer-center/models/yolov8-tomato-detection/): card3classes Fully-ripe/Semi-ripe/Unripe,640,ONNX11,7MB; MITcard nhưng trainingdata/revision chưa rõ | Chưaweights/inference. Cần exactdownloadhash/metadata/licenselineage/provenance;khôngsuy chắc model tốt hơn từarchitecture/card |
| Laboro MaskRCNN upstream | Cùng trainingdomain, `.pth`, nặng hơn và outputkhác; không có lý do evidence để tích hợp ngay | Không tải/chạy |

Promotion cần giảm falsepositive trên validation và holdout riêng, không tăngFP trên negativekind còn lại; recall không giảm quá0,02absolute so baseline và countMAE không tệ hơn (đây là engineeringgate đăngký trước, không claim85%). Báo raw counts/CIs và mọi tradeoff; smallsample hoặc thiếupositive/negative holdout ⇒ **no promotion**. Sau đó mới managerreview, Unity strictbackend/parity/cancel/memory/latency và Honor thực khi userchophép. Không đổi release khi chỉ twofixture/testPASS.

## Nguồn chính

- [Laboro dataset](https://github.com/laboroai/LaboroTomato/tree/1afeb891086dedde0f2ee153d4df125a21852b13), CC BY-NC-SA4.0.
- [Pinned Laboro publisher model](https://huggingface.co/DavidAtRedpine/sentis-LaboroTomatoYoloV8/tree/2ae85999b9db203a6403549d991d7e9123fea2fe); cardGPLv3/ONNXmetadataAGPL3.0 khác nhau, giữ cả notice.
- [Publisher training source](https://github.com/DavidAtRedpine/LaboroTomatoYoloV8/tree/418fe0c8315a794916525978163fe5711cf68de7), raw snapshots dưới sources, chỉ đọc.
- [AgRob dataset creator record](https://zenodo.org/records/5596799), [API metadata/license](https://zenodo.org/api/records/5596799).
- [Pinned alternative publisher](https://huggingface.co/afeefaazam/tomato-ripeness-detector/tree/318c3e91578a748fa7020da80cbef00a357002e3).

Trạng thái: protocol/source/puretests; chưa model inference, chưa cải thiện đo được, chưa claim fieldaccuracy.
