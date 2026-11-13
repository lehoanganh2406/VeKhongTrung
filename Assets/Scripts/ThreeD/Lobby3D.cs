using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.UI;

namespace VeCuChiTay.ThreeD
{
    /// <summary>
    /// Sảnh chờ Thách đấu 3D: hai bệ đứng, nhân vật của bé (trái) và đối thủ (phải), camera xoay nhẹ.
    /// - Sảnh: bé đứng chờ, bệ phải trống (dấu "?" xoay).
    /// - Đang tìm: nhân vật ngó nghiêng.
    /// - Kết quả: người thắng NHẢY, người thua cúi đầu; ở giữa là CÚP = bức vẽ thắng dựng thành ống 3D xoay tròn.
    /// Tên hiển thị là chữ UI bám theo vị trí 3D (WorldToScreenPoint).
    /// </summary>
    public class Lobby3D : MonoBehaviour
    {
        Stage3D _stage;
        Transform _root;
        Character3D _me, _opp;
        GameObject _question, _trophy;
        Transform _trophySpin;
        Text _meLabel, _oppLabel;
        RectTransform _labels;

        static readonly Vector3 LeftSpot = new Vector3(-1.6f, 0.6f, 0f), RightSpot = new Vector3(1.6f, 0.6f, 0f);

        public void Init(Stage3D stage, Transform uiParent)
        {
            _stage = stage;
            _root = new GameObject("Lobby3D").transform;
            _root.SetParent(stage.Root, false);
            foreach (var x in new[] { -1.6f, 1.6f })
            {
                var ped = Mesh3D.Create("Pedestal", Mesh3D.Primitive(PrimitiveType.Cylinder, new Color(1f, 0.85f, 0.35f)), _root);
                ped.transform.localPosition = new Vector3(x, 0.3f, 0f);
                ped.transform.localScale = new Vector3(1.3f, 0.3f, 1.3f);
            }
            _me = Character3D.Create(_root, new Color(0.35f, 0.7f, 1f), "Me");
            _me.transform.localPosition = LeftSpot;
            _opp = Character3D.Create(_root, new Color(1f, 0.5f, 0.45f), "Opponent");
            _opp.transform.localPosition = RightSpot;
            _question = Mesh3D.Create("Question", DrawingExtruder.BuildMesh(QuestionMark(), true, 1.1f, 0.07f), _root);
            _question.transform.localPosition = RightSpot + new Vector3(0f, 1f, 0f);

            BuildLabels(uiParent);
            _root.gameObject.SetActive(false);
        }

        /// <summary>Tên hai người chơi bám vị trí 3D (trình sinh scene gọi để tạo prefab Lobby3DScreen).</summary>
        public void BuildLabels(Transform uiParent)
        {
            _labels = UIFactory.CreateRect(uiParent, "Lobby3DLabels");
            UIFactory.Stretch(_labels);
            _meLabel = Label("MeName");
            _oppLabel = Label("OppName");
            _labels.gameObject.SetActive(false);
        }

