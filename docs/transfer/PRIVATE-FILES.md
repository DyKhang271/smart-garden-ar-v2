# Dữ liệu riêng và khôi phục

Git chứa source, MD, contract, tests, evidence đã lọc và model baseline qua LFS. Private Release chứa archive **AES-256-GCM** có manifest SHA256 cho từng file. Khóa giải mã ở máy cũ, tách khỏi repo/Release; giữ thêm bản khóa ở nơi riêng. Mất khóa thì không khôi phục được archive.

Archive gồm `workspace/resources` (archive SDK/guides/license gốc vàv2), `workspace/asset-sources`, SDK EasyAR embedded, `infra/.env`, mật khẩu broker, ML data/checkpoints/outputs hiện có, APK cuối, raw phone evidence hiện có và `volumes/*.tar.gz` của4volumes. Không gồm venv/cache/UnityLibrary/thùng rác/token GitHub. Đây là bản sao dữ liệu, không phải quyền chạy lại ML.

Archive lớn2,412,753,469bytes được chia3part để tải qua Release. Trong một thư mục cha mới, ví dụ `D:\GardenTransfer`, đặt repo đã clone cạnh3file `.sgbackup.part01`/02/03, manifest `.parts.json` và khóa. Từ root repo, ghép file trước (stdlib, không cần cài thêm):

```powershell
python scripts/transfer/join_backup.py --manifest ..\smart-garden-state-2026-10-22.parts.json --output ..\smart-garden-state-2026-10-22.sgbackup
```

Script đối chiếu SHA từng part và archive hoàn chỉnh, từ chối ghi đè file hiện có. SHA archive: `1005f43c45b3eccc0f4f29253399f9788a8c93dfbad538d65a478f4863d28add`.
Sau đó xác thực và giải nén:

```powershell
python -m venv .transfer-venv
.\.transfer-venv\Scripts\python -m pip install -r scripts/transfer/requirements.txt
.\.transfer-venv\Scripts\python scripts/transfer/private_bundle.py verify --bundle ..\smart-garden-state-2026-10-22.sgbackup --key-file ..\smart-garden-state-2026-10-22.sgbackup.key
.\.transfer-venv\Scripts\python scripts/transfer/private_bundle.py restore --bundle ..\smart-garden-state-2026-10-22.sgbackup --key-file ..\smart-garden-state-2026-10-22.sgbackup.key --destination ..\restored-state
```

`restore` chỉ nhận destination chưa tồn tại, xác thực GCM trước khi giải nén và đối chiếu hash. Archive mở ra có:

```text
restored-state/
  manifest.json
  workspace/
    smart-garden-ar-v2/  # chỉ các file riêng không có trong Git
    resources/
    asset-sources/
  volumes/
```

Copy các file từ `restored-state/workspace/smart-garden-ar-v2/` vào repo clone `smart-garden-ar-v2/`. Copy `resources/` và `asset-sources/` vào **cùng thư mục cha** với repo. Giữ tên repo hoặc điều chỉnh đường dẫn khi copy. Không copy đè Git source từ một bản dự án cũ.

Mở Docker Desktop Linux, giữ mọi container dự án dừng, chạy từ repo:

```powershell
python scripts/transfer/restore_volumes.py --backup-dir ..\restored-state\volumes
python scripts/transfer/verify_checkout.py
```

Script volume chỉ cho ghi vào4volumes **rỗng** tên `smart-garden-ar-v2_{pgdata,images,mqtt-data,mqtt-log}` và từ chối target đã có dữ liệu. Không chạy restore vào máy cũ. Dữ liệu DB là snapshot physical PostgreSQL16/Timescale2.17.2: dùng đúng image pin và Linux x86_64 như máy nguồn. Khác kiến trúc phải làm logical dump/restore riêng trước khi chuyển, không mặc định archive volume portable mọi nền tảng.

Giữ nguyên `.env` tương ứng volumes nếu muốn tiếp tục dữ liệu cũ; không chạy `init` tạo password khác rồi gắn DB cũ. App trên máy mới cần nhập API key từ `.env` một cách riêng tư, đổi địa chỉ host theo LAN mới. Không đưa key vào Markdown/log/Git dù repo private. Firmware hiện chưa có `secrets.h` thật; chỉ có template, hardware vẫn deferred.
