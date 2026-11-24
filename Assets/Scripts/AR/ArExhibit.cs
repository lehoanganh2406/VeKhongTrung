#if AR_FOUNDATION
// =====================================================================================================
// "Triển lãm AR" — AR Foundation 6.7 (ARCore trên Android, ARKit trên iOS, XR Simulation trong Editor).
// Assembly VeCuChiTay.AR: define AR_FOUNDATION tự bật khi có package com.unity.xr.arfoundation.
// =====================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using VeCuChiTay.AI;
using VeCuChiTay.Inputs;
using VeCuChiTay.Online;
using VeCuChiTay.ThreeD;
using VeCuChiTay.UI;

namespace VeCuChiTay.AR
{
    /// <summary>
    /// Đặt bức vẽ 3D (từ Bộ sưu tập) vào không gian thật bằng camera SAU:
    /// - Phát hiện mặt phẳng ngang (ARPlaneManager), chạm lên mặt phẳng (ARRaycastManager) để ĐẶT bức vẽ.
    /// - Một ngón kéo: di chuyển bức vẽ đang chọn trên mặt phẳng; hai ngón: chụm = thu phóng, xoay = quay.
    /// - Nút: chụp ảnh (ẩn giao diện, lưu PNG vào persistentDataPath/AR), đổi bức vẽ, xóa hết, quay lại.
    /// - AR + DEEP LEARNING: mỗi bức vừa đặt được mạng CNN của dự án (DrawingClassifier, chạy trên máy) nhận dạng lại;
    ///   nhãn nổi "AI nhận ra: con mèo 92%" bám theo bức vẽ trong không gian thật (chữ UI đặt theo vị trí chiếu của camera AR).
    /// Trong AR chỉ dùng CHẠM: HandInput bị ép về chuột/chạm, camera trước (MediaPipe) tạm dừng.
    /// Toàn bộ rig AR (ARSession, XROrigin, camera AR) dựng bằng code, chỉ một lần.
    /// Camera AR dùng renderer "Universal" có AR Background Renderer Feature (menu AirDraw/Configure AR tạo sẵn),
    /// vì Renderer2D của dự án không vẽ được ảnh camera.
    /// </summary>
    public class ArExhibit : MonoBehaviour, IArExhibit
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => ArExhibitFactory.Factory = host => host.AddComponent<ArExhibit>();

        const float DrawingHeight = 0.3f;   // mét

        public bool Active { get; private set; }

        GameObject _rig, _planeTemplateHolder;
        ARSession _session;
        XROrigin _origin;
        ARPlaneManager _planes;
        ARRaycastManager _raycast;
        Camera _arCam;
        readonly List<ARRaycastHit> _hits = new List<ARRaycastHit>();
        readonly List<Transform> _placed = new List<Transform>();
        readonly List<(Transform target, RectTransform label)> _aiLabels = new List<(Transform, RectTransform)>();
        Transform _selected;
        CollectionItem _item;
        int _itemIndex;

        RectTransform _ui;
        Text _hint;
        Canvas[] _hideOnCapture;
        Action<string, float> _toast;
        Action _onExit;
        Camera[] _disabledCams = Array.Empty<Camera>();
        float _lastPinch = -1f, _lastTwist;
        bool _supported, _checked;

        // ------------------------------------------------------------------ hỗ trợ thiết bị

        public void CheckSupport(Action<bool> done)
        {
            if (_checked) { done?.Invoke(_supported); return; }
            StartCoroutine(Check(done));
        }

        // CheckAvailability bị đánh dấu deprecated từ AR Foundation 6.7 nhưng vẫn hoạt động; API mới (TryStartAsync)
        // khởi động cả session — ở đây chỉ cần hỏi thiết bị có hỗ trợ AR không.
#pragma warning disable 0618
        IEnumerator Check(Action<bool> done)
        {
            if (ARSession.state == ARSessionState.None || ARSession.state == ARSessionState.CheckingAvailability)
                yield return ARSession.CheckAvailability();
            _supported = ARSession.state != ARSessionState.Unsupported && ARSession.state != ARSessionState.None;
            _checked = true;
            done?.Invoke(_supported);
        }
#pragma warning restore 0618