        Text Label(string n)
        {
            var t = UIFactory.CreateText(_labels, n, "", 40, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (UIFactory.IsNew(t)) t.rectTransform.sizeDelta = new Vector2(500, 60);
            UIFactory.AddShadow(t);
            return t;
        }

        static List<List<Vector2>> QuestionMark()
        {
            var s = new List<Vector2>();
            for (int i = 0; i <= 16; i++)
            {
                float a = Mathf.PI - i * Mathf.PI * 1.25f / 16f;
                s.Add(new Vector2(Mathf.Cos(a), -Mathf.Sin(a) - 1f) * 0.5f);
            }
            s.Add(new Vector2(0f, 0.15f));
            return new List<List<Vector2>> { s, new List<Vector2> { new Vector2(0f, 0.55f), new Vector2(0f, 0.6f) } };
        }

        public bool Visible => _root.gameObject.activeSelf;

        /// <summary>Sảnh: bé đứng chờ bên trái, bên phải là dấu hỏi.</summary>
        public void ShowLobby(string myName)
        {
            Enter();
            _me.SetMood(Character3D.Mood.Idle);
            _opp.gameObject.SetActive(false);
            _question.SetActive(true);
            SetTrophy(null);
            _meLabel.text = myName;
            _oppLabel.text = "?";
        }

        public void ShowSearching()
        {
            if (!Visible) Enter();
            _me.SetMood(Character3D.Mood.Searching);
        }

        /// <summary>winner: 0 = bé, 1 = đối thủ, -1 = hòa. trophyStrokes: nét (y xuống) của bức vẽ thắng.</summary>
        public void ShowResult(string myName, string oppName, int winner, List<List<Vector2>> trophyStrokes)
        {
            Enter();
            _question.SetActive(false);
            _opp.gameObject.SetActive(true);
            _meLabel.text = myName;
            _oppLabel.text = oppName;
            _me.SetMood(winner == 0 ? Character3D.Mood.Happy : winner == 1 ? Character3D.Mood.Sad : Character3D.Mood.Idle);
            _opp.SetMood(winner == 1 ? Character3D.Mood.Happy : winner == 0 ? Character3D.Mood.Sad : Character3D.Mood.Idle);
            SetTrophy(trophyStrokes);
        }

        /// <summary>Dịch cảnh sang phải: thẻ hồ sơ (bên trái màn hình) không che nhân vật của bé.</summary>
        public static readonly Vector3 SceneOffset = new Vector3(0.9f, 0f, 0f);

        void Enter()
        {
            _root.localPosition = SceneOffset;
            _stage.YawBias = -12f;
            _stage.Show();
            _root.gameObject.SetActive(true);
            _labels.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (!Visible) return;
            _root.gameObject.SetActive(false);
            _labels.gameObject.SetActive(false);
            _stage.Hide();
        }

        /// <summary>Cúp: bệ nhỏ + bức vẽ thắng dạng ống 3D, xoay tròn.</summary>
        void SetTrophy(List<List<Vector2>> strokes)
        {
            if (_trophy != null) Destroy(_trophy);
            _trophy = null;
            if (strokes == null || strokes.Count == 0) return;
            _trophy = new GameObject("Trophy");
            _trophy.transform.SetParent(_root, false);
            _trophy.transform.localPosition = new Vector3(0f, 0f, 0.6f);
            var baseGo = Mesh3D.Create("Base", Mesh3D.Primitive(PrimitiveType.Cylinder, new Color(0.95f, 0.75f, 0.2f)), _trophy.transform);
            baseGo.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            baseGo.transform.localScale = new Vector3(0.7f, 0.2f, 0.7f);
            _trophySpin = new GameObject("Spin").transform;
            _trophySpin.SetParent(_trophy.transform, false);
            _trophySpin.localPosition = new Vector3(0f, 1.15f, 0f);
            var drawing = Mesh3D.Create("Drawing", DrawingExtruder.BuildMesh(strokes, true, 1.4f, 0.045f), _trophySpin);
            drawing.transform.localPosition = Vector3.zero;
        }

        void LateUpdate()
        {
            if (!Visible) return;
            if (_trophySpin != null) _trophySpin.localRotation = Quaternion.Euler(0f, Time.time * 60f, 0f);
            if (_question.activeSelf) _question.transform.localRotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
            Place(_meLabel, LeftSpot + new Vector3(0f, 2.5f, 0f));
            Place(_oppLabel, RightSpot + new Vector3(0f, 2.5f, 0f));
        }

        void Place(Text t, Vector3 local)
        {
            Vector3 sp = _stage.Cam.WorldToScreenPoint(_root.TransformPoint(local));
            t.enabled = sp.z > 0;
            // Không đè tiêu đề "THÁCH ĐẤU" (dải ~18% trên cùng)
            sp.y = Mathf.Min(sp.y, _stage.Cam.pixelHeight * 0.80f);
            UIFactory.SetScreenPosition(t.rectTransform, sp);
        }
    }
}
