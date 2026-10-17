# Ánh xạ digital twin V3 — Task08

Digital twin là hình minh họa trạng thái, không phải mô hình sinh học được hiệu chuẩn. Không suy tuổi/giai đoạn từ cảm biến, không tính lại health trên client. Giữ model/bố cục đã được duyệt tại07. Không đổi contract.

`TwinStateMapper.Map(PlantSummary, DateTime nowVietnam, Diagnosis detail = null)` là hàm thuần. Người gọi đổi UTC sang UTC+7 trước khi gọi. Các giá trị float/Color nullable trong kết quả biểu thị **giữ kênh hình ảnh hiện có**, không đổi null thành0. Snapshot unknown/offline đóng băng pose/màu/đất hiện tại trước khi giảm bão hòa; chỉ tắt nước và đổi trang trí đèn.

| Nguồn | Quy tắc |
|---|---|
| health.components.soil | Droop=1-clamp01(soil). Góc xoay tương đối từ pose tự nhiên của mesh V3, tối đa60°; cành dưới giới hạn18° để không xuyên chậu. Thân nghiêng thêm12° quanh mặt đất. Không dựng lại góc15° vốn đã có trong mesh. |
| health.value | Xanh(.225,.426,.162) tại1, vàng(.68,.58,.22) tại0,55, nâu(.46,.29,.16) tại0; gradient tuyến tính từng đoạn. Giữ các sắc độ vật liệu V3 bằng tỉ lệ màu gốc. |
| temp_c, health.components.temp | Chỉ khi temp_c>30 và temp score có dữ liệu: curl=1-score; scale X/Z của cành giảm tối đa30%. temp<=30 đưa curl về0; temp hoặc score thiếu giữ curl cuối. |
| soil_moisture_pct | Nội suy nâu khô(.48,.33,.20)→ẩm(.25,.19,.13) trong20–80%; ngoài khoảng clamp. Không suy health từ soil. |
| diagnosis | Chỉ nhãn bệnh, uncertain=false và diagnosis chi tiết đúng plant_id/label/created_at mới dùng advice.severity low/medium/high→1/2/3. Summary không chứa advice: thiếu advice/none/không khớp→0, không bịa severity. |
| latest.pump_on | Nước chỉ khi snapshot online, health known và pump_on=true. FX không gọi API/relay. Offline/unknown tắt FX; không dùng FX để khẳng định relay đã tắt. |
| device_online=false, state=unknown, health.value=null hoặc mất kết nối app | Giữ ngay pose thực đang hiển thị, giữ màu trước khi xám hóa80%, tắt nước. Thiếu dữ liệu đầu tiên dùng pose trung tính của asset, UI vẫn báo thiếu dữ liệu. Kết nối phục hồi tiếp tục mượt từ pose đó. |
| giờ Việt Nam18:00–06:00 | Đèn chính chuyển sang xanh lam dịu, chỉ trang trí; không đổi health/growth. |

Controller dùng SmoothDamp1,5s cho droop/curl/leaf/soil/grey. Mốc1,5s là tham số bộ lọc, không phải cam kết đã đến100% target sau1,5s. Đốm và bật/tắt hạt nước là trạng thái rời rạc. Đốm dashboard lấy mesh nguồn, phóng1,8lần quanh từng cụm đốm, gắn tâm vào bề mặt lá và xoay trục mỏng theo pháp tuyến. Halo nhấc3mm, tâm nâu nhấc7mm để không bị chìm trong halo/lá; không phóng cả cành hay sửa file nguồn. MPB được tái dùng; renderer/material slot/màu gốc cache một lần, không tạo material mỗi frame. Mỗi cây có controller/RT riêng, subscription lọc plant_id và hủy trong OnDestroy. Restart dịch vụ gắn store mới.

## Asset và LOD

Nguồn người dùng: `../asset-sources/SmartGarden_Tomato_Unity_V3`, archive `../resources/archives/SmartGardenAR_Tomato_Unity_V3_RealModel.zip`. Parts/manifest và palette MTL có từ07;08 giữ bản controller nguồn `.cs.txt`, import Spots và LOD nguyên byte. `PlantTwinController` là bản sửa controller đó để nhận trạng thái nullable/store, đóng băng pose offline, tăng mật độ đốm và smoothing đầy đủ.

- `Resources/Twins/PlantTwin.prefab`:19cành từ Parts V3,219.100tam giác gốc (chưa tính đốm/nước).
- `Resources/Twins/PlantTwin_LOD.prefab`: dùng **chính mesh Tomato_AR_LOD_V3.obj34.604tam giác**. `python unity/tools/split_v3_lod.py` tách toàn bộ vertex/face component thành11cụm cành và phần nền/thân/quả/hoa, không giảm/tự sinh mesh cây. Phân cụm theo hướng/cao độ cành LOD; giữ nguyên mọi tọa độ và face. Đốm LOD trích các tam giác bề mặt lá, nhấc2mm theo pháp tuyến hướng lên để thấy trên mặt lá; không đặt decal high mesh lên lá khác hình. Cần review hình AR tại09.
- Dashboard: hai camera/RT768×960,MSAA4; camera chi tiết chỉ bật cây được chọn, Vườn bật cả hai. Settings không render twin. Chừa portrait đã duyệt; zoom0,62–1,10; kéo xoay Y, pinch chỉ trong viewport.

## API cho09

Instantiate `Resources.Load<GameObject>("Twins/PlantTwin_LOD")` tại pose marker. Prefab không mang camera/light/UI. `PlantTwinController.PlantId` mặc địnhplant-01; `AutoBind=true` tự gắn store khi bootstrap có sẵn. Có thể đặt `AutoBind=false`, rồi `Bind(GardenStore, plantId)` để kiểm soát lifetime. `Apply(TwinVisualState)` cho visual-only integration; scale trên root transform theo kích thước marker. Không dùng `Apply` để gọi bơm. `Target`, `CurrentDroop`, `CurrentCurl`, `Watering` phục vụ kiểm chứng.

Development: chạm3lần tiêu đề Cây mở bảng ép visual; luôn có nhãn DEBUG khi ép, nút Về dữ liệu thật. Overrides không ghi store, không gọi API, build release không cho bật. UI sản phẩm giữ các giới hạn ML bằng ngôn ngữ ngắn; số đo model ở tài liệu.

## Giới hạn

PlantDoc24/68=35,29%; threshold0,6chưa đạt mục tiêu; confidence chưa hiệu chuẩn. Đốm bệnh chỉ minh họa kết quả API có thể sai, không chứng minh chất lượng model, không gợi ý tự dùng thuốc/tự tưới. Hardware03DEFERRED. Mọi kiểm bơm08 dùng mock đã xác minh.
