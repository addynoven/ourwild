package com.addynoven.wildbrush;

import android.app.Activity;
import android.app.Fragment;
import android.content.ContentResolver;
import android.content.ContentValues;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.os.Environment;
import android.provider.MediaStore;

import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;

/** The share sheet, the gallery, Downloads and the file picker. None of them needs a permission (API 29). */
public final class Wild {
    private static final int MOST = 256 * 1024;

    private Wild() {}

    public static boolean share(Activity activity, String text) {
        Intent send = new Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT, text);
        activity.startActivity(Intent.createChooser(send, null));
        return true;
    }

    public static boolean savePicture(Activity activity, byte[] png, String name) {
        return save(activity, MediaStore.Images.Media.EXTERNAL_CONTENT_URI, Environment.DIRECTORY_PICTURES + "/Wildbrush", "image/png", png, name);
    }

    public static boolean saveDownload(Activity activity, byte[] file, String name) {
        return save(activity, MediaStore.Downloads.EXTERNAL_CONTENT_URI, Environment.DIRECTORY_DOWNLOADS, "application/octet-stream", file, name);
    }

    private static boolean save(Activity activity, Uri collection, String folder, String type, byte[] bytes, String name) {
        ContentResolver resolver = activity.getContentResolver();
        ContentValues values = new ContentValues();
        values.put(MediaStore.MediaColumns.DISPLAY_NAME, name);
        values.put(MediaStore.MediaColumns.MIME_TYPE, type);
        values.put(MediaStore.MediaColumns.RELATIVE_PATH, folder);
        Uri made = resolver.insert(collection, values);
        if (made == null) return false;
        try (OutputStream out = resolver.openOutputStream(made)) {
            out.write(bytes);
            return true;
        } catch (IOException e) {
            resolver.delete(made, null, null);
            return false;
        }
    }

    public static boolean pick(Activity activity, String receiver) {
        Picker picker = new Picker();
        Bundle args = new Bundle();
        args.putString("receiver", receiver);
        picker.setArguments(args);
        activity.getFragmentManager().beginTransaction().add(picker, "wild-picker").commit();
        return true;
    }

    /** A fragment without a view, so that the answer of the file picker has somewhere to come. */
    public static final class Picker extends Fragment {
        @Override
        public void onCreate(Bundle saved) {
            super.onCreate(saved);
            if (saved == null)
                startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("*/*"), 1);
        }

        @Override
        public void onActivityResult(int request, int result, Intent data) {
            String path = "";
            if (result == Activity.RESULT_OK && data != null && data.getData() != null) path = copy(data.getData());
            UnityPlayer.UnitySendMessage(getArguments().getString("receiver"), "Picked", path);
            getFragmentManager().beginTransaction().remove(this).commit();
        }

        /** A copy in the cache, no larger than a world may be; a larger one is cut and so found broken. */
        private String copy(Uri from) {
            File to = new File(getActivity().getCacheDir(), "chosen.wild");
            try (InputStream in = getActivity().getContentResolver().openInputStream(from);
                 OutputStream out = new FileOutputStream(to)) {
                byte[] part = new byte[8192];
                int total = 0, read;
                while (total <= MOST && (read = in.read(part)) > 0) {
                    out.write(part, 0, read);
                    total += read;
                }
                return to.getAbsolutePath();
            } catch (IOException | SecurityException e) {
                return "";
            }
        }
    }
}
