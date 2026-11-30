using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.Play;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// "Tờ giấy vẽ" trắng lớn ở giữa (world space, sau nét vẽ và hình mẫu): bóng đổ mềm như giấy dán + hai miếng băng
    /// dính ở góc trên. Phủ PlayArea.ContentRect (vùng vẽ trừ thanh công cụ/HUD) với lề nhỏ, tự co giãn theo màn hình.
    /// Tự hiện khi đang vẽ được (DrawingManager.InputEnabled), còn nét vẽ hoặc đang có hình mẫu; ẩn ở menu.
    /// </summary>
    public class PaperSheet : MonoBehaviour
    {
        DrawingManager _drawing;
        GuideRenderer _guide;
        SpriteRenderer _paper, _tapeL, _tapeR;
        float _alpha;

        public static PaperSheet Create(Transform parent, DrawingManager drawing, GuideRenderer guide)
        {
            var go = new GameObject("PaperSheet");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<PaperSheet>();
            p._drawing = drawing;
            p._guide = guide;
            p._paper = p.Sprite("Paper", KidArt.Get("Paper"), -50);
            p._paper.drawMode = SpriteDrawMode.Sliced;
            // Băng dính −48: nằm trên ảnh nền Tự do (DrawingBackground −49)
            p._tapeL = p.Sprite("TapeL", KidArt.Get("Tape"), -48);
            p._tapeR = p.Sprite("TapeR", KidArt.Get("Tape"), -48);
            p.SetAlpha(0f);
            return p;
        }

        SpriteRenderer Sprite(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = RenderUtil.LineMaterial;
            sr.sortingOrder = order;
            return sr;
        }

        void LateUpdate()
        {
            var area = PlayArea.Instance;
            bool want = _drawing != null && (_drawing.InputEnabled || _drawing.Strokes.Count > 0) || _guide != null && _guide.HasGuide;
            _alpha = Mathf.MoveTowards(_alpha, want ? 1f : 0f, Time.unscaledDeltaTime * (UITween.ReduceMotion ? 100f : 5f));
            SetAlpha(_alpha);
            if (area == null || _alpha <= 0f) return;
            var r = area.ContentRect;
            float m = Mathf.Min(r.width, r.height) * 0.02f;
            r = Rect.MinMaxRect(r.xMin - m, r.yMin - m, r.xMax + m, r.yMax + m);
            // Sprite Paper có lề bóng 22 px (PPU 200 → 0.11 đơn vị) mỗi bên → nới kích thước cho phần giấy trắng khớp vùng vẽ
            float shadow = 0.12f;
            _paper.size = new Vector2(r.width + shadow * 2f, r.height + shadow * 2f);
            _paper.transform.position = new Vector3(r.center.x, r.center.y - 0.05f, 0f);
            _tapeL.transform.position = new Vector3(r.xMin + 0.35f, r.yMax - 0.05f, 0f);
            _tapeL.transform.rotation = Quaternion.Euler(0, 0, 28f);
            _tapeR.transform.position = new Vector3(r.xMax - 0.35f, r.yMax - 0.05f, 0f);
            _tapeR.transform.rotation = Quaternion.Euler(0, 0, -28f);
        }

        void SetAlpha(float a)
        {
            foreach (var sr in new[] { _paper, _tapeL, _tapeR })
            {
                if (sr == null) continue;
                var c = sr.color; c.a = a; sr.color = c;
                sr.enabled = a > 0.001f;
            }
        }
    }
}
