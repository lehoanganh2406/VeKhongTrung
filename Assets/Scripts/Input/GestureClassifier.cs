using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Phân loại cử chỉ từ 21 landmark MediaPipe Hands — port 1:1 từ PythonTracker/gesture_logic.py
    /// để bản điện thoại (MediaPipePluginSource) cho kết quả giống bản desktop.
    ///
    /// Chỉ số landmark: 0 cổ tay; 1–4 ngón cái; 5–8 trỏ; 9–12 giữa; 13–16 áp út; 17–20 út.
    /// - Ngón (trỏ..út) duỗi nếu |đầu ngón − cổ tay| &gt; |khớp PIP − cổ tay| · 1.1 (không phụ thuộc xoay tay).
    /// - Ngón cái duỗi nếu |đầu ngón cái − gốc ngón út| &gt; |gốc ngón cái − gốc ngón út| · 1.2.
    /// - draw: CHỤM đầu ngón cái + đầu ngón trỏ: |đầu cái − đầu trỏ| / cỡ tay &lt; 0.33 (đang vẽ: &lt; 0.45 — ngưỡng trễ) và
    ///   ngón trỏ không quặp sát gốc (|đầu trỏ − gốc trỏ| / cỡ tay &gt; 0.2 — các ngón khác nắm lại vẫn nhận). Cỡ tay = cổ tay → gốc ngón giữa.
    /// - palm: 5 ngón duỗi · fist: 4 ngón gập · hover: ngón trỏ duỗi (một mình / cùng ngón giữa) · còn lại none.
    /// </summary>
    public static class GestureClassifier
    {
        const int Wrist = 0, ThumbMcp = 2, ThumbTip = 4, IndexMcp = 5, IndexTip = 8, MiddleMcp = 9, PinkyMcp = 17;
        public const float PinchOn = 0.33f, PinchOff = 0.45f, IndexReach = 0.2f;
        static readonly int[,] Fingers = { { 8, 6 }, { 12, 10 }, { 16, 14 }, { 20, 18 } };

        public static bool FingerExtended(IList<Vector2> lm, int tip, int pip, float ratio = 1.1f) =>
            Vector2.Distance(lm[tip], lm[Wrist]) > Vector2.Distance(lm[pip], lm[Wrist]) * ratio;

        public static bool ThumbExtended(IList<Vector2> lm, float ratio = 1.2f) =>
            Vector2.Distance(lm[ThumbTip], lm[PinkyMcp]) > Vector2.Distance(lm[ThumbMcp], lm[PinkyMcp]) * ratio;

        /// <summary>Chụm ngón cái + trỏ (prev = cử chỉ đang giữ → ngưỡng trễ khi đang vẽ).</summary>
        public static bool IsPinching(IList<Vector2> lm, GestureType prev = GestureType.None)
        {
            float size = Mathf.Max(1e-6f, Vector2.Distance(lm[Wrist], lm[MiddleMcp]));
            float limit = prev == GestureType.Draw ? PinchOff : PinchOn;
            return Vector2.Distance(lm[ThumbTip], lm[IndexTip]) / size < limit
                   && Vector2.Distance(lm[IndexTip], lm[IndexMcp]) / size > IndexReach;
        }

        public static GestureType Classify(IList<Vector2> lm, GestureType prev = GestureType.None)
        {
            if (lm == null || lm.Count < 21) return GestureType.None;
            if (IsPinching(lm, prev)) return GestureType.Draw;
            bool thumb = ThumbExtended(lm);
            bool index = FingerExtended(lm, Fingers[0, 0], Fingers[0, 1]);
            bool middle = FingerExtended(lm, Fingers[1, 0], Fingers[1, 1]);
            bool ring = FingerExtended(lm, Fingers[2, 0], Fingers[2, 1]);
            bool pinky = FingerExtended(lm, Fingers[3, 0], Fingers[3, 1]);
            if (thumb && index && middle && ring && pinky) return GestureType.Palm;
            if (!(index || middle || ring || pinky)) return GestureType.Fist;
            if (index && !ring && !pinky) return GestureType.Hover;
            return GestureType.None;
        }

        /// <summary>Ánh xạ vùng hoạt động [margin, 1 − margin] ra [0, 1] (giống remap_active_area).</summary>
        public static float RemapActiveArea(float v, float margin)
        {
            if (margin <= 0f) return Mathf.Clamp01(v);
            return Mathf.Clamp01((v - margin) / (1f - 2f * margin));
        }
    }

    /// <summary>
    /// Chống nhấp nháy: cử chỉ đầu ra chỉ đổi khi cử chỉ mới xuất hiện liên tiếp `required` frame. Tùy chọn cho riêng
    /// cử chỉ VẼ: vào sau `drawEnter` frame, thôi vẽ sau `drawExit` frame (vào nhanh, ra chậm → nét không đứt).
    /// </summary>
    public class GestureStabilizer
    {
        public readonly int Required;
        int _drawEnter, _drawExit;
        public GestureType Current { get; private set; }
        GestureType _candidate;
        int _count;

        public GestureStabilizer(int required = 4, GestureType initial = GestureType.None)
        {
            Required = required;
            _drawEnter = _drawExit = required;
            Current = _candidate = initial;
        }

        public GestureStabilizer(int required, int drawEnter, int drawExit) : this(required)
        {
            _drawEnter = Mathf.Max(1, drawEnter);
            _drawExit = Mathf.Max(1, drawExit);
        }

        public GestureType Update(GestureType raw)
        {
            if (raw == Current)
            {
                _candidate = raw;
                _count = 0;
                return Current;
            }
            if (raw == _candidate) _count++;
            else
            {
                _candidate = raw;
                _count = 1;
            }
            int need = raw == GestureType.Draw ? _drawEnter : Current == GestureType.Draw ? _drawExit : Required;
            if (_count >= need)
            {
                Current = raw;
                _count = 0;
            }
            return Current;
        }

        public void Reset(GestureType value = GestureType.None)
        {
            Current = _candidate = value;
            _count = 0;
        }
    }
}
