using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Nhãn debug góc trên phải: nguồn input, cử chỉ, FPS tracker/game, độ trễ. Phím F2 để ẩn/hiện.
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        Text _text;
        Image _bg;
        float _timer;
        float _fpsAccum;
        int _fpsFrames;
        float _gameFps;

        public void Build(Transform parent)
        {
            _bg = UIFactory.CreateRoundedPanel(parent, "DebugPanel", new Color(0, 0, 0, 0.45f));
            UIFactory.Place(_bg.rectTransform, new Vector2(1, 1), new Vector2(-12, -12), new Vector2(380, 150));
            _text = UIFactory.CreateText(_bg.transform, "DebugText", "", GameConfig.FontSizeSmall,
                Color.white, TextAnchor.UpperLeft);
            UIFactory.Stretch(_text.rectTransform);
            _text.rectTransform.offsetMin = new Vector2(12, 8);
            _text.rectTransform.offsetMax = new Vector2(-12, -8);
            // Điện thoại không có phím F2 → mặc định ẩn
            if (Application.isMobilePlatform) _bg.gameObject.SetActive(false);
        }

        void Update()
        {
            if (InputCompat.KeyDown(KeyCode.F2)) _bg.gameObject.SetActive(!_bg.gameObject.activeSelf);

            _fpsAccum += Time.unscaledDeltaTime;
            _fpsFrames++;
            _timer += Time.unscaledDeltaTime;
            if (_timer < 0.25f) return;
            _gameFps = _fpsFrames / Mathf.Max(0.0001f, _fpsAccum);
            _fpsAccum = 0f;
            _fpsFrames = 0;
            _timer = 0f;

            var input = HandInput.Instance;
            if (input == null || _text == null) return;
            bool hand = input.Source == InputSource.Hand;
            string listening = input.Receiver != null && input.Receiver.IsListening
                ? $"UDP :{GameConfig.UdpPort}"
                : "UDP: lỗi cổng";
            _text.text =
                $"Nguồn: <b>{input.SourceName}</b>\n" +
                $"Cử chỉ: <b>{input.Gesture.ToVietnamese()}</b>\n" +
                $"FPS tracker: {(hand ? input.TrackerFps.ToString("0.0") : "-")}   FPS game: {_gameFps:0}\n" +
                $"Độ trễ: {(hand ? input.LatencyMs.ToString("0") + " ms" : "-")}   {listening}\n" +
                "<size=18>F1: kiểm thử nhận dạng · F2: ẩn bảng này</size>";
        }
    }
}
