package com.smartgarden.settings;

import android.app.Activity;
import android.app.Dialog;
import android.content.Context;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Rect;
import android.graphics.Typeface;
import android.graphics.drawable.ColorDrawable;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.graphics.drawable.StateListDrawable;
import android.os.Build;
import android.os.Handler;
import android.os.Looper;
import android.text.Editable;
import android.text.InputFilter;
import android.text.InputType;
import android.text.TextWatcher;
import android.view.ContextThemeWrapper;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.view.Window;
import android.view.WindowManager;
import android.view.inputmethod.EditorInfo;
import android.widget.Button;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import com.unity3d.player.UnityPlayer;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;
import org.json.JSONTokener;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.SocketTimeoutException;
import java.net.URI;
import java.net.URISyntaxException;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;
import java.util.concurrent.TimeUnit;

public final class ConnectionEditor {
    // Order shared with GardenAppView.AndroidConnection.cs; Unity owns the theme.
    private static final int INK=0, MUTED=1, ACCENT=2, ON_ACCENT=3, SURFACE=4, RAISED=5, FIELD=6, LINE=7, ERROR=8, PAPER=9, WARNING=10;
    private static final int TIMEOUT_MS = 6000;
    private static final String TEST_LABEL = "Kiểm tra kết nối";
    private static final int MAX_HEALTH_BYTES = 16 * 1024;
    private static final int MAX_ROSTER_BYTES = 2 * 1024 * 1024;
    private static final ExecutorService PROBES = Executors.newFixedThreadPool(2, work -> {
        Thread thread = new Thread(work, "SmartGarden draft check");
        thread.setDaemon(true);
        return thread;
    });
    private static ConnectionEditor active;

    private final Activity activity;
    private final Dialog dialog;
    private final Handler ui = new Handler(Looper.getMainLooper());
    private final String receiver;
    private final boolean mock;
    private final int sessionId;
    private final int[] palette;
    private final RevealScrollView scroll;
    private final Field url;
    private final Field key;
    private final LinearLayout testGroup;
    private final TextView status;
    private final Button test;
    private DraftProbe pending;
    private boolean closed;

    public static void show(Activity activity, String receiver, String initialUrl, String initialKey,
                            boolean mock, int[] palette, int sessionId) {
        activity.runOnUiThread(() -> {
            if (activity.isFinishing() || activity.isDestroyed() || palette == null || palette.length != 11) return;
            if (active != null) active.close();
            active = new ConnectionEditor(activity, receiver, initialUrl, initialKey, mock, palette, sessionId);
            active.dialog.show();
        });
    }

    public static void dismiss(Activity activity, int sessionId) {
        activity.runOnUiThread(() -> {
            if (active != null && active.activity == activity && active.sessionId == sessionId) active.close();
        });
    }

