# Nâng cấp backend quản lý cây trên máy LAN

Thực hiện từ gốc repo bằng Git Bash. Chỉ áp dụng cho Compose project `smart-garden-ar-v2` trên laptop. Migration 003–005 đi cùng bản API mới. Giữ database gốc và image API cũ đến khi xác nhận bản mới ổn định. [ADR-008](../decisions/ADR-008-self-service-plants.md)

## Trước khi mở Docker Desktop

Compose dùng `restart: unless-stopped`. Khi daemon khởi động, container đã chạy có thể tự lên bằng cấu hình cũ. `.env` hiện đặt `AUTO_STOP_ENABLED=true`, nên API cũ có thể gửi OFF khi nhận telemetry. `docker desktop start` trên máy không có tùy chọn ngăn container tự khởi động. Cần xác nhận từ phiên trước rằng API đã được dừng bằng `docker compose stop api`, hoặc cô lập mọi đường ESP32/nhà phát telemetry và client truy cập stack trước khi mở Docker Desktop. Giữ cô lập qua lần kiểm tra API. Khi cả hai phương án chưa xác minh được, hoãn thao tác với stack. [Docker restart policies](https://docs.docker.com/engine/containers/start-containers-automatically/) · [Docker Desktop start](https://docs.docker.com/reference/cli/docker/desktop/start/)

Một phương án cho lần khởi động có kiểm soát là tạm chặn cả quyền đọc telemetry và quyền publish của tài khoản `backend` trong `infra/mosquitto/config/acl`, giữ quyền đọc `$SYS/#` cho broker health và giữ các client app ngắt kết nối. Broker hiện tại dùng `start.sh` để chép ACL bind-mounted vào `tmpfs` mỗi lần lên. Trước khi dựa vào cách này, xác nhận container broker hiện hữu dùng đúng script và đường dẫn đã ghi ở lần chạy trước. Khi cấu hình container cũ chưa xác minh được, vẫn cần cô lập nguồn MQTT trước khi khởi động. Sau khi Docker chạy, kiểm tra ACL đã áp dụng, tránh dùng lệnh thử publish vào topic bơm.

Khi daemon sẵn sàng, đối chiếu context và đúng project, kiểm tra volume `pgdata` hiện hữu, lưu image đang gắn với API và dừng API. Tạm ngắt publisher/simulator của đúng project và chờ mọi chu kỳ bơm đã kết thúc theo trạng thái thiết bị trước bảo trì. Các bước kiểm tra dưới đây chỉ dùng SQL và HTTP GET. `demo-lan.sh`, `deploy.sh`, probe MQTT/latency và bộ kiểm thử Docker integration có thể phát telemetry hoặc điều khiển simulator.

```bash
set -euo pipefail
compose=(docker --context desktop-linux compose --env-file infra/.env -f infra/docker-compose.yml)
"${compose[@]}" ps -a
api_id=$("${compose[@]}" ps -aq api)
db_id=$("${compose[@]}" ps -aq db)
test -n "$api_id" && test -n "$db_id" || exit 1
docker --context desktop-linux inspect --format '{{range .Mounts}}{{if eq .Destination "/var/lib/postgresql/data"}}{{.Name}}{{end}}{{end}}' "$db_id"
stamp=$(date -u +%Y%m%d%H%M%S)
old_image="smart-garden-ar-v2-api:before-self-service-$stamp"
"${compose[@]}" stop api
test -z "$("${compose[@]}" ps --status running -q api)" || exit 1
docker --context desktop-linux tag "$(docker --context desktop-linux inspect --format '{{.Image}}' "$api_id")" "$old_image"
"${compose[@]}" start --wait db
```

Nếu image gốc đã biến mất khỏi image store, giữ nguyên container dừng. Có thể xuất rootfs bằng `docker container export`, nhập lại bằng `docker import` với `USER`, `WORKDIR`, `CMD` và các biến môi trường hệ thống cần thiết. Chỉ lấy các biến được xác định rõ như `PATH` và `LANG`. Khôi phục vào một DB thử riêng và xác minh image chạy được trước khi thay container API cũ.

## Sao lưu và thử migration trên bản khôi phục

Giữ API và mọi nguồn ghi vào DB dừng từ khi sao lưu đến khi xác minh xong. Dùng thư mục riêng tư có đủ chỗ chứa bản dump và kiểm tra dung lượng volume DB cho bản khôi phục. `pg_dump` chỉ chứa metadata chẩn đoán, ảnh chẩn đoán vẫn nằm trên volume `images`. Giữ volume đó cùng bản sao lưu riêng đang có. Ghi lại phiên bản PostgreSQL và TimescaleDB; đích khôi phục dưới đây ở cùng PostgreSQL, cùng bản extension. [Tiger Data logical backup](https://www.tigerdata.com/docs/deploy/self-hosted/backup-and-restore/logical-backup)

```bash
umask 077
work="infra/backup/dumps/self-service-$stamp"
mkdir "$work"
dump="$work/before.dump"
candidate="sg_candidate_$stamp"
live=$("${compose[@]}" exec -T db sh -c 'printf "%s" "$POSTGRES_DB"')
[[ $live =~ ^[a-z_][a-z0-9_]{0,62}$ ]] || exit 1
[[ $live != postgres && $live != "$candidate" ]] || exit 1
db_sql() {
  "${compose[@]}" exec -T db sh -c 'exec psql -X -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$1" -Atq' sh "$1"
}
db_sql "$live" <<'SQL'
SHOW server_version;
SELECT extversion FROM pg_extension WHERE extname = 'timescaledb';
SELECT count(*) FROM pump_commands WHERE status IN ('sent', 'accepted');
SQL
```

Xác nhận số lệnh đang chờ là 0. Tiếp tục với cùng phiên Git Bash để giữ các biến trên.

```bash
"${compose[@]}" exec -T db sh -c 'exec pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Fc -Z 6' > "$dump.partial"
test -s "$dump.partial" || exit 1
mv "$dump.partial" "$dump"
sha256sum "$dump" > "$work/before.sha256"
"${compose[@]}" exec -T db pg_restore --list < "$dump" > "$work/before.toc"
printf 'CREATE DATABASE "%s";\n' "$candidate" | db_sql postgres
db_sql "$candidate" <<'SQL'
CREATE EXTENSION timescaledb;
SELECT timescaledb_pre_restore();
SQL
"${compose[@]}" exec -T db sh -c 'exec pg_restore -U "$POSTGRES_USER" -d "$1" --no-owner --exit-on-error' sh "$candidate" < "$dump"
db_sql "$candidate" <<'SQL'
SELECT timescaledb_post_restore();
SQL
cat > "$work/verify.sql" <<'SQL'
SELECT extversion FROM pg_extension WHERE extname = 'timescaledb';
SELECT hypertable_schema, hypertable_name, num_chunks
  FROM timescaledb_information.hypertables WHERE hypertable_name = 'readings';
SELECT 'devices', count(*) FROM devices
UNION ALL SELECT 'plants', count(*) FROM plants
UNION ALL SELECT 'readings', count(*) FROM readings
UNION ALL SELECT 'alerts', count(*) FROM alerts
UNION ALL SELECT 'diagnoses', count(*) FROM diagnoses
UNION ALL SELECT 'pump_commands', count(*) FROM pump_commands ORDER BY 1;
SELECT device_id, count(*), min(time), max(time) FROM readings GROUP BY device_id ORDER BY 1;
SQL
db_sql "$live" < "$work/verify.sql" > "$work/before.check"
db_sql "$candidate" < "$work/verify.sql" > "$work/restored.check"
diff -u "$work/before.check" "$work/restored.check"
grep -q '^public|readings|' "$work/restored.check"
sha256sum -c "$work/before.sha256"
for file in 003_self_service_plants.sql 004_reading_receipt.sql 005_pump_command_binding.sql; do
  cmp "infra/db/init/$file" "backend/app/migrations/$file"
  db_sql "$candidate" < "infra/db/init/$file"
done
db_sql "$candidate" < "$work/verify.sql" > "$work/migrated.check"
diff -u "$work/before.check" "$work/migrated.check"
```

Kiểm thêm trên candidate rằng các cột trong 003–005, `plant_identity_seq` và các index mới đều hiện diện. Các hàng đọc cũ có `received_at` null và lệnh cũ có `binding_known=false` nếu các cột chưa có trước nâng cấp. Kiểm nhóm cảnh báo được đóng theo 003–004 và giữ lịch sử. Nếu bất kỳ lệnh nào lỗi, giữ database gốc, dump, log và candidate để kiểm tra. Chỉ chuyển sang bước sau khi khôi phục hoàn chỉnh, hypertable và dữ liệu đều đạt. PostgreSQL chạy từng migration trong một transaction, nên lỗi ở migration sau có thể xảy ra khi migration trước đã commit trên candidate.

## Kiểm bản API mới trên database đã nâng cấp

Tạo file Compose bổ sung trong thư mục riêng tư của đợt nâng cấp. Override giới hạn API ở loopback và tắt hai tác vụ tự động lúc xác minh. Cú pháp `!override` thay toàn bộ danh sách cổng. [Compose merge](https://docs.docker.com/reference/compose-file/merge/)

```yaml
services:
  api:
    image: ${SG_UPGRADE_API_IMAGE:?set upgrade image}
    environment:
      DATABASE_URL: ${SG_UPGRADE_DATABASE_URL:?set upgrade database URL}
      AUTO_WATER_ENABLED: "false"
      AUTO_STOP_ENABLED: "false"
    ports: !override
      - "127.0.0.1:${API_PUBLISHED_PORT:-8000}:8000"
```

Lưu tệp là `verify.compose.yml` trong `$work`. Dùng Python 3.12 để thay đúng phần tên database trong URL do Compose giải quyết. URL và mật khẩu chỉ đi qua pipe và biến môi trường trong phiên này. Chạy khi shell tracing đang tắt. Kiểm và build riêng API, sau đó khởi động API trên candidate. Trỏ API sang candidate giữ nguyên database gốc. Lệnh đổi tên database của TimescaleDB 2.17.2 dừng background worker. [Mã nguồn TimescaleDB 2.17.2](https://github.com/timescale/timescaledb/blob/2.17.2/src/loader/loader.c#L457-L470)

```bash
export SG_UPGRADE_API_IMAGE="smart-garden-ar-v2-api:self-service-$stamp"
db_url() {
  "${compose[@]}" config --format json | python -c '
import json, sys
from urllib.parse import quote, unquote, urlsplit, urlunsplit
try:
    url = urlsplit(json.load(sys.stdin)["services"]["api"]["environment"]["DATABASE_URL"])
    assert url.scheme == "postgresql+asyncpg" and url.hostname == "db"
    assert unquote(url.path) == "/" + sys.argv[1]
    print(urlunsplit(url._replace(path="/" + quote(sys.argv[2], safe=""))))
except (KeyError, ValueError, AssertionError):
    raise SystemExit("DATABASE_URL does not match the expected Compose DB") from None
' "$live" "$1"
}
SG_UPGRADE_DATABASE_URL=$(db_url "$candidate")
export SG_UPGRADE_DATABASE_URL
verify_compose=("${compose[@]}" -f "$work/verify.compose.yml")
"${verify_compose[@]}" config --quiet
"${verify_compose[@]}" build api
"${compose[@]}" start --wait mosquitto
"${verify_compose[@]}" up -d --no-deps --no-build --pull never --wait api
```

Broker hiện hữu cần healthy để `/health` xác nhận MQTT. Dùng HTTP GET qua `127.0.0.1` và cổng API của máy. Đối chiếu `/health`, `/api/v1/plants`, `/api/v1/devices/available`, hai PNG seed theo SHA-256 trong `backend/app/marker_assets`, PDF đúng kiểu và tên file, cùng lịch sử ít nhất một cây seed. Nếu có marker do người dùng tạo từ bản trước, so SHA-256 của PNG với bytes lưu trong DB. GET thiếu key cần trả 401. Đọc key qua biến trong tiến trình kiểm hoặc từ env bên trong API container và đặt vào `X-API-Key`. Chỉ ghi mã HTTP, hash hoặc kết quả so sánh. Tránh trace request, in toàn bộ `docker inspect`/`docker compose config` hoặc đưa key vào URL. Các fixture backend riêng bao phủ thêm/sửa/xóa và tạo marker mà không cần ghi cây thử vào vườn thật.

Giữ truy cập loopback và cô lập publisher đến khi các kiểm tra đạt. Khi chuyển cấu hình chạy lâu dài, cập nhật phần tên DB của `DATABASE_URL` trong `infra/.env` và giữ `POSTGRES_DB` trỏ đến DB gốc. `backup.sh`, `verify_restore.sh` và `manage.py psql` lấy đích từ `DATABASE_URL` và kiểm tra khớp với container API đang chạy. `restore.sh` bảo vệ cả DB đang dùng lẫn DB gốc. `manage.py up` và `demo-lan.sh` dùng cấu hình Compose chính, nên giữ đích DB đã cập nhật khi chạy sau này. Duy trì `AUTO_STOP_ENABLED=false` và `AUTO_WATER_ENABLED=false` trong lượt kiểm. Khi đưa app trở lại sử dụng, giữ cấu hình mạng và bảo vệ bơm đã xác nhận trước bảo trì.

## Khôi phục nếu lỗi sau chuyển database

Khi API mới chưa mở cho client/publisher, dừng API rồi trỏ image cũ vào database gốc. Candidate được giữ để kiểm tra. Nếu hệ thống đã mở lại để ghi dữ liệu, giữ cả hai bản và đối chiếu các bản ghi phát sinh trước khi chuyển tiếp.

```bash
"${verify_compose[@]}" stop api
export SG_UPGRADE_API_IMAGE="$old_image"
SG_UPGRADE_DATABASE_URL=$(db_url "$live")
"${verify_compose[@]}" up -d --no-deps --no-build --pull never --wait api
```

Xác nhận lại `/health`, dữ liệu cây và lịch sử trước khi mở lại client. Không ghi đè database bằng `restore.sh FORCE_LIVE=1` trong quy trình này. Giữ bản sao và hai database đến khi xác nhận khôi phục thành công.

## Kết quả diễn tập ngày 13/11/2026

- PostgreSQL 16.10 riêng, chỉ nghe `127.0.0.1`, dùng dữ liệu tổng hợp. 238 kiểm thử backend đạt, 4 ca tích hợp Docker loại khỏi lượt chạy. 9 ca kiểm thử script vận hành đạt với lệnh Docker mô phỏng.
- `pg_dump` và `pg_restore` phục hồi chính xác nội dung sáu bảng mẫu. Restore từ dump bị cắt trả lỗi. Lỗi mô phỏng giữa migration 004 hoàn tác cột và index của 004. Migration 003–005 chạy lại hai lượt giữ dữ liệu cũ. Thử lỗi trước `COMMIT` khi chuyển hai tên DB, sau đó chuyển thật và đổi ngược trên các DB tổng hợp đều đạt.
- Gói TimescaleDB 2.17.2 chính thức cho PostgreSQL 16 Windows có SHA-256 `71f3967732e2f963bd8c92402d94adf56dd89c13c7fd19778648d2eb9f86681a`. Windows Application Control chặn nạp `timescaledb.dll` trong cụm thử. Diễn tập PostgreSQL thuần dùng schema mẫu và bỏ phần tạo hypertable. [Bản phát hành TimescaleDB 2.17.2](https://github.com/timescale/timescaledb/releases/tag/2.17.2)

## Kết quả kiểm chứng TimescaleDB Linux ngày 13/11/2026

- Sau khi xác nhận thiết bị và client đã ngắt kết nối, Docker Desktop khởi động lại API, DB, broker và model-server. API v2 được dừng trước khi tạo bản sao lưu. Simulator ở trạng thái dừng. Đã xác nhận đúng volume `smart-garden-ar-v2_pgdata`, PostgreSQL 16.6 và TimescaleDB 2.17.2.
- Dump `infra/backup/dumps/self-service-20261113150438/before.dump` có 123.863 byte, SHA-256 `2e3245d45542632a91640f186c9a763d9dc0be756a863135b8301765dfba5413`. TOC và khôi phục đầy đủ đều đạt. `sg_candidate_20261113150438` có ba chunk của hypertable `readings`. Digest dữ liệu của sáu bảng khớp DB gốc sau khôi phục. Có 5.866 số đo, 131 lệnh lịch sử, 102 chẩn đoán, 113 cảnh báo, hai cây và hai thiết bị. Migration 003–005 chạy hai lần, giữ số hàng và dữ liệu cũ. Database `smartgarden` gốc giữ nguyên digest trong phép so sánh trước và sau migration.
- Image mới `smart-garden-ar-v2-api:self-service-20261113150438`, digest `sha256:5ad1277891594f3b8d5b3241cf0681fa745ca3ecd4b27458915baa5de687c977`. Digest image cũ của container hiện hữu không còn trong image store. Đã giữ container cũ và dựng lại image `smart-garden-ar-v2-api:recovered-20261113150438` từ rootfs chỉ đọc của nó, digest `sha256:4d0e85c5300b3c5dae5b1825e7cd6c3f3179de07af1b8842321f2f39b12fa869`. Rootfs export có SHA-256 `b65ce0b67c04a9b3dcdad009cc42f7f935da52d4dedd2013bbc785196080ac78`. Image dựng lại có UID 10001, thư mục `/srv` và lệnh Uvicorn của container cũ.
- Hai image dùng database đã sao chép, broker thử riêng, không mở cổng host, không mount volume ảnh thật, `AUTO_WATER_ENABLED=false` và `AUTO_STOP_ENABLED=false`. GET xác nhận health 200, truy cập thiếu key 401, hai cây seed và bốn điểm lịch sử `time_bucket`. Image mới trả 200 cho danh sách thiết bị và hai PDF. SHA-256 của hai PNG seed khớp tệp nguồn. Image phục hồi trả 404 cho route mới như bản trước nâng cấp. Hai API thử cùng chạy trong lượt GET đầu nên dùng trùng MQTT client ID. Kiểm ổn định chạy riêng từng container. Số lệnh bơm giữ nguyên ở cả ba database.
- API chính vẫn dừng tại thời điểm bàn giao. Database gốc và candidate cùng tồn tại. Khi chuyển đổi được duyệt, có thể giữ API cũ và chuyển traffic bằng cấu hình API riêng, hoặc dùng image phục hồi để trỏ trở lại `smartgarden` nếu cần rollback. Ghi lại tên DB mới và chỉnh đích backup định kỳ trước khi mở cho người dùng.
