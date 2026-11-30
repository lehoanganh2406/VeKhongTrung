package com.iuh.vecuchitay;

import android.app.Activity;
import android.app.Fragment;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Matrix;
import android.media.ExifInterface;
import android.net.Uri;
import android.os.Bundle;

import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;

/**
 * Bộ chọn ảnh cho Android (NativeImagePicker.cs): Fragment ẩn gắn vào Activity của Unity, mở Intent ACTION_GET_CONTENT
 * (image/*, không cần quyền đọc bộ nhớ), nhận kết quả ở onActivityResult rồi:
 * giải mã thu nhỏ (inSampleSize + co chính xác cạnh dài ≤ maxSize), xoay theo EXIF, ghi JPEG (có alpha → PNG) vào cacheDir,
 * trả đường dẫn qua UnityPlayer.UnitySendMessage (chuỗi rỗng = hủy / lỗi).
 */
@SuppressWarnings("deprecation")
public class VcctImagePicker extends Fragment {
    private static final int REQUEST = 0x5C1;
    private String objectName = "", methodName = "";
    private int maxSize = 2048;
    private boolean started;

    public static void pick(final Activity activity, final String objectName, final String methodName, final int maxSize) {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                VcctImagePicker f = new VcctImagePicker();
                f.objectName = objectName;
                f.methodName = methodName;
                f.maxSize = maxSize;
                activity.getFragmentManager().beginTransaction().add(f, "VcctImagePicker").commitAllowingStateLoss();
            }
        });
    }

    @Override
    public void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        if (started) return;
        started = true;
        Intent intent = new Intent(Intent.ACTION_GET_CONTENT);
        intent.setType("image/*");
        intent.addCategory(Intent.CATEGORY_OPENABLE);
        try {
            startActivityForResult(Intent.createChooser(intent, "Chọn ảnh nền"), REQUEST);
        } catch (Exception e) {
            finish(null);
        }
    }

    @Override
    public void onActivityResult(int requestCode, int resultCode, Intent data) {
        if (requestCode != REQUEST) return;
        String path = null;
        if (resultCode == Activity.RESULT_OK && data != null && data.getData() != null) {
            try {
                path = save(data.getData());
            } catch (Exception e) {
                path = null;
            }
        }
        finish(path);
    }

    private void finish(String path) {
        UnityPlayer.UnitySendMessage(objectName, methodName, path == null ? "" : path);
        try {
            getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
        } catch (Exception ignored) {
        }
    }

    private String save(Uri uri) throws Exception {
        Activity activity = getActivity();
        BitmapFactory.Options bounds = new BitmapFactory.Options();
        bounds.inJustDecodeBounds = true;
        InputStream in = activity.getContentResolver().openInputStream(uri);
        BitmapFactory.decodeStream(in, null, bounds);
        in.close();
        int longest = Math.max(bounds.outWidth, bounds.outHeight);
        int sample = 1;
        while (maxSize > 0 && longest / (sample * 2) >= maxSize) sample *= 2;

        BitmapFactory.Options opts = new BitmapFactory.Options();
        opts.inSampleSize = sample;
        in = activity.getContentResolver().openInputStream(uri);
        Bitmap bmp = BitmapFactory.decodeStream(in, null, opts);
        in.close();
        if (bmp == null) return null;

        int rotation = 0;
        try {
            in = activity.getContentResolver().openInputStream(uri);
            ExifInterface exif = new ExifInterface(in);
            int o = exif.getAttributeInt(ExifInterface.TAG_ORIENTATION, ExifInterface.ORIENTATION_NORMAL);
            in.close();
            if (o == ExifInterface.ORIENTATION_ROTATE_90) rotation = 90;
            else if (o == ExifInterface.ORIENTATION_ROTATE_180) rotation = 180;
            else if (o == ExifInterface.ORIENTATION_ROTATE_270) rotation = 270;
        } catch (Exception ignored) {
        }

        int bmpLongest = Math.max(bmp.getWidth(), bmp.getHeight());
        float scale = (maxSize > 0 && bmpLongest > maxSize) ? maxSize / (float) bmpLongest : 1f;
        if (rotation != 0 || scale < 1f) {
            Matrix m = new Matrix();
            m.postScale(scale, scale);
            m.postRotate(rotation);
            Bitmap r = Bitmap.createBitmap(bmp, 0, 0, bmp.getWidth(), bmp.getHeight(), m, true);
            if (r != bmp) bmp.recycle();
            bmp = r;
        }
        // Ảnh có kênh alpha (PNG nền trong suốt — vd. nhãn dán) → ghi PNG giữ trong suốt; ảnh chụp thường → JPEG
        boolean alpha = bmp.hasAlpha();
        File file = new File(activity.getCacheDir(), alpha ? "vcct_picked.png" : "vcct_picked.jpg");
        FileOutputStream out = new FileOutputStream(file);
        bmp.compress(alpha ? Bitmap.CompressFormat.PNG : Bitmap.CompressFormat.JPEG, 90, out);
        out.close();
        bmp.recycle();
        return file.getAbsolutePath();
    }
}
