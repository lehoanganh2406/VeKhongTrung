using System;
using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Core
{
    /// <summary>
    /// Vùng chơi (world units) tự thích ứng với mọi màn hình (4:3 tablet, 16:9, 19.5:9 điện thoại):
    /// - Camera orthographic giữ chiều cao cố định 2·CameraSize; chiều rộng = chiều cao · tỉ lệ màn hình.
    /// - WorldRect: toàn bộ vùng camera nhìn thấy. SafeWorldRect: phần nằm trong Screen.safeArea.
    /// - ContentRect: SafeWorldRect trừ các thanh giao diện đang hiện ở mép (thanh công cụ, HUD...)
    ///   và lề PlayAreaPadding. Mọi hình mẫu / hình nắn / hiệu ứng được đặt và co theo ContentRect.
    /// - Phát sự kiện Changed khi kích thước màn hình, safe area hoặc các thanh che thay đổi.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class PlayArea : MonoBehaviour
    {
        public static PlayArea Instance { get; private set; }

        public Camera Cam { get; private set; }
        public Rect WorldRect { get; private set; }
        public Rect SafeWorldRect { get; private set; }
        public Rect ContentRect { get; private set; }
        /// <summary>Số pixel màn hình ứng với 1 world unit.</summary>
        public float PixelsPerUnit => Cam != null ? Cam.pixelHeight / (2f * Cam.orthographicSize) : 100f;

        public event Action Changed;

        readonly List<RectTransform> _occluders = new List<RectTransform>();
        readonly Vector3[] _corners = new Vector3[4];

        public void Init(Camera cam)
        {
            Instance = this;
            Cam = cam;
            Recompute(true);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Đăng ký một panel giao diện nằm sát mép màn hình (vùng vẽ sẽ tránh nó khi nó đang hiện).</summary>
        public void RegisterOccluder(RectTransform rt)
        {
            if (rt != null && !_occluders.Contains(rt)) _occluders.Add(rt);
        }

        void LateUpdate() => Recompute(false);

        void Recompute(bool force)
        {
            if (Cam == null) return;
            // Camera luôn orthographic, chiều cao cố định
            if (!Mathf.Approximately(Cam.orthographicSize, GameConfig.CameraSize)) Cam.orthographicSize = GameConfig.CameraSize;

            Rect world = ScreenToWorld(new Rect(0, 0, Cam.pixelWidth, Cam.pixelHeight));
            Rect safePx = ScreenInfo.SafeArea;
            // Safe area tính theo màn hình; camera có thể render vào texture khác cỡ (chụp ảnh) → quy theo pixel camera
            if (ScreenInfo.Width > 0 && (Cam.pixelWidth != ScreenInfo.Width || Cam.pixelHeight != ScreenInfo.Height))
            {
                float kx = Cam.pixelWidth / (float)ScreenInfo.Width, ky = Cam.pixelHeight / (float)ScreenInfo.Height;
                safePx = new Rect(safePx.x * kx, safePx.y * ky, safePx.width * kx, safePx.height * ky);
            }
            Rect safe = ScreenToWorld(safePx);

            // Tính phần bị che ở 4 mép (pixel) bởi các panel đang hiện
            float left = 0, right = 0, top = 0, bottom = 0;
            for (int i = _occluders.Count - 1; i >= 0; i--)
            {
                var rt = _occluders[i];
                if (rt == null) { _occluders.RemoveAt(i); continue; }
                if (!rt.gameObject.activeInHierarchy) continue;
                Rect r = VeCuChiTay.UI.UIFactory.ScreenRect(rt);   // pixel màn hình (Overlay hoặc Screen Space - Camera)
                if (!r.Overlaps(safePx)) continue;
                float dl = r.xMin - safePx.xMin, dr = safePx.xMax - r.xMax, db = r.yMin - safePx.yMin, dt = safePx.yMax - r.yMax;
                float m = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(db, dt));
                // Dải phủ gần hết bề ngang (HUD trên / dưới) → chỉ xét mép trên/dưới; cột phủ gần hết chiều cao (hộp bút)
                // → chỉ xét mép trái/phải. Trước đây dải ngang chạm cả mép trái nên bị coi là "cột trái" → khoét hết bề ngang.
                if (r.width >= safePx.width * 0.9f) m = Mathf.Min(db, dt);
                else if (r.height >= safePx.height * 0.9f) m = Mathf.Min(dl, dr);
                else if (Mathf.Min(dl, dr) <= safePx.width * 0.06f && Mathf.Min(db, dt) <= safePx.height * 0.06f)
                    // Ô ở GÓC (khung camera): khoét phía mất ít diện tích hơn (dải dọc nếu ô hẹp so với bề ngang)
                {
                    bool side = r.width / safePx.width <= r.height / safePx.height;
                    if (side) { if (dl <= dr) left = Mathf.Max(left, r.xMax - safePx.xMin); else right = Mathf.Max(right, safePx.xMax - r.xMin); }
                    else if (db <= dt) bottom = Mathf.Max(bottom, r.yMax - safePx.yMin);
                    else top = Mathf.Max(top, safePx.yMax - r.yMin);
                    continue;
                }
                // Panel "ôm" mép gần nhất → khoét phần đó khỏi vùng nội dung
                if (m == dt && r.width >= safePx.width * 0.9f) top = Mathf.Max(top, safePx.yMax - r.yMin);
                else if (m == db && r.width >= safePx.width * 0.9f) bottom = Mathf.Max(bottom, r.yMax - safePx.yMin);
                else if (m == dl) left = Mathf.Max(left, r.xMax - safePx.xMin);
                else if (m == dr) right = Mathf.Max(right, safePx.xMax - r.xMin);
                else if (m == db) bottom = Mathf.Max(bottom, r.yMax - safePx.yMin);
                else top = Mathf.Max(top, safePx.yMax - r.yMin);
            }
            Rect contentPx = Rect.MinMaxRect(safePx.xMin + left, safePx.yMin + bottom, safePx.xMax - right, safePx.yMax - top);
            if (contentPx.width < 50 || contentPx.height < 50) contentPx = safePx;
            Rect content = ScreenToWorld(contentPx);
            float pad = GameConfig.PlayAreaPadding;
            content = Rect.MinMaxRect(content.xMin + pad, content.yMin + pad, content.xMax - pad, content.yMax - pad);

            bool changed = force || !Approx(world, WorldRect) || !Approx(safe, SafeWorldRect) || !Approx(content, ContentRect);
            WorldRect = world;
            SafeWorldRect = safe;
            ContentRect = content;
            if (changed && !force) Changed?.Invoke();
        }

        Rect ScreenToWorld(Rect px)
        {
            float z = -Cam.transform.position.z;
            Vector3 a = Cam.ScreenToWorldPoint(new Vector3(px.xMin, px.yMin, z));
            Vector3 b = Cam.ScreenToWorldPoint(new Vector3(px.xMax, px.yMax, z));
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        static bool Approx(Rect a, Rect b) =>
            Mathf.Abs(a.xMin - b.xMin) < 1e-3f && Mathf.Abs(a.xMax - b.xMax) < 1e-3f &&
            Mathf.Abs(a.yMin - b.yMin) < 1e-3f && Mathf.Abs(a.yMax - b.yMax) < 1e-3f;

        /// <summary>
        /// Phép biến đổi đặt một hình thiết kế (khung bao `design`) vào giữa ContentRect,
        /// co đều (giữ tỉ lệ) để vừa khít: p' = (p − tâm_design)·scale + tâm_content.
        /// maxScale giới hạn phóng to (hình nhỏ không bị phóng quá lớn).
        /// </summary>
        public Placement Fit(Rect design, float maxScale = float.MaxValue)
        {
            Rect c = ContentRect;
            float sx = c.width / Mathf.Max(1e-4f, design.width);
            float sy = c.height / Mathf.Max(1e-4f, design.height);
            float s = Mathf.Min(Mathf.Min(sx, sy), maxScale);
            return new Placement(design.center, s, c.center);
        }
    }

    /// <summary>Phép đặt (tịnh tiến + co đều) từ tọa độ thiết kế sang world.</summary>
    public struct Placement
    {
        public Vector2 DesignCenter;
        public float Scale;
        public Vector2 WorldCenter;

        public Placement(Vector2 designCenter, float scale, Vector2 worldCenter)
        {
            DesignCenter = designCenter;
            Scale = scale;
            WorldCenter = worldCenter;
        }

        public static Placement Identity => new Placement(Vector2.zero, 1f, Vector2.zero);

        public Vector2 Apply(Vector2 p) => (p - DesignCenter) * Scale + WorldCenter;
        public Vector2 Inverse(Vector2 w) => (w - WorldCenter) / Mathf.Max(1e-6f, Scale) + DesignCenter;

        public List<Vector2> Apply(IList<Vector2> pts)
        {
            var r = new List<Vector2>(pts.Count);
            foreach (var p in pts) r.Add(Apply(p));
            return r;
        }
    }
}