        // ------------------------------------------------------------------ giao diện

        public void Init(Transform uiParent, Canvas[] hideWhenCapturing, Action<string, float> toast, Action onExit)
        {
            _hideOnCapture = hideWhenCapturing;
            _toast = toast;
            _onExit = onExit;
            _ui = UIFactory.CreateRect(uiParent, "ArUI");
            UIFactory.Stretch(_ui);
            float btn = Mathf.Max(110f, UIMetrics.MinTouch);
            var back = KidUI.RoundButton(_ui, "Back", "back", KidPalette.Blue, btn, () => _onExit?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 1f), new Vector2(20, -20), Vector2.one * btn);
            _hint = UIFactory.CreateText(_ui, "Hint", "", 34, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(_hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(1300, 120));
            UIFactory.AddShadow(_hint);
            var size = new Vector2(btn * 1.9f, btn);
            var capture = KidUI.PillButton(_ui, "Capture", "camera", "Chụp ảnh", UITheme.Primary, size, () => StartCoroutine(Capture()), 32);
            UIFactory.Place(capture.Rect, new Vector2(0.5f, 0f), new Vector2(0, 30), size);
            var next = KidUI.PillButton(_ui, "Next", "next", "Bức khác", KidPalette.Blue, size, NextDrawing, 32);
            UIFactory.Place(next.Rect, new Vector2(0.5f, 0f), new Vector2(size.x + 30, 30), size);
            var clear = KidUI.PillButton(_ui, "Clear", "trash", "Xóa hết", KidPalette.TryAgain, size, ClearPlaced, 32);
            clear.HoldSeconds = 1f;   // thao tác nguy hiểm → giữ 1 giây
            UIFactory.Place(clear.Rect, new Vector2(0.5f, 0f), new Vector2(-size.x - 30, 30), size);
            // KHÔNG đăng ký _ui (phủ kín màn hình) làm vùng chặn — trước đây làm UIHitTest.IsBlocked đúng ở MỌI điểm nên chạm
            // không bao giờ đặt được bức vẽ. Các nút tự chặn chạm (DwellButton.AnyContains + raycast EventSystem).
            _hint.raycastTarget = false;
            _ui.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ vào / ra

        public bool Enter(CollectionItem item)
        {
            if (_checked && !_supported)
            {
                _toast?.Invoke("Thiết bị này không hỗ trợ AR", 2.5f);
                return false;
            }
            if (CollectionStore.Items.Count == 0)
            {
                _toast?.Invoke("Bộ sưu tập trống — hãy vẽ và lưu tranh trước!", 2.5f);
                return false;
            }
            _item = item ?? CollectionStore.Items[0];
            _itemIndex = Mathf.Max(0, IndexOf(_item));
            if (_rig == null) BuildRig();
            // Tắt các camera khác (2D, 3D) — camera AR vẽ ảnh thật làm nền
            var cams = new List<Camera>();
            foreach (var c in Camera.allCameras) if (c != _arCam && c.enabled) { c.enabled = false; cams.Add(c); }
            _disabledCams = cams.ToArray();
            _rig.SetActive(true);
            _session.enabled = true;
            _ui.gameObject.SetActive(true);
            HandInput.ForcePointer = true;
            Active = true;
            SetHint();
            return true;
        }

        public void Exit()
        {
            if (!Active) return;
            Active = false;
            ClearPlaced();
            _session.enabled = false;
            _rig.SetActive(false);
            _ui.gameObject.SetActive(false);
            foreach (var c in _disabledCams) if (c != null) c.enabled = true;
            _disabledCams = Array.Empty<Camera>();
            HandInput.ForcePointer = false;
        }

        static int IndexOf(CollectionItem it)
        {
            var items = CollectionStore.Items;
            for (int i = 0; i < items.Count; i++) if (items[i].id == it.id) return i;
            return -1;
        }

        // ------------------------------------------------------------------ dựng rig AR bằng code

        void BuildRig()
        {
            _rig = new GameObject("AR Rig");
            _rig.transform.SetParent(transform, false);

            var sessionGo = new GameObject("AR Session");
            sessionGo.transform.SetParent(_rig.transform, false);
            _session = sessionGo.AddComponent<ARSession>();
            sessionGo.AddComponent<ARInputManager>();

            var originGo = new GameObject("XR Origin");
            originGo.transform.SetParent(_rig.transform, false);
            _origin = originGo.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGo.transform, false);
            var camGo = new GameObject("AR Camera");
            camGo.transform.SetParent(offset.transform, false);
            _arCam = camGo.AddComponent<Camera>();
            _arCam.clearFlags = CameraClearFlags.SolidColor;
            _arCam.backgroundColor = Color.black;
            _arCam.nearClipPlane = 0.05f;
            _arCam.farClipPlane = 30f;
            _arCam.depth = 5;
            camGo.AddComponent<ARCameraManager>();
            camGo.AddComponent<ARCameraBackground>();
            // Tư thế camera lấy từ thiết bị AR (Input System)
            var tpd = camGo.AddComponent<TrackedPoseDriver>();
            tpd.positionInput = new InputActionProperty(new InputAction("ArPosition", binding: "<HandheldARInputDevice>/devicePosition"));
            tpd.rotationInput = new InputActionProperty(new InputAction("ArRotation", binding: "<HandheldARInputDevice>/deviceRotation"));
            tpd.positionInput.action.Enable();
            tpd.rotationInput.action.Enable();
            _origin.Camera = _arCam;
            _origin.CameraFloorOffsetObject = offset;
            UseArRenderer(camGo);

            _planes = originGo.AddComponent<ARPlaneManager>();
            _planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            _planes.planePrefab = MakePlaneTemplate();
            _raycast = originGo.AddComponent<ARRaycastManager>();
            _session.enabled = false;
            _rig.SetActive(false);
        }

