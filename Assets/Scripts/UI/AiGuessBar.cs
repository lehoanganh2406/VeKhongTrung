using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.AI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>Bảng "AI đoán": 3 dòng (tên đề + thanh xác suất); đề đúng tô xanh.</summary>
    public class AiGuessBar : MonoBehaviour
    {
        [SerializeField] RectTransform _root;
        readonly Text[] _labels = new Text[3];
        readonly Image[] _fills = new Image[3];
        [SerializeField] Text _title;

        public RectTransform Root => _root;

        /// <summary>Tạo bảng (hoặc dùng lại bảng cùng tên có sẵn trong scene).</summary>
        public static AiGuessBar Create(Transform parent, Vector2 size)
        {
            var bg = UIFactory.CreateRoundedPanel(parent, "AiGuessBar", new Color(0.1f, 0.13f, 0.24f, 0.88f));
            UIFactory.MarkSection(bg, "AiGuessBar");
            var bar = UIFactory.GetOrAdd<AiGuessBar>(bg.gameObject);
            bar._root = bg.rectTransform;
            if (UIFactory.IsNew(bg)) bar._root.sizeDelta = size;
            bar._title = UIFactory.CreateText(bar._root, "Title", "AI đoán:", 28, UITheme.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.Anchors(bar._title.rectTransform, new Vector2(0f, 0.75f), Vector2.one, new Vector2(16, 0), new Vector2(-16, -4));
            for (int i = 0; i < 3; i++)
            {
                float y0 = 0.75f - (i + 1) * 0.245f, y1 = y0 + 0.21f;
                var track = UIFactory.CreateRoundedPanel(bar._root, "Track" + i, new Color(1, 1, 1, 0.08f));
                UIFactory.Anchors(track.rectTransform, new Vector2(0f, y0), new Vector2(1f, y1), new Vector2(14, 0), new Vector2(-14, 0));
                bar._fills[i] = UIFactory.CreateRoundedPanel(track.transform, "Fill", UITheme.Bright[4]);
                UIFactory.Anchors(bar._fills[i].rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
                var ftg = bar._fills[i].GetComponent<ThemedGraphic>();
                if (ftg != null && UIFactory.IsNew(bar._fills[i])) ftg.color = ThemeColor.None;   // màu đổi theo kết quả
                bar._labels[i] = UIFactory.CreateText(track.transform, "Label", "", 26, Color.white, TextAnchor.MiddleLeft);
                UIFactory.Stretch(bar._labels[i].rectTransform, new Vector2(12, 0), Vector2.zero);
                UIFactory.AddShadow(bar._labels[i]);
            }
            bar.Clear();
            return bar;
        }

        public void SetTitle(string t) => _title.text = t;

        public void Clear()
        {
            for (int i = 0; i < 3; i++)
            {
                _labels[i].text = i == 0 ? "…" : "";
                _fills[i].rectTransform.anchorMax = new Vector2(0f, 1f);
            }
        }

        public void Set(AiPrediction[] preds, string targetId = null)
        {
            for (int i = 0; i < 3; i++)
            {
                bool has = preds != null && i < preds.Length;
                _labels[i].text = has ? $"{preds[i].Vi}  {preds[i].Prob * 100f:0}%" : "";
                float v = has ? Mathf.Clamp01(preds[i].Prob) : 0f;
                _fills[i].rectTransform.anchorMax = new Vector2(v, 1f);
                bool target = has && targetId != null && preds[i].Id == targetId;
                _fills[i].color = target ? UITheme.Bright[3] : (i == 0 ? UITheme.Bright[4] : new Color(0.45f, 0.55f, 0.8f));
            }
        }
    }
}
