using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.Recognition;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Bảng "Dạy mẫu" (chạy trong chế độ Tự do): chọn ký tự / hình, vẽ nó trên bảng rồi bấm "Lưu mẫu".
    /// Mỗi lần lưu thêm một template riêng cho $P (JSON trong persistentDataPath) → nhận dạng nét viết
    /// của chính bé chính xác hơn. Có nút xóa mẫu của ký tự đang chọn và xóa tất cả.
    /// Khi bảng mở, chế độ Tự do tắt việc nắn hình để giữ nguyên nét vừa vẽ.
    /// </summary>
    public class TeachPanel : MonoBehaviour
    {
        [SerializeField] RectTransform _panel;
        [SerializeField] GlyphPicker _picker;
        [SerializeField] Text _info;
        [SerializeField] Image _preview;
        FreeDrawMode _free;
        Action _openFree;

        public bool Visible => _panel != null && _panel.gameObject.activeSelf;

        public void Init(Transform parent, FreeDrawMode free, Action openFreeMode)
        {
            _free = free;
            _openFree = openFreeMode;
            Build(parent);
            CustomTemplateStore.Changed -= Refresh;
            CustomTemplateStore.Changed += Refresh;
            _panel.gameObject.SetActive(false);
        }

        void OnDestroy() => CustomTemplateStore.Changed -= Refresh;

        /// <summary>Dựng giao diện (trình sinh scene gọi trực tiếp để tạo prefab TeachScreen).</summary>
        public void Build(Transform parent)
        {
            const float w = 560f, pad = 16f;
            var bg = UIFactory.CreateRoundedPanel(parent, "TeachPanel", UITheme.PanelColor);
            _panel = bg.rectTransform;
            UIFactory.Layout(_panel, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(w, -16f));
            UIHitTest.Register(_panel);
            PlayArea.Instance?.RegisterOccluder(_panel);

            var title = UIFactory.CreateText(_panel, "TitleText", "DẠY MẪU", 34, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -pad), new Vector2(w - 2 * pad, 46));
            var close = UIFactory.CreateIconButton(_panel, "CloseButton", "close", "", Vector2.one * Mathf.Max(70f, UIMetrics.MinTouch), Hide);
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-8, -8), close.Rect.sizeDelta);

            var area = UIFactory.CreateRect(_panel, "PickerArea");
            UIFactory.Anchors(area, new Vector2(0f, 0.45f), Vector2.one, new Vector2(pad, 0f), new Vector2(-pad, -80f));
            _picker = GlyphPicker.Create(area);
            _picker.Picked += _ => Refresh();

            _preview = UIFactory.CreateImage(_panel, "GlyphPreview", Color.white);
            if (UIFactory.IsNew(_preview)) _preview.preserveAspect = true;
            UIFactory.Layout(_preview.rectTransform, new Vector2(0f, 0.45f), new Vector2(0f, 0.45f), new Vector2(0f, 1f), new Vector2(pad, -16f), new Vector2(150, 150));
            _info = UIFactory.CreateText(_panel, "InfoText", "", 26, Color.white, TextAnchor.UpperLeft);
            UIFactory.Layout(_info.rectTransform, new Vector2(0f, 0.45f), new Vector2(0f, 0.45f), new Vector2(0f, 1f),
                new Vector2(pad + 170f, -16f), new Vector2(w - 3 * pad - 170f, 170f));

            float bh = Mathf.Max(76f, UIMetrics.MinTouch), bw = (w - 3 * pad) / 2f;
            AddButton("SaveSampleButton", "Lưu mẫu", new Vector2(pad, pad + 2 * (bh + 10)), new Vector2(bw, bh), SaveSample, UITheme.Bright[3]);
            AddButton("ClearStrokesButton", "Xóa nét", new Vector2(2 * pad + bw, pad + 2 * (bh + 10)), new Vector2(bw, bh), () => _free.ClearAll(), UITheme.ButtonNormal);
            AddButton("DeleteGlyphSamplesButton", "Xóa mẫu chữ này", new Vector2(pad, pad + bh + 10), new Vector2(w - 2 * pad, bh), DeleteSelected, UITheme.Bright[1]);
            AddButton("DeleteAllSamplesButton", "Xóa tất cả mẫu đã dạy", new Vector2(pad, pad), new Vector2(w - 2 * pad, bh), DeleteAll, UITheme.Bright[0]);
            Refresh();
        }

        void AddButton(string name, string label, Vector2 pos, Vector2 size, Action onClick, Color color)
        {
            var b = UIFactory.CreateButton(_panel, name, label, size, onClick, 26);
            if (!UIFactory.IsNew(b)) return;
            b.NormalColor = color;
            var rt = b.Rect;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        public void Show()
        {
            _openFree?.Invoke();
            _panel.gameObject.SetActive(true);
            _free.TeachMode = true;
            _free?.Toast.Show("Chọn ký tự, vẽ nó lên bảng rồi bấm \"Lưu mẫu\" (nên dạy 3 lần trở lên)", 3f);
            Refresh();
        }

        public void Hide()
        {
            _panel.gameObject.SetActive(false);
            if (_free != null) _free.TeachMode = false;
        }

        void Update()
        {
            if (Visible && _free != null && !_free.Active) Hide();
        }

        void SaveSample()
        {
            if (_picker.SelectedId == null)
            {
                _free.Toast.Show("Hãy chọn ký tự trước", 1.5f);
                return;
            }
            var strokes = FreeDrawMode.CollectPoints(_free.Drawing.Strokes);
            if (strokes.Count == 0)
            {
                _free.Toast.Show("Hãy vẽ lên bảng trước", 1.5f);
                return;
            }
            CustomTemplateStore.Add(_picker.SelectedId, strokes);
            _free.DiscardGroup();
            _free.Drawing.ClearAll();
            _free.Toast.Show($"Đã lưu mẫu cho {RecognitionPipeline.DisplayOf(_picker.SelectedId)}", 1.5f, new Color(0.6f, 1f, 0.7f));
        }

        void DeleteSelected()
        {
            if (_picker.SelectedId == null) return;
            string id = _picker.SelectedId;
            ConfirmDialog.Show($"Xóa các mẫu đã dạy của {RecognitionPipeline.DisplayOf(id)}?", () => CustomTemplateStore.Remove(id));
        }

        void DeleteAll()
        {
            ConfirmDialog.Show($"Xóa TẤT CẢ {CustomTemplateStore.TotalCount} mẫu đã dạy?", () => CustomTemplateStore.Remove(null));
        }

        void Refresh()
        {
            if (_info == null) return;
            string id = _picker != null ? _picker.SelectedId : null;
            if (id == null)
            {
                _info.text = $"Chọn một ký tự / hình.\nTổng số mẫu đã dạy: {CustomTemplateStore.TotalCount}";
                _preview.enabled = false;
                return;
            }
            var g = StrokeFont.Get(id);
            _preview.enabled = g != null;
            if (g != null) _preview.sprite = IconFactory.FromStrokes("glyph_" + id, g.Strokes);
            int n = CustomTemplateStore.Count(id);
            _info.text = $"<b>{RecognitionPipeline.DisplayOf(id)}</b>\nĐã dạy: {n} mẫu" +
                         (n < GameConfig.TeachSamplesSuggested ? $" (nên {GameConfig.TeachSamplesSuggested})" : " ✓") +
                         $"\nTổng: {CustomTemplateStore.TotalCount} mẫu";
        }
    }
}
