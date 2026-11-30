using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Online;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Sảnh Thách đấu: thẻ bên trái (tên + Đổi tên, Tìm trận, Đấu với bot offline, Bảng xếp hạng, Lịch sử, trạng thái máy chủ);
    /// phần giữa/bên phải để trống cho sảnh 3D. Lớp "Đang tìm đối thủ…" với vòng đếm ngược 10 giây + nút Hủy.
    /// Bảng xếp hạng / Lịch sử hiện trong một bảng cuộn được.
    /// Kiểu trẻ em: thẻ trắng, nút viên kẹo có biểu tượng (tia chớp = Tìm trận); màn tìm bạn có RADAR quét (vệt xanh
    /// quay), các avatar con vật bay vòng quanh, vòng đếm 10 giây quanh radar.
    /// </summary>
    public class DuelLobbyUI : MonoBehaviour
    {
        [SerializeField] RectTransform _root, _card, _searching, _listPanel;
        [SerializeField] Text _name, _status, _searchText, _listTitle, _rank;
        [SerializeField] Image _ring;
        [SerializeField] RectTransform _sweep, _orbit;
        [SerializeField] DwellButton _findBtn;
        [SerializeField] ScrollArea _list;
        readonly List<GameObject> _rows = new List<GameObject>();
        /// <summary>Số giây hiển thị khi đã chờ `waited` giây: bắt đầu từ 1, tăng mãi.</summary>
        public static int SearchSeconds(float waited) => Mathf.FloorToInt(Mathf.Max(0f, waited)) + 1;

        public string SearchText => _searchText != null ? _searchText.text : "";

        public event Action FindClicked, OfflineClicked, BackClicked, CancelClicked;
        public Func<System.Threading.Tasks.Task<List<LeaderboardEntry>>> LoadLeaderboard;
        public Func<System.Threading.Tasks.Task<List<HistoryEntry>>> LoadHistory;
        public RectTransform Card => _card;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "DuelLobby");
            UIFactory.Stretch(_root);
            float btn = Mathf.Max(112f, UIMetrics.MinTouch);
            var back = KidUI.RoundButton(_root, "BackButton", "home", KidPalette.Blue, btn, () => BackClicked?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 1f), new Vector2(24, -20), Vector2.one * btn);
            var title = KidUI.Title(_root, "TitleText", "Thách đấu", 76);
            UIFactory.TopStretch(title.rectTransform, -24, 110, btn + 60f);
            var card = UIFactory.CreateRoundedPanel(_root, "ProfileCard", UITheme.PanelColor);
            _card = card.rectTransform;
            // Thẻ bám mép TRÁI, cao theo màn hình (dưới tiêu đề → mép dưới); nội dung xếp bằng VerticalLayoutGroup
            UIFactory.Layout(_card, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(30f, -70f), new Vector2(640f, -200f));
            UIHitTest.Register(_card);
            var col = UIFactory.GetOrAdd<VerticalLayoutGroup>(_card.gameObject);
            if (UIFactory.IsNew(_card))
            {
                col.padding = new RectOffset(30, 30, 30, 30);
                col.spacing = 16f;
                col.childAlignment = TextAnchor.UpperCenter;
                col.childControlWidth = col.childControlHeight = true;
                col.childForceExpandWidth = true;
                col.childForceExpandHeight = false;
            }
            var y = -30f;
            var lbl = UIFactory.CreateText(_card, "NameCaptionText", "Tên của bé:", 30, UITheme.TextDim, TextAnchor.MiddleLeft);
            Row(lbl.rectTransform, ref y, 40);
            _name = UIFactory.CreateText(_card, "PlayerNameText", "", 52, UITheme.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            Row(_name.rectTransform, ref y, 70);
            // Điểm hạng hiện có (bảng xếp hạng) + thắng / số trận — từ hồ sơ tài khoản
            _rank = UIFactory.CreateText(_card, "RankText", "", 36, KidPalette.Orange, TextAnchor.MiddleLeft, FontStyle.Bold);
            Row(_rank.rectTransform, ref y, 52);
            var rename = KidUI.RoundButton(_card, "RenameButton", "pencil", KidPalette.Yellow, 88, BeginRename);
            UIFactory.Place(rename.Rect, new Vector2(1f, 1f), new Vector2(-30, -40), new Vector2(88, 88));
            UIFactory.GetOrAdd<LayoutElement>(rename.gameObject).ignoreLayout = true;   // nút góc, không xếp theo cột
            y -= 10;
            _findBtn = Button("FindMatchButton", "bolt", "Tìm trận", UITheme.Primary, ref y, btn + 24, () => FindClicked?.Invoke(), 48);
            Button("OfflineBotButton", "ai", "Đấu với bot", KidPalette.Purple, ref y, btn, () => OfflineClicked?.Invoke(), 36);
            Button("LeaderboardButton", "trophy", "Xếp hạng", KidPalette.Blue, ref y, btn, () => ShowList(true), 36);
            Button("HistoryButton", "list", "Lịch sử", KidPalette.Green, ref y, btn, () => ShowList(false), 36);
            _status = UIFactory.CreateText(_card, "ServerStatusText", "", 24, UITheme.TextDim, TextAnchor.UpperLeft);
            Row(_status.rectTransform, ref y, 90);
            UIFactory.Element(_status, -1, -1, -1, 1);   // chiếm phần cao còn lại

            BuildSearching();
            BuildList();
            Hide();
        }

        /// <summary>Một dòng trong thẻ (VerticalLayoutGroup xếp; LayoutElement giữ chiều cao mong muốn).</summary>
        void Row(RectTransform rt, ref float y, float h)
        {
            y -= h + 16;
            UIFactory.Element(rt, -1, h);
        }

        DwellButton Button(string name, string icon, string label, Color color, ref float y, float h, Action onClick, int font)
        {
            var b = KidUI.PillButton(_card, name, icon, label, color, new Vector2(560, h), onClick, font);
            Row(b.Rect, ref y, h);
            return b;
        }

        void BuildSearching()
        {
            var dim = UIFactory.CreatePanel(_root, "Searching", new Color(KidPalette.Ink.r, KidPalette.Ink.g, KidPalette.Ink.b, 0.45f));
            UIFactory.Untheme(dim);
            _searching = dim.rectTransform;
            UIFactory.MarkSection(dim, "SearchingOverlay");
            UIFactory.Stretch(_searching);
            UIHitTest.Register(_searching);
            var card = UIFactory.CreateRoundedPanel(_searching, "Card", UITheme.PanelColor);
            UIFactory.Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 900));
            // Radar: vòng tròn + vệt quét xoay + avatar con vật bay vòng quanh
            var radar = UIFactory.CreateImage(_searching, "Radar", Color.white, KidArt.Get("RadarRings"));
            if (UIFactory.IsNew(radar)) { radar.preserveAspect = true; UIFactory.Untheme(radar); }
            UIFactory.Place(radar.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(400, 400));
            var sweep = UIFactory.CreateImage(radar.transform, "Sweep", Color.white, KidArt.Get("RadarSweep"));
            if (UIFactory.IsNew(sweep)) { sweep.preserveAspect = true; UIFactory.Untheme(sweep); }
            UIFactory.Stretch(sweep.rectTransform);
            _sweep = sweep.rectTransform;
            _orbit = UIFactory.CreateRect(radar.transform, "Orbit");
            UIFactory.Stretch(_orbit);
            string[] animals = { "cat", "rabbit", "bird", "turtle" };
            for (int i = 0; i < animals.Length; i++)
            {
                var a = UIFactory.CreateImage(_orbit, "Avatar_" + animals[i], KidPalette.Bright[i % 6], KidArt.Get("CandyCircle"));
                if (UIFactory.IsNew(a)) a.preserveAspect = true;
                float ang = i * Mathf.PI * 0.5f + 0.4f;
                UIFactory.Place(a.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 175f, new Vector2(104, 104));
                var face = UIFactory.CreateImage(a.transform, "Face", Color.white, AvatarArt.Get(animals[i]));
                if (UIFactory.IsNew(face)) { face.preserveAspect = true; UIFactory.Untheme(face); }
                UIFactory.Stretch(face.rectTransform, new Vector2(10, 14), new Vector2(-10, -6));
            }
            var bg = UIFactory.CreateImage(_searching, "CountdownRingBg", Color.white, KidArt.Get("RingTrack"));
            UIFactory.Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(470, 470));
            _ring = UIFactory.CreateImage(_searching, "CountdownRing", KidPalette.Green, KidArt.Get("RingFill"));
            UIFactory.Place(_ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(470, 470));
            UIFactory.Untheme(_ring);
            // Kiểu vòng tiến trình (logic) → luôn đặt
            _ring.type = Image.Type.Filled;
            _ring.fillMethod = Image.FillMethod.Radial360;
            _ring.fillOrigin = (int)Image.Origin360.Top;
            _searchText = KidUI.Title(_searching, "SearchingText", "", 46);
            UIFactory.Layout(_searchText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -190), new Vector2(760, 110));
            float btn = Mathf.Max(112f, UIMetrics.MinTouch);
            var cancel = KidUI.PillButton(_searching, "CancelButton", "close", "Hủy", KidPalette.TryAgain, new Vector2(320, btn), () => CancelClicked?.Invoke(), 40);
            UIFactory.Place(cancel.Rect, new Vector2(0.5f, 0.5f), new Vector2(0, -330), new Vector2(320, btn));
        }

        void BuildList()
        {
            var bg = UIFactory.CreateRoundedPanel(_root, "ListPanel", UITheme.PanelColor);
            _listPanel = bg.rectTransform;
            UIFactory.MarkSection(bg, "ListPanel");
            // Bám mép PHẢI, cao theo màn hình; rộng tối đa 900 (màn 1920 còn chừa chỗ cho thẻ bên trái)
            UIFactory.Layout(_listPanel, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-30f, -70f), new Vector2(900f, -200f));
            UIHitTest.Register(_listPanel);
            _listTitle = KidUI.Title(_listPanel, "ListTitleText", "", 48);
            UIFactory.TopStretch(_listTitle.rectTransform, -22, 70, 110f);
            var close = KidUI.RoundButton(_listPanel, "CloseButton", "close", KidPalette.TryAgain, 96, () => _listPanel.gameObject.SetActive(false));
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-20, -16), new Vector2(96, 96));
            _list = ScrollArea.Create(_listPanel, "ListScroll");
            UIFactory.Stretch(_list.Viewport, new Vector2(40, 40), new Vector2(-40, -120));
            _list.ConfigureList(8f, new RectOffset(4, 4, 4, 4));
            _listPanel.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ API

        public void Show(string status, bool online)
        {
            if (!_root.gameObject.activeSelf) UITween.SlideFadeIn(_card, new Vector2(-140f, 0f));
            _root.gameObject.SetActive(true);
            _searching.gameObject.SetActive(false);
            _name.text = GameSettings.Current.playerName;
            SetStatus(status);
            _findBtn.SetLabel(online ? "Tìm trận" : "Tìm trận (offline)");
        }

        public void Hide()
        {
            _root.gameObject.SetActive(false);
        }

        /// <summary>Dòng điểm hạng: "Điểm hạng: 125 · Thắng 4/10 trận" (null = chưa có hồ sơ máy chủ).</summary>
        public void SetRank(Account.PlayerProfile p)
        {
            if (_rank == null) return;
            if (p == null) { _rank.text = "Điểm hạng: 0"; return; }
            var st = p.stats ?? new Account.ProfileStats();
            _rank.text = $"Điểm hạng: {p.rankPoints}" + (st.played > 0 ? $"   ·   Thắng {st.won}/{st.played} trận" : "");
        }

        public string RankText => _rank != null ? _rank.text : "";

        public void SetStatus(string s) => _status.text = "Máy chủ: " + s;

        /// <summary>Lớp phủ "Đang tìm bạn…": đồng hồ ĐẾM LÊN từ 1 giây (không có mốc kết thúc trên màn hình).</summary>
        public void ShowSearching()
        {
            _root.gameObject.SetActive(true);
            _listPanel.gameObject.SetActive(false);
            _searching.gameObject.SetActive(true);
            _searching.SetAsLastSibling();
            SetSearchProgress(0f);
        }

        public void SetSearchProgress(float waited)
        {
            // Vòng tiến trình: một cung 1/3 quay tròn liên tục (không báo còn bao lâu)
            _ring.fillAmount = 0.33f;
            _ring.rectTransform.localEulerAngles = new Vector3(0f, 0f, -waited * 220f);
            _searchText.text = $"Đang tìm bạn… {SearchSeconds(waited)}s";
        }

        /// <summary>Nút đổi tên mở màn Hồ sơ (tên do máy chủ kiểm tra: độ dài, từ ngữ, không trùng).</summary>
        public event Action ProfileClicked;

        void BeginRename() => ProfileClicked?.Invoke();

        async void ShowList(bool leaderboard)
        {
            _listPanel.gameObject.SetActive(true);
            _listTitle.text = leaderboard ? "Bảng xếp hạng" : "Lịch sử trận";
            UITween.PopIn(_listPanel, 0f, UITween.Fast);
            SetRows(new List<string> { "Đang tải…" }, -1);
            try
            {
                if (leaderboard)
                {
                    var items = LoadLeaderboard != null ? await LoadLeaderboard() : null;
                    var lines = new List<string>();
                    int me = -1;
                    if (items != null)
                        for (int i = 0; i < items.Count; i++)
                        {
                            lines.Add($"#{items[i].Rank}   {items[i].Name}   —   {items[i].Score} điểm");
                            if (items[i].IsMe) me = i;
                        }
                    SetRows(lines.Count > 0 ? lines : new List<string> { "Chưa có dữ liệu (cần kết nối máy chủ)" }, me);
                }
                else
                {
                    var items = LoadHistory != null ? await LoadHistory() : null;
                    var lines = new List<string>();
                    if (items != null)
                        foreach (var h in items)
                        {
                            // Với trẻ: không dùng chữ "Thua"
                            string res = h.Result == "win" ? "<color=#1F8A4C>Thắng</color>" : h.Result == "lose" ? "<color=#C2410C>Cố lên</color>" : "Hòa";
                            lines.Add($"{h.Time:dd/MM HH:mm}  {res}  vẽ {h.Prompt}  vs {h.Opponent}{(h.OpponentIsBot ? " (bot)" : "")}  ({(h.Delta >= 0 ? "+" : "")}{h.Delta} = {h.RankAfter} điểm)");
                        }
                    SetRows(lines.Count > 0 ? lines : new List<string> { "Chưa có trận nào (cần kết nối máy chủ)" }, -1);
                }
            }
            catch (Exception e)
            {
                SetRows(new List<string> { "Không tải được: " + e.Message }, -1);
            }
        }

        /// <summary>Bố cục một dòng danh sách (prefab khuôn ListRow).</summary>
        public static GameObject BuildRowTemplate(Transform parent)
        {
            var bg = UIFactory.CreateImage(parent, "ListRow", RowColor, KidArt.Get("Pill"));
            bg.type = Image.Type.Sliced;
            var tg = bg.GetComponent<ThemedGraphic>();
            if (tg != null) tg.color = ThemeColor.None;
            ((RectTransform)bg.transform).sizeDelta = new Vector2(800, 70);
            bg.gameObject.AddComponent<LayoutElement>().preferredHeight = 70f;
            var t = UIFactory.CreateText(bg.transform, "RowText", "Dòng", 30, UITheme.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.Stretch(t.rectTransform, new Vector2(24, 0), new Vector2(-16, 0));
            return bg.gameObject;
        }

        static readonly Color RowColor = new Color(0.91f, 0.94f, 0.97f);

        /// <summary>Radar quay + avatar bay vòng khi đang tìm (giảm chuyển động → đứng yên).</summary>
        void Update()
        {
            if (_searching == null || !_searching.gameObject.activeInHierarchy || UITween.ReduceMotion) return;
            if (_sweep != null) _sweep.Rotate(0f, 0f, -140f * Time.unscaledDeltaTime);
            if (_orbit != null)
            {
                _orbit.Rotate(0f, 0f, 25f * Time.unscaledDeltaTime);
                foreach (Transform a in _orbit) a.localRotation = Quaternion.Inverse(_orbit.localRotation);   // mặt luôn thẳng
            }
        }

        void SetRows(List<string> lines, int highlight)
        {
            foreach (var r in _rows) { r.transform.SetParent(null, false); Destroy(r); }
            _rows.Clear();
            for (int i = 0; i < lines.Count; i++)
            {
                var row = UIFactory.FromTemplate(UITemplateLibrary.ListRow, _list.Content, "ListRow_" + i, BuildRowTemplate);
                var bg = row.GetComponent<Image>();
                if (bg != null) bg.color = i == highlight ? KidPalette.Lighter(KidPalette.Green, 0.45f) : RowColor;
                var t = row.transform.Find("RowText")?.GetComponent<Text>();
                if (t != null) t.text = lines[i];
                UIFactory.GetOrAdd<LayoutElement>(row).preferredHeight = 64f;
                _rows.Add(row);
            }
            _list.Rebuild();
            _list.ScrollToTop();
        }
    }
}
