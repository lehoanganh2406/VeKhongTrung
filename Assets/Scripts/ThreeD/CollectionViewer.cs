using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Inputs;
using VeCuChiTay.Online;
using VeCuChiTay.UI;

namespace VeCuChiTay.ThreeD
{
    /// <summary>
    /// "Bộ sưu tập 3D": xem lại các bức vẽ dạng ống 3D trên bệ xoay.
    /// Vuốt ngang/dọc để xoay (quán tính giảm dần), lăn chuột / chụm hai ngón để phóng to, tự xoay khi không chạm.
    /// Nút: Trước / Sau / Xóa / "Xem trong AR" (Phase 6) / Quay lại.
    /// </summary>
    public class CollectionViewer : MonoBehaviour
    {
        Stage3D _stage;
        Transform _root, _pivot;
        GameObject _drawing;
        [SerializeField] RectTransform _ui;
        [SerializeField] Text _title, _note, _empty;
        [SerializeField] DwellButton _arBtn;
        int _index;
        float _yaw, _pitch, _velYaw, _velPitch, _idle, _zoom = 1f;
        Vector2 _lastPointer;
        bool _dragging;
        Action _onBack;

        public event Action<CollectionItem> ViewInArRequested;
        public bool Active { get; private set; }
        public CollectionItem Current => _index >= 0 && _index < CollectionStore.Items.Count ? CollectionStore.Items[_index] : null;

        public void Init(Stage3D stage, Transform uiParent, Action onBack)
        {
            _stage = stage;
            _onBack = onBack;
            _root = new GameObject("Collection3D").transform;
            _root.SetParent(stage.Root, false);
            var ped = Mesh3D.Create("Pedestal", Mesh3D.Primitive(PrimitiveType.Cylinder, new Color(0.95f, 0.8f, 0.4f)), _root);
            ped.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            ped.transform.localScale = new Vector3(1.6f, 0.25f, 1.6f);
            _pivot = new GameObject("Pivot").transform;
            _pivot.SetParent(_root, false);
            _pivot.localPosition = new Vector3(0f, 1.6f, 0f);
            _root.gameObject.SetActive(false);
            BuildUI(uiParent);
        }

