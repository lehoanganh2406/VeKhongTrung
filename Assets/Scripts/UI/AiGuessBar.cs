using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.AI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>Thẻ trắng "AI đoán" (biểu tượng robot): 3 thanh viên kẹo (tên đề + xác suất); đề đúng tô xanh lá.</summary>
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
            var bg = UIFactory.CreateRoundedPanel(parent, "AiGuessBar", UITheme.PanelColor);
            UIFactory.MarkSection(bg, "AiGuessBar");
            var bar = UIFactory.GetOrAdd<AiGuessBar>(bg.gameObject);
            bar._root = bg.rectTransform;
            if (UIFactory.IsNew(bg)) bar._root.sizeDelta = size;
            var robot = UIFactory.CreateImage(bar._root, "Robot", KidPalette.Purple, IconFactory.Get("ai"));
            if (UIFactory.IsNew(robot)) robot.preserveAspect = true;
            UIFactory.Anchors(robot.rectTransform, new Vector2(0f, 0.74f), new Vector2(0f, 0.97f), new Vector2(26, 0), new Vector2(76, 0));
            bar._title = UIFactory.CreateText(bar._root, "Title", "AI đoán:", 32, UITheme.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.Anchors(bar._title.rectTransform, new Vector2(0f, 0.74f), Vector2.one, new Vector2(88, 0), new Vector2(-20, -6));
            for (int i = 0; i < 3; i++)
            {
                float y0 = 0.75f - (i + 1) * 0.245f, y1 = y0 + 0.21f;
                var track = UIFactory.CreateImage(bar._root, "Track" + i, KidPalette.Hex("#E7EEF6"), KidArt.Get("Pill"));
                if (UIFactory.IsNew(track)) { track.type = Image.Type.Sliced; track.pixelsPerUnitMultiplier = 1.4f; }
                UIFactory.Anchors(track.rectTransform, new Vector2(0f, y0), new Vector2(1f, y1), new Vector2(22, 0), new Vector2(-22, 0));
                bar._fills[i] = UIFactory.CreateImage(track.transform, "Fill", KidPalette.Blue, KidArt.Get("Pill"));
                if (UIFactory.IsNew(bar._fills[i])) { bar._fills[i].type = Image.Type.Sliced; bar._fills[i].pixelsPerUnitMultiplier = 1.4f; }
                UIFactory.Anchors(bar._fills[i].rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
                var ftg = bar._fills[i].GetComponent<ThemedGraphic>();
                if (ftg != null && UIFactory.IsNew(bar._fills[i])) ftg.color = ThemeColor.None;   // màu đổi theo kết quả
                bar._labels[i] = UIFactory.CreateText(track.transform, "Label", "", 28, UITheme.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIFactory.Stretch(bar._labels[i].rectTransform, new Vector2(16, 0), Vector2.zero);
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
                // Thanh màu nhạt (chữ mực trên nền nhạt luôn đủ tương phản); đề đúng = xanh lá nhạt
                _fills[i].color = target ? KidPalette.Lighter(KidPalette.Green, 0.35f) : (i == 0 ? KidPalette.Lighter(KidPalette.Blue, 0.45f) : KidPalette.Hex("#CFE0F2"));
            }
        }
    }
}
