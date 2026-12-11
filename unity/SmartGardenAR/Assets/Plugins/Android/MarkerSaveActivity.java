package com.smartgarden.export;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.provider.DocumentsContract;
import com.unity3d.player.UnityPlayer;
import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;

/** Storage Access Framework: user chooses provider and path. */
public final class MarkerSaveActivity extends Activity {
    private static final int SAVE = 8408;
    private static final int CHUNK = 16384;
    private String path, receiver, request;
    private boolean completed;

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        Intent source = getIntent();
        path = source.getStringExtra("path");
        receiver = source.getStringExtra("receiver");
        request = source.getStringExtra("request");
        if (state != null) return; // The original picker delivers its result to the recreated activity.
        String filename = source.getStringExtra("filename");
        if (path == null || filename == null || receiver == null || request == null
                || !(filename.endsWith(".pdf") || filename.endsWith(".png"))) {
            complete("picker_error");
            return;
        }
        Intent intent = new Intent(Intent.ACTION_CREATE_DOCUMENT);
        intent.addCategory(Intent.CATEGORY_OPENABLE);
        intent.setType(filename.endsWith(".pdf") ? "application/pdf" : "image/png");
        intent.putExtra(Intent.EXTRA_TITLE, filename);
        try { startActivityForResult(intent, SAVE); }
        catch (RuntimeException error) { complete("picker_error"); }
    }

    @Override protected void onActivityResult(int code, int result, Intent data) {
        super.onActivityResult(code, result, data);
        if (code != SAVE || completed) return;
        if (result == RESULT_CANCELED) { complete("cancelled"); return; }
        if (result != RESULT_OK || data == null || data.getData() == null) { complete("error"); return; }
        Uri destination = data.getData();
        try {
            write(destination);
            verify(destination);
        } catch (Exception error) {
            android.util.Log.w("MarkerSaveActivity", "Could not write or reopen the selected marker document", error);
            boolean deleted = false;
            try { deleted = DocumentsContract.deleteDocument(getContentResolver(), destination); }
            catch (Exception unsupported) { /* Some providers cannot remove a document. */ }
            complete(deleted ? "error" : "cleanup_failed");
            return;
        }
        complete("saved");
    }

    private void write(Uri destination) throws IOException {
        try (InputStream input = new FileInputStream(path);
             OutputStream output = getContentResolver().openOutputStream(destination, "wt")) {
            if (output == null) throw new IOException("No provider write stream");
            byte[] buffer = new byte[CHUNK];
            for (int read; (read = input.read(buffer)) != -1;) output.write(buffer, 0, read);
            output.flush();
        }
    }

    private void verify(Uri destination) throws IOException {
        // Reopen the selected document after the provider commits on close. Some providers
        // use pipes, so verification only requires a readable stream and does not seek.
        try (InputStream actual = getContentResolver().openInputStream(destination);
             InputStream expected = new FileInputStream(path)) {
            if (actual == null) throw new IOException("No provider read stream");
            byte[] reference = new byte[CHUNK], saved = new byte[CHUNK];
            for (int count; (count = expected.read(reference)) != -1;) {
                int offset = 0;
                while (offset < count) {
                    int read = actual.read(saved, offset, count - offset);
                    if (read <= 0) throw new IOException("Saved document is shorter than the source");
                    offset += read;
                }
                for (int i = 0; i < count; ++i)
                    if (reference[i] != saved[i]) throw new IOException("Saved document differs from the source");
            }
            if (actual.read() != -1) throw new IOException("Saved document is longer than the source");
        }
    }

    private void complete(String status) {
        if (completed) return;
        completed = true;
        try {
            if (receiver != null && request != null)
                UnityPlayer.UnitySendMessage(receiver, "OnMarkerSaved", request + ":" + status);
        } finally {
            if (path != null) new File(path).delete();
            finish();
        }
    }
}