    private ConnectionEditor(Activity activity, String receiver, String initialUrl, String initialKey,
                             boolean mock, int[] palette, int sessionId) {
        this.activity = activity;
        this.receiver = receiver;
        this.mock = mock;
        this.palette = palette;
        this.sessionId = sessionId;
        Context c = new ContextThemeWrapper(activity, Color.luminance(palette[PAPER]) > .5
            ? android.R.style.Theme_Material_Light_Dialog_NoActionBar : android.R.style.Theme_Material_Dialog_NoActionBar);
        dialog = new Dialog(c);
        Window window = dialog.getWindow();
        window.requestFeature(Window.FEATURE_NO_TITLE);
        int screen = activity.getWindow().getDecorView().getWidth();
        if (screen <= 0) screen = c.getResources().getDisplayMetrics().widthPixels;
        int width = Math.min(dp(c, 440), screen - dp(c, 16));
        int padding = width < dp(c, 360) ? 12 : 16;

        LinearLayout card = column(c);
        card.setClipToOutline(true);
        GradientDrawable surface = new GradientDrawable(GradientDrawable.Orientation.TOP_BOTTOM,
            new int[]{palette[RAISED] | 0xff000000, palette[SURFACE] | 0xff000000});
        surface.setCornerRadius(dp(c, 24));
        surface.setStroke(dp(c, 1), palette[LINE]);
        card.setBackground(surface);
        scroll = new RevealScrollView(c);
        scroll.setSmoothScrollingEnabled(false);
        card.addView(scroll, new LinearLayout.LayoutParams(-1, -2, 1));

        LinearLayout form = column(c);
        form.setPadding(dp(c, padding), dp(c, 16), dp(c, padding), dp(c, 8));
        scroll.addView(form);
        TextView heading = label(form, "Chỉnh kết nối", 24, palette[INK], true);
        if (Build.VERSION.SDK_INT >= 28) heading.setAccessibilityHeading(true);
        url = new Field(form, "Địa chỉ máy chủ", initialUrl, InputType.TYPE_TEXT_VARIATION_URI, 256, palette);
        key = new Field(form, "Khóa truy cập", initialKey, InputType.TYPE_TEXT_VARIATION_PASSWORD, 512, palette);
        url.input.setImeOptions(EditorInfo.IME_ACTION_NEXT);
        url.input.setNextFocusForwardId(key.input.getId());
        key.input.setImeOptions(EditorInfo.IME_ACTION_DONE | EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING);

        testGroup = column(c);
        testGroup.setPadding(0, dp(c, 12), 0, 0);
        form.addView(testGroup);
        test = action(c, TEST_LABEL, palette[FIELD], palette[INK], palette[ACCENT]);
        test.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        testGroup.addView(test, new LinearLayout.LayoutParams(-1, -2));
        status = feedback(testGroup, palette[MUTED]);
        status.setGravity(Gravity.CENTER);
        status.setLayoutParams(new LinearLayout.LayoutParams(-1, -2));
        test.setOnClickListener(view -> startTest());

        LinearLayout buttons = new LinearLayout(c);
        buttons.setGravity(Gravity.CENTER_VERTICAL);
        buttons.setPadding(dp(c, padding), dp(c, 8), dp(c, padding), dp(c, 12));
        card.addView(buttons);
        Button cancel = action(c, "Hủy", palette[FIELD], palette[INK], palette[LINE]);
        buttons.addView(cancel, new LinearLayout.LayoutParams(0, -2, 1));
        cancel.setOnClickListener(view -> close());
        Button save = action(c, "Lưu", palette[ACCENT], palette[ON_ACCENT], 0);
        LinearLayout.LayoutParams saveParams = new LinearLayout.LayoutParams(0, -2, 1.65f);
        saveParams.setMarginStart(dp(c, 8));
        buttons.addView(save, saveParams);
        save.setOnClickListener(view -> save());

        watchDraft(url.input);
        watchDraft(key.input);
        dialog.setContentView(card);
        dialog.setCanceledOnTouchOutside(false);
        dialog.setOnDismissListener(ignored -> endSession());
        window.setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
        window.setDimAmount(.55f);
        window.addFlags(WindowManager.LayoutParams.FLAG_DIM_BEHIND);
        window.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE
            | WindowManager.LayoutParams.SOFT_INPUT_STATE_ALWAYS_VISIBLE);
        window.setLayout(width, WindowManager.LayoutParams.WRAP_CONTENT);
        url.input.requestFocus();
    }

    private void watchDraft(EditText input) {
        input.addTextChangedListener(new TextWatcher() {
            @Override public void beforeTextChanged(CharSequence value, int start, int count, int after) {}
            @Override public void onTextChanged(CharSequence value, int start, int before, int count) {}
            @Override public void afterTextChanged(Editable value) {
                cancelProbe();
                clearFeedback();
            }
        });
    }

    private void clearFeedback() {
        url.error.setVisibility(View.GONE);
        key.error.setVisibility(View.GONE);
        status.setVisibility(View.GONE);
        scroll.reveal(null);
    }

    private boolean validate(String address, String secret, boolean requireKey) {
        clearFeedback();
        if (!validAddress(address)) {
            showError(url, "Nhập địa chỉ máy chủ hợp lệ");
            return false;
        }
        if (requireKey && secret.isEmpty()) {
            showError(key, isFirebase(address) ? "Nhập email:mật khẩu" : "Nhập khóa truy cập");
            return false;
        }
        if (!validHeader(secret)) {
            showError(key, "Khóa chứa ký tự không hợp lệ");
            return false;
        }
        return true;
    }

    private void showError(Field field, String message) {
        field.error.setText(message);
        field.error.setVisibility(View.VISIBLE);
        field.input.requestFocus();
        scroll.reveal(field.group);
    }

    private void startTest() {
        if (!isOpen() || pending != null) return;
        String address = url.input.getText().toString().trim();
        String secret = key.input.getText().toString().trim();
        if (!validate(address, secret, true)) return;

        // The Android dialog has no Firebase session. Unity authenticates on save.
        if (isFirebase(address)) {
            if (!secret.contains("@")) showError(key, "Nhập email:mật khẩu");
            else showStatus(mock ? "Tắt dữ liệu mẫu để kết nối" : "Lưu để xác thực Firebase", MUTED);
            return;
        }

        DraftProbe probe = new DraftProbe(address, secret);
        pending = probe;
        test.setEnabled(false);
        test.setText("Đang kiểm tra…");
        scroll.reveal(testGroup);
        probe.timeout = () -> finishProbe(probe, ProbeResult.TIMEOUT);
        ui.postDelayed(probe.timeout, TIMEOUT_MS);
        probe.task = PROBES.submit(() -> {
            ProbeResult result = probe.run();
            ui.post(() -> finishProbe(probe, result));
        });
    }

    private void finishProbe(DraftProbe probe, ProbeResult result) {
        // Each task belongs to the draft at the moment Test was tapped.
        if (!isOpen() || pending != probe) return;
        cancelProbe();
        showStatus(result.message, result.color);
    }

    private void cancelProbe() {
        if (pending == null) return;
        ui.removeCallbacks(pending.timeout);
        pending.task.cancel(true);
        pending = null;
        test.setText(TEST_LABEL);
        test.setEnabled(true);
    }

    private void showStatus(String message, int color) {
        status.setTextColor(palette[color]);
        status.setText(message);
        status.setVisibility(View.VISIBLE);
        scroll.reveal(testGroup);
    }

    private void save() {
        if (!isOpen()) return;
        String address = url.input.getText().toString().trim();
        String secret = key.input.getText().toString().trim();
        if (!validate(address, secret, !mock)) return;
        close();
        String payload = new JSONArray().put(address).put(secret).put(Integer.toString(sessionId)).toString();
        UnityPlayer.UnitySendMessage(receiver, "OnConnectionEditorSave", payload);
    }

    private boolean isOpen() {
        return !closed && dialog.isShowing() && !activity.isFinishing() && !activity.isDestroyed();
    }

    private void close() {
        endSession();
        dialog.dismiss();
    }

    private void endSession() {
        closed = true;
        cancelProbe();
        if (active == this) active = null;
    }

    private static int dp(Context context, int amount) {
        return Math.round(context.getResources().getDisplayMetrics().density * amount);
    }

    private static LinearLayout column(Context context) {
        LinearLayout group = new LinearLayout(context);
        group.setOrientation(LinearLayout.VERTICAL);
        return group;
    }

    private static GradientDrawable shape(Context c, int radius, int fill, int border, int width) {
        GradientDrawable drawable = new GradientDrawable();
        drawable.setColor(fill);
        drawable.setCornerRadius(dp(c, radius));
        if (width > 0) drawable.setStroke(dp(c, width), border);
        return drawable;
    }

    private static TextView label(LinearLayout parent, String value, int sp, int color, boolean bold) {
        TextView text = new TextView(parent.getContext());
        text.setText(value);
        text.setTextSize(sp);
        text.setTextColor(color);
        text.setTypeface(Typeface.create(bold ? "sans-serif-medium" : "sans-serif", Typeface.NORMAL));
        parent.addView(text);
        return text;
    }

    private static TextView feedback(LinearLayout parent, int color) {
        TextView text = label(parent, "", 14, color, false);
        text.setPadding(0, dp(parent.getContext(), 5), 0, 0);
        text.setVisibility(View.GONE);
        text.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        return text;
    }

    private static Button action(Context c, String title, int fill, int text, int outline) {
        Button button = new Button(c);
        button.setAllCaps(false);
        button.setText(title);
        button.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
        button.setTextSize(16);
        button.setTextColor(text);
        button.setLetterSpacing(0);
        button.setStateListAnimator(null);
        button.setMinWidth(0);
        button.setMinimumWidth(0);
        button.setPadding(dp(c, 8), dp(c, 6), dp(c, 8), dp(c, 6));
        button.setMinHeight(dp(c, 48));
        button.setBackground(new RippleDrawable(ColorStateList.valueOf((text & 0x00ffffff) | 0x22000000),
            shape(c, 16, fill, outline, outline == 0 ? 0 : 1), null));
        return button;
    }

    private static boolean validAddress(String value) {
        try {
            URI uri = new URI(value);
            return ("http".equalsIgnoreCase(uri.getScheme()) || "https".equalsIgnoreCase(uri.getScheme()))
                && uri.getHost() != null && uri.getRawUserInfo() == null && uri.getRawQuery() == null
                && uri.getRawFragment() == null && (uri.getRawPath().isEmpty() || "/".equals(uri.getRawPath()))
                && uri.getPort() <= 65535;
        } catch (URISyntaxException e) {
            return false;
        }
    }

    private static boolean isFirebase(String value) {
        try {
            String host = new URI(value).getHost();
            if (host == null) return false;
            host = host.toLowerCase(java.util.Locale.ROOT);
            return host.endsWith(".firebasedatabase.app") || host.endsWith(".firebaseio.com");
        } catch (URISyntaxException e) {
            return false;
        }
    }

    private static boolean validHeader(String value) {
        for (int i = 0; i < value.length(); i++) {
            char ch = value.charAt(i);
            if (ch < ' ' || ch > '~') return false;
        }
        return true;
    }

    private static final class Field {
        final LinearLayout group;
        final EditText input;
        final TextView error;

        Field(LinearLayout parent, String name, String value, int variation, int limit, int[] p) {
            Context c = parent.getContext();
            group = column(c);
            group.setPadding(0, dp(c, 12), 0, 0);
            parent.addView(group, new LinearLayout.LayoutParams(-1, -2));
            TextView title = label(group, name, 14, p[INK], true);
            title.setPadding(0, 0, 0, dp(c, 5));

            input = new EditText(c);
            input.setId(View.generateViewId());
            title.setLabelFor(input.getId());
            input.setSingleLine(true);
            input.setInputType(InputType.TYPE_CLASS_TEXT | variation | InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
            input.setTypeface(Typeface.create("sans-serif", Typeface.NORMAL));
            input.setTextSize(16);
            input.setTextColor(p[INK]);
            input.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
            input.setSaveEnabled(false);
            input.setFilters(new InputFilter[] {new InputFilter.LengthFilter(limit)});
            StateListDrawable background = new StateListDrawable();
            background.addState(new int[]{android.R.attr.state_focused}, shape(c, 14, p[FIELD], p[ACCENT], 2));
            background.addState(new int[]{}, shape(c, 14, p[FIELD], p[LINE], 1));
            input.setBackground(background);
            input.setPadding(dp(c, 14), dp(c, 8), dp(c, 14), dp(c, 8));
            input.setMinHeight(dp(c, 48));
            input.setHighlightColor((p[ACCENT] & 0x00ffffff) | 0x66000000);
            if (Build.VERSION.SDK_INT >= 29 && input.getTextCursorDrawable() != null) {
                android.graphics.drawable.Drawable cursor = input.getTextCursorDrawable().mutate();
                cursor.setTint(p[ACCENT]);
                input.setTextCursorDrawable(cursor);
            }
            input.setText(value);
            input.setSelection(input.length());
            group.addView(input, new LinearLayout.LayoutParams(-1, -2));
            error = feedback(group, p[ERROR]);
        }
    }

    private static final class RevealScrollView extends ScrollView {
        private View target;

        RevealScrollView(Context context) { super(context); }

        void reveal(View view) {
            target = view;
            if (view != null) requestLayout();
        }

        @Override public boolean dispatchTouchEvent(MotionEvent event) {
            if (event.getActionMasked() == MotionEvent.ACTION_DOWN) target = null;
            return super.dispatchTouchEvent(event);
        }

        @Override public boolean requestChildRectangleOnScreen(View child, Rect rect, boolean immediate) {
            // A deferred cursor visibility request should not move a revealed error below the viewport.
            return target == null && super.requestChildRectangleOnScreen(child, rect, immediate);
        }

        @Override protected void onLayout(boolean changed, int left, int top, int right, int bottom) {
            super.onLayout(changed, left, top, right, bottom);
            if (target == null) return;
            Rect bounds = new Rect(0, 0, target.getWidth(), target.getHeight());
            offsetDescendantRectToMyCoords(target, bounds);
            int viewTop = getScrollY();
            if (bounds.bottom > viewTop + getHeight()) scrollTo(0, bounds.bottom - getHeight());
            else if (bounds.top < viewTop) scrollTo(0, bounds.top);
            // The IME can resize again after this layout. A touch or draft edit releases the target.
        }
    }

    private enum Readiness { UNVERIFIED, READY, DEGRADED }

    private enum ProbeResult {
        OK("Kết nối thành công", ACCENT),
        LIMITED("Khóa hợp lệ · Dịch vụ hạn chế", WARNING),
        KEY("Khóa bị từ chối", ERROR),
        HEALTH("Chưa xác minh được máy chủ", ERROR),
        ROSTER("Chưa xác minh được khóa", ERROR),
        FORMAT("Danh sách cây không hợp lệ", ERROR),
        TIMEOUT("Quá thời gian chờ. Thử lại", ERROR),
        NETWORK("Kiểm tra mạng và địa chỉ", ERROR);

        final String message;
        final int color;
        ProbeResult(String message, int color) { this.message = message; this.color = color; }
    }

    private static final class DraftProbe {
        private final String address;
        private final String secret;
        private final long deadline = System.nanoTime() + TimeUnit.MILLISECONDS.toNanos(TIMEOUT_MS);
        Runnable timeout;
        Future<?> task;

        DraftProbe(String address, String secret) {
            this.address = address.endsWith("/") ? address.substring(0, address.length() - 1) : address;
            this.secret = secret;
        }

        ProbeResult run() {
            try {
                Readiness readiness;
                HttpURLConnection health = open("/health");
                try {
                    int code = health.getResponseCode();
                    if (code != 200 && code != 503) return ProbeResult.HEALTH;
                    try {
                        readiness = readReadiness(code == 200 ? health.getInputStream() : health.getErrorStream(), code);
                    } catch (JSONException e) {
                        return ProbeResult.HEALTH;
                    }
                    if (readiness == Readiness.UNVERIFIED) return ProbeResult.HEALTH;
                } finally {
                    health.disconnect();
                }
                HttpURLConnection roster = open("/api/v1/plants");
                try {
                    roster.setRequestProperty("X-API-Key", secret);
                    int code = roster.getResponseCode();
                    if (code == 401 || code == 403) return ProbeResult.KEY;
                    if (code != 200) return ProbeResult.ROSTER;
                    if (!readRoster(roster)) return ProbeResult.FORMAT;
                    return readiness == Readiness.DEGRADED ? ProbeResult.LIMITED : ProbeResult.OK;
                } finally {
                    roster.disconnect();
                }
            } catch (SocketTimeoutException e) {
                return ProbeResult.TIMEOUT;
            } catch (IOException e) {
                return ProbeResult.NETWORK;
            } catch (JSONException e) {
                return ProbeResult.FORMAT;
            }
        }

        private HttpURLConnection open(String path) throws IOException {
            int remaining = remainingTime();
            HttpURLConnection connection = (HttpURLConnection) new URL(address + path).openConnection();
            connection.setConnectTimeout(remaining);
            connection.setReadTimeout(remaining);
            connection.setInstanceFollowRedirects(false);
            connection.setUseCaches(false);
            connection.setRequestMethod("GET");
            connection.setRequestProperty("Accept", "application/json");
            return connection;
        }

        private Readiness readReadiness(InputStream input, int code) throws IOException, JSONException {
            Object response = readJson(input, MAX_HEALTH_BYTES);
            if (!(response instanceof JSONObject)) return Readiness.UNVERIFIED;
            Object status = ((JSONObject) response).opt("status");
            if ("degraded".equals(status)) return Readiness.DEGRADED;
            if (code == 200 && "ok".equals(status)) return Readiness.READY;
            return Readiness.UNVERIFIED;
        }

        private boolean readRoster(HttpURLConnection connection) throws IOException, JSONException {
            Object value = readJson(connection.getInputStream(), MAX_ROSTER_BYTES);
            if (!(value instanceof JSONArray)) return false;
            JSONArray plants = (JSONArray) value;
            for (int i = 0; i < plants.length(); i++) {
                JSONObject plant = plants.optJSONObject(i);
                if (plant == null || !(plant.opt("id") instanceof String) || plant.getString("id").trim().isEmpty()) return false;
            }
            return true;
        }

        private Object readJson(InputStream source, int maximumBytes) throws IOException, JSONException {
            if (source == null) return null;
            try (InputStream input = source) {
                ByteArrayOutputStream body = new ByteArrayOutputStream();
                byte[] buffer = new byte[4096];
                for (int count; (count = input.read(buffer)) != -1;) {
                    remainingTime();
                    if (body.size() + count > maximumBytes) return null;
                    body.write(buffer, 0, count);
                }
                remainingTime();
                JSONTokener json = new JSONTokener(new String(body.toByteArray(), StandardCharsets.UTF_8));
                Object value = json.nextValue();
                return json.nextClean() == 0 ? value : null;
            }
        }

        private int remainingTime() throws SocketTimeoutException {
            long nanos = deadline - System.nanoTime();
            if (nanos <= 0 || Thread.currentThread().isInterrupted()) throw new SocketTimeoutException();
            return (int) Math.max(1, TimeUnit.NANOSECONDS.toMillis(nanos));
        }
    }
}
