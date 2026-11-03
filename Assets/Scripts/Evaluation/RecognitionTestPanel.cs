using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.Inputs;
using VeCuChiTay.Shapes;
using VeCuChiTay.UI;

namespace VeCuChiTay.Evaluation
{
    /// <summary>
    /// Bảng kiểm thử nhận dạng (bật/tắt bằng F1, chạy trong chế độ Tự do):
    /// chọn hình mong đợi → vẽ GameConfig.RecognitionTestTrials (20) lần → hiện tỉ lệ nhận dạng đúng
    /// và phân bố kết quả. Mỗi nét vẽ (kết thúc bình thường hoặc giữ yên để nắn) tính là một lần thử.
    /// Khi bắt đầu nét mới, các nét cũ được xóa để màn hình gọn.
    /// </summary>
    public class RecognitionTestPanel : MonoBehaviour
    {
        static readonly ShapeType[] Choices =
        {
            ShapeType.Line, ShapeType.Circle, ShapeType.Ellipse, ShapeType.Triangle,
            ShapeType.Rectangle, ShapeType.Square, ShapeType.Quadrilateral,
        };

        RectTransform _panel;
        Text _stats;
        readonly List<DwellButton> _choiceButtons = new List<DwellButton>();

        FreeDrawMode _free;
        GameFlow _flow;
        ToastUI _toast;

        ShapeType? _expected;
        int _trials, _correct;
        readonly Dictionary<ShapeType, int> _histogram = new Dictionary<ShapeType, int>();
        string _last = "";

        public bool Visible => _panel != null && _panel.gameObject.activeSelf;

        public void Init(Canvas canvas, FreeDrawMode free, GameFlow flow, ToastUI toast)
        {
            _free = free;
            _flow = flow;
            _toast = toast;
            Build(canvas);
            _free.StrokeRecognized += OnRecognized;
            _free.Drawing.StrokeStarted += OnStrokeStarted;
            _panel.gameObject.SetActive(false);
        }

        void Build(Canvas canvas)
        {
            const float w = 440f, pad = 16f;
            var bg = UIFactory.CreatePanel(canvas.transform, "RecognitionTest", UITheme.PanelColor);
            _panel = bg.rectTransform;
            UIFactory.Place(_panel, new Vector2(1f, 0.5f), new Vector2(-12f, -60f), new Vector2(w, 780f));
            UIHitTest.Register(_panel);

            var title = UIFactory.CreateText(_panel, "Title", "KIỂM THỬ NHẬN DẠNG (F1)", 28, UITheme.Accent,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -pad), new Vector2(w - 2 * pad, 40));
            var hint = UIFactory.CreateText(_panel, "Hint", "Chọn hình mong đợi rồi vẽ hình đó " +
                GameConfig.RecognitionTestTrials + " lần", 22, UITheme.TextDim);
            UIFactory.Place(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(w - 2 * pad, 34));

            float bw = (w - 3 * pad) / 2f, bh = 58f;
            for (int i = 0; i < Choices.Length; i++)
            {
                var type = Choices[i];
                var b = UIFactory.CreateButton(_panel, "Choice" + type, type.ToVietnamese(), new Vector2(bw, bh),
                    () => Select(type), 24);
                var rt = b.Rect;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(pad + (i % 2) * (bw + pad), -104f - (i / 2) * (bh + 10f));
                _choiceButtons.Add(b);
            }

            _stats = UIFactory.CreateText(_panel, "Stats", "", 24, Color.white, TextAnchor.UpperLeft);
            var srt = _stats.rectTransform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0f, 1f);
            srt.anchoredPosition = new Vector2(pad, -380f);
            srt.sizeDelta = new Vector2(w - 2 * pad, 300f);

