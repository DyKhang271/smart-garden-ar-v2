package com.smartgarden.ar.v2;

import android.Manifest;
import android.app.Activity;
import android.app.Dialog;
import android.bluetooth.BluetoothAdapter;
import android.bluetooth.BluetoothDevice;
import android.bluetooth.BluetoothGatt;
import android.bluetooth.BluetoothGattCallback;
import android.bluetooth.BluetoothGattCharacteristic;
import android.bluetooth.BluetoothGattService;
import android.bluetooth.BluetoothManager;
import android.bluetooth.BluetoothProfile;
import android.bluetooth.BluetoothStatusCodes;
import android.bluetooth.le.BluetoothLeScanner;
import android.bluetooth.le.ScanCallback;
import android.bluetooth.le.ScanFilter;
import android.bluetooth.le.ScanResult;
import android.bluetooth.le.ScanSettings;
import android.content.Context;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.ColorDrawable;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.ParcelUuid;
import android.text.InputFilter;
import android.text.InputType;
import android.view.ContextThemeWrapper;
import android.view.View;
import android.view.Window;
import android.view.WindowManager;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputMethodManager;
import android.widget.Button;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import java.nio.ByteBuffer;
import java.nio.CharBuffer;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.security.SecureRandom;
import java.util.Arrays;
import java.util.Collections;
import java.util.HashSet;
import java.util.UUID;
import javax.crypto.Cipher;
import javax.crypto.Mac;
import javax.crypto.spec.GCMParameterSpec;
import javax.crypto.spec.SecretKeySpec;

// Unity only opens this platform dialog. No credential or callback crosses JNI.
@SuppressWarnings("deprecation")
public final class GardenWifiSetup extends android.app.DialogFragment {
    private static final String TAG = "GardenWifiSetup";
    private static final UUID SERVICE = UUID.fromString("53470001-e12e-4a32-b864-a800c8ee265c");
    private static final UUID CHANNEL = UUID.fromString("53470002-e12e-4a32-b864-a800c8ee265c");
    private static final String START = "Nhấn và thả EN, chờ nửa giây, rồi giữ BOOT 2 giây và thả ra.";
    private int ink, muted, green, onGreen, fieldColor, line, errorColor;
    private final Handler ui = new Handler(Looper.getMainLooper());
    private final HashSet<BluetoothDevice> found = new HashSet<>();
    private LinearLayout devices, form;
    private TextView hint, status;
    private Button action;
    private EditText proof, ssid, password;
    private BluetoothLeScanner scanner;
    private ScanCallback scan;
    private boolean scanWhenResumed;
    private BluetoothDevice device;
    private String boardId;
    private Transfer transfer;

    public static void open(Activity activity, boolean light) {
        if (activity == null) return;
        activity.runOnUiThread(() -> {
            if (activity.isFinishing() || activity.isDestroyed()) return;
            android.app.FragmentManager manager = activity.getFragmentManager();
            if (manager.isStateSaved() || manager.findFragmentByTag(TAG) != null) return;
            GardenWifiSetup setup = new GardenWifiSetup();
            Bundle args = new Bundle();
            args.putBoolean("light", light);
            setup.setArguments(args);
            setup.show(manager, TAG);
        });
    }

    private int dp(int value) {
        return Math.round(getResources().getDisplayMetrics().density * value);
    }

    private GradientDrawable box(int color, int radius, int border) {
        GradientDrawable bg = new GradientDrawable();
        bg.setColor(color);
        bg.setCornerRadius(dp(radius));
        if (border != 0) bg.setStroke(dp(1), border);
        return bg;
    }

    private LinearLayout column(Context c) {
        LinearLayout layout = new LinearLayout(c);
        layout.setOrientation(LinearLayout.VERTICAL);
        return layout;
    }

    private TextView label(LinearLayout parent, String value, int sp, int color) {
        TextView text = new TextView(parent.getContext());
        text.setText(value);
        text.setTextSize(sp);
        text.setTextColor(color);
        text.setPadding(0, dp(6), 0, dp(6));
        parent.addView(text);
        return text;
    }

