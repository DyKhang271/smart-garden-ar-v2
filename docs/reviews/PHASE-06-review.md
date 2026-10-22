# Review Phase 06 — Model server và chẩn đoán

- Reviewer: chat quản lý độc lập, ngày16/10/2026; baseaeac415, implementation7118f94, snapshot bàn giao `82b974d8c4bb992c4be846408b58aa44829a651d`.
- **Kết luận: PASS WITH NOTES.** Không có finding implementation mở. Đủ điều kiện bắt đầu07 theo quyền người dùng. NotesN1/N2 về model05 còn hiệu lực; không chứng nhận model tin cậy thực địa.
- Đã đọc prompt06/90-review, handoff06, contract§4/8/schema/ADR003 và diff toàn phase. Reviewer không sửa implementation; chỉ chạy kiểm chứng sau khi Task06 bàn giao và dừng probes.

## DoD reviewer tự kiểm

|Mục|Bằng chứng reviewer|Kết quả|
|---|---|---|
|Backend unit/contract|pytestbackend -m not integration|135PASS/4deselected,12deprecationwarnings Starlette/Uvicorn|
|Model unit/paritythật|pytestmodel-server/tests|34PASS/1Starlettewarning, khôngskip20sample thật; MIME/rỗng/hỏng/truncated/5MiB/kíchthước/EXIF/ảnhL-RGBA/singleSession/missingmodel|
|Lint/contract/hồiquy|Ruffbackend/model; validator; bootstrap;simulator|Ruffsạch;20schemas/50valid/15invalid/8vectors;15bootstrap;111simulator PASS|
|Tiềnxửlý|verify_torchvision.py bằngmôi trườngML sẵn|21cases/tensorerror0.0, bilinearshortedge/crop/normalize/EXIF, khôngtrain|
|Integration thật|Chạy3ca04+1ca06 tuần tự sauhandoff, evidence riêng|4PASS/163,93s, DB/MQTT/REST/WS/modelHTTP thật; pump chỉsimulator/synthetic|
|Luồng06|Ảnhrelease→POSTimage201→DB/ảnh→WS/history/schema|Certain/uncertain đúng, uncertainadvice=null; healthcapbệnh xácnhận24h dùlatestuncertain; KB10label/404/422/uploaderror đạt|
|Modeldown|Test dừng riêngmodel-serverv2,khởiđộnglại finally|diagnose502MODEL_UNAVAILABLE, healthbackend200 đúng3field,plants/KB/history sống; khôngrecordlỗi|
|HTTPparity/latency|verify_http.py từcontainerAPI→modelinternal|20/20top1, maxprobabilityerror7,153e-7<1e-3;100requestCSV: median8,54ms,p959,76ms; inferenceonlymedian4,31ms|
|Runtime/source|verify_runtime.py vàinfra/audit.py|4servicehealthy, uidAPI10001/model10002; sourceapp/KB SHA bằngworkspace; modelSHA e2a20d86… đúng05;modelinternal8001/khônghostport,API1worker|
|Ảnh/DB|Probe đúng2UUID của reviewer live06|2record tồn tại; date/UUID.jpg trong/data/images, JPEG/RGB/EXIFtrống,modelversion thật|
|Modelthiếu|Uvicornthật loopback8003 trongcontainermodelv2,MODEL_DIR cốýthiếu|health503,logđườngdẫn,dừngprocessphụ sauprobe|
|KB|GET12URLthật,đọcnộidung10entry/schema;đốichiếunguồnchínhthứcvềvirus/targetspot|12HTTP200;đủnhãn/nguồn,khôngthuốc-liều;nội dungToMV/TYLCVphânbiệtđúng,khôngbịa chữa khỏi|
|Secret/phạmvi|Quét65blob thayđổibằnggiátrịsecretlocal;đọcdiff liênquan|Khôngmatch,khônginsecret; khôngCONTRACTCHANGE/đổiML/Unity/firmware,khôngpush/merge/oldvolume|

Evidence riêng reviewer: `docs/reviews/evidence/PHASE-06-initial/`. Gồm backend/model-unit.txt, lint, contracts,bootstrap,simulator,torchvision.json,kb-sources.json,source-secret-scan.json,integration.txt/live-diagnosis.json,regression04/*.json,http-parity-latency.json/model_server_latency.csv,runtime-identity.json,infra-audit.txt. Không ghi đè log bàn giao Task06. Các probes/tạm dừngservice đã kết thúc; stackv2 healthy vàsimulator được phục hồi.

## Đọc nguồn và các lựa chọn đúng contract

Đã kiểmmodelEngine nạp1ORTsession/startup, kiểmSHA/version/giao diện,decode/bounds/preprocessfile/softmax và HTTPerrors/threadpool;backendimagevalidate/store/client10s/response strict/top3/cleanup/rate6phút,DBtransaction→WS,history vàKBserialization. Cácroute/auth/health04 vàpump/ACK/auto-water nguyênlogic;tests04 được chạy lại trênDB đã códiagnosis.

Backend nhậnfield`image`,modelserver nhận`file`;healthbackend giữnguyênschema3field thay vì thêmfield trái contract. Không códummy đểnéparity vì modelthật cósẵn. Modelrelease mountread-only trực tiếp, giữcard/thresholdcùngnguồn05. CSVtechnical ởevidence thayreporttheouser. Probe livehealth dùngthờiquansát vàhistorydiagnosis thực đểkiểm cap“bấtkỳ bệnh xácnhận24h”;đã đọchelper,khôngbỏso côngthức. Cácfield/safetyfixture cũ không bịđổiđểqua test.

Nguồn KB được reviewer mở và đối chiếu: [UCIPM ToMV](https://ipm.ucanr.edu/agriculture/tomato/tobacco-mosaic/),[NCState tobamoviruses](https://content.ces.ncsu.edu/tobamoviruses-that-affect-tomato-tmv-tomv-tobrfv),[NCStateTYLCV](https://content.ces.ncsu.edu/tomato-yellow-leaf-curl-virus),[UFIFAS targetspot](https://ask.ifas.ufl.edu/publication/PP351). Bằngchứng12URL200 lưujson,khôngsaochép bài nguồn.

## Notes và phần việc kế tiếp

- **N1/N2 kếthừa05:** PV98,95% nhưng PlantDoc24/68=35,29%; confidence≥0,6 chỉ10/21đúng;threshold.target_met=false,confidencechưacalibrate,testselectionbias,chưaField/Honoraccuracy. PASS06 chỉ chứngminh tíchhợpđúngartifact/contract. UI07/09 phảigiữgiớihạn vàuncertain/advice-null,khôngclaimconfidence làđộchínhxác hoặcchẩnđoánchắcchắn. Khôngtựđộngdùngthuốc/bơmtừmodel. Khôngretrain/đổicờđểchấtlượnggiảtốt.
- Độtrễ làHTTPnộibộmáyhiệntại,khônggồmHonor/WiFi; cầnđothựcởphaseđúng. Giớihạnảnh8192/cạnh20triệupixel/tỉlệ32:1 vàrate6/phútcầnUIxửlý400/413/415/429/502. Ảnhsynthetic telemetry khônglàESP32thật;hardware03vẫnDEFERRED.
- Chưacóphone/UIpreview/APK07,bắtđầu07 rồiđếnbàicầnHonor mớibáocắm. KhôngbỏDoDpreview/phone bởingoạilệESP32. Model3DV3/ARlogic dành08/09,giữUnity6000.6/URP/EasyAR/Honor.