            var reset = UIFactory.CreateButton(_panel, "Reset", "Đặt lại", new Vector2(w - 2 * pad, 60f), ResetStats, 26);
            UIFactory.Place(reset.Rect, new Vector2(0.5f, 0f), new Vector2(0, pad), new Vector2(w - 2 * pad, 60f));
            Refresh();
        }

        void Update()
        {
            if (InputCompat.KeyDown(KeyCode.F1)) Toggle();
            // Rời chế độ Tự do thì ẩn bảng
            if (Visible && !_free.Active) _panel.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            if (Visible)
            {
                _panel.gameObject.SetActive(false);
                return;
            }
            if (!_free.Active) _flow.StartFreeDraw();
            _panel.gameObject.SetActive(true);
            Refresh();
        }

        void Select(ShapeType type)
        {
            _expected = type;
            for (int i = 0; i < Choices.Length; i++) _choiceButtons[i].Selected = Choices[i] == type;
            ResetStats();
            _toast.Show($"Kiểm thử: hãy vẽ {type.ToVietnamese()} {GameConfig.RecognitionTestTrials} lần", 2.5f);
        }

        void ResetStats()
        {
            _trials = 0;
            _correct = 0;
            _histogram.Clear();
            _last = "";
            Refresh();
        }

        void OnStrokeStarted(Stroke s)
        {
            // Đang kiểm thử: xóa các nét cũ, chỉ giữ nét đang vẽ
            if (!Visible || !_expected.HasValue) return;
            var strokes = _free.Drawing.Strokes;
            for (int i = strokes.Count - 1; i >= 0; i--)
                if (strokes[i] != s) _free.Drawing.RemoveStroke(strokes[i]);
        }

        void OnRecognized(ShapeResult r, bool viaHold)
        {
            bool testing = Visible && _expected.HasValue && _trials < GameConfig.RecognitionTestTrials;
            EvalLogger.Instance?.LogRecognition(testing ? "test" : "free", viaHold, testing ? _expected : null, r);
            if (!testing) return;

            // Bỏ qua nét quá ngắn (chạm nhầm)
            if (StrokeMath.PathLength(r.CleanPoints) < 0.3f && !r.IsRecognized) return;

            _trials++;
            bool ok = r.Type == _expected.Value;
            if (ok) _correct++;
            _histogram.TryGetValue(r.Type, out int c);
            _histogram[r.Type] = c + 1;
            _last = (ok ? "<color=#6BE37A>ĐÚNG</color> " : "<color=#FF6A5A>SAI</color> ") + r.DisplayName;

            if (_trials >= GameConfig.RecognitionTestTrials)
            {
                EvalLogger.Instance?.LogRecognitionSummary(_expected.Value, _correct, _trials);
                _toast.Show($"Hoàn tất: {_expected.Value.ToVietnamese()} đúng {_correct}/{_trials} " +
                            $"({100f * _correct / _trials:0.#}%)", 4f, new Color(0.6f, 1f, 0.7f));
            }
            Refresh();
        }

        void Refresh()
        {
            if (_stats == null) return;
            var sb = new StringBuilder();
            if (!_expected.HasValue)
            {
                sb.Append("Chưa chọn hình mong đợi.");
            }
            else
            {
                float rate = _trials > 0 ? 100f * _correct / _trials : 0f;
                sb.AppendLine($"Mong đợi: <b>{_expected.Value.ToVietnamese()}</b>");
                sb.AppendLine($"Lần thử: <b>{_trials}/{GameConfig.RecognitionTestTrials}</b>");
                sb.AppendLine($"Đúng: <b>{_correct}</b>  —  Tỉ lệ: <b><color=#FFD633>{rate:0.#}%</color></b>");
                if (_last.Length > 0) sb.AppendLine("Lần cuối: " + _last);
                if (_histogram.Count > 0)
                {
                    sb.Append("<size=20>Nhận thành: ");
                    bool first = true;
                    foreach (var kv in _histogram)
                    {
                        if (!first) sb.Append(", ");
                        sb.Append($"{kv.Key.ToVietnamese()} {kv.Value}");
                        first = false;
                    }
                    sb.Append("</size>");
                }
                if (_trials >= GameConfig.RecognitionTestTrials) sb.Append("\n<color=#6BE37A>Đã xong! Bấm \"Đặt lại\" để làm lại.</color>");
            }
            _stats.text = sb.ToString();
        }
    }
}
