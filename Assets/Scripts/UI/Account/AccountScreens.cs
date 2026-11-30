using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Khung chung cho các màn tài khoản: nền BẦU TRỜI phủ kín (cả vùng tai thỏ), bảng trắng co giãn theo màn hình, tiêu đề chữ mực, nút
    /// quay lại, nội dung trong vùng cuộn (VerticalLayoutGroup → màn thấp / bàn phím mở vẫn xem hết), ô lỗi, đẩy lên
    /// khi bàn phím che (KeyboardAvoider). Run(): nút chuyển trạng thái "Đang xử lý…", lỗi → câu tiếng Việt.
    /// </summary>
    public abstract class AccountScreen : MonoBehaviour
    {
        [SerializeField] protected RectTransform _root, _panel, _content;
        [SerializeField] protected Text _title, _error;
        [SerializeField] protected MascotView _mascot;
        protected FormNavigator _nav;
        public event Action BackClicked;
        public bool Visible => _root != null && _root.gameObject.activeSelf;

        protected void BuildFrame(Transform parent, string rootName, string title, bool back, Vector2 min, Vector2 max)
        {
            _root = UIFactory.CreateRect(parent, rootName);
            UIFactory.Stretch(_root);
            var sky = UIFactory.AddBackdrop(_root, Color.white);
            if (UIFactory.IsNew(sky)) sky.sprite = KidArt.Get("Sky");
            UIFactory.Untheme(sky);
            var panel = UIFactory.CreateRoundedPanel(_root, "Panel", UITheme.PanelColor);
            _panel = panel.rectTransform;
            UIFactory.Fraction(_panel, min, max);
            UIHitTest.Register(_panel);
            UIFactory.GetOrAdd<KeyboardAvoider>(_panel.gameObject);
            float btn = Mathf.Max(104f, UIMetrics.MinTouch);
            _title = KidUI.Title(_panel, "TitleText", title, 62);
            UIFactory.TopStretch(_title.rectTransform, -24, 96, btn + 40f);
            if (back)
            {
                var b = KidUI.RoundButton(_panel, "BackButton", "back", KidPalette.Blue, btn, () => BackClicked?.Invoke());
                UIFactory.Place(b.Rect, new Vector2(0f, 1f), new Vector2(24, -20), Vector2.one * btn);
            }
            // Bi Bút Chì đứng cạnh bảng (bên trái, ngoài bảng — chỉ hiện khi còn chỗ)
            _mascot = MascotView.Create(_root, "Mascot", 320f, null);
            UIFactory.Layout(_mascot.Rect, new Vector2(min.x, 0f), new Vector2(min.x, 0f), new Vector2(1f, 0f), new Vector2(-16f, 30f), new Vector2(213f, 320f));
            var scroll = ScrollArea.Create(_panel, "FormScroll");
            UIFactory.Stretch(scroll.Viewport, new Vector2(50, 30), new Vector2(-50, -130));
            scroll.ConfigureList(22f, new RectOffset(10, 10, 10, 30));
            _content = scroll.Content;
            _nav = UIFactory.GetOrAdd<FormNavigator>(_root.gameObject);
            _root.gameObject.SetActive(false);
        }

        protected Text Info(Transform parent, string name, string text, int size = 32, Color? color = null, TextAnchor align = TextAnchor.MiddleCenter, float height = 70f)
        {
            var t = UIFactory.CreateText(parent, name, text, size, color ?? UITheme.TextDim, align);
            UIFactory.Element(t, -1, height);
            return t;
        }

        protected DwellButton Button(Transform parent, string name, string label, Action onClick, Color? color = null, float height = 0f)
        {
            float h = height > 0 ? height : Mathf.Max(110f, UIMetrics.MinTouch);
            var b = UIFactory.CreateButton(parent, name, label, new Vector2(600, h), onClick, 38);
            if (color.HasValue && UIFactory.IsNew(b)) b.NormalColor = color.Value;
            UIFactory.Element(b, -1, h);
            return b;
        }

        public virtual void Show()
        {
            bool was = _root.gameObject.activeSelf;
            _root.gameObject.SetActive(true);
            transform.SetAsLastSibling();
            SetError(null);
            ScrollTop();
            if (isActiveAndEnabled) StartCoroutine(ScrollTopNextFrame());
            if (_mascot != null) _mascot.gameObject.SetActive(_panel.anchorMin.x >= 0.14f);
            if (!was) UITween.PopIn(_panel, 0f, UITween.Appear);
        }

        public virtual void Hide() { if (_root != null) _root.gameObject.SetActive(false); }

        /// <summary>Về đầu form (dựng lại layout trước: ContentSizeFitter đổi chiều cao làm lệch vị trí cuộn).</summary>
        void ScrollTop()
        {
            if (_content == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            _content.GetComponentInParent<ScrollArea>()?.ScrollToTop();
        }

        System.Collections.IEnumerator ScrollTopNextFrame()
        {
            yield return null;
            ScrollTop();
        }

        protected void SetError(string msg) => FormWidgets.SetError(_error, msg);

        /// <summary>Chạy thao tác mạng: khóa nút, hiện lỗi thân thiện, gọi onOk khi thành công.</summary>
        protected async void Run(DwellButton btn, Func<Task> action, Action onOk)
        {
            if (btn != null && btn.Loading) return;
            SetError(null);
            btn?.SetLoading(true);
            try
            {
                await action();
                btn?.SetLoading(false);
                onOk?.Invoke();
            }
            catch (Exception e)
            {
                btn?.SetLoading(false);
                SetError(AccountErrors.Friendly(e));
            }
        }

        protected static AccountService Acc => AccountService.Instance;

        /// <summary>
        /// Lưới chọn avatar (6 cột, 2 hàng): 10 con vật + ô cuối "Ảnh từ máy" (Avatar_photo) mở thư viện ảnh → ảnh cắt tròn
        /// (AvatarPhoto.LoadCircle) hiện ngay trong ô rồi gọi photoPicked(texture). Chọn con vật → picked(id).
        /// </summary>
        protected List<DwellButton> AvatarPicker(Transform parent, string name, Action<string> picked, Action<Texture2D> photoPicked = null)
        {
            var grid = UIFactory.CreateRect(parent, name);
            var g = UIFactory.GetOrAdd<GridLayoutGroup>(grid.gameObject);
            float cell = Mathf.Max(128f, UIMetrics.MinTouch);
            if (UIFactory.IsNew(grid))
            {
                g.cellSize = new Vector2(cell, cell);
                g.spacing = new Vector2(18, 18);
                g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                g.childAlignment = TextAnchor.UpperCenter;
            }
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 6;
            UIFactory.Element(grid, -1, cell * 2 + 22);
            var list = new List<DwellButton>();
            foreach (var id in AvatarIcons.Ids)
            {
                string a = id;
                // Nút tròn kẹo màu riêng + avatar con vật (ảnh màu → không tô lại biểu tượng); đang chọn = xanh lá
                var b = KidUI.RoundButton(grid, "Avatar_" + id, "user", AvatarIcons.ColorOf(id), cell, null);
                b.ContrastIcon = false;
                if (b.Icon != null)
                {
                    b.Icon.sprite = AvatarIcons.Get(id);
                    b.Icon.color = Color.white;
                    if (UIFactory.IsNew(b)) { var irt = b.Icon.rectTransform; irt.anchorMin = new Vector2(0.1f, 0.14f); irt.anchorMax = new Vector2(0.9f, 0.92f); }
                }
                b.NormalColor = AvatarIcons.ColorOf(id);
                b.SetOnClick(() => { foreach (var x in list) x.Selected = x == b; picked(a); });
                list.Add(b);
            }
            if (photoPicked != null)
            {
                var pb = KidUI.RoundButton(grid, "Avatar_" + AvatarPhoto.Id, "image", KidPalette.Blue, cell, null);
                pb.NormalColor = KidPalette.Blue;
                SetPhotoIcon(pb, null);
                pb.SetOnClick(() =>
                {
                    if (!NativeImagePicker.IsSupported) { SetError("Chọn ảnh từ máy chỉ có trên điện thoại / máy tính bảng."); return; }
                    NativeImagePicker.Pick(path =>
                    {
                        if (path == null || pb == null) return;   // hủy chọn / màn đã đóng
                        var tex = AvatarPhoto.LoadCircle(path);
                        if (tex == null) { SetError("Không đọc được ảnh này — bé chọn ảnh khác nhé."); return; }
                        SetPhotoIcon(pb, AvatarPhoto.MakeSprite(tex));
                        foreach (var x in list) x.Selected = x == pb;
                        photoPicked(tex);
                    }, 1024, "Chọn ảnh đại diện");
                });
                list.Add(pb);
            }
            return list;
        }

        /// <summary>Ô "Ảnh từ máy": có ảnh → hiện ảnh tròn phủ gần kín ô; chưa có → biểu tượng khung ảnh trắng.</summary>
        protected static void SetPhotoIcon(DwellButton b, Sprite photo)
        {
            if (b == null || b.Icon == null) return;
            b.ContrastIcon = photo == null;
            b.Icon.sprite = photo != null ? photo : IconFactory.Get("image");
            b.Icon.color = Color.white;
            b.Icon.preserveAspect = true;
            var irt = b.Icon.rectTransform;
            irt.anchorMin = photo != null ? new Vector2(0.1f, 0.14f) : new Vector2(0.24f, 0.28f);
            irt.anchorMax = photo != null ? new Vector2(0.9f, 0.92f) : new Vector2(0.76f, 0.8f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;
        }

        protected static void SelectAvatar(List<DwellButton> list, string id)
        {
            foreach (var b in list) b.Selected = b.name == "Avatar_" + id;
        }
    }
}
