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
    /// </summary>
    public class DuelLobbyUI : MonoBehaviour
    {
        [SerializeField] RectTransform _root, _card, _searching, _listPanel;
        [SerializeField] Text _name, _status, _searchText, _listTitle;
        [SerializeField] Image _ring;
        [SerializeField] DwellButton _findBtn;
        [SerializeField] TextEntry _entry;
        [SerializeField] ScrollArea _list;
        readonly List<GameObject> _rows = new List<GameObject>();
        float _searchTotal;

        public event Action FindClicked, OfflineClicked, BackClicked, CancelClicked;
        public Func<System.Threading.Tasks.Task<List<LeaderboardEntry>>> LoadLeaderboard;
        public Func<System.Threading.Tasks.Task<List<HistoryEntry>>> LoadHistory;
        public RectTransform Card => _card;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "DuelLobby");
            UIFactory.Stretch(_root);
            _entry = UIFactory.GetOrAdd<TextEntry>(_root.gameObject);
            float btn = Mathf.Max(96f, UIMetrics.MinTouch);

            var back = UIFactory.CreateIconButton(_root, "BackButton", "home", "", Vector2.one * btn, () => BackClicked?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 1f), new Vector2(20, -20), back.Rect.sizeDelta);
            var title = UIFactory.CreateText(_root, "TitleText", "THÁCH ĐẤU", 72, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(1000, 100));
            UIFactory.AddShadow(title);

            var card = UIFactory.CreateRoundedPanel(_root, "ProfileCard", UITheme.PanelColor);
            _card = card.rectTransform;
            float w = 640f;
            UIFactory.Place(_card, new Vector2(0f, 0.5f), new Vector2(30, -40), new Vector2(w, 820));
            UIHitTest.Register(_card);
            var y = -30f;
            var lbl = UIFactory.CreateText(_card, "NameCaptionText", "Tên của bé:", 30, UITheme.TextDim, TextAnchor.MiddleLeft);
            Row(lbl.rectTransform, ref y, 40);
            _name = UIFactory.CreateText(_card, "PlayerNameText", "", 48, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Row(_name.rectTransform, ref y, 70);
            var rename = UIFactory.CreateIconButton(_card, "RenameButton", "teach", "", Vector2.one * 80, BeginRename);
            UIFactory.Place(rename.Rect, new Vector2(1f, 1f), new Vector2(-24, -60), new Vector2(80, 80));
            y -= 10;
            _findBtn = Button("FindMatchButton", "Tìm trận", UITheme.Bright[3], ref y, btn + 20, () => FindClicked?.Invoke(), 46);
            Button("OfflineBotButton", "Đấu với bot (offline)", UITheme.Bright[5], ref y, btn, () => OfflineClicked?.Invoke(), 32);
            Button("LeaderboardButton", "Bảng xếp hạng", UITheme.Bright[1], ref y, btn, () => ShowList(true), 32);
            Button("HistoryButton", "Lịch sử trận", UITheme.Bright[4], ref y, btn, () => ShowList(false), 32);
            _status = UIFactory.CreateText(_card, "ServerStatusText", "", 24, UITheme.TextDim, TextAnchor.UpperLeft);
            Row(_status.rectTransform, ref y, 90);

            BuildSearching();
            BuildList();
            Hide();
        }

        void Row(RectTransform rt, ref float y, float h)
        {
            if (!UIFactory.IsNew(rt)) { y -= h + 16; return; }   // có sẵn trong scene → giữ bố cục đã chỉnh
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(30, 0);
            rt.offsetMax = new Vector2(-30, 0);
            rt.anchoredPosition = new Vector2(0, y);
            rt.sizeDelta = new Vector2(-60, h);
            y -= h + 16;
        }

        DwellButton Button(string name, string label, Color color, ref float y, float h, Action onClick, int font)
        {
            var b = UIFactory.CreateButton(_card, name, label, new Vector2(100, h), onClick, font);
            if (UIFactory.IsNew(b)) b.NormalColor = color;
            Row(b.Rect, ref y, h);
            return b;
        }

        void BuildSearching()
        {
            var dim = UIFactory.CreatePanel(_root, "Searching", new Color(0f, 0f, 0f, 0.65f));
            _searching = dim.rectTransform;
            UIFactory.MarkSection(dim, "SearchingOverlay");
            UIFactory.Stretch(_searching);
            UIHitTest.Register(_searching);
            var bg = UIFactory.CreateImage(_searching, "CountdownRingBg", new Color(1, 1, 1, 0.15f), RenderUtil.Ring);
            UIFactory.Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(260, 260));
            _ring = UIFactory.CreateImage(_searching, "CountdownRing", UITheme.Bright[3], RenderUtil.Ring);
            UIFactory.Place(_ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(260, 260));
            // Kiểu vòng tiến trình (logic) → luôn đặt
            _ring.type = Image.Type.Filled;
            _ring.fillMethod = Image.FillMethod.Radial360;
            _ring.fillOrigin = (int)Image.Origin360.Top;
            _searchText = UIFactory.CreateText(_searching, "SearchingText", "", 44, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(_searchText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -120), new Vector2(1400, 120));
            float btn = Mathf.Max(96f, UIMetrics.MinTouch);
            var cancel = UIFactory.CreateButton(_searching, "CancelButton", "Hủy", new Vector2(320, btn), () => CancelClicked?.Invoke(), 40);
            if (UIFactory.IsNew(cancel)) cancel.NormalColor = UITheme.Bright[0];
            UIFactory.Place(cancel.Rect, new Vector2(0.5f, 0.5f), new Vector2(0, -260), new Vector2(320, btn));
        }

        void BuildList()
        {
            var bg = UIFactory.CreateRoundedPanel(_root, "ListPanel", new Color(0.1f, 0.13f, 0.24f, 0.97f));
            _listPanel = bg.rectTransform;
            UIFactory.MarkSection(bg, "ListPanel");
            UIFactory.Place(_listPanel, new Vector2(1f, 0.5f), new Vector2(-30, -40), new Vector2(900, 820));
            UIHitTest.Register(_listPanel);
            _listTitle = UIFactory.CreateText(_listPanel, "ListTitleText", "", 40, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(_listTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(800, 60));
            var close = UIFactory.CreateIconButton(_listPanel, "CloseButton", "close", "", Vector2.one * 72, () => _listPanel.gameObject.SetActive(false));
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-12, -12), close.Rect.sizeDelta);
            _list = ScrollArea.Create(_listPanel, "ListScroll");
            UIFactory.Stretch(_list.Viewport, new Vector2(20, 20), new Vector2(-20, -96));
            _listPanel.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ API

        public void Show(string status, bool online)
        {
            _root.gameObject.SetActive(true);
            _searching.gameObject.SetActive(false);
            _name.text = GameSettings.Current.playerName;
            SetStatus(status);
            _findBtn.SetLabel(online ? "Tìm trận" : "Tìm trận (offline)");
        }

        public void Hide()
        {
            if (_entry != null && _entry.Active) _entry.Commit();
            _root.gameObject.SetActive(false);
        }

        public void SetStatus(string s) => _status.text = "Máy chủ: " + s;

        public void ShowSearching(float total)
        {
            _root.gameObject.SetActive(true);
            _listPanel.gameObject.SetActive(false);
            _searching.gameObject.SetActive(true);
            _searching.SetAsLastSibling();
            _searchTotal = total;
            SetSearchProgress(0f);
        }

        public void SetSearchProgress(float waited)
        {
            _ring.fillAmount = 1f - Mathf.Clamp01(waited / Mathf.Max(0.01f, _searchTotal));
            int left = Mathf.CeilToInt(Mathf.Max(0f, _searchTotal - waited));
            _searchText.text = left > 0 ? $"Đang tìm đối thủ… {left}s" : "Chưa có ai — ghép với bạn BOT AI!";
        }

        void BeginRename()
        {
            _entry.Begin(_name, GameSettings.Current.playerName, 20, v =>
            {
                if (string.IsNullOrWhiteSpace(v)) v = NameGenerator.Random();
                _name.text = v;
                GameSettings.Current.playerName = v;
                GameSettings.Current.Save();
            });
        }

        async void ShowList(bool leaderboard)
        {
            _listPanel.gameObject.SetActive(true);
            _listTitle.text = leaderboard ? "BẢNG XẾP HẠNG" : "LỊCH SỬ TRẬN";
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
                            string res = h.Result == "win" ? "<color=#7CF08A>THẮNG</color>" : h.Result == "lose" ? "<color=#FF7A6A>THUA</color>" : "HÒA";
                            lines.Add($"{h.Time:dd/MM HH:mm}  {res}  vẽ {h.Prompt}  vs {h.Opponent}{(h.OpponentIsBot ? " (bot)" : "")}  ({(h.Delta >= 0 ? "+" : "")}{h.Delta} → {h.RankAfter})");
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
            var bg = UIFactory.CreateRoundedPanel(parent, "ListRow", new Color(1, 1, 1, 0.06f));
            var tg = bg.GetComponent<ThemedGraphic>();
            if (tg != null) tg.color = ThemeColor.None;
            ((RectTransform)bg.transform).sizeDelta = new Vector2(800, 64);
            var t = UIFactory.CreateText(bg.transform, "RowText", "Dòng", 28, Color.white, TextAnchor.MiddleLeft);
            UIFactory.Stretch(t.rectTransform, new Vector2(16, 0), Vector2.zero);
            return bg.gameObject;
        }

        void SetRows(List<string> lines, int highlight)
        {
            foreach (var r in _rows) Destroy(r);
            _rows.Clear();
            var rts = new List<RectTransform>();
            for (int i = 0; i < lines.Count; i++)
            {
                var row = UIFactory.FromTemplate(UITemplateLibrary.ListRow, _list.Content, "ListRow_" + i, BuildRowTemplate);
                var bg = row.GetComponent<Image>();
                if (bg != null) bg.color = i == highlight ? UITheme.ButtonSelected : new Color(1, 1, 1, 0.06f);
                var t = row.transform.Find("RowText")?.GetComponent<Text>();
                if (t != null) t.text = lines[i];
                _rows.Add(row);
                rts.Add((RectTransform)row.transform);
            }
            float w = Mathf.Max(100f, _list.Viewport.rect.width - 10f);
            _list.LayoutGrid(rts, new Vector2(w, 64f), 8f);
            _list.ScrollToTop();
        }
    }
}