        /// <summary>
        /// Chọn renderer "Universal" có ARBackgroundRendererFeature trong URP Asset cho camera AR
        /// (Renderer2D không vẽ được ảnh camera). Không có → cảnh báo (chạy menu AirDraw/Configure AR).
        /// </summary>
        static void UseArRenderer(GameObject camGo)
        {
            var data = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            var asset = UniversalRenderPipeline.asset;
            if (asset == null) return;
            var list = asset.rendererDataList;
            for (int i = 0; i < list.Length; i++)
            {
                if (!(list[i] is UniversalRendererData urd)) continue;
                foreach (var f in urd.rendererFeatures)
                {
                    if (f is ARBackgroundRendererFeature)
                    {
                        data.SetRenderer(i);
                        return;
                    }
                }
            }
            Debug.LogWarning("[AR] Không tìm thấy Universal Renderer có AR Background Renderer Feature — " +
                             "chạy menu AirDraw/Configure AR (ảnh camera sẽ không hiện).");
        }

        /// <summary>Mẫu mặt phẳng: lưới bán trong suốt màu xanh (ARPlaneMeshVisualizer) — đặt dưới một GameObject tắt.</summary>
        GameObject MakePlaneTemplate()
        {
            _planeTemplateHolder = new GameObject("PlaneTemplateHolder");
            _planeTemplateHolder.transform.SetParent(transform, false);
            _planeTemplateHolder.SetActive(false);
            var go = new GameObject("ARPlane");
            go.transform.SetParent(_planeTemplateHolder.transform, false);
            go.AddComponent<ARPlane>();
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(RenderUtilShader()) { color = new Color(0.3f, 0.85f, 1f, 0.25f) };
            mr.sharedMaterial = mat;
            go.AddComponent<ARPlaneMeshVisualizer>();
            return go;
        }

