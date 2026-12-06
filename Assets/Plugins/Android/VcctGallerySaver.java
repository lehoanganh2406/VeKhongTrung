package com.iuh.vecuchitay;

import android.Manifest;
import android.app.Activity;
import android.content.ContentResolver;
import android.content.ContentValues;
import android.content.pm.PackageManager;
import android.media.MediaScannerConnection;
import android.net.Uri;
import android.os.Build;
import android.os.Environment;
import android.provider.MediaStore;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;

/**
 * Lưu ảnh vào thư viện ảnh cho GallerySaver.cs, thư mục Pictures/&lt;album&gt;.
 * - Android 10+ (API 29): MediaStore với RELATIVE_PATH — không cần quyền bộ nhớ.
 * - Android 7–9: ghi vào Pictures công khai rồi quét MediaScanner — cần WRITE_EXTERNAL_STORAGE (khai báo trong manifest
 *   với maxSdkVersion 28 bởi AndroidCameraPermissionPostprocessor). Chưa có quyền → xin quyền, trả "permission".
 * Trả về: "ok" | "permission" | "denied" | "error".
 */
public class VcctGallerySaver {
    private static final int REQUEST = 0x5C2;

    public static String save(Activity activity, String path, String album) {
        File src = new File(path);
        if (!src.exists()) return "error";
        String name = src.getName();
        try {
            if (Build.VERSION.SDK_INT >= 29) return saveMediaStore(activity, src, name, album);
            if (activity.checkSelfPermission(Manifest.permission.WRITE_EXTERNAL_STORAGE) != PackageManager.PERMISSION_GRANTED) {
                if (!activity.shouldShowRequestPermissionRationale(Manifest.permission.WRITE_EXTERNAL_STORAGE)
                        && asked(activity)) return "denied";   // đã từ chối và chọn “Không hỏi lại”
                markAsked(activity);
                activity.requestPermissions(new String[]{Manifest.permission.WRITE_EXTERNAL_STORAGE}, REQUEST);
                return "permission";
            }
            File dir = new File(Environment.getExternalStoragePublicDirectory(Environment.DIRECTORY_PICTURES), album);
            if (!dir.exists() && !dir.mkdirs()) return "error";
            File dst = new File(dir, name);
            try (InputStream in = new FileInputStream(src); OutputStream out = new FileOutputStream(dst)) { copy(in, out); }
            MediaScannerConnection.scanFile(activity, new String[]{dst.getAbsolutePath()}, new String[]{"image/png"}, null);
            return "ok";
        } catch (Exception e) {
            android.util.Log.w("VcctGallerySaver", e);
            return "error";
        }
    }

    private static String saveMediaStore(Activity activity, File src, String name, String album) throws Exception {
        ContentResolver cr = activity.getContentResolver();
        ContentValues v = new ContentValues();
        v.put(MediaStore.Images.Media.DISPLAY_NAME, name);
        v.put(MediaStore.Images.Media.MIME_TYPE, "image/png");
        v.put(MediaStore.Images.Media.RELATIVE_PATH, Environment.DIRECTORY_PICTURES + "/" + album);
        v.put(MediaStore.Images.Media.IS_PENDING, 1);
        Uri uri = cr.insert(MediaStore.Images.Media.EXTERNAL_CONTENT_URI, v);
        if (uri == null) return "error";
        try (InputStream in = new FileInputStream(src); OutputStream out = cr.openOutputStream(uri)) {
            if (out == null) throw new Exception("openOutputStream null");
            copy(in, out);
        } catch (Exception e) {
            cr.delete(uri, null, null);
            throw e;
        }
        v.clear();
        v.put(MediaStore.Images.Media.IS_PENDING, 0);
        cr.update(uri, v, null, null);
        return "ok";
    }

    private static void copy(InputStream in, OutputStream out) throws Exception {
        byte[] buf = new byte[64 * 1024];
        int n;
        while ((n = in.read(buf)) > 0) out.write(buf, 0, n);
    }

    private static boolean asked(Activity a) {
        return a.getSharedPreferences("vcct_gallery", 0).getBoolean("asked", false);
    }

    private static void markAsked(Activity a) {
        a.getSharedPreferences("vcct_gallery", 0).edit().putBoolean("asked", true).apply();
    }
}
