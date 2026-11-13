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
            var bg = UIFactory.CreateRoundedPanel(parent, "AiLiveGuess", new Color(0.1f, 0.13f, 0.24f, 0.85f));
            _root = bg.rectTransform;
            UIFactory.Layout(_root, new Vector2(0.3f, 1f), new Vector2(0.7f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(0, 70));
            _text = UIFactory.CreateText(_root, "Text", "", 32, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Stretch(_text.rectTransform);
            _root.gameObject.SetActive(false);
        }

        void Update()
        {
            if (_root == null) return;
            var clf = DrawingClassifier.Instance;
            bool show = _free != null && _free.Active && GameSettings.Current.aiGuess && clf != null && clf.IsReady
                        && !_free.TeachMode && _free.Drawing.Strokes.Count > 0;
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
                _text.text = p.Prob >= 0.25f ? $"AI đoán: {p.Vi} {p.Prob * 100f:0}%" : "AI đoán: … chưa rõ";
            });
        }
    }
}
