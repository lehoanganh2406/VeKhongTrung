using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>Màn hình menu chính: "Tự do", "Vẽ theo mẫu", "Thoát" + hướng dẫn cử chỉ.</summary>
    public class MainMenuUI : MonoBehaviour
    {
        RectTransform _root;

        public void Build(Canvas canvas, Action onFree, Action onChallenge, Action onQuit)
        {
            _root = UIFactory.CreateRect(canvas.transform, "MainMenu");
            UIFactory.Stretch(_root);
            var bg = _root.gameObject.AddComponent<Image>();
            bg.sprite = RenderUtil.White;
            bg.color = new Color(0.05f, 0.06f, 0.1f, 0.85f);
            bg.raycastTarget = false;

            var title = UIFactory.CreateText(_root, "Title", "VẼ BẰNG CỬ CHỈ TAY", 96, UITheme.Accent,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(1600, 130));
            UIFactory.AddShadow(title);
            var sub = UIFactory.CreateText(_root, "Subtitle",
                "Giơ ngón trỏ để vẽ trên không trung — giữ con trỏ trên nút 1 giây để chọn", 32, UITheme.TextDim);
            UIFactory.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -230), new Vector2(1600, 50));

            var size = new Vector2(520, 110);
            AddButton("BtnFree", "Tự do", new Vector2(0, 150), size, onFree);
            AddButton("BtnChallenge", "Vẽ theo mẫu", new Vector2(0, 10), size, onChallenge);
            AddButton("BtnQuit", "Thoát", new Vector2(0, -130), size, onQuit);

            var help = UIFactory.CreateText(_root, "Help",
                "Ngón trỏ: VẼ   •   Trỏ + giữa: DI CHUYỂN   •   Xòe tay giữ 1s: XÓA HẾT   •   Nắm tay: dừng\n" +
                "Không có camera? Dùng chuột: giữ chuột trái để vẽ, bấm để chọn nút.",
                26, UITheme.TextDim);
            UIFactory.Place(help.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(1700, 100));
        }

        void AddButton(string name, string label, Vector2 pos, Vector2 size, Action onClick)
        {
            var b = UIFactory.CreateButton(_root, name, label, size, onClick, 44);
            UIFactory.Place(b.Rect, new Vector2(0.5f, 0.5f), pos, size);
        }

        public void SetVisible(bool v) => _root.gameObject.SetActive(v);
    }
}
