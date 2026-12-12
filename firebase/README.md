# Chạy Smart Garden bằng Firebase (không cần máy chủ riêng)

Theo [ADR-011](../docs/decisions/ADR-011-firebase-rtdb.md), ESP32 và điện thoại cùng dùng Firebase Realtime Database. Hai bên không cần chung Wi-Fi. Hợp đồng dữ liệu nằm trong [firebase-rtdb.md](../docs/contracts/firebase-rtdb.md). Gói **Spark (miễn phí)** là đủ dùng.

**Nâng từ 0.7.33–0.7.35 lên 0.7.36**

1. Sao lưu luật hiện tại, `/plants` và `/bindings`. Chạy kiểm thử trên trình giả lập ở cuối trang. Chỉ phát hành luật của Realtime Database. Không nạp lại `seed.json` vào vườn đang dùng.
2. Kênh 1 giữ mã mạch cũ. Hai kênh tùy chọn của `esp32-01` có mã `esp32-01-ch2` và `esp32-01-ch3`. Chúng dùng chung tài khoản `esp32-01@devices.smartgarden`. Không tạo tài khoản có hậu tố kênh.
3. Nạp [firmware tương ứng](../firmware/README.md) rồi cập nhật app. Vào **Thêm cây → Tìm cảm biến**. Cần kênh chưa ghép, trạng thái và số đo đất dưới 30 giây, không có lệnh tưới chưa kết thúc. Nếu tất cả kênh đã ghép, dùng **Ghép sau**.

**Vườn cũ hơn 0.7.33**

Sao lưu quy tắc, `/plants` và `/bindings` trước khi nâng cấp. Tạm ngừng chỉnh cây trên các máy.
Với mỗi cây đang hoạt động có `device_id`, tạo liên kết còn thiếu trong `/bindings`, ví dụ `"esp32-01": "plant-01"`.
Nếu hai cây dùng cùng thiết bị hoặc liên kết cũ khác hồ sơ hiện tại, kiểm tra lại trước khi tiếp tục.
Kiểm thử rồi cập nhật luật ở bước 3, đối chiếu lại liên kết và cập nhật tất cả điện thoại. Bỏ qua bước 4.

Luật trong `database.rules.json` yêu cầu lệnh bật tưới dùng giờ máy chủ `{".sv":"timestamp"}`,
thời lượng nguyên từ 1 đến 30 giây và đúng thiết bị đang gắn với cây còn hoạt động.
Lệnh dừng không cần thời lượng. Cây đã lưu trữ không thể bị khôi phục bằng bản chỉnh sửa cũ.

## 1. Tạo dự án Firebase

