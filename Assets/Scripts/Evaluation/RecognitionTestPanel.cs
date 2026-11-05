using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.Inputs;
using VeCuChiTay.Recognition;
using VeCuChiTay.UI;

namespace VeCuChiTay.Evaluation
{
    /// <summary>
    /// Bảng kiểm thử nhận dạng (bật/tắt bằng F1, chạy trong chế độ Tự do):
    /// chọn ký tự / hình mong đợi → vẽ GameConfig.RecognitionTestTrials (20) lần → tỉ lệ nhận đúng.
    /// Mỗi NHÓM NÉT (nắn bằng giữ yên hoặc hết thời gian gom nhóm) là một lần thử.
    /// Mỗi lần hiện top-3 kết quả kèm điểm. Khi bắt đầu nhóm nét mới, nét cũ được xóa cho gọn.
    /// </summary>
    public class RecognitionTestPanel : MonoBehaviour
    {
        RectTransform _panel;
        Text _stats;
        GlyphPicker _picker;

        FreeDrawMode _free;
        GameFlow _flow;
        ToastUI _toast;

        string _expected;
        int _trials, _correct;
        readonly Dictionary<string, int> _histogram = new Dictionary<string, int>();
        readonly List<string> _history = new List<string>();

        public bool Visible => _panel != null && _panel.gameObject.activeSelf;

        public void Init(Transform parent, FreeDrawMode free, GameFlow flow, ToastUI toast)
        {
            _free = free;
            _flow = flow;
            _toast = toast;
            Build(parent);
            _free.GroupRecognized += OnRecognized;
            _free.Drawing.StrokeStarted += OnStrokeStarted;
            _panel.gameObject.SetActive(false);
        }

        void Build(Transform parent)
        {
            const float w = 560f, pad = 16f;
            var bg = UIFactory.CreateRoundedPanel(parent, "RecognitionTest", UITheme.PanelColor);
            _panel = bg.rectTransform;
            _panel.anchorMin = new Vector2(1f, 0f);
            _panel.anchorMax = new Vector2(1f, 1f);
            _panel.pivot = new Vector2(1f, 0.5f);
            _panel.anchoredPosition = new Vector2(-8f, 0f);
            _panel.sizeDelta = new Vector2(w, -16f);
            UIHitTest.Register(_panel);
            PlayArea.Instance?.RegisterOccluder(_panel);

            var title = UIFactory.CreateText(_panel, "Title", "KIỂM THỬ NHẬN DẠNG (F1)", 30, UITheme.Accent,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -pad), new Vector2(w - 2 * pad, 44));

            // Lưới chọn ký tự (nửa trên)
            var area = UIFactory.CreateRect(_panel, "PickerArea");
            area.anchorMin = new Vector2(0f, 0.5f);
            area.anchorMax = new Vector2(1f, 1f);
            area.offsetMin = new Vector2(pad, 0f);
            area.offsetMax = new Vector2(-pad, -70f);
            _picker = GlyphPicker.Create(area);
            _picker.Picked += Select;

            _stats = UIFactory.CreateText(_panel, "Stats", "", 24, Color.white, TextAnchor.UpperLeft);
            var srt = _stats.rectTransform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 0.5f);
            srt.offsetMin = new Vector2(pad, 100f);
            srt.offsetMax = new Vector2(-pad, -10f);
            _stats.verticalOverflow = VerticalWrapMode.Truncate;

