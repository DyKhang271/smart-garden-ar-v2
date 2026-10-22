# Đề xuất sửa lượt ML kế tiếp — chờ review protocol

User hỏi tiếp tục sửa và yêu cầu báo quản lý ngày18/10/2026. Đây là đề xuất
cụ thể để quản lý review; chưa sửa snapshot572d6bb9925ed783 hoặc khởi chạy train.
Giữ nguyên kết luận QUALITY REJECTED và ZIP củaupgrade01.

## Vấn đề thấy được từvalidation và mã chọn checkpoint

model.py chọn best theo PD-select macro-F1 trên cảheadwarmup vàfine-tune.
PV-val guard chỉ được áp khi chọn giữa2best đã lưu, không áp ởlúc lưu checkpoint.
Earlystopfine còn so vớibestwarmup. Vì thế cả2best nằm ởepoch3, PV-valF1
0,87547/0,82152, thấp hơnfloor0,9457544946693446. Riêngnaturalepoch7 cóPV-valF1
0,95704 nhưng không thể trở thànhbest dù đạtguard, vìPD-selectF1 0,52011 thấp
hơnwarmup0,56009. Đây là nguyên nhân đủđể sửa cơ chế chọn; chưa chứng minh
checkpoint khác cótest tốt hơn. Không đưa checkpoint cuối sang test saukhi
đã xemtest củaứngviên vừa xong.

## Thay đổi hẹp đề nghị cho lượt mới

1. Tạo source/run mới trong ml/experiments/upgrade01/revision02/, giữ nguyên
   toànbộnguồn/kếtquả/candidateZIP/lựa chọn củaupgrade01 đểaudit. Hash nguồn,
   policy vàsplit vàoidentity; không dùnglatest/best củalượt cũ để tiếp tục.
2. Giữ2recipe dữ liệu/sampler,ImageNetinitialization,augmentation,LR,batch24,
   seed42,head3+fine12,patience4 vàsplits nhưlượt đãreview. Chỉ đổi logic chọn
   checkpoint/earlystop để cô lập thay đổi; chưa thêm kiến trúc hoặc search rộng.
3. Warmup dùng đểhọc classifier, khônglàm incumbent/earlystopbest chogiai đoạn
   fine. Khi vào fine, reset trạng thái best/bad. Lưu besteligible chỉ khi
   PV-valF1>=floor cũ; chọn PD-selectF1 cao nhất, tie bằngPV-valF1. Định trước
   patience4trongfine, chỉ bắt đầu đếm sau khi đã có1checkpointeligible; nếu
   chưacóeligible chạy tốida12fineepochs rồi trảNO_ELIGIBLE_CANDIDATE. Không
   nớiPVguard hoặc tự hạ mục tiêu confidence đểqua gate.
4. Nếu cả2recipe khôngcóeligible, dừng tại validation; không chọn fallback
   đểđưa vàoapp, không đọctest thêm. Khi cóeligible, chọn1lần trênVAL, fit
   temperature/ngưỡng trênPD-cal, khóa trước evaluation theo protocolreview.
5. Unitchecks cócase warmupPDcao/PVfail, finePDthấphơn/PVpass; fine reset
   patience; khôngeligible; tie; resume stage/best/checksum; lockcấmtrain.
   Smoke nhỏ thực chỉ khi tài nguyên rảnh, ghiSMOKE_NOT_RELEASE; review source
   vàpolicy trướcfulltrain local, cócheckpoint/ràng buộctài nguyên nhưadapter cũ.

Khởi tạo từbaseline hoặcdistillation là giả thuyết khác cóthể xem ởlượt sau,
không gộp thêmvào thay đổi hẹp này trước review. Không hứađạtaccuracy nào.

## Giới hạn đánh giá và tích hợp

Test05 đãđược xemtrongbaseline vàupgrade01. Từlượt mới, cùngtest chỉ được gọi
là benchmark phát triển/hồi quy, không phải blindholdout. Không dùng test để
chọnconfig/checkpoint/threshold hoặc thửcả2recipe rồi chọn theo kếtquảtest.
Muốn claimtổngquáthóa field cần bộholdout mới cónguồn/nhãn/license/kiểmtrùng;
hiện chưa cónguồnnhưvậy đãaudit. Không giả rằng chỉrandomsplit lại làtest mới.

GiữcổngPVtestdrop<=1điểm phần trăm vàcác kiểmsupport/perclass/calibration/
coverage/parity200/latency100 khi đánhgiá ứngviên đãkhóa; giữN1/N2 vàselectionbias.
Chỉmodel đạt chấtlượng, được reviewđộclập vàquaAPIcompatibility mớiđềxuất
thayrelease. Không chạysharedprobes cạnhphase09, không sửabackend/Unity/
infra/contract/canonical05 hoặccommit/stage. Baseline rollback giữ nguyên.

## Bằng chứng bàn giao cho quản lý

- RESULTS-LOCAL.md: kếtluậnvàperclass/PVregression/calibration.
- evidence/local-result-audit.json vàaudit_local_result.py: kiểm93fileZIP,
  hashsource/env/split/lock/checkpoints vàrecomputemetrics bằngstdlib;
  khôngphảireview độc lập hoặcinferONNX lại.
- ZIP58.400.301byte, SHA256
  5bf8745134308dc84659fb79cccd56c867ff68230bd073de1cd9028be96429f5.
- Notebook/source cũ không đổi; khôngcòn process train, lịch7phút PAUSED sau
  khi hoàn tấtvàaudit. Chỉ bật lại lịch khi cólượt mới thực sự cần theo dõi.