1. Vào [console.firebase.google.com](https://console.firebase.google.com) → **Add project**. Có thể tắt Google Analytics.
2. **Build → Realtime Database → Create database**:
   - Vùng: **Singapore (asia-southeast1)**.
   - Chế độ: **Locked mode**.
   - Ghi lại địa chỉ dạng `https://<tên>-default-rtdb.asia-southeast1.firebasedatabase.app`.
3. **Build → Authentication → Get started → Sign-in method**: bật **Email/Password**.
4. **Project settings → General**: chép **Web API key**. Khóa này không phải bí mật, nhưng đừng dùng chung cho việc khác.

## 2. Tạo tài khoản

Tạo trong **Authentication → Users → Add user**:

| Tài khoản | Email | Dùng cho |
|---|---|---|
| Chủ vườn | email của bạn | ứng dụng trên điện thoại |
| Thiết bị 1 | `esp32-01@devices.smartgarden` | ESP32 số 1 (mỗi bo một tài khoản, đúng `DEVICE_ID`) |

Mỗi tài khoản đặt một mật khẩu mạnh riêng. Chép **User UID** của tài khoản chủ vườn để dùng ở bước 4.

## 3. Nạp luật bảo mật

**Realtime Database → Rules**: dán toàn bộ nội dung [`database.rules.json`](database.rules.json) → **Publish**.

Hoặc dùng dòng lệnh, trong thư mục `firebase/`:

```powershell
npx firebase-tools login
npx firebase-tools deploy --only database --project <project-id>
```

## 4. Nạp dữ liệu ban đầu

1. Mở [`seed.json`](seed.json), thêm khối sau vào cấp gốc (thay bằng UID chủ vườn ở bước 2):
   ```json
   "owners": { "<UID chủ vườn>": true }
   ```
2. **Realtime Database → Data → ⋮ → Import JSON**, chọn tệp vừa sửa.

   ⚠️ Import ở gốc sẽ **ghi đè toàn bộ** cơ sở dữ liệu. Chỉ import lúc mới tạo.

## 5. Cấu hình ứng dụng (Unity)

1. Khi dùng dự án Firebase riêng, thay cả `apiKey` và `databaseURL` trong `unity/SmartGardenAR/Assets/_Project/Resources/Firebase/config.json`. Hai giá trị phải thuộc cùng dự án. Chỉ đặt cấu hình ứng dụng khách trong tệp này. Không đưa mật khẩu hay khóa tài khoản dịch vụ vào kho mã.
   ```json
   { "apiKey": "<Web API key>", "databaseURL": "https://<tên>-default-rtdb.asia-southeast1.firebasedatabase.app", "emulatorNamespace": "", "authEmulator": "" }
   ```
2. Build APK như bình thường.
3. Trên điện thoại vào **Cài đặt → Chỉnh kết nối**, tắt **Dữ liệu mẫu**, rồi điền:
   - **Địa chỉ:** URL Realtime Database ở trên.
   - **Khóa truy cập:** `email:mật khẩu` của tài khoản chủ vườn.

   Sau lần đăng nhập đầu, app chỉ giữ email và refresh token, **không lưu mật khẩu**.
4. Trên Android, **Kiểm tra kết nối** hiển thị **Lưu để xác thực Firebase**. Nhấn **Lưu** để đăng nhập. Vào **Vườn**, chọn cây đã gắn cảm biến và xem thời điểm cập nhật số đo.

## 6. Cấu hình ESP32

Xem [`firmware/README.md`](../firmware/README.md). Trong `firmware/include/secrets.h` điền Wi-Fi, `FIREBASE_DB_URL`, `FIREBASE_API_KEY`, `DEVICE_EMAIL`, `DEVICE_PASSWORD` và `DEVICE_ID`. Tệp này không được commit.

## Tự bấm thử trên máy tính (không cần Firebase thật, không cần ESP32)

Cấu hình đã kiểm tra dùng Node.js, Java 21, Firebase CLI 15.39.0 và Python có gói `requests`. Để thử trong Unity Editor, lưu lại cấu hình Firebase hiện tại rồi tạm đặt `apiKey` và `databaseURL` thành chuỗi rỗng trong `config.json`. Khôi phục cấu hình trước khi build APK.

Mở PowerShell trong thư mục gốc của dự án.

```powershell
Set-Location firebase
npx firebase-tools@15.39.0 emulators:exec --project demo-garden --only auth,database "python -u tools/e2e.py --manual"
```

Lệnh này làm ba việc:
- chạy Firebase giả trên máy (database ở cổng 9000, đăng nhập ở cổng 9099)
- nạp sẵn 2 cây và tài khoản `chu@vuon.test` / `secret123`
- chạy ESP32 giả `esp32-01`, gửi số đo mỗi 5 giây

Để cửa sổ này mở. Ánh sáng giả đi từ tối tới sáng rồi quay lại trong 2 phút. Bấm Ctrl+C để dừng; dữ liệu giả sẽ mất.

Trong Unity Editor:
1. Bấm **Play** → tab **Cài đặt**.
2. Tắt **Dữ liệu mẫu**.
3. Điền **Địa chỉ máy chủ** `http://127.0.0.1:9000` và **Khóa truy cập** `chu@vuon.test:secret123`.
4. Bấm **Kiểm tra kết nối**, rồi **Lưu thay đổi**.

Bản Editor tự trỏ tới emulator khi `config.json` còn trống. Bản APK không có cơ chế này.

## Thử với Firebase thật nhưng chưa có ESP32

Trình mô phỏng đóng vai `esp32-01`, dùng đúng giao thức của firmware:

```powershell
python firebase/tools/sim.py --db <URL database> --api-key <Web API key> --email esp32-01@devices.smartgarden --password <mật khẩu thiết bị>
```

Trong app, cây “Cà chua 1” sẽ có số đo mới khoảng 5 giây một lần. Lệnh tưới sẽ được trả `accepted` rồi `done`, và áp dụng thời gian nghỉ 60 giây như firmware.

## Kiểm tra luật trên máy (Firebase Emulator)

Cần Node.js và **Java 11 trở lên**:

```powershell
cd firebase
npx firebase-tools emulators:exec --project demo-garden "python tools/rules_test.py"
```

Script tạo tài khoản giả trong emulator rồi thử các trường hợp: thiết bị không ghi được lệnh bơm hay dữ liệu thiết bị khác, người lạ không đọc được vườn, `marker_id` không đổi được, cây không xóa cứng được, v.v.

Thử end-to-end với code thật của app. Cần đóng Unity Editor trước khi chạy:

```powershell
cd firebase
npx firebase-tools emulators:exec --project demo-garden "python tools/e2e.py --out ../unity/evidence/firebase-e2e"
```

Script nạp dữ liệu vào emulator, bật `sim.py` đóng vai `esp32-01`, rồi chạy PlayMode test `FirebaseEmulatorTests`. Test đi qua các bước:
- đăng nhập, nhận số đo trực tiếp
- tưới và nhận ack `accepted` → `done`, lệnh thứ hai bị từ chối vì đang nghỉ
- đọc lịch sử và cảnh báo
- thêm/sửa/xóa cây và lấy ảnh/PDF mã chậu

## Giới hạn

- Cảnh báo được tính khi ứng dụng đang mở. Không có thông báo đẩy khi app tắt.
- Lịch sử lưu 5 phút một mẫu.
- Ảnh lá không tải lên cloud, chỉ kết quả chẩn đoán được lưu.
- Ứng dụng có sẵn 30 mã chậu (`pot-01` … `pot-30`).
- Tưới tự động theo lịch không hỗ trợ ở chế độ này. Firmware vẫn tự ngừng bơm khi đất ≥75 %.