            var size = new Vector2(w - 2 * pad, Mathf.Max(70f, UIMetrics.MinTouch));
            var reset = UIFactory.CreateButton(_panel, "Reset", "Đặt lại", size, ResetStats, 28);
            UIFactory.Place(reset.Rect, new Vector2(0.5f, 0f), new Vector2(0, pad), size);
            Refresh();
        }

        float _aiRefresh;

        void Update()
        {
            if (Visible && (_aiRefresh += Time.unscaledDeltaTime) > 0.5f) { _aiRefresh = 0f; Refresh(); }
            if (InputCompat.KeyDown(KeyCode.F1)) Toggle();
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

        void Select(string id)
        {
            _expected = id;
            ResetStats();
            _toast.Show($"Kiểm thử: hãy vẽ {RecognitionPipeline.DisplayOf(id)} {GameConfig.RecognitionTestTrials} lần", 2.5f);
        }

        void ResetStats()
        {
            _trials = 0;
            _correct = 0;
            _histogram.Clear();
            _history.Clear();
            Refresh();
        }

        void OnStrokeStarted(Stroke s)
        {
            // Đang kiểm thử và đây là nét đầu của nhóm mới → xóa các nét cũ
            if (!Visible || _expected == null || _free.CurrentGroup.Count > 1) return;
            var strokes = _free.Drawing.Strokes;
            for (int i = strokes.Count - 1; i >= 0; i--)
                if (strokes[i] != s) _free.Drawing.RemoveStroke(strokes[i]);
        }

        void OnRecognized(RecognitionResult r, bool viaHold)
        {
            bool testing = Visible && _expected != null && _trials < GameConfig.RecognitionTestTrials;
            EvalLogger.Instance?.LogRecognition(testing ? "test" : "free", viaHold, testing ? _expected : null, r);
            if (!testing) return;

            _trials++;
            bool ok = r.Id != null && StrokeFont.AreConfusable(r.Id, _expected);
            if (ok) _correct++;
            string key = r.Id ?? "?";
            _histogram.TryGetValue(key, out int c);
            _histogram[key] = c + 1;
            _history.Insert(0, $"#{_trials} {(ok ? "<color=#6BE37A>ĐÚNG</color>" : "<color=#FF6A5A>SAI</color>")}  <size=20>{r.TopText()}</size>");
            if (_history.Count > 4) _history.RemoveAt(_history.Count - 1);

            if (_trials >= GameConfig.RecognitionTestTrials)
            {
                EvalLogger.Instance?.LogRecognitionSummary(_expected, _correct, _trials);
                _toast.Show($"Hoàn tất: {RecognitionPipeline.DisplayOf(_expected)} đúng {_correct}/{_trials} " +
                            $"({100f * _correct / _trials:0.#}%)", 4f, new Color(0.6f, 1f, 0.7f));
            }
            Refresh();
        }

        void Refresh()
        {
            if (_stats == null) return;
            var sb = new StringBuilder();
            if (_expected == null)
            {
                sb.Append("Chọn ký tự / hình mong đợi ở trên.");
            }
            else
            {
                float rate = _trials > 0 ? 100f * _correct / _trials : 0f;
                sb.AppendLine($"Mong đợi: <b>{RecognitionPipeline.DisplayOf(_expected)}</b>   " +
                              $"Lần: <b>{_trials}/{GameConfig.RecognitionTestTrials}</b>   " +
                              $"Đúng: <b><color=#FFD633>{_correct} ({rate:0.#}%)</color></b>");
                foreach (var h in _history) sb.AppendLine(h);
                if (_histogram.Count > 0)
                {
                    sb.Append("<size=20>Nhận thành: ");
                    bool first = true;
                    foreach (var kv in _histogram)
                    {
                        if (!first) sb.Append(", ");
                        sb.Append($"{(kv.Key == "?" ? "Không rõ" : RecognitionPipeline.DisplayOf(kv.Key))} {kv.Value}");
                        first = false;
                    }
                    sb.Append("</size>");
                }
            }
            var clf = VeCuChiTay.AI.DrawingClassifier.Instance;
            if (clf != null)
                sb.Append(clf.IsReady
                    ? $"\n<size=20><color=#9FD8FF>CNN: {clf.InferenceCount} lần suy luận, TB {clf.AverageMs:0.0} ms, lần cuối {clf.LastMs:0.0} ms</color></size>"
                    : $"\n<size=20>CNN: {clf.Status}</size>");
            _stats.text = sb.ToString();
        }
    }
}