        static Shader RenderUtilShader() =>
            Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

        // ------------------------------------------------------------------ chạm: đặt, kéo, chụm, xoay

        void Update()
        {
            if (!Active) return;
            int touches = InputCompat.TouchCount;
            if (touches >= 2)
            {
                HandleTwoFingers();
                return;
            }
            _lastPinch = -1f;
            Vector2 p = InputCompat.PointerPosition;
            if (UIHitTest.IsBlocked(p)) return;
            if (InputCompat.PointerDown)
            {
                var hit = PickPlaced(p);
                if (hit != null) _selected = hit;
                else if (RaycastPlane(p, out Pose pose)) Place(pose);
            }
            else if (InputCompat.PointerHeld && _selected != null && RaycastPlane(p, out Pose drag))
            {
                _selected.position = drag.position;
            }
        }

        bool RaycastPlane(Vector2 screen, out Pose pose)
        {
            pose = default;
            if (_raycast == null || !_raycast.Raycast(screen, _hits, TrackableType.PlaneWithinPolygon)) return false;
            pose = _hits[0].pose;
            return true;
        }

        /// <summary>Chọn bức vẽ gần điểm chạm nhất trên màn hình (trong bán kính 120 px).</summary>
        Transform PickPlaced(Vector2 screen)
        {
            Transform best = null;
            float bestD = 120f * Mathf.Max(1f, Screen.dpi / 320f);
            foreach (var t in _placed)
            {
                Vector3 sp = _arCam.WorldToScreenPoint(t.position + Vector3.up * DrawingHeight * 0.5f * t.localScale.y);
                if (sp.z < 0) continue;
                float d = Vector2.Distance(screen, sp);
                if (d < bestD) { bestD = d; best = t; }
            }
            return best;
        }

        void HandleTwoFingers()
        {
            if (_selected == null) return;
            var a = InputCompat.TouchPosition(0);
            var b = InputCompat.TouchPosition(1);
            float dist = Vector2.Distance(a, b);
            float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            if (_lastPinch > 0f)
            {
                float s = Mathf.Clamp(_selected.localScale.x * dist / _lastPinch, 0.3f, 4f);
                _selected.localScale = Vector3.one * s;
                _selected.Rotate(0f, -Mathf.DeltaAngle(_lastTwist, angle), 0f, Space.World);
            }
            _lastPinch = dist;
            _lastTwist = angle;
        }

        /// <summary>Đặt bức vẽ (ống 3D cao 0.3 m) đứng trên mặt phẳng, quay mặt về phía camera.</summary>
        void Place(Pose pose)
        {
            var root = new GameObject("Exhibit").transform;
            root.SetParent(_rig.transform, true);
            root.position = pose.position;
            Vector3 toCam = _arCam.transform.position - pose.position;
            toCam.y = 0f;
            if (toCam.sqrMagnitude > 1e-4f) root.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
            var mesh = DrawingExtruder.BuildMesh(DuelJson.ToPoints(_item.strokes), true, DrawingHeight, 0.006f);
            var drawing = Mesh3D.Create("Drawing", mesh, root);
            drawing.transform.localPosition = new Vector3(0f, DrawingHeight * 0.5f + 0.03f, 0f);
            var stand = Mesh3D.Create("Stand", Mesh3D.Primitive(PrimitiveType.Cylinder, new Color(1f, 0.85f, 0.35f)), root);
            stand.transform.localScale = new Vector3(0.12f, 0.012f, 0.12f);
            stand.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            _placed.Add(root);
            _selected = root;
            AddAiLabel(root);
            SetHint();
        }

