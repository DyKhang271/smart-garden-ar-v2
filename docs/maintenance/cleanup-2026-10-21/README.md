# Dọn bản nháp và Docker — 21/10/2026

Theo yêu cầu user: dọn bản nháp/cache và Docker ngoài dự án, giữ phần cần chạy v2. Task10 đã dừng hai worker và checkpoint trước khi dọn; Task05 vẫn dừng.

- Chuyển 12 mục (8.680.689.602 byte) vào Windows Recycle Bin: Library/.utmp/Logs Unity và 9 APK cũ. Chỉ giữ Builds/SmartGarden-v2-phase09.apk, SHA2a28fd5b… đúng bản đã được user duyệt. Không dọn Thùng rác chung. Dung lượng này đã rời thư mục dự án nhưng chưa phải dung lượng ổ đĩa được giải phóng vì còn ở Thùng rác.
- Lệnh xóa vĩnh viễn ban đầu bị kiểm duyệt tự động từ chối với thông báo blocked by policy; phương án đưa vào Thùng rác đã thực hiện thành công.
- Docker: xóa ba image không có container sử dụng: linemod-studio:local, postgres:16-alpine, eclipse-mosquitto:2; builder prune dọn2,214GB cache. Docker system df images4,408→3,409GB, build cache2,214→0. Không suy dung lượng VHD Windows tự co lại.
- Giữ5container của v2 (4runninghealthy, simulator đangstopped),5tagimage cần thiết, network và4volume images/pgdata/mqtt-data/mqtt-log. Không có container/volume ngoài dự án trong Docker engine hiện hành.
- Kiểm lại2.998file source/evidence/model/config/SDK/APK: toàn bộhash nguyên. Giữ .git, uncommitted source, ML/data/checkpoints/recipes/baseline, credentials, archives và assetV3. API /health HTTP200, db/mqtt connected. Không inference/train/Unityrebuild hoặc phần cứng.
- Library là cache được Unity tạo lại khi mở Editor; không cần cho APK và backend đang chạy. Không build lại chỉ để tái tạo cache vừa dọn.

Định danh và đường dẫn đã kiểm ở file-delete-plan.json, recycled-files.jsonl, docker-delete-plan.json; before/after và verification.json cùng thư mục. Chỉ thao tác đúng target đã xác minh trong repo, không dựa vào trạng thái Git untracked để xóa source.