    private Button button(LinearLayout parent, String value, boolean primary) {
        Button button = new Button(parent.getContext());
        button.setText(value);
        button.setAllCaps(false);
        button.setTextSize(16);
        button.setTextColor(primary ? onGreen : ink);
        button.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
        button.setLetterSpacing(0);
        button.setPadding(dp(8), dp(6), dp(8), dp(6));
        button.setMinHeight(dp(48));
        button.setStateListAnimator(null);
        button.setBackground(new RippleDrawable(ColorStateList.valueOf(0x2288ccaa),
            box(primary ? green : fieldColor, 16, primary ? 0 : line), null));
        LinearLayout.LayoutParams lp = parent.getOrientation() == LinearLayout.HORIZONTAL
            ? new LinearLayout.LayoutParams(0, -2, primary ? 1.8f : 1)
            : new LinearLayout.LayoutParams(-1, -2);
        lp.topMargin = dp(8);
        if (primary) lp.setMarginStart(dp(8));
        parent.addView(button, lp);
        return button;
    }

    private EditText field(String title, boolean hidden, int limit) {
        TextView label = label(form, title, 15, muted);
        EditText input = new EditText(form.getContext());
        input.setId(View.generateViewId());
        label.setLabelFor(input.getId());
        input.setSaveEnabled(false);
        input.setSingleLine();
        input.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS |
            (hidden ? InputType.TYPE_TEXT_VARIATION_PASSWORD : InputType.TYPE_TEXT_VARIATION_NORMAL));
        input.setImeOptions(EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING | EditorInfo.IME_ACTION_NEXT);
        input.setFilters(new InputFilter[] {new InputFilter.LengthFilter(limit)});
        input.setMinHeight(dp(48));
        input.setTextSize(16);
        input.setTextColor(ink);
        input.setPadding(dp(12), dp(6), dp(12), dp(6));
        input.setBackground(box(fieldColor, 12, line));
        form.addView(input);
        return input;
    }

    @Override public Dialog onCreateDialog(Bundle state) {
        boolean light = getArguments() != null && getArguments().getBoolean("light");
        ink = light ? 0xff18352b : 0xfff1faf4;
        muted = light ? 0xff3e5f52 : 0xffbad2c5;
        green = light ? 0xff276147 : 0xffb5f2c9;
        onGreen = light ? 0xfff9fffa : 0xff102b24;
        fieldColor = light ? 0xffe2efe6 : 0xff132c25;
        line = light ? 0xff86aa98 : 0xff36594c;
        errorColor = light ? 0xff852736 : 0xffffadad;
        Context c = new ContextThemeWrapper(getActivity(), light
            ? android.R.style.Theme_Material_Light_Dialog_NoActionBar : android.R.style.Theme_Material_Dialog_NoActionBar);
        Dialog dialog = new Dialog(c);
        dialog.setCanceledOnTouchOutside(false);
        Window window = dialog.getWindow();
        window.addFlags(WindowManager.LayoutParams.FLAG_SECURE);
        window.setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
        window.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        LinearLayout card = column(c);
        card.setPadding(dp(16), dp(12), dp(16), dp(14));
        card.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
        GradientDrawable surface = new GradientDrawable(GradientDrawable.Orientation.TOP_BOTTOM,
            light ? new int[]{0xffe0f0e7, 0xfff5fcf6} : new int[]{0xff26483b, 0xff1a372f});
        surface.setCornerRadius(dp(24));
        surface.setStroke(dp(1), line);
        card.setBackground(surface);
        ScrollView scroll = new ScrollView(c);
        card.addView(scroll, new LinearLayout.LayoutParams(-1, -2, 1));
        LinearLayout content = column(c);
        scroll.addView(content);
        TextView title = label(content, "Wi-Fi cho ESP32", 24, ink);
        title.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
        if (Build.VERSION.SDK_INT >= 28) title.setAccessibilityHeading(true);
        hint = label(content, "", 15, muted);
        devices = column(c);
        content.addView(devices);
        form = column(c);
        content.addView(form);
        button(form, "Chọn mạch khác", false).setOnClickListener(v -> chooseBoard());
        proof = field("Mã riêng của mạch (32 ký tự)", true, 96);
        label(form, "Nhập hoặc dán mã trên nhãn. Có thể dùng dấu cách và gạch nối.", 14, muted);
        ssid = field("Tên Wi-Fi 2,4 GHz (SSID)", false, 64);
        password = field("Mật khẩu Wi-Fi", true, 128);
        password.setImeOptions(EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING | EditorInfo.IME_ACTION_DONE);
        status = label(card, "", 14, muted);
        status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        LinearLayout row = new LinearLayout(c);
        card.addView(row);
        button(row, "Đóng", false).setOnClickListener(v -> dismiss());
        action = button(row, "", true);
        action.setOnClickListener(v -> {
            if (device == null) requestScan();
            else send();
        });
        chooseBoard();
        dialog.setContentView(card);
        return dialog;
    }

    @Override public void onStart() {
        super.onStart();
        int width = getActivity().getWindow().getDecorView().getWidth();
        if (width <= 0) width = getResources().getDisplayMetrics().widthPixels;
        getDialog().getWindow().setLayout(Math.min(dp(440), width - dp(16)), -2);
    }

    private void showStatus(String text, boolean error) {
        status.setTextColor(error ? errorColor : muted);
        status.setText(text);
        status.setVisibility(text.isEmpty() ? View.GONE : View.VISIBLE);
    }

    private void chooseBoard() {
        device = null;
        boardId = null;
        clearFields();
        devices.removeAllViews();
        devices.setVisibility(View.VISIBLE);
        form.setVisibility(View.GONE);
        hint.setText(START + " Bạn có 3 phút để gửi thông tin Wi-Fi. Lần đầu, xem mã riêng qua USB ở 115200 baud và giữ mã ở nơi an toàn.");
        action.setText("Tìm thiết bị");
        showStatus("", false);
    }

    private void clearFields() {
        proof.getText().clear();
        password.getText().clear();
        ssid.getText().clear();
    }

    private String[] permissions() {
        return Build.VERSION.SDK_INT >= 31
            ? new String[]{Manifest.permission.BLUETOOTH_SCAN, Manifest.permission.BLUETOOTH_CONNECT}
            : new String[]{Manifest.permission.ACCESS_FINE_LOCATION};
    }

    private boolean permitted() {
        for (String permission : permissions())
            if (getActivity().checkSelfPermission(permission) != android.content.pm.PackageManager.PERMISSION_GRANTED)
                return false;
        return true;
    }

    private void requestScan() {
        if (permitted()) startScan();
        else requestPermissions(permissions(), 1);
    }

    @Override public void onRequestPermissionsResult(int request, String[] names, int[] grants) {
        if (request != 1 || !isAdded() || getDialog() == null || device != null) return;
        if (!permitted()) showStatus(Build.VERSION.SDK_INT >= 31
            ? "Cần quyền Thiết bị ở gần. Hãy cấp quyền trong cài đặt ứng dụng rồi tìm lại."
            : "Android cần quyền Vị trí để tìm mạch qua Bluetooth. Hãy cấp quyền rồi tìm lại.", true);
        else if (isResumed()) startScan();
        else scanWhenResumed = true;
    }

    @Override public void onResume() {
        super.onResume();
        if (scanWhenResumed) {
            scanWhenResumed = false;
            if (permitted() && device == null) startScan();
        }
    }

    private void startScan() {
        stopScan();
        devices.removeAllViews();
        found.clear();
        try {
            BluetoothManager manager = getActivity().getSystemService(BluetoothManager.class);
            BluetoothAdapter adapter = manager == null ? null : manager.getAdapter();
            scanner = adapter == null ? null : adapter.getBluetoothLeScanner();
            if (scanner == null) {
                showStatus("Hãy bật Bluetooth trên điện thoại có hỗ trợ Bluetooth LE.", true);
                return;
            }
            scan = new ScanCallback() {
                @Override public void onScanResult(int type, ScanResult result) {
                    if (this != scan || result.getScanRecord() == null || found.size() >= 12) return;
                    String name = result.getScanRecord().getDeviceName();
                    if (name == null || !name.matches("esp32-[0-9]{2}") || !found.add(result.getDevice())) return;
                    button(devices, name, false).setOnClickListener(v -> {
                        stopScan();
                        device = result.getDevice();
                        boardId = name;
                        devices.setVisibility(View.GONE);
                        form.setVisibility(View.VISIBLE);
                        hint.setText(name + "  ·  Wi-Fi 2,4 GHz có mật khẩu");
                        action.setText("Kết nối");
                        showStatus("", false);
                    });
                    showStatus("Chọn mạch cần kết nối.", false);
                }

                @Override public void onScanFailed(int error) {
                    if (this != scan) return;
                    stopScan();
                    showStatus("Không thể tìm thiết bị. Kiểm tra Bluetooth rồi thử lại sau vài giây.", true);
                }
            };
            action.setEnabled(false);
            showStatus("Đang tìm mạch ở gần…", false);
            scanner.startScan(Collections.singletonList(
                new ScanFilter.Builder().setServiceUuid(new ParcelUuid(SERVICE)).build()),
                new ScanSettings.Builder().setScanMode(ScanSettings.SCAN_MODE_LOW_LATENCY).build(), scan);
            ui.postDelayed(() -> {
                stopScan();
                if (found.isEmpty()) showStatus("Không tìm thấy mạch. " + START
                    + (Build.VERSION.SDK_INT < 31 ? " Cần bật Vị trí trên điện thoại." : ""), true);
            }, 10000);
        } catch (SecurityException | IllegalStateException ex) {
            stopScan();
            showStatus("Kiểm tra Bluetooth và quyền tìm thiết bị.", true);
        }
    }

    private void stopScan() {
        ui.removeCallbacksAndMessages(null);
        if (scan != null) {
            try { scanner.stopScan(scan); } catch (SecurityException | IllegalStateException ignored) {}
            scan = null;
        }
        scanner = null;
        action.setEnabled(true);
    }

    private void send() {
        if (!permitted()) {
            chooseBoard();
            showStatus("Quyền Bluetooth đã thay đổi. Hãy tìm lại thiết bị.", true);
            return;
        }
        try {
            byte[] code = Wire.parseCode(proof.getText());
            Arrays.fill(code, (byte) 0);
            byte[] fields = Wire.network(ssid.getText(), password.getText());
            Arrays.fill(fields, (byte) 0);
        } catch (IllegalArgumentException ex) {
            showStatus(ex.getMessage(), true);
            return;
        }
        getActivity().getSystemService(InputMethodManager.class)
            .hideSoftInputFromWindow(password.getWindowToken(), 0);
        for (int i = 0; i < form.getChildCount(); i++) form.getChildAt(i).setEnabled(false);
        action.setEnabled(false);
        showStatus("Đang kết nối Bluetooth với " + boardId + "…", false);
        transfer = new Transfer();
        transfer.connect();
    }

    private void finish(String message, boolean success) {
        ui.removeCallbacksAndMessages(null);
        if (transfer != null) transfer.close();
        transfer = null;
        clearFields();
        for (int i = 0; i < form.getChildCount(); i++) form.getChildAt(i).setEnabled(true);
        action.setEnabled(true);
        if (success) {
            form.setVisibility(View.GONE);
            action.setVisibility(View.GONE);
            hint.setText(boardId + " đã lưu Wi-Fi và sẽ khởi động lại.");
        }
        showStatus(message, !success);
    }

    @Override public void onStop() {
        if (action != null) {
            if (scan != null) {
                stopScan();
                showStatus("Đã dừng tìm thiết bị.", false);
            }
            if (transfer != null) transfer.lost();
            clearFields();
        }
        super.onStop();
    }

    // One connection, one challenge pair, one request. The default ATT MTU works.
    private final class Transfer extends BluetoothGattCallback {
        private BluetoothGatt link;
        private BluetoothGattCharacteristic channel;
        private byte[] key, packet;
        private int offset;

        void connect() {
            try {
                link = device.connectGatt(getActivity(), false, this, BluetoothDevice.TRANSPORT_LE,
                    BluetoothDevice.PHY_LE_1M_MASK, ui);
                if (link == null) lost();
                else ui.postDelayed(this::lost, 40000);
            } catch (SecurityException | IllegalStateException ex) { lost(); }
        }

        void close() {
            if (key != null) Arrays.fill(key, (byte) 0);
            if (link == null) return;
            BluetoothGatt old = link;
            link = null;
            try { old.disconnect(); } catch (SecurityException | IllegalStateException ignored) {}
            try { old.close(); } catch (SecurityException | IllegalStateException ignored) {}
        }

        void lost() {
            if (this != transfer) return;
            finish(packet != null && offset == packet.length
                ? "Chưa nhận được kết quả. Kiểm tra mạch trước khi thử lại."
                : "Mất kết nối Bluetooth. Kiểm tra mạch còn trong 3 phút cài đặt rồi thử lại.", false);
        }

        @Override public void onConnectionStateChange(BluetoothGatt g, int status, int state) {
            if (link != g) return;
            try {
                if (status != BluetoothGatt.GATT_SUCCESS || state != BluetoothProfile.STATE_CONNECTED
                    || !g.discoverServices()) lost();
            } catch (SecurityException | IllegalStateException ex) { lost(); }
        }

        @Override public void onServicesDiscovered(BluetoothGatt g, int status) {
            if (link != g || channel != null) return;
            BluetoothGattService service = g.getService(SERVICE);
            int required = BluetoothGattCharacteristic.PROPERTY_READ | BluetoothGattCharacteristic.PROPERTY_WRITE;
            if (status != BluetoothGatt.GATT_SUCCESS || service == null
                || (channel = service.getCharacteristic(CHANNEL)) == null
                || (channel.getProperties() & required) != required) {
                finish("Mạch không hỗ trợ cài Wi-Fi qua Bluetooth.", false);
                return;
            }
            showStatus("Đang xác minh mã của " + boardId + "…", false);
            read();
        }

        private void read() {
            try {
                if (link != null && !link.readCharacteristic(channel)) lost();
            } catch (SecurityException | IllegalStateException ex) { lost(); }
        }

        private void write(byte[] value) {
            int type = BluetoothGattCharacteristic.WRITE_TYPE_DEFAULT;
            try {
                if (Build.VERSION.SDK_INT >= 33) {
                    if (link.writeCharacteristic(channel, value, type) != BluetoothStatusCodes.SUCCESS) lost();
                } else {
                    channel.setWriteType(type);
                    if (!channel.setValue(value) || !link.writeCharacteristic(channel)) lost();
                }
            } catch (SecurityException | IllegalStateException ex) { lost(); }
        }

        private void sendNext() {
            int start = offset;
            offset = Math.min(packet.length, start + 20);
            write(Arrays.copyOfRange(packet, start, offset));
        }

        @Override public void onCharacteristicWrite(BluetoothGatt g, BluetoothGattCharacteristic c, int status) {
            if (link != g || channel != c) return;
            if (status != BluetoothGatt.GATT_SUCCESS) lost();
            else if (packet == null) read();
            else if (offset < packet.length) sendNext();
            else {
                showStatus("Mạch đang thử Wi-Fi. Giữ điện thoại gần mạch…", false);
                ui.postDelayed(this::read, 650);
            }
        }

        @Override public void onCharacteristicRead(BluetoothGatt g, BluetoothGattCharacteristic c, int status) {
            onCharacteristicRead(g, c, c.getValue(), status);
        }

        @Override public void onCharacteristicRead(BluetoothGatt g, BluetoothGattCharacteristic c,
                                                   byte[] value, int status) {
            if (link != g || channel != c) return;
            if (status != BluetoothGatt.GATT_SUCCESS || value == null) { lost(); return; }
            try {
                if (key == null) {
                    if (value.length != 16) { lost(); return; }
                    byte[] phone = new byte[16];
                    new SecureRandom().nextBytes(phone);
                    key = Wire.derive(Wire.parseCode(proof.getText()), boardId, value, phone);
                    proof.getText().clear();
                    write(phone);
                } else if (packet == null) {
                    if (Wire.open(key, 1, value) != 0) throw new GeneralSecurityException();
                    packet = Wire.seal(key, Wire.network(ssid.getText(), password.getText()));
                    clearFields();
                    showStatus("Đã xác minh mạch. Đang gửi thông tin Wi-Fi đã mã hóa…", false);
                    sendNext();
                } else if (value.length == 1 && value[0] == 0) {
                    ui.postDelayed(this::read, 650);
                } else {
                    switch (Wire.open(key, 3, value)) {
                        case 1: finish("Đã kết nối Wi-Fi.", true); break;
                        case 2: finish("Mạch chưa kết nối được. Kiểm tra Wi-Fi 2,4 GHz và mật khẩu. " + START, false); break;
                        case 3: finish("Mạch không lưu được Wi-Fi. Kiểm tra bộ nhớ của mạch.", false); break;
                        default: lost();
                    }
                }
            } catch (GeneralSecurityException | IllegalArgumentException ex) {
                finish(packet == null
                    ? "Không xác minh được mạch. Kiểm tra mã riêng và thiết bị đã chọn."
                    : "Không xác minh được kết quả. Kiểm tra mạch trước khi thử lại.", false);
            }
        }
    }

    // SGW1, mirrored in GardenWifi.cpp. Fixed-size zero padding hides both field lengths.
    static final class Wire {
        static byte[] parseCode(CharSequence value) {
            byte[] code = new byte[16];
            int digits = 0;
            for (int i = 0; i < value.length(); i++) {
                char ch = value.charAt(i);
                if (ch == '-' || Character.isWhitespace(ch)) continue;
                int n = Character.digit(ch, 16);
                if (ch > 127 || n < 0 || digits >= 32) { digits = -1; break; }
                int index = digits++ / 2;
                code[index] = (byte) (code[index] * 16 + n);
            }
            if (digits != 32) {
                Arrays.fill(code, (byte) 0);
                throw new IllegalArgumentException("Mã riêng cần 32 ký tự từ 0 đến 9 hoặc A đến F.");
            }
            return code;
        }

        private static boolean encode(CharSequence text, byte[] data, int start, int min, int max) {
            for (int i = 0; i < text.length(); i++) if (text.charAt(i) == 0) return false;
            ByteBuffer bytes = ByteBuffer.wrap(data, start, max);
            return StandardCharsets.UTF_8.newEncoder().encode(CharBuffer.wrap(text), bytes, true).isUnderflow()
                && bytes.position() - start >= min;
        }

        static byte[] network(CharSequence ssid, CharSequence password) {
            byte[] data = new byte[96];
            if (!encode(ssid, data, 0, 1, 31))
                throw new IllegalArgumentException("Tên Wi-Fi cần từ 1 đến 31 byte UTF-8.");
            if (!encode(password, data, 32, 8, 63)) {
                Arrays.fill(data, (byte) 0);
                throw new IllegalArgumentException("Mật khẩu Wi-Fi cần từ 8 đến 63 byte UTF-8.");
            }
            return data;
        }

        static byte[] derive(byte[] code, String board, byte[] challenge, byte[] phone)
                throws GeneralSecurityException {
            try {
                Mac mac = Mac.getInstance("HmacSHA256");
                mac.init(new SecretKeySpec(code, "HmacSHA256"));
                mac.update(("SGW1" + board).getBytes(StandardCharsets.US_ASCII));
                mac.update(challenge);
                return mac.doFinal(phone);
            } finally { Arrays.fill(code, (byte) 0); }
        }

        private static byte[] record(byte[] key, int type, byte[] data, int mode)
                throws GeneralSecurityException {
            byte[] iv = new byte[12];
            iv[0] = (byte) type;
            Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(mode, new SecretKeySpec(key, "AES"), new GCMParameterSpec(128, iv));
            return cipher.doFinal(data);
        }

        static byte[] seal(byte[] key, byte[] data) throws GeneralSecurityException {
            try { return record(key, 2, data, Cipher.ENCRYPT_MODE); }
            finally { Arrays.fill(data, (byte) 0); }
        }

        static int open(byte[] key, int type, byte[] data) throws GeneralSecurityException {
            if (data.length != 17) throw new GeneralSecurityException();
            return record(key, type, data, Cipher.DECRYPT_MODE)[0];
        }
    }
}
