using UnityEngine;
using UnityEngine.UI;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Linh vật Bi Bút Chì trên giao diện: 4 lớp ảnh chồng khít (tay · thân · mắt · miệng — MascotArt) trong "Rig"
    /// (gốc ở chân → nhún/nhảy quanh chân), bong bóng thoại tùy chọn.
    /// - Biểu cảm: Happy (vẫy tay), Cheer (giơ hai tay, nhảy), Surprised, Sad (buồn nhẹ).
    /// - Hoạt ảnh: thở (co giãn 2%), chớp mắt ngẫu nhiên 2.5–5s, Cheer nhún nhảy; Jump() nhảy một cái.
    ///   "Giảm chuyển động" → đứng yên (vẫn chớp mắt).
    /// Dựng bằng UIFactory → có trong prefab (chỉnh vị trí/kích thước trong Editor).
    /// </summary>
    public class MascotView : MonoBehaviour
    {
        [SerializeField] RectTransform _rig, _bubble, _tail;
        [SerializeField] Image _arms, _body, _eyes, _mouth;
        [SerializeField] Text _bubbleText;
        [SerializeField] MascotMood _mood = MascotMood.Happy;

        float _blinkAt, _blinkEnd, _hopTime = -1f, _bubbleHideAt;
        public MascotMood Mood => _mood;
        public RectTransform Rect => (RectTransform)transform;

        public enum BubbleSide { Right, Left, Top, TopRight }

        /// <summary>Dựng Bi trong `parent`: kích thước theo chiều cao (tỉ lệ 2:3), bong bóng thoại phía `side`.</summary>
        public static MascotView Create(Transform parent, string name, float height, BubbleSide? bubble = BubbleSide.Right, float bubbleWidth = 460f)
        {
            var root = UIFactory.CreateRect(parent, name);
            if (UIFactory.IsNew(root)) root.sizeDelta = new Vector2(height * 2f / 3f, height);
            var m = UIFactory.GetOrAdd<MascotView>(root.gameObject);
            m._rig = UIFactory.CreateRect(root, "Rig");
            if (UIFactory.IsNew(m._rig))
            {
                m._rig.anchorMin = Vector2.zero; m._rig.anchorMax = Vector2.one;
                m._rig.pivot = new Vector2(0.5f, 0.06f);
                m._rig.offsetMin = m._rig.offsetMax = Vector2.zero;
            }
            Image Layer(string n, string sprite)
            {
                var img = UIFactory.CreateImage(m._rig, n, Color.white, MascotArt.Get(sprite));
                UIFactory.Stretch(img.rectTransform);
                var tg = img.GetComponent<ThemedGraphic>(); if (tg != null) tg.color = ThemeColor.None;
                img.raycastTarget = false;
                img.preserveAspect = true;
                return img;
            }
            var (arms, eyes, mouth) = MascotArt.Layers(MascotMood.Happy);
            m._arms = Layer("Arms", arms);
            m._body = Layer("Body", "Bi_Body");
            m._eyes = Layer("Eyes", eyes);
            m._mouth = Layer("Mouth", mouth);
            if (bubble.HasValue) m.BuildBubble(root, bubble.Value, bubbleWidth, height);
            m.ApplyMood();
            return m;
        }

        void BuildBubble(RectTransform root, BubbleSide side, float width, float height)
        {
            var bg = UIFactory.CreateImage(root, "Bubble", Color.white, KidArt.Get("Bubble"));
            _bubble = bg.rectTransform;
            if (UIFactory.IsNew(bg))
            {
                bg.type = Image.Type.Sliced;
                var tg = bg.GetComponent<ThemedGraphic>(); if (tg != null) tg.color = ThemeColor.None;
                float h = Mathf.Max(130f, height * 0.42f);
                switch (side)
                {
                    case BubbleSide.Left:
                        UIFactory.Layout(_bubble, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -height * 0.02f), new Vector2(width, h));
                        break;
                    case BubbleSide.Top:
                        UIFactory.Layout(_bubble, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(width, h));
                        break;
                    case BubbleSide.TopRight:   // phía trên, mép trái thẳng mép trái của Bi (Bi ở góc trái màn hình)
                        UIFactory.Layout(_bubble, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 24f), new Vector2(width, h));
                        break;
                    default:
                        UIFactory.Layout(_bubble, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(10f, -height * 0.02f), new Vector2(width, h));
                        break;
                }
            }
            var tail = UIFactory.CreateImage(_bubble, "Tail", Color.white, KidArt.Get("BubbleTail"));
            _tail = tail.rectTransform;
            if (UIFactory.IsNew(tail))
            {
                var tg = tail.GetComponent<ThemedGraphic>(); if (tg != null) tg.color = ThemeColor.None;
                // Đuôi chỉ xuống-trái (bên phải Bi); bong bóng bên trái → lật ngang; phía trên → chỉ xuống giữa
                float sx = side == BubbleSide.Left ? -1f : 1f;
                var anchor = side == BubbleSide.Top ? new Vector2(0.5f, 0f) : side == BubbleSide.Left ? new Vector2(1f, 0f) : new Vector2(0f, 0f);
                float tx = side == BubbleSide.Top ? 0f : side == BubbleSide.TopRight ? height * 0.3f : 40f * sx;
                UIFactory.Layout(_tail, anchor, anchor, new Vector2(0.5f, 1f), new Vector2(tx, 10f), new Vector2(52, 52));
                _tail.localScale = new Vector3(sx, 1f, 1f);
            }
            _bubbleText = UIFactory.CreateText(_bubble, "BubbleText", "", 34, KidPalette.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Stretch(_bubbleText.rectTransform, new Vector2(26, 18), new Vector2(-26, -16));
            var btg = _bubbleText.GetComponent<ThemedGraphic>(); if (btg != null) btg.color = ThemeColor.Text;
            _bubble.gameObject.SetActive(false);
        }

        public void SetMood(MascotMood mood)
        {
            _mood = mood;
            ApplyMood();
            if (mood == MascotMood.Cheer || mood == MascotMood.Surprised) Jump();
        }

        void ApplyMood()
        {
            var (arms, eyes, mouth) = MascotArt.Layers(_mood);
            if (_arms != null) _arms.sprite = MascotArt.Get(arms);
            if (_eyes != null) _eyes.sprite = MascotArt.Get(eyes);
            if (_mouth != null) _mouth.sprite = MascotArt.Get(mouth);
        }

        /// <summary>Nói một câu trong bong bóng thoại (seconds &gt; 0: tự ẩn).</summary>
        public void Say(string text, float seconds = 0f)
        {
            if (_bubble == null) return;
            bool show = !string.IsNullOrEmpty(text);
            bool wasHidden = !_bubble.gameObject.activeSelf;
            _bubble.gameObject.SetActive(show);
            if (!show) return;
            _bubbleText.text = text;
            _bubbleHideAt = seconds > 0f ? Time.unscaledTime + seconds : 0f;
            if (wasHidden) UITween.PopIn(_bubble);
        }

        public void HideBubble()
        {
            if (_bubble != null) _bubble.gameObject.SetActive(false);
        }

        /// <summary>Nhảy lên một cái (vui mừng / ngạc nhiên).</summary>
        public void Jump() => _hopTime = 0f;

        void OnEnable()
        {
            _blinkAt = Time.unscaledTime + Random.Range(1.5f, 3.5f);
            ApplyMood();
        }

        void Update()
        {
            if (_rig == null) return;
            float t = Time.unscaledTime;
            // Chớp mắt (mắt nhắm sẵn khi Cheer thì không cần)
            if (_eyes != null && _mood != MascotMood.Cheer)
            {
                if (t >= _blinkAt && _blinkEnd <= 0f)
                {
                    _eyes.sprite = MascotArt.Get("Bi_Eyes_Closed");
                    _blinkEnd = t + 0.12f;
                }
                else if (_blinkEnd > 0f && t >= _blinkEnd)
                {
                    _eyes.sprite = MascotArt.Get(MascotArt.Layers(_mood).eyes);
                    _blinkEnd = 0f;
                    _blinkAt = t + Random.Range(2.5f, 5f);
                }
            }
            if (_bubbleHideAt > 0f && t >= _bubbleHideAt) { HideBubble(); _bubbleHideAt = 0f; }

            if (UITween.ReduceMotion)
            {
                _rig.localScale = Vector3.one;
                _rig.anchoredPosition = Vector2.zero;
                return;
            }
            // Thở: co giãn dọc ±2% (easeInOutSine), Cheer: nhún nhảy liên tục
            float breathe = Ease.InOutSine(Mathf.PingPong(t * 0.9f, 1f));
            float sy = 1f + (breathe - 0.5f) * 0.04f;
            float y = 0f;
            if (_mood == MascotMood.Cheer && _hopTime < 0f) _hopTime = 0f;
            if (_hopTime >= 0f)
            {
                _hopTime += Time.unscaledDeltaTime;
                const float dur = 0.55f;
                float k = _hopTime / dur;
                if (k >= 1f) { _hopTime = _mood == MascotMood.Cheer ? 0f : -1f; k = 1f; }
                y = Mathf.Sin(k * Mathf.PI) * Rect.rect.height * 0.12f;
                // nén trước khi bật lên và khi tiếp đất
                float squash = k < 0.15f || k > 0.85f ? 0.08f : -0.04f;
                sy -= squash;
            }
            _rig.localScale = new Vector3(2f - sy, sy, 1f);
            _rig.anchoredPosition = new Vector2(0f, y);
        }
    }
}
