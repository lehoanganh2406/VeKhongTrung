using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.AI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>Bảng "AI đoán": 3 dòng (tên đề + thanh xác suất); đề đúng tô xanh.</summary>
    public class AiGuessBar : MonoBehaviour
    {
        RectTransform _root;
        readonly Text[] _labels = new Text[3];
        readonly Image[] _fills = new Image[3];
        Text _title;

        public RectTransform Root => _root;

        public static AiGuessBar Create(Transform parent, Vector2 size)
        {
            var bg = UIFactory.CreateRoundedPanel(parent, "AiGuessBar", new Color(0.1f, 0.13f, 0.24f, 0.88f));
            var bar = bg.gameObject.AddComponent<AiGuessBar>();
            bar._root = bg.rectTransform;
            bar._root.sizeDelta = size;
            bar._title = UIFactory.CreateText(bar._root, "Title", "AI đoán:", 28, UITheme.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            var trt = bar._title.rectTransform;
            trt.anchorMin = new Vector2(0f, 0.75f);
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(16, 0);
            trt.offsetMax = new Vector2(-16, -4);
            for (int i = 0; i < 3; i++)
            {
                float y0 = 0.75f - (i + 1) * 0.245f, y1 = y0 + 0.21f;
                var track = UIFactory.CreateImage(bar._root, "Track" + i, new Color(1, 1, 1, 0.08f), RenderUtil.RoundedRect);
                track.type = Image.Type.Sliced;
                var r = track.rectTransform;
                r.anchorMin = new Vector2(0f, y0);
                r.anchorMax = new Vector2(1f, y1);
                r.offsetMin = new Vector2(14, 0);
                r.offsetMax = new Vector2(-14, 0);
                bar._fills[i] = UIFactory.CreateImage(track.transform, "Fill", UITheme.Bright[4], RenderUtil.RoundedRect);
                bar._fills[i].type = Image.Type.Sliced;
                var f = bar._fills[i].rectTransform;
                f.anchorMin = Vector2.zero;
                f.anchorMax = new Vector2(0f, 1f);
                f.offsetMin = f.offsetMax = Vector2.zero;
                bar._labels[i] = UIFactory.CreateText(track.transform, "Label", "", 26, Color.white, TextAnchor.MiddleLeft);
                UIFactory.Stretch(bar._labels[i].rectTransform);
                bar._labels[i].rectTransform.offsetMin = new Vector2(12, 0);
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
