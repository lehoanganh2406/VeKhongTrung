using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>Phép biến đổi affine 2D: x' = A·x + B·y + Tx, y' = C·x + D·y + Ty.</summary>
    public struct Affine2
    {
        public float A, B, C, D, Tx, Ty;

        public Affine2(float a, float b, float tx, float c, float d, float ty)
        {
            A = a; B = b; Tx = tx; C = c; D = d; Ty = ty;
        }

        public static Affine2 Identity => new Affine2(1, 0, 0, 0, 1, 0);
        public static Affine2 Translate(Vector2 t) => new Affine2(1, 0, t.x, 0, 1, t.y);
        public static Affine2 Scale(float sx, float sy) => new Affine2(sx, 0, 0, 0, sy, 0);

        public static Affine2 Rotate(float theta)
        {
            float c = Mathf.Cos(theta), s = Mathf.Sin(theta);
            return new Affine2(c, -s, 0, s, c, 0);
        }

        /// <summary>Ghép: (p * q)(x) = p(q(x)).</summary>
        public static Affine2 operator *(Affine2 p, Affine2 q) => new Affine2(
            p.A * q.A + p.B * q.C, p.A * q.B + p.B * q.D, p.A * q.Tx + p.B * q.Ty + p.Tx,
            p.C * q.A + p.D * q.C, p.C * q.B + p.D * q.D, p.C * q.Tx + p.D * q.Ty + p.Ty);

        public Vector2 Apply(Vector2 v) => new Vector2(A * v.x + B * v.y + Tx, C * v.x + D * v.y + Ty);

        public Affine2 Inverse()
        {
            float det = A * D - B * C;
            float ia = D / det, ib = -B / det, ic = -C / det, id = A / det;
            return new Affine2(ia, ib, -(ia * Tx + ib * Ty), ic, id, -(ic * Tx + id * Ty));
        }
    }

    /// <summary>Vùng bàn tay (trong không gian tensor detector 192×192, y hướng xuống): tâm, cạnh hình vuông, góc xoay.</summary>
    public struct HandRoi
    {
        public Vector2 Center;
        public float Size;
        public float Rotation;
    }

    /// <summary>
    /// Toán của pipeline BlazeHand (MediaPipe Hands — Google; bản ONNX của Unity, giấy phép Apache-2.0), tách riêng để
    /// unit test (kiểm chứng với bản Python Tools/hand_reference.py):
    ///
    /// 1) Ảnh camera (texture Unity, gốc DƯỚI-trái) → ảnh vuông 192×192 có viền đen (letterbox) → mô hình TÌM LÒNG BÀN TAY:
    ///    2016 anchor, mỗi anchor 18 số [dx, dy, w, h, 7 điểm mốc (x, y)] + 1 điểm tin cậy (logit).
    /// 2) Lấy anchor điểm cao nhất → khung lòng bàn tay; hướng tay = vector cổ tay (mốc 0) → gốc ngón giữa (mốc 2);
    ///    dịch tâm về phía ngón 0.5·cạnh, phóng cạnh ×2.6 → vùng chứa CẢ bàn tay, xoay cho ngón tay chĩa lên.
    /// 3) Cắt vùng đó (xoay + co giãn) thành ảnh 224×224 → mô hình 21 ĐIỂM KHỚP TAY (x, y, z theo pixel 224) + xác suất có tay.
    /// 4) BÁM THEO: khung sau không chạy lại bước 1–2 mà lấy vùng từ 21 điểm khung trước (hướng cổ tay → khớp gốc ngón giữa,
    ///    hình vuông bao các điểm ×2) → nhanh gấp ~2 lần; mất tay (xác suất &lt; ngưỡng) thì quay lại bước 1.
    /// 5) HAI TAY: detector chọn nhiều lòng bàn tay khác nhau (SelectPalms); mỗi tay bám theo riêng; khi mới thấy 1 tay
    ///    detector chạy thưa (vài khung một lần) để tìm tay thứ hai, bỏ qua vùng của tay đang bám theo.
    /// Lấy mẫu ảnh giống shader ImageTransform của Unity: song tuyến tại tâm texel, ngoài ảnh = đen, giá trị 0..1 (sRGB).
    /// </summary>
    public static class BlazeHandMath
    {
        public const int DetectorSize = 192, LandmarkerSize = 224, NumAnchors = 2016, NumKeypoints = 21;
        public const int BoxStride = 18;
        public const float PalmBoxScale = 2.6f, TrackingBoxScale = 2.0f;

        public static float[,] LoadAnchors(string csv)
        {
            var anchors = new float[NumAnchors, 4];
            var lines = csv.Split('\n');
            for (int i = 0; i < NumAnchors; i++)
            {
                var v = lines[i].Split(',');
                for (int j = 0; j < 4; j++) anchors[i, j] = float.Parse(v[j], CultureInfo.InvariantCulture);
            }
            return anchors;
        }

        /// <summary>Tensor detector (cột, hàng; hàng 0 ở TRÊN) → pixel texture (gốc dưới-trái): ảnh vuông có viền, giữ tỉ lệ.</summary>
        public static Affine2 LetterboxMatrix(int width, int height)
        {
            float size = Mathf.Max(width, height);
            float s = size / DetectorSize;
            return Affine2.Translate(new Vector2(0.5f * (width - size), 0.5f * (height + size))) * Affine2.Scale(s, -s);
        }

        public static int ArgMax(float[] v)
        {
            int best = 0;
            for (int i = 1; i < v.Length; i++) if (v[i] > v[best]) best = i;
            return best;
        }

        public static float Sigmoid(float x) => 1f / (1f + Mathf.Exp(-Mathf.Clamp(x, -100f, 100f)));

        /// <summary>Giải mã anchor `index` của detector thành vùng bàn tay (không gian tensor 192, y xuống).</summary>
        public static HandRoi DecodePalm(float[,] anchors, int index, float[] boxes)
        {
            int o = index * BoxStride;
            var anchor = DetectorSize * new Vector2(anchors[index, 0], anchors[index, 1]);
            var center = anchor + new Vector2(boxes[o], boxes[o + 1]);
            float size = Mathf.Max(boxes[o + 2], boxes[o + 3]);
            var wrist = anchor + new Vector2(boxes[o + 4], boxes[o + 5]);
            var middleMcp = anchor + new Vector2(boxes[o + 8], boxes[o + 9]);
            var delta = middleMcp - wrist;
            var up = delta.sqrMagnitude > 1e-8f ? delta.normalized : Vector2.down;
            return new HandRoi
            {
                Center = center + 0.5f * size * up,
                Size = size * PalmBoxScale,
                Rotation = 0.5f * Mathf.PI - Mathf.Atan2(delta.y, delta.x),
            };
        }

        /// <summary>
        /// Hai vùng là CÙNG một bàn tay nếu tâm cách nhau &lt; 0.5 × cạnh nhỏ hơn. Nhiều anchor kề nhau cùng "thấy" một lòng
        /// bàn tay (tâm gần như trùng) còn hai bàn tay khác nhau thì tâm cách xa cỡ một bàn tay → ngưỡng nửa cạnh tách được.
        /// </summary>
        public static bool SameHand(HandRoi a, HandRoi b) =>
            (a.Center - b.Center).sqrMagnitude < Sq(0.5f * Mathf.Min(a.Size, b.Size));

        static float Sq(float v) => v * v;

        /// <summary>
        /// NHIỀU BÀN TAY: chọn tối đa `max` lòng bàn tay KHÁC NHAU từ output detector — ứng viên có xác suất ≥ ngưỡng,
        /// xét theo điểm giảm dần (thay cho NMS đầy đủ), bỏ ứng viên trùng tay đã chọn hoặc trùng tay đang bám theo
        /// (`existing`). Giống select_palms trong Tools/hand_reference.py.
        /// </summary>
        public static List<HandRoi> SelectPalms(float[,] anchors, float[] boxes, float[] logits, float threshold, int max,
            IList<HandRoi> existing = null)
        {
            var result = new List<HandRoi>(max);
            if (max <= 0) return result;
            float minLogit = Mathf.Log(threshold / (1f - threshold));
            var candidates = new List<int>();
            for (int i = 0; i < logits.Length; i++) if (logits[i] >= minLogit) candidates.Add(i);
            // Sắp xếp ổn định theo điểm giảm dần (cùng điểm → chỉ số nhỏ trước, giống np.argsort kind="stable")
            candidates.Sort((x, y) => logits[y] != logits[x] ? logits[y].CompareTo(logits[x]) : x.CompareTo(y));
            foreach (int i in candidates)
            {
                var roi = DecodePalm(anchors, i, boxes);
                if (Overlaps(roi, existing) || Overlaps(roi, result)) continue;
                result.Add(roi);
                if (result.Count >= max) break;
            }
            return result;
        }

        static bool Overlaps(HandRoi roi, IList<HandRoi> others)
        {
            if (others == null) return false;
            for (int i = 0; i < others.Count; i++) if (SameHand(roi, others[i])) return true;
            return false;
        }

        /// <summary>Vùng bám theo từ 21 điểm khung trước (không gian tensor 192): xoay theo cổ tay → khớp gốc ngón giữa.</summary>
        public static HandRoi RoiFromLandmarks(IList<Vector2> lm, float scale = TrackingBoxScale)
        {
            var d = lm[9] - lm[0];
            float rot = 0.5f * Mathf.PI - Mathf.Atan2(d.y, d.x);
            Vector2 ctr = Vector2.zero;
            for (int i = 0; i < lm.Count; i++) ctr += lm[i];
            ctr /= lm.Count;
            float c = Mathf.Cos(-rot), s = Mathf.Sin(-rot);
            Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < lm.Count; i++)
            {
                var p = lm[i] - ctr;
                var q = new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);   // về khung bàn tay thẳng đứng
                lo = Vector2.Min(lo, q);
                hi = Vector2.Max(hi, q);
            }
            var mid = 0.5f * (lo + hi);
            float c2 = Mathf.Cos(rot), s2 = Mathf.Sin(rot);
            return new HandRoi
            {
                Center = ctr + new Vector2(mid.x * c2 - mid.y * s2, mid.x * s2 + mid.y * c2),
                Size = Mathf.Max(hi.x - lo.x, hi.y - lo.y) * scale,
                Rotation = rot,
            };
        }

        /// <summary>Tensor landmarker 224 (cột, hàng) → pixel texture.</summary>
        public static Affine2 RoiMatrix(Affine2 letterbox, HandRoi roi)
        {
            float s = roi.Size / LandmarkerSize;
            float half = 0.5f * LandmarkerSize;
            return letterbox * Affine2.Translate(roi.Center) * Affine2.Scale(s, -s) * Affine2.Rotate(roi.Rotation) *
                   Affine2.Translate(new Vector2(-half, -half));
        }

        /// <summary>
        /// Cắt ảnh theo phép affine `m` (tensor → pixel texture) vào `dst` dạng NHWC n×n×3, giá trị 0..1.
        /// `pixels` theo thứ tự của Texture.GetPixels32 (hàng 0 ở DƯỚI). Ngoài ảnh = 0 (đen).
        /// </summary>
        public static void Sample(Color32[] pixels, int width, int height, Affine2 m, int n, float[] dst)
        {
            const float inv = 1f / 255f;
            int maxX = width - 1, maxY = height - 1;
            for (int row = 0; row < n; row++)
            {
                for (int col = 0; col < n; col++)
                {
                    float x = m.A * col + m.B * row + m.Tx;
                    float y = m.C * col + m.D * row + m.Ty;
                    int o = (row * n + col) * 3;
                    if (x < 0f || x > width || y < 0f || y > height)
                    {
                        dst[o] = dst[o + 1] = dst[o + 2] = 0f;
                        continue;
                    }
                    float fx = Mathf.Clamp(x - 0.5f, 0f, maxX), fy = Mathf.Clamp(y - 0.5f, 0f, maxY);
                    int x0 = (int)fx, y0 = (int)fy;
                    int x1 = x0 < maxX ? x0 + 1 : maxX, y1 = y0 < maxY ? y0 + 1 : maxY;
                    float ax = fx - x0, ay = fy - y0;
                    var p00 = pixels[y0 * width + x0];
                    var p10 = pixels[y0 * width + x1];
                    var p01 = pixels[y1 * width + x0];
                    var p11 = pixels[y1 * width + x1];
                    float w00 = (1 - ax) * (1 - ay), w10 = ax * (1 - ay), w01 = (1 - ax) * ay, w11 = ax * ay;
                    dst[o] = (p00.r * w00 + p10.r * w10 + p01.r * w01 + p11.r * w11) * inv;
                    dst[o + 1] = (p00.g * w00 + p10.g * w10 + p01.g * w01 + p11.g * w11) * inv;
                    dst[o + 2] = (p00.b * w00 + p10.b * w10 + p01.b * w01 + p11.b * w11) * inv;
                }
            }
        }

        /// <summary>
        /// Điểm (pixel texture, gốc dưới-trái) → tọa độ chuẩn hóa kiểu MediaPipe (0..1, gốc TRÊN-trái) cho
        /// GestureClassifier / CameraCoords. Camera trước iOS có thể trả ảnh lật dọc (videoVerticallyMirrored).
        /// </summary>
        public static Vector2 ToNormalizedTopLeft(Vector2 texPx, int width, int height, bool verticallyMirrored)
        {
            float y = verticallyMirrored ? height - texPx.y : texPx.y;
            return new Vector2(texPx.x / width, 1f - y / height);
        }
    }
}
