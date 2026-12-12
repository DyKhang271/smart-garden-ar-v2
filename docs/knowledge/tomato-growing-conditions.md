# Điều kiện sống của cà chua — tra cứu cho cảnh báo và tưới tự động

> **Bản điện thoại 0.7.30** · Xem [khuyến cáo và nguồn đã kiểm tra](khuyen-cao-ca-chua.md) cho DHT11, đầu dò đất và quang trở D35. Các mốc ADC của bộ thử này chỉ biểu thị mức tương đối.

Tổng hợp ngày **25/10/2026** từ tài liệu khuyến nông/đại học và báo chí trong nước năm 2026. Ngưỡng máy đọc được nằm ở [`backend/app/kb/tomato_conditions.json`](../../backend/app/kb/tomato_conditions.json); quyết định thiết kế ở [ADR-005](../decisions/ADR-005-environmental-alerts-auto-actions.md). Khi cập nhật số, sửa **cả hai file** và ghi nguồn + ngày truy cập.

> Đây là ngưỡng thận trọng cho cà chua thường (không phải giống chịu nhiệt), dùng để **cảnh báo sớm**. Không thay khuyến cáo của trạm khuyến nông địa phương; giống, giai đoạn sinh trưởng và vùng trồng làm số thay đổi.

## 1. Nhiệt độ không khí

| Vùng | Ngưỡng | Ảnh hưởng | Nguồn |
|---|---|---|---|
| Tối ưu đậu quả | 18,5–26,5 °C | Ra hoa, đậu quả tốt | Ontario OMAFRA [1] |
| Tối ưu ngày/đêm | ngày 15,5–32 °C (60–90 °F), đêm 15,5–24 °C (60–75 °F) | Cả nhiệt đêm phải nằm trong khoảng | Vegetable Crops Hotline (Purdue) [2] |
| Nóng | **> 35 °C** | Giảm đậu quả, rụng hoa | OMAFRA [1]; báo Hải Phòng 07/06/2026: cà chua trái vụ trồng trong nắng nóng "năng suất thấp hơn hẳn" [6] |
| Rất nóng | > 40 °C trong 3 giờ, 2 ngày liền | Có thể mất đậu quả; hạt phấn nảy mầm kém trên ~38 °C | Vegetable Crops Hotline [2] |
| Đêm nóng | trung bình đêm > 21–24 °C; ≥ 26 °C là stress rõ | Đậu quả kém (yếu tố quan trọng hơn nhiệt ngày) | Indian J. Hort. 2012, Yadav et al. 2014 [3] |
| Lạnh | **< 10 °C** khi ra hoa | Thụ phấn kém, quả méo (catface); < 13 °C dễ méo quả | OMAFRA [1] |
| Tổn thương lạnh | **0–5 °C** | Cây còi, héo, hoại lá, dễ nhiễm bệnh | OMAFRA [1] |
| Sương giá | 0 °C ở độ cao 1,5 m | Lá/thân sẫm, héo nâu | OMAFRA [1] |

## 2. Độ ẩm không khí và nguy cơ nấm bệnh

| Điều kiện | Ngưỡng | Nguy cơ | Nguồn |
|---|---|---|---|
| Khoảng khuyến nghị | 60–70 % (một số nguồn 60–80 %) | — | Tổng hợp kỹ thuật trồng trong nước [7] |
| Ẩm cao kéo dài | **> 85 %** trong tán | Thuận lợi mọi bệnh nấm lá; mốc lá (leaf mold) khi > 85 % và 18–27 °C | UConn IPM [4], Virginia Tech SPES-820 [4] |
| Mốc sương (late blight) | **RH > 90 % ≈ 10 giờ** khi nhiệt trung bình 15,5–25,5 °C (60–78 °F) | Nhiễm bệnh | UC IPM [5]; Oregon State: 10 giờ liên tục RH > 90 % khi > 10 °C [5] |
| Mốc xám (gray mold) | 18–23 °C, ẩm, thông gió kém | Không cần ẩm kéo dài; giữ RH < 80 % trong nhà màng | CT Agricultural Experiment Station [4] |
| Đốm vòng (early blight) | 24–29 °C, ẩm cao, lá ướt lâu | Nhiễm bệnh | UMass, UGA [4] |
| Khô không khí | < 40 % (ngưỡng thiết kế) | Thoát hơi nước mạnh, stress khi nắng nóng | Suy ra từ khoảng khuyến nghị 60–70 % [7] — độ tin cậy thấp hơn |

Thực hành: tưới vào gốc, tránh làm ướt lá; cho lá khô trước đêm; thông gió, tỉa lá già.

## 3. Độ ẩm đất và tưới

| Nội dung | Khuyến nghị | Nguồn |
|---|---|---|
| Nguyên tắc | **Giữ ẩm đều**; dao động ẩm là nguyên nhân chính gây thối đuôi quả (thiếu Ca do nước) | Michigan State [8], Vegetable Crops Hotline [8] |
| Mức ẩm | 60–100 % sức chứa đồng ruộng; không có ngưỡng VWC chung cho cà chua | UF/IFAS [8] |
| Úng | Đất bão hòa làm rễ hút kém | Michigan State [8] |
| Lượng/độ sâu | thấm 15–20 cm vùng rễ; tưới ngắn, nhiều lần tốt hơn dài, ít lần | UGA, UF/IFAS [8] |
| Thời điểm | **Sáng sớm hoặc chiều mát**, tránh giữa trưa nắng (sốc nhiệt rễ, nứt quả) | Báo Hải Phòng 2026 [6], tổng hợp trong nước [7] |
| Che phủ | Phủ gốc rơm/cỏ khô, lưới che đen cho cây non khi nắng nóng | Báo Hải Phòng 2026 [6] |

