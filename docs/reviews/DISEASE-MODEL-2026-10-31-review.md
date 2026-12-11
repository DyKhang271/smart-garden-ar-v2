# Review ứng viên nhận bệnh cà chua — 31/10/2026

**Trạng thái mới18:52 ngày02/11:** D3 đã sửa nguồn và manager kiểm độc lập **33/33puretests PASS**, source/hash khớp `68ac333163b06542536861f7ecbd7a21b1085d0bf3cf3236e876698c2189c7c8`. Helper quan sát counter AdamW thật; smoke yêu cầu tham số đổi, retry AMP tối đa8lần; zero-update epoch không advance scheduler/VAL/selection. Chưa rerun model, D3 chưa đóng runtime và chưa fulltrain. UI giữ độc quyền Unity/GPU để preview polish, disease source-only. Evidence `independent-d3-source-review-20261102.json`; failed source e604 được lưu14file khớp SHA tại `evidence/source-snapshots/e604fe08`, bao gồm runtime được phục hồi theo inverse diff và xác nhận hash.

**Cập nhật02/11,18:34:** Fruit/UI owner đã xác nhận không còn Unity/bee/python và tạm trả tài nguyên trong lúc sửa source giao diện. Manager cấp grant gắn source `e604fe08…` chỉ cho **verify-data + smoke**, hết hạn19:34giờ địa phương; UI chỉ source/docs đến khi manager trả quyền. Grant `ml/experiments/disease20261031/evidence/resource-grant-smoke-20261102.json`. Chưa cấp fulltrain/evaluate/test/release; không thay model hiện hành. Kết quả runtime phải bổ sung sau khi chạy thật, không suy từ27puretests.

Trạng thái: review source đang triển khai, chưa chạy model/train, chưa nghiệm thu chất lượng hoặc đổi release. Người dùng trực tiếp yêu cầu model nhận diện bệnh cà chua tốt hơn; nhánh mới `ml/experiments/disease20261031/` được phép thực hiện riêng. Các agent dùng `gpt-6.1-sol/high`. Unity/fruit-count đang giữ tài nguyên; disease chỉ source/protocol/metadata/pure tests đến khi manager bàn giao.

Baseline giữ nguyên SHA256 `e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2`,10nhãn,threshold0,6 và preprocess/API. Không sửa run/ZIP/revision02 lịch sử. Upgrade01 đã bị loại vì PV giảm7,1978điểm dù PD tăng; không dùng ứng viên đó làm release.

## Cổng kiểm chứng

- Dữ liệu có nguồn/giấy phép; dedup SHA/pHash/capture group trước chia train/select/CAL/blind. Giữ nguyên các tập hồi quy PV/PD cũ; PD68ảnh đã được xem là development, không còn blind.
- Recipe/nguồn/dependency/splits khóa trước train/test; pretrained ImageNet là khởi tạo, không chứng minh độ đúng bệnh cây. Contract resize256/crop224 được giữ có chủ đích dù ConvNeXt mặc định upstream dùng236.
- Head không eligible; fine chỉ lưu best qua PV-val guard, ưu tiên PD-select rồi PV-val khi hòa. Patience tính sau best đầu tiên; không eligible thì dừng mà không tự xuất fallback.
- Resume kiểm model/optimizer/scheduler/scaler/RNG/identity/checkpointSHA và lịch sử selection; smoke thật trước fulltrain.
- CAL riêng chọn temperature với threshold phục vụ0,6; thiếu OOD/field mới phải hiện thiếu bằng chứng. Không tự quảng cáo accuracy85–90% ngoài vườn.
- Candidate khóa trước test; kiểm PV-regression/perclass, PD/phân lớp, calibration/coverage/OOD, parity200ảnh thực và latency100/API compatibility trước bất kỳ đề xuất thay release.

## Finding source

