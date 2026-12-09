# Rà soát bổ sung giao diện và đồng bộ trạng thái —22/10/2026

Nền: c6008f5 + patch repair22Oct chưa commit. Không resume Task05ML, không hardwareactuation, heartbeat giữdừng.

## Kiểm tra trực tiếp

Unity6000.6.0f1, GameViewportrait. Đã thao tác Vườn→Chi tiết→Settings, chuyển Live→Mock→Live và trả về cấu hình ban đầu URL/key không đổi; khóa trong ảnhinputmask/JSONredacted.

- Live ESP32DHT11:cardfallback nhiệt độ/độẩm hiển thị, soil/lightnull hiện dấu—; plant02offline cótwinxám.
- Mock:chọncây, cuộnchi tiết tới cuối, hộpxácnhậntưới5s, kếtthúc/cooldown, nútDừng còn dùngđược; không gọi bơmthật.
- Uncertaindiagnosis:hướngdẫnchụplại,không lời khuyên bệnh.
- AR Editor:không mở đượccamera thì báo rõ và cóVềkhuvườn; khôngkiểmtracking/crop trênphone.
- 6PNG+JSONruntime ở evidence/ui-audit-2026-10-22:Garden1080×1920,Detailtop/bottom1080×1920,Settings1080×1920,Garden1440×2960và480×800. **0activeTMPoverflow**; các phầnngoàiviewport detailcuộnđược,khôngphảibịcắt vĩnhviễn. SafeAreaEditorfullrect,khôngthaykiểmnotch/keyboard/physicalphone.

## Finding cần tái hiện/sửa

| ID | Mức | File:dòng | Trigger và ảnh hưởng |
|---|---|---|---|
| UI22-1 | P2 | State/GardenStore.cs:55;Net/RealtimeClient.cs:90 | GETsnapshot cũt0hoàn tất sauWSreadingt1→ghiđè latest/health/online; SetDetailhistory córace tươngtự vớiDiagnosisEvent. |
| UI22-2 | P2 | State/GardenStore.cs:54;Twin/PlantTwinController.cs:100 | Replacesnapshot2→1/0 khôngpháteventIDbịxóa→twingiữ target/watering cũtrong cùngsession. |
| UI22-3 | P2 | backend/app/alerts.py:54;UI/GardenAppView.cs:274 | Heat>35→25giảiquyếtalertDB,WSchỉbroadcastcreate;banner cảnhbáođangmởgiữcũđếnmanualrefresh. |
| UI22-4 | P2 developerpreview | Editor/InteractivePreview.cs:30 | activeAndroid nhưngAddCustomSizeStandalone vàchọnindextrongAndroid→thực tế2160×1080Landscape trongkhi log1080×1920ready. Manualportraitkhắcphụckiểmtra,chưaảnhhưởngAPKorientationđãPortrait. |

Finding nguồn từ independentagent6.1sol/high; sẽ thêm repro và kếtquảsửa ởcuối. WarningTMPellipsis khiFitDialog cầnkiểm thêm trước gọi lỗi visual; cácmodal đãthấychữđầyđủ. Khônggán warningsUnityLicensing/networkaccount thànhlỗiapp.