        /// <summary>Dựng giao diện 2D (trình sinh scene gọi để tạo prefab CollectionScreen).</summary>
        public void BuildUI(Transform parent)
        {
            _ui = UIFactory.CreateRect(parent, "CollectionUI");
            UIFactory.Stretch(_ui);
            float btn = Mathf.Max(100f, UIMetrics.MinTouch);
            var back = UIFactory.CreateIconButton(_ui, "BackButton", "home", "", Vector2.one * btn, () => _onBack?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 1f), new Vector2(20, -20), back.Rect.sizeDelta);
            _title = UIFactory.CreateText(_ui, "TitleText", "", 60, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.TopStretch(_title.rectTransform, -30, 90, btn + 60f);
            UIFactory.AddShadow(_title);
            _note = UIFactory.CreateText(_ui, "NoteText", "", 30, Color.white, TextAnchor.MiddleCenter);
            UIFactory.TopStretch(_note.rectTransform, -115, 50, btn + 60f);
            UIFactory.AddShadow(_note);
            _empty = UIFactory.CreateText(_ui, "EmptyText", "Bộ sưu tập còn trống.\nHãy chơi Thách đấu, AI đoán hình hoặc bấm Lưu ảnh ở chế độ Tự do!",
                40, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Fraction(_empty.rectTransform, new Vector2(0.1f, 0.35f), new Vector2(0.9f, 0.65f));
            UIFactory.AddShadow(_empty);

            var size = Vector2.one * btn;
            var prev = UIFactory.CreateIconButton(_ui, "PrevButton", "back", "", size, () => Show(_index + 1));
            UIFactory.Place(prev.Rect, new Vector2(0f, 0.5f), new Vector2(30, 0), size);
            var next = UIFactory.CreateIconButton(_ui, "NextButton", "next", "", size, () => Show(_index - 1));
            UIFactory.Place(next.Rect, new Vector2(1f, 0.5f), new Vector2(-30, 0), size);
            var bottom = UIFactory.CreateRect(_ui, "BottomButtons");
            UIFactory.BottomStretch(bottom, 30f, btn, 40f);
            UIFactory.Row(bottom, 40f);
            var del = UIFactory.CreateIconButton(bottom, "DeleteButton", "trash", "Xóa", new Vector2(btn * 1.6f, btn), () =>
            {
                var cur = Current;
                if (cur != null) ConfirmDialog.Show($"Xóa bức vẽ \"{cur.title}\"?", () => { CollectionStore.Remove(cur.id); Show(_index); });
            });
            if (UIFactory.IsNew(del)) del.NormalColor = UITheme.Bright[0];
            UIFactory.Element(del, btn * 1.6f, btn);
            _arBtn = UIFactory.CreateIconButton(bottom, "ArButton", "ar", "Xem trong AR", new Vector2(btn * 2.4f, btn), () =>
            {
                if (Current != null) ViewInArRequested?.Invoke(Current);
            });
            if (UIFactory.IsNew(_arBtn)) _arBtn.NormalColor = UITheme.Bright[5];
            UIFactory.Element(_arBtn, btn * 2.4f, btn);
            UIHitTest.Register(_ui);   // không vẽ khi ở màn này
            _ui.gameObject.SetActive(false);
        }

        /// <summary>Hiện/ẩn nút AR (thiết bị không hỗ trợ AR thì ẩn).</summary>
        public void SetArAvailable(bool v) => _arBtn.gameObject.SetActive(v);

        public bool Enter()
        {
            Active = true;
            ScreenFader.Instance?.Fade(() =>
            {
                _stage.YawBias = 0f;
                _stage.OrbitAmplitude = 0f;
                _stage.Show();
                _root.gameObject.SetActive(true);
                _ui.gameObject.SetActive(true);
                Show(0);
            });
            return true;
        }

        public void Exit()
        {
            Active = false;
            _root.gameObject.SetActive(false);
            _ui.gameObject.SetActive(false);
            _stage.OrbitAmplitude = 14f;
            _stage.Hide();
        }

        void Show(int index)
        {
            var items = CollectionStore.Items;
            if (_drawing != null) Destroy(_drawing);
            _drawing = null;
            _empty.gameObject.SetActive(items.Count == 0);
            if (items.Count == 0) { _title.text = "BỘ SƯU TẬP 3D"; _note.text = ""; return; }
            _index = ((index % items.Count) + items.Count) % items.Count;
            var it = items[_index];
            _title.text = $"{it.title}  ({_index + 1}/{items.Count})";
            _note.text = $"{DateTimeOffset.FromUnixTimeMilliseconds(it.time).LocalDateTime:dd/MM/yyyy HH:mm}  ·  {it.note}";
            _drawing = Mesh3D.Create("Drawing", DrawingExtruder.BuildMesh(DuelJson.ToPoints(it.strokes), true, 2.2f, 0.06f), _pivot);
            _yaw = 0f; _pitch = 0f; _velYaw = 25f; _zoom = 1f;
        }

        void Update()
        {
            if (!Active || _drawing == null) return;
            Vector2 p = InputCompat.PointerPosition;
            bool overUi = DwellButton.AnyContains(p);
            if (InputCompat.PointerDown && !overUi) { _dragging = true; _lastPointer = p; }
            if (!InputCompat.PointerHeld) _dragging = false;
            if (_dragging)
            {
                Vector2 d = (p - _lastPointer) / Mathf.Max(1f, Screen.dpi > 0 ? Screen.dpi / 160f : 1f);
                _lastPointer = p;
                // tốc độ xoay (độ/giây) tỉ lệ với quãng vuốt mỗi frame → thả tay vẫn trôi theo quán tính
                _velYaw = -d.x * 25f;
                _velPitch = d.y * 15f;
                _idle = 0f;
            }
            else
            {
                _idle += Time.deltaTime;
                _velYaw = Mathf.Lerp(_velYaw, _idle > 2f ? 25f : 0f, Time.deltaTime * 2f);   // tự xoay chậm khi để yên
                _velPitch = Mathf.Lerp(_velPitch, 0f, Time.deltaTime * 4f);
                _pitch = Mathf.Lerp(_pitch, 0f, Time.deltaTime * (_idle > 2f ? 1f : 0f));
            }
            _yaw += _velYaw * Time.deltaTime;
            _pitch = Mathf.Clamp(_pitch + _velPitch * Time.deltaTime, -60f, 60f);
            // Phóng to: lăn chuột hoặc chụm 2 ngón
            _zoom = Mathf.Clamp(_zoom + InputCompat.ScrollDelta * 0.1f + PinchDelta() * 0.004f, 0.5f, 2f);
            _pivot.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
            _pivot.localScale = Vector3.one * _zoom;
        }

        float _lastPinch = -1f;

        float PinchDelta()
        {
            if (InputCompat.TouchCount < 2) { _lastPinch = -1f; return 0f; }
            float d = Vector2.Distance(InputCompat.TouchPosition(0), InputCompat.TouchPosition(1));
            float delta = _lastPinch < 0 ? 0f : d - _lastPinch;
            _lastPinch = d;
            _dragging = false;
            return delta;
        }
    }
}
