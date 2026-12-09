# Kiểm lại c6008f5 và sửa lỗi tiếp — 22/10/2026

User yêu cầu kiểm lại bản vừa làm và tự sửa mọi lỗi còn tái hiện được bằng **gpt-6.1-sol/high**. Agent implementation: `/root/repair_remaining` đúng cấu hình đó; manager kiểm chứng độc lập. Source nền `c6008f5`; không commit/push/merge trong lượt này. Không resume05/ML, flash hoặc kích bơm thật.

## Bằng chứng mới được xác nhận

- E1/E3: tự tính lại10dòng CSV; E1 first-reading median8.0143327s/max9.2100786s (<15s); E3 median22.65403025s/max22.9997409s (<45s). Đã có lượt sau sửa, không còn pending như review e835a9a.
- Watchdog: đọc log thấy loopTask watchdog, Rebooting và reset_reason6. Không suy thời điểm đóng tải vật lý từ log chip reset.
- TLS ESP32: log tls1,connect_ms750,free_heap198680,min190988,**ntp0**. NTP/certificate-date risk đã được handoff/threatmodel nêu, không gọi là đã xác thực hạn chứng chỉ.
- LiveEsp32 XML:1/1Passed, khôngskipped,3khung WS liên tiếp. Đây là bằng chứng desktop của implementer; không gán sang APK cũ.
- Handoff11/12, CHECKLIST và SUMMARY đã có. Cloud/physical/video giữ trạng thái userdeferred/waived; rehearsal vẫn cần người thực hiện.

Evidence đọc/hash và tính lại: `evidence/project-audit-2026-10-22/c6008f5-evidence-audit.json`.

## Lỗi còn lại và kết quả sửa source

| Mục | Tái hiện / ảnh hưởng | Sửa và kiểm lại |
|---|---|---|
| PR22-01 sau bản vá đầu | c6008f5 bỏ IP limit cho tất cả pump paths; ON/sai auth/body có thể đi qua limiter. OFF trailing-slash lại bị429 trước redirect. | Chỉ POST OFF có key, JSONmedia và `PumpRequest` hợp lệ được miễn. ON/invalid/unauth vẫn bị hạn mức; slash redirect OFF hợp lệ được giữ. Regression nhiều trường hợp. |
| Bộ nhớ limiter | Bucket IP không quay lại không được thu hồi, số key tăng không có bound. | Ordered expiry theo hit cuối; cap10000bucket, không evict allowance đang sống; validOFF không phụ thuộc capacity. Kiểm expiry/capacity và quota không reset. |
| PR22-02 / thiếu file dump | c6008f5 đã truyền lỗi pg_restore đúng. Nhưng file dump không tồn tại vẫn có thể DROP/CREATE target trước khi shell mở input thất bại. | Guard readable regular file trước mọiDocker/SQL; fake-Docker regression gồm mấtfile, fatalrestore exit37/no success/no posthook, successposthook, liveguard. |
| LAN TLS customport | Compose dùng MQTT_TLS_PUBLISHED_PORT khác8883 nhưng smoke luôn probe8883. | Probe theo biến cấu hình; fixture9883 đạt. |
| VPS smoke dependencies | bootstrap chỉ cài Python/venv, deploy gọi smoke imports ở systemPython chưa cài thư viện. | Venv riêng, requirements pin, cài trước thay đổi services; smoke dùng interpreter đó. Fixture máy sạch đạt; không deployVPS. |
| Số đo ESP32 | SUMMARY suy publish→WS≈50–60ms từ độ trễ UART/USB chưa đo độc lập. | Bỏ ước lượng; chỉ giữ WS-receive minus Serial-receive đã đo, không gọi là latency một chiều. |

Source sửa và test: [handoff repair](../handoffs/REPAIR-2026-10-22.md).

## Kiểm chứng độc lập source sau sửa

| Suite | Kết quả |
|---|---|
| Backend canonical dependencies | **161passed**,4integration deselected |
| Model-server baseline | **34passed** |
| Script/contract + latency + simulator | **142passed** (gồm9 operational regressions) |
| Quét knownsecret/privatekey/token ở candidatefiles | **0matches**, không in secret |

**Môi trường:** repo-root `.venv/Scripts/python.exe` có FastAPI0.159.1/Starlette1.3.1 đúngpyproject. `backend/.venv` cũ là0.119.0/0.48.0; không dùng để kết luận runtime hiện tại. Executable `model-server/.venv/Scripts/python.exe` từng bị Windows ApplicationControl chặn **không được chạy lại/đổi tên/bypass**; model-server tests ở đây chạy bằng canonical interpreter được phép. Không thay policyWindows hoặc dependency đã pin.