Ngưỡng của hệ thống dùng thang **% tương đối** của cảm biến điện dung đã hiệu chuẩn (0 % khô ngoài không khí, 100 % trong nước — `firmware/CALIBRATION.md`), không phải VWC tuyệt đối. Hồ sơ health index contract §7 dùng vùng tốt 40–70 %.

## 4. Ánh sáng

Cà chua là cây ưa sáng mạnh: DLI ~ 20–30 mol·m⁻²·ngày⁻¹ cho năng suất tốt, cần ít nhất ~6 giờ sáng/ngày và ~6 giờ tối [9]. Health index dùng vùng 5 000–50 000 lux ban ngày. Bộ thử hiện tại **chưa có BH1750**, nên luật ánh sáng chưa hoạt động (giá trị null bị bỏ qua).

## 5. Bối cảnh thời tiết Việt Nam 2026

- Trung tâm Dự báo KTTV quốc gia: nắng nóng 2026 đến sớm, kéo dài, gay gắt hơn trung bình nhiều năm; mùa đông ấm hơn [10].
- Lâm Đồng (13/04/2026): nắng nóng diện rộng sớm, khô hạn kéo dài; triển khai hướng dẫn chăm sóc cây trồng chống hạn [11].
- Hệ quả cho thiết kế: ưu tiên cảnh báo **nóng + đêm nóng + khô đất**, vẫn giữ cảnh báo lạnh/ẩm cho vụ đông xuân và nhà màng.

## Nguồn (truy cập 25/10/2026)

1. OMAFRA Ontario — Extreme temperature effects on tomato and pepper crops: https://www.ontario.ca/page/extreme-temperature-effects-tomato-and-pepper-crops
2. Vegetable Crops Hotline (Purdue) — Understanding High Temperature Effects on Fruit Set of Tomatoes: https://vegcropshotline.org/article/understanding-high-temperature-effects-on-fruit-set-of-tomatoes/
3. Yadav et al., Indian J. Agric. Sci. 2014 — high day/night temperature regimes: https://epubs.icar.org.in/index.php/IJAgS/article/view/38052 ; Indian J. Hort. 2012: https://journal.iahs.org.in/index.php/ijh/article/download/2042/708
4. UConn IPM greenhouse tomato foliar diseases: https://ipm.cahnr.uconn.edu/wp-content/uploads/sites/3216/2022/12/2017greenhousetomatofoliardiseases.pdf ; Virginia Tech SPES-820: https://www.pubs.ext.vt.edu/content/dam/pubs_ext_vt_edu/spes/spes-820/SPES-820.pdf ; CT AES gray mold: https://portal.ct.gov/-/media/caes/documents/publications/fact_sheets/plant_pathology_and_ecology/2020/gray-mold-of-tomato-(1).pdf ; UMass tomato diseases: https://ag.umass.edu/sites/ag.umass.edu/files/pdf-doc-ppt/tomato_disease.pdf ; UGA B1285: https://openscholar.uga.edu/record/21794/files/B1285.pdf
5. UC IPM — Tomato late blight: https://ipm.ucanr.edu/agriculture/tomato/late-blight/ ; Oregon State late blight risk: https://hopper.science.oregonstate.edu/risk/ptlb_app
6. Báo Hải Phòng (07/06/2026) — Để cây trồng giảm thiệt hại vì nắng nóng: https://baohaiphong.vn/de-cay-trong-giam-thiet-hai-vi-nang-nong-544839.html
7. Tổng hợp kỹ thuật trồng trong nước (độ tin cậy thấp hơn tài liệu khuyến nông): https://nongthonmoi.hatinh.gov.vn/Nha-nong-can-biet/Ky-thuat-trong-ca-chua-31219.html ; https://sfarm.vn/ca-chua-chiu-nhiet-cac-giong-pho-bien-va-ky-thuat-trong-mua-nong/
8. Michigan State — blossom end rot: https://www.canr.msu.edu/uploads/resources/pdfs/blossom-end_rot2011.pdf ; Vegetable Crops Hotline — consistent water: https://vegcropshotline.org/article/tomatoes-need-a-consistent-water-supply/ ; UF/IFAS heat–drought: https://blogs.ifas.ufl.edu/nfrec/?p=18786 ; UGA: https://site.extension.uga.edu/gardener/wp-json/wp/v2/posts/280
9. Purdue HO-238 (greenhouse lighting): https://www.extension.purdue.edu/extmedia/HO/HO-238-B-W.pdf ; WUR continuous light: https://research.wur.nl/en/publications/continuous-light-as-a-way-to-increase-greenhouse-tomato-productio
10. VOV1 — Lo ngại năm 2026 nắng nóng gay gắt hơn trung bình nhiều năm: https://vov1.vov.vn/xa-hoi/tin-doi-song-xa-hoi/lo-ngai-nam-2026-nang-nong-gay-gat-hon-trung-binh-nhieu-nam-124055.vov
11. UBND Di Linh, Lâm Đồng (13/04/2026): https://dilinh.lamdong.gov.vn/trien-khai-huong-dan-cham-soc-cay-trong-thich-ung-voi-thoi-tiet-nang-nong-va-cac-bien-phap-chong-han-trong-mua-kho-nam-2026-N241.aspx