        /// <summary>CNN nhận dạng bức vẽ vừa đặt → nhãn nổi phía trên bức vẽ (top-1 + xác suất). Model chưa sẵn sàng thì bỏ qua.</summary>
        void AddAiLabel(Transform target)
        {
            var clf = DrawingClassifier.Instance;
            if (clf == null || !clf.IsReady || _item == null || _item.strokes.Count == 0) return;
            float[] probs;
            try { probs = clf.ClassifyBlocking(StrokeSpace.NetToImage(DuelJson.ToPoints(_item.strokes))); }
            catch (Exception e) { Debug.LogWarning("[AR] Không nhận dạng được bức vẽ: " + e.Message); return; }
            var top = DrawingClassifier.TopK(probs, 1);
            if (top.Length == 0) return;
            // Viên trắng chữ mực (đọc rõ trên mọi hình camera)
            var panel = UIFactory.CreateImage(_ui, "AiLabel", Color.white, KidArt.Get("PillOutlined"));
            panel.type = UnityEngine.UI.Image.Type.Sliced;
            panel.raycastTarget = false;
            var rt = panel.rectTransform;
            rt.sizeDelta = new Vector2(560f, 92f);
            var text = UIFactory.CreateText(rt, "Text", $"AI nhận ra: {top[0].Vi} {top[0].Prob * 100f:0}%", 38,
                KidPalette.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Stretch(text.rectTransform);
            text.raycastTarget = false;
            _aiLabels.Add((target, rt));
            _toast?.Invoke($"AI đoán bức này là \"{top[0].Vi}\" ({top[0].Prob * 100f:0}%)", 2f);
        }

        /// <summary>Nhãn AI bám theo bức vẽ: chiếu điểm phía trên bức vẽ ra màn hình; ra sau camera thì ẩn.</summary>
        void LateUpdate()
        {
            if (!Active || _arCam == null) return;
            for (int i = _aiLabels.Count - 1; i >= 0; i--)
            {
                var (target, label) = _aiLabels[i];
                if (target == null || label == null) { if (label != null) Destroy(label.gameObject); _aiLabels.RemoveAt(i); continue; }
                Vector3 top = target.position + Vector3.up * (DrawingHeight + 0.06f) * target.localScale.y;
                Vector3 sp = _arCam.WorldToScreenPoint(top);
                bool visible = sp.z > 0f;
                if (label.gameObject.activeSelf != visible) label.gameObject.SetActive(visible);
                if (visible) UIFactory.SetScreenPosition(label, sp);
            }
        }

        void ClearPlaced()
        {
            foreach (var t in _placed) if (t != null) Destroy(t.gameObject);
            _placed.Clear();
            foreach (var (_, label) in _aiLabels) if (label != null) Destroy(label.gameObject);
            _aiLabels.Clear();
            _selected = null;
            if (Active) SetHint();
        }

        void NextDrawing()
        {
            var items = CollectionStore.Items;
            if (items.Count == 0) return;
            _itemIndex = (_itemIndex + 1) % items.Count;
            _item = items[_itemIndex];
            SetHint();
        }

        void SetHint()
        {
            string name = _item != null ? _item.title : "";
            _hint.text = _placed.Count == 0
                ? $"Quét chậm sàn nhà / mặt bàn, rồi CHẠM để đặt \"{name}\""
                : $"Kéo để di chuyển · 2 ngón: chụm để phóng to, xoay để quay · Đang đặt: \"{name}\"";
        }

        // ------------------------------------------------------------------ chụp ảnh

        IEnumerator Capture()
        {
            var hidden = new List<Canvas>();
            if (_hideOnCapture != null)
                foreach (var c in _hideOnCapture) if (c != null && c.enabled) { c.enabled = false; hidden.Add(c); }
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            foreach (var c in hidden) c.enabled = true;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "AR");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, $"ar_{DateTime.Now:yyyyMMdd_HHmmss}.png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                _toast?.Invoke("Đã chụp ảnh AR: " + Path.GetFileName(path), 3f);
            }
            catch (Exception e)
            {
                _toast?.Invoke("Không lưu được ảnh: " + e.Message, 3f);
            }
            finally
            {
                Destroy(tex);
            }
        }
    }
}
#endif