| ID | Vị trí | Tái hiện và ảnh hưởng | Trạng thái |
|---|---|---|---|
| D-1 | `ml/experiments/disease20261031/protocol.py`, `source_identity` | Bộ lọc suffix bỏ `requirements.txt`; sửa dependency manifest không đổi source/grant identity dù dependency có thể thay input và runtime. Cần hash requirements và ghi dependency thực trong environment. | CLOSED02/11: đã hash `.txt`, test đổi requirements làm đổi identity; runtime kiểm và ghi dependency thực |
| D-2 | `ml/experiments/disease20261031/runtime.py`, `Dataset.__getitem__` | API tại `model-server/app/inference.py:49` dùng `ImageOps.exif_transpose` trước RGB; candidate chỉ `image.convert('RGB')`. JPEG Orientation6/8 cho tensor khác giữa train/eval và API dù cùng resize/crop metadata. pHash lịch sử vẫn cần đo trên raw; ảnh đưa vào model cần cùng hướng với serving. | CLOSED source02/11: shared EXIF→RGB trong Dataset, rawpHash giữ nguyên,27/27puretests độc lập; smoke11ca/API actual-helpers còn chờ grant |
| D-3 | `ml/experiments/disease20261031/runtime.py`, smoke/epoch optimizer và scheduler | Chạy CUDA thật có GradScaler bỏ qua bước AdamW vì overflow: checkpoint optimizer.state rỗng, scale65536→32768; scheduler vẫn tiến và smoke.json gán cứng optimizer_step=true. Exit0/parity không chứng minh model đã được cập nhật. | OPEN18:38: đã xác nhận độc lập qua ZIP/pickle opcode; giao sửa source-only, chưa cho fulltrain |

Chưa ghi kết quả train, runtime hay accuracy mới. Số pure tests và manifest sẽ được manager kiểm lại khi source bàn giao ổn định.

## Review độc lập02/11/2026

Source `cbefad8c02cdfd8b82f618f792e532fc9fc1772fcefb4668a20fcff56557d0f7`: manager tự chạy **23/23 pure tests PASS**, tự tính lại dedup/splits từ10246metadata: train7133/select92/CAL92/PVval1430/PVtest1431/PDoldtest68, quarantine0. SplitSHA `b60d9a1d7feb76740fe6501dc1bebf8f6b184913c462c8f1ad55cc19278f797e` khớp.19hash source/protected-input khớp manifest; hash toàn baseline ONNX khớp `e2a20d86…`. Không import framework/model hoặc giải mã ảnh trong lần review này. Evidence `docs/reviews/evidence/disease20261031/independent-source-review-20261102.json`.

**CODE PASS WITH NOTES**, đủ chuyển sang verify-data/smoke sau khi Unity trả tài nguyên; chưa cấp grant và chưa QUALITY PASS. Không có blind/OOD mới; không gọi PD cũ là kiểm thực địa mù. Cần chạy API/checkpoint/RNG/ONNX thật trong smoke, rồi huấn luyện và đánh giá đúng khóa trước kết luận model.

Bổ sung D-2: source mới `e604fe08a0e373eae6bfd16da6c0100e3c73f4621dc604f4223af3895ddbcabd` được manager kiểm **27/27puretests PASS**, source/protected-hash khớp, splitSHA không đổi, không heavy imports. Helper smoke trích AST từ chính decode/preprocess của model-server, kiểm fingerprint và11ảnh tổng hợp gồm JPEG EXIF1–8; chưa thực thi phần ảnh/model. Evidence `independent-d2-source-review-20261102.json`. Source trước vẫn giữ để audit; source mới này thay bản cbef cho grant tiếp theo.

## Chạy thử thực18:34–18:37 ngày02/11

`outputs/smoke-20261102-e604fe08/`: xác minh SHA+pHash của **10246ảnh PASS**. Smoke CUDA exit0, EXIF/API11ảnh tổng hợp có sai lệch tensor tối đa0; ONNX dynamicbatch1/2 có sai lệch xác suất tối đa≈3,204e-7. Đây không phải số đo accuracy bệnh.

**Overall smoke NOT ACCEPTED vì D-3.** Root tự kiểm checkpoint111399315bytes, SHA `537f7d73810e15b623e56b0fa6d8a2c9fb04fbd79985176d966e8028daee5240`: optimizer state rỗng, scale32768, scheduler last_epoch1/_step_count2, trong khi file smoke báo optimizer_step=true. Audit chỉ đọc ZIP/pickle opcode, không thực thi pickle hoặc import Torch. Xem `docs/reviews/evidence/disease20261031/independent-smoke-e604-audit.json`.

Giữ nguyên failed artifacts. Grant cũ đã revoke, worker kết thúc và trả Unity/GPU; UI owner tiếp tục compile/preview. Nhánh bệnh chỉ sửa source để ghi nhận update thật, retry AMP có giới hạn trong smoke và không advance epoch scheduler khi không có update; cần source review/grant mới trước chạy lại. Baseline/release/services và các run cũ không đổi; chưa fulltrain.
