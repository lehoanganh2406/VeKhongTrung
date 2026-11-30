using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.UI;

namespace VeCuChiTay.AI
{
    /// <summary>
    /// Nhãn "AI đoán: con mèo 87%" ở chế độ Tự do: mỗi khi bức vẽ thay đổi, gửi toàn bộ nét cho
    /// DrawingClassifier (tối đa 5 lần/giây, bất đồng bộ). Bật/tắt bằng nút "AI" trên thanh công cụ.
    /// </summary>
    public class AiLiveGuess : MonoBehaviour
    {
        FreeDrawMode _free;
        [SerializeField] RectTransform _root;
        [SerializeField] Text _text;
        int _seenVersion = -1;

        public void Init(Transform parent, FreeDrawMode free)
        {
            _free = free;
            BuildUI(parent);
        }

        /// <summary>Dựng nhãn (trình sinh scene gọi để tạo prefab AiLiveGuessScreen).</summary>
        public void BuildUI(Transform parent)
        {
            // Viên trắng có robot nhỏ ở giữa mép trên ("AI đoán: con mèo 87%")
            var bg = UIFactory.CreateImage(parent, "AiLiveGuess", Color.white, KidArt.Get("PillOutlined"));
            if (UIFactory.IsNew(bg)) bg.type = Image.Type.Sliced;
            _root = bg.rectTransform;
            UIFactory.Layout(_root, new Vector2(0.32f, 1f), new Vector2(0.72f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -14), new Vector2(0, 84));
            var robot = UIFactory.CreateImage(_root, "Robot", KidPalette.Purple, IconFactory.Get("ai"));
            if (UIFactory.IsNew(robot)) robot.preserveAspect = true;
            UIFactory.Anchors(robot.rectTransform, new Vector2(0f, 0.15f), new Vector2(0f, 0.85f), new Vector2(26, 0), new Vector2(84, 0));
            _text = UIFactory.CreateText(_root, "Text", "", 36, UITheme.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Stretch(_text.rectTransform, new Vector2(90, 4), new Vector2(-30, -4));
            _root.gameObject.SetActive(false);
        }

        void Update()
        {
            if (_root == null) return;
            var clf = DrawingClassifier.Instance;
            bool show = _free != null && _free.Active && GameSettings.Current.aiGuess && clf != null && clf.IsReady
                        && !_free.TeachMode && _free.Drawing.Strokes.Count > 0
                        && (_free.Toolbar == null || !_free.Toolbar.AnyPopupOpen);   // bảng màu / màu tô đang mở → nhường chỗ
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (!show)
            {
                _seenVersion = -1;
                return;
            }
            if (_free.Drawing.Version == _seenVersion) return;
            _seenVersion = _free.Drawing.Version;
            var strokes = DrawingRasterizer.FromWorld(FreeDrawMode.CollectPoints(_free.Drawing.Strokes));
            clf.Request(strokes, preds =>
            {
                if (preds.Length == 0 || _text == null) return;
                var p = preds[0];
                // Chắc chắn → một đáp án; phân vân giữa hai → hỏi lại "mèo hay chó?" (top-3 đúng ~96% với nét vẽ tay)
                if (p.Prob >= 0.5f || (p.Prob >= 0.25f && (preds.Length < 2 || preds[1].Prob < 0.15f)))
                    _text.text = $"AI đoán: {p.Vi} {p.Prob * 100f:0}%";
                else if (p.Prob >= 0.2f && preds.Length >= 2)
                    _text.text = $"AI đoán: {p.Vi} hay {preds[1].Vi}?";
                else _text.text = "AI đoán: … chưa rõ";
            });
        }
    }
}