Ca OFF khôngContent-Type chỉ202 ở thư viện cũ, nhưng422 ở FastAPI hiện tại có strictcontent-type; đã kiểm lại phiên bản và **không ghi thành lỗi source hiện hành**, không thêm compatibility ngoài phạm vi.

## Build và kiểm tra runtime

- Unity mới: EditMode113/113 và Navigation15/15 đã đạt; manager sẽ đối chiếu XML/sourcehash/artifact sau handoff. Suite Navigation dùng mock, không thay physicalAR.
- APK22/10 mới đang build riêng, giữ nguyên APK09 SHA2a28fd5b và metadata lịch sử. Chưa coi build là đã cài lên Honor.
- E12run3 đang sở hữu stack: giữ nguyên service/broker/DB, không tạo publisher cạnh tranh. API đang chạy chưa được cập nhật patch mới trong lúc đo.
- Sau E12 hoàn tất, manager mới rebuild/recreate riêng API giữdata, kiểm sourcehash trong container và smoke/auth không phát lệnh phần cứng.

Trạng thái build/runtime cuối sẽ được cập nhật vào cuối file trước khi chốt lượt sửa. Không dùng các dòng đangchạy/pending này làm bằng chứng đã hoàn tất.

## Finding bổ sung trong vòng sửa

- `infra/backup/verify_restore.sh`: hai query đếm lỗi SQL từng có thể cùng trả stdout rỗng/exit0 và báo PASS giả. Đã thêm ON_ERROR_STOP; regression kiểm exit39/noPASS và trường hợp thành công.
- `infra/backup/restore.sh`: POSTGRES_DB có quote hoặc .env cũ khác container có thể vượt guard FORCE_LIVE. Nay lấy tên database từ container đang chạy, lỗi/empty thì dừng trước DROP. Regression quoted/stale.env đạt. Không chạy restore vào DB thật.

## Kết quả cuối lượt sửa

**Các lỗi phần mềm tái hiện trong vòng review đã sửa và kiểm lại đạt.** Implementation bởi gpt-6.1-sol/high; manager kiểm độc lập. Không có commit/push trong lượt này.

- API image đã rebuild và chỉ recreate API sau khi E12 kết thúc; container healthy, SHA256 ip_limit.py trong image/container bằng source `90d30fc54f11d17147a0838c968478b79722fdbb9a9c4ee5f176265faa9e5305`. Volumes/DB/broker/model-server giữ nguyên; autowater false.
- Security live **16/16 PASS**,21.93s; valid pump1s chỉ simulatorplant02. HTTPhealth/authenticatedplants/WebSocket/MQTTTLS smoke **PASS**. Không validON/flash vào phần cứng.
- Unity XML độc lập **113EditMode+15Navigation PASS**; **744/744 sourcehash khớp**. APK mới `unity/SmartGardenAR/Builds/SmartGarden-v2-phase10-repair-22oct.apk`,60,379,262bytes, SHA256 `6e60d70f951eb78cae040192704271d08b5054d3cd442f01d5f61c96a60ee20e`; ARM64IL2CPP/packagev2/signaturev2 đã kiểm. ADB không thấydevice tại lần kiểm, **chưa cài/chưaphonePASS**. APK09 và metadata cũ đã khớp hash bản gốc; không gán FPS cũ cho APK mới.
- E12run3 tự kết thúc32phút: **192published/192readings**,soil54.91→22.89,cảnh báo soil_dry tại1526.4s. Chỉstatewarning vì diseasecap24h; không đủ chứng minh đầy đủ healthy→warning→critical. Không xoá dữ liệu/chẩn đoán để ép PASS.
- E1/TLS/watchdog/LiveXML ở c6008f5 đã audit ở đầu review. P09physical/relay tải thật/cloudVPS/diễn tậpbấmgiờ và soak2giờ còn giới hạn/deferred; không tự nghiệm thu toàn bộ12tasks. Task05/ML và heartbeat vẫn dừng.

Bằng chứng máy đọc: `evidence/project-audit-2026-10-22/repair-followup-checks.json`, `repair-unity-independent.json`, `e12-run3-independent.json`. Các mục pending/building ở trên là diễn biến trước kết quả cuối này.
