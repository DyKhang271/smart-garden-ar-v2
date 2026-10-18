import android.os.SystemClock;
import android.view.InputDevice;
import android.view.InputEvent;
import android.view.MotionEvent;
import java.lang.reflect.Method;

// Shell-only multi-touch gesture. No APK installation, app data access or network.
public final class TwinPinch {
    static Object manager;
    static Method inject;
    static long down;
    static final MotionEvent.PointerProperties[] properties = new MotionEvent.PointerProperties[2];
    static final MotionEvent.PointerCoords[] coords = new MotionEvent.PointerCoords[2];
    static void send(int action, int count, float cx, float cy, float distance) throws Exception {
        coords[0].x = cx - distance / 2; coords[1].x = cx + distance / 2;
        coords[0].y = coords[1].y = cy;
        MotionEvent event = MotionEvent.obtain(down, SystemClock.uptimeMillis(), action, count,
            properties, coords, 0, 0, 1, 1, 0, 0, InputDevice.SOURCE_TOUCHSCREEN, 0);
        if (!(Boolean)inject.invoke(manager, event, 2)) throw new IllegalStateException("Gesture injection rejected");
        event.recycle();
    }
    public static void main(String[] args) throws Exception {
        Class<?> type = Class.forName("android.hardware.input.InputManagerGlobal");
        manager = type.getMethod("getInstance").invoke(null);
        inject = type.getMethod("injectInputEvent", InputEvent.class, int.class);
        for (int i = 0; i < 2; i++) {
            properties[i] = new MotionEvent.PointerProperties(); properties[i].id = i;
            properties[i].toolType = MotionEvent.TOOL_TYPE_FINGER;
            coords[i] = new MotionEvent.PointerCoords(); coords[i].pressure = 1; coords[i].size = 1;
        }
        float cx = Float.parseFloat(args[0]), cy = Float.parseFloat(args[1]);
        float start = Float.parseFloat(args[2]), end = Float.parseFloat(args[3]);
        down = SystemClock.uptimeMillis(); send(MotionEvent.ACTION_DOWN, 1, cx, cy, start);
        send(MotionEvent.ACTION_POINTER_DOWN | (1 << MotionEvent.ACTION_POINTER_INDEX_SHIFT), 2, cx, cy, start);
        for (int i = 1; i <= 25; i++) { SystemClock.sleep(16); send(MotionEvent.ACTION_MOVE, 2, cx, cy, start + (end - start) * i / 25); }
        send(MotionEvent.ACTION_POINTER_UP | (1 << MotionEvent.ACTION_POINTER_INDEX_SHIFT), 2, cx, cy, end);
        send(MotionEvent.ACTION_UP, 1, cx, cy, end);
        System.out.println("Two-finger gesture injected");
    }
}
