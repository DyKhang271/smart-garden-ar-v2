package com.smartgarden.export;

import android.app.Activity;
import android.os.Bundle;
import android.content.Intent;
import android.net.Uri;
import android.provider.DocumentsContract;
import java.io.FileInputStream;
import java.io.OutputStream;
import com.unity3d.player.UnityPlayer;

/** Storage Access Framework: user chooses provider/path; no storage permission. */
public final class MarkerSaveActivity extends Activity {
    private static final int SAVE = 8408;
    private String path, receiver;
    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        path = getIntent().getStringExtra("path");
        receiver = getIntent().getStringExtra("receiver");
        if (state != null) return;
        String filename = getIntent().getStringExtra("filename");
        Intent intent = new Intent(Intent.ACTION_CREATE_DOCUMENT);
        intent.addCategory(Intent.CATEGORY_OPENABLE);
        intent.setType(filename.endsWith(".pdf") ? "application/pdf" : "image/png");
        intent.putExtra(Intent.EXTRA_TITLE, filename);
        try { startActivityForResult(intent, SAVE); }
        catch (Exception error) { complete("error"); }
    }
    @Override protected void onActivityResult(int request, int result, Intent data) {
        super.onActivityResult(request, result, data);
        if (request != SAVE) return;
        if (result != RESULT_OK || data == null || data.getData() == null) { complete("cancelled"); return; }
        Uri destination = data.getData();
        try (FileInputStream input = new FileInputStream(path);
             OutputStream output = getContentResolver().openOutputStream(destination, "w")) {
            if (output == null) throw new java.io.IOException("No provider stream");
            byte[] buffer = new byte[16384]; int count;
            while ((count = input.read(buffer)) != -1) output.write(buffer, 0, count);
            output.flush();
        } catch (Exception error) {
            boolean deleted = false;
            try { deleted = DocumentsContract.deleteDocument(getContentResolver(), destination); }
            catch (Exception unsupported) { /* Some providers cannot remove a document. */ }
            complete(deleted ? "error" : "cleanup_failed");
            return;
        }
        // Report success only after provider close has succeeded, including cloud providers.
        complete("saved");
    }
    private void complete(String status) {
        UnityPlayer.UnitySendMessage(receiver, "OnMarkerSaved", status);
        if (path != null) new java.io.File(path).delete();
        finish();
    }
}
