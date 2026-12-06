using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Audio;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;
using VeCuChiTay.Recognition;
using VeCuChiTay.Shapes;
using VeCuChiTay.UI;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Chế độ Tự do:
    /// - Nối thanh công cụ với DrawingManager; xòe tay giữ 1s = xóa hết.
    /// - GOM NHÓM NÉT: các nét vẽ liên tiếp kể từ lần nắn/xóa gần nhất, cách nhau không quá
    ///   GameConfig.StrokeGroupTimeout giây — hoặc tới StrokeGroupMaxTimeout giây nếu nét mới bắt đầu gần nhóm —
    ///   thuộc cùng một nhóm (một chữ có thể nhiều nét: A, E, đ, ô...).
    /// - Đang vẽ mà giữ yên (HoldDetector) → cắt phần rung, nhận dạng CẢ NHÓM bằng RecognitionPipeline,
    ///   nắn thành nét chuẩn (đúng vị trí, kích thước khung bao) + nhãn "Chữ A" trong 1.5 giây.
    /// - Nhóm hết hạn (không vẽ thêm) cũng được nhận dạng (không nắn) để thống kê / bảng kiểm thử F1.
    /// - Chế độ Dạy mẫu: tắt nắn hình, giữ nguyên các nét để lưu làm mẫu.
    /// - HAI TAY (nút "2 tay", GameSettings.twoHands): camera thấy hai bàn tay → mỗi tay vẽ một nét cùng lúc
    ///   (DrawingManager.MultiHand). Giữ yên để nắn áp dụng cho nét bắt đầu gần nhất; nét của tay kia đang vẽ dở
    ///   không bị nắn theo mà chuyển sang nhóm sau.
    /// - CỤC TẨY: nút trong hộp bút bật/tắt DrawingManager.Eraser (chọn bút sáp / màu → tự tắt); vòng tròn đầu tẩy
    ///   bám con trỏ; cỡ đầu tẩy theo nút Độ dày (GameConfig.EraserRadii).
    /// - TÔ MÀU: nút thùng sơn bật DrawingManager.Filler + mở BẢNG MÀU TÔ riêng (FillColor, "Không màu" = xóa màu tô) rồi chạm
    ///   vào vùng được các nét bao quanh → vùng đó được tô kín. Chọn bút sáp / màu bút = quay về VẼ. Tô và tẩy loại trừ nhau.
    /// - ẢNH NỀN: DrawingBackground (mẫu vẽ bằng code hoặc ảnh từ máy qua NativeImagePicker), chỉ hiện ở Tự do.
    /// </summary>
    public class FreeDrawMode : MonoBehaviour
    {
        /// <summary>(kết quả, true nếu do giữ yên để nắn)</summary>
        public event Action<RecognitionResult, bool> GroupRecognized;
        /// <summary>Phát ra khi bấm Lưu ảnh (để thêm vào Bộ sưu tập 3D).</summary>
        public event Action<List<List<Vector2>>> DrawingSaved;

        DrawingManager _drawing;
        ToolbarUI _toolbar;
        ToastUI _toast, _shapeLabel;
        ShapeBeautifier _beautifier;
        Camera _cam;
        Action _onMenu;

        readonly HoldDetector _hold = new HoldDetector(GameConfig.HoldRadius, GameConfig.HoldDuration);
        readonly List<Stroke> _group = new List<Stroke>();
        float _lastStrokeEnd;
        bool _endingByHold;

        DrawingBackground _background;
        EraserCursor _eraserCursor;
        bool _eraserHinted, _fillHinted;

        float _palmTimer;
        bool _palmConsumed;   // đã xóa trong lần xòe tay này → chờ hạ tay

        public bool Active { get; private set; }
        /// <summary>Đang dạy mẫu: không nắn, không tự kết thúc nhóm.</summary>
        public bool TeachMode { get; set; }
        public DrawingManager Drawing => _drawing;
        public ToolbarUI Toolbar => _toolbar;
        public ToastUI Toast => _toast;
        int _selectHints;
        public IReadOnlyList<Stroke> CurrentGroup => _group;
        public DrawingBackground Background => _background;

        public void Init(DrawingManager drawing, ToolbarUI toolbar, ToastUI toast, ToastUI shapeLabel,
            ShapeBeautifier beautifier, Camera cam, Action onMenu)
        {
            _drawing = drawing;
            _toolbar = toolbar;
            _toast = toast;
            _shapeLabel = shapeLabel;
            _beautifier = beautifier;
            _cam = cam;
            _onMenu = onMenu;

            _toolbar.ColorSelected += i => SetColor(GameConfig.Palette[i]);
            _toolbar.CustomColorSelected += SetColor;   // bảng màu đầy đủ
            _toolbar.NoColorSelected += () =>
            {
                // "Không màu" (bảng màu tô) = xóa màu tô của vùng được chạm
                _drawing.FillErase = true;
                SetFill(true);
                _toolbar.SetFillSelected(true);
                _toast.ShowAtScreen("Không màu: chạm vào vùng đã tô để xóa màu vùng đó",
                    new Vector2(Screen.width * 0.58f, Screen.height * 0.86f), 2.4f);
            };
            _toolbar.FillColorSelected += c =>
            {
                _drawing.FillColor = c;
                _drawing.FillErase = false;
                SetFill(true);
                _toolbar.SetFillSelected(true);
            };
            // Bấm Tô màu: bật chế độ tô + mở bảng MÀU TÔ riêng (đang tô → bấm lại = mở/đóng bảng). Về vẽ: chọn bút sáp.
            // Nhãn dán: mở bảng → nạp hình + trạng thái khóa; chọn nhãn đã mở → chế độ dán (chạm lên giấy để dán)
            _toolbar.StickerPanelOpened += RefreshStickerPanel;
            _toolbar.StickerPicked += PickSticker;
            _toolbar.UserStickerPicked += PickUserSticker;
            _toolbar.StickerUploadRequested += UploadSticker;
            _drawing.Stamped += ok =>
            {
                if (ok) SoundFX.Instance?.Click();
                else _toast.Show("Bé dán nhãn lên tờ giấy nhé!", 1.4f);
            };
            _toolbar.FillClicked += () =>
            {
                bool already = _drawing.Filler;
                SetFill(true);
                _toolbar.SetFillPanelOpen(!already || !_toolbar.FillPanelOpen);
            };
            _drawing.Filled += ok =>
            {
                if (ok) SoundFX.Instance?.Click();
                else _toast.Show("Bé chạm vào BÊN TRONG vùng muốn tô nhé!", 1.6f);
            };
            _toolbar.WidthSelected += i => _drawing.CurrentWidth = GameConfig.BrushWidths[i];
            // Bấm Cục tẩy: đang tắt → bật + mở bảng cỡ tẩy; đang bật → tắt (về bút)
            _toolbar.EraserClicked += () =>
            {
                bool on = !_drawing.Eraser;
                SetEraser(on);
                _toolbar.SetEraserSizePanelOpen(on);
            };
            _toolbar.EraserSizeSelected += i => SetEraserSize(i);
            _toolbar.BackgroundSelected += id => _background.Set(id);
            _toolbar.PhotoRequested += PickPhoto;
            _background = DrawingBackground.Create(transform);
            _toolbar.SetSelectedBackground(_background.Current);
            _toolbar.HoldSelected += s =>
            {
                GameConfig.HoldDuration = s;
                GameSettings.Current.holdDuration = s;
                GameSettings.Current.Save();
                _toast.Show($"Giữ yên {s:0.#} giây để nắn hình", 1.5f);
            };
            _toolbar.UndoClicked += () => _drawing.Undo();
            _toolbar.ClearClicked += ClearAll;
            _toolbar.SaveClicked += SavePng;
            _toolbar.MenuClicked += () => _onMenu?.Invoke();

            _drawing.StrokeStarted += OnStrokeStarted;
            _drawing.StrokeEnded += OnStrokeEnded;
            _drawing.StrokeRemoved += s => _group.Remove(s);
            // Nhấc nét / nhãn lên để kéo: tiếng "pop" + rung nhẹ
            _drawing.PickedUp += () =>
            {
                SoundFX.Instance?.Click();
                Haptics.Tap();
            };
            // Chạm 2 lần chọn nhãn / hình: tiếng "pop" + nhắc cách dùng (2 lần đầu mỗi phiên)
            _drawing.Selected += () =>
            {
                SoundFX.Instance?.Click();
                Haptics.Tap();
                if (_selectHints++ < 2)
                    _toast.Show("Đã chọn — kéo để di chuyển, 2 ngón để phóng to / xoay, kéo vào thùng rác để xóa", 2.2f);
            };
            // Đổi lớp thứ đang chọn
            _drawing.LayerChanged += front =>
            {
                SoundFX.Instance?.Click();
                Haptics.Tap();
                _toast.Show(front ? "Đã đưa lên trên cùng" : "Đã đưa xuống dưới cùng", 1.4f);
            };
            // Đang dán mà chạm thùng rác → thôi dán, nhãn đã dán giữ nguyên
            _drawing.StampCancelled += () =>
            {
                SetStamp(false);
                SoundFX.Instance?.Click();
                _toast.Show("Thôi dán nhãn — chọn bút sáp để vẽ tiếp nhé", 1.6f);
            };
            // Bỏ vào thùng rác: tiếng xóa + nhắc có thể hoàn tác
            _drawing.ItemDeleted += () =>
            {
                SoundFX.Instance?.Clear();
                _toast.Show("Đã bỏ vào thùng rác — bấm Hoàn tác nếu muốn lấy lại", 1.8f);
            };
            _drawing.Cleared += () => _group.Clear();

            _drawing.CurrentColor = GameConfig.Palette[GameConfig.DefaultColorIndex];
            _toolbar.SetFillColor(_drawing.FillColor);
            _drawing.CurrentWidth = GameConfig.BrushWidths[GameConfig.DefaultWidthIndex];
            SetEraserSize(GameSettings.Current.eraserSize, save: false);
            _toolbar.SetSelectedColor(GameConfig.DefaultColorIndex);
            _toolbar.SetSelectedWidth(GameConfig.DefaultWidthIndex);
            _toolbar.SetSelectedHold(GameConfig.HoldDuration);
            _toolbar.SetVisible(false);
        }

        DwellButton _autoBtn, _kindBtn, _aiBtn, _twoHandsBtn;

        /// <summary>
        /// Thêm các nút nhận dạng: bật/tắt "Tự nhận dạng" (giữ yên để nắn), chọn loại nhận dạng
        /// (Hình / Chữ / Cả hai), mở bảng "Dạy mẫu". Cuối cùng thêm nút "Menu".
        /// </summary>
        public void FinishToolbar(Action onTeach, Action onToggleAi = null)
        {
            _autoBtn = _toolbar.AddButton("AutoRecognize", "magic", "Tự nhận", () =>
            {
                var st = GameSettings.Current;
                st.autoRecognize = !st.autoRecognize;
                st.Save();
                _toast.Show(st.autoRecognize ? "Đã BẬT tự nhận dạng: giữ yên cuối nét để nắn" : "Đã TẮT tự nhận dạng", 1.5f);
            });
            _kindBtn = _toolbar.AddButton("RecognizeKind", "both", "Cả hai", () =>
            {
                var st = GameSettings.Current;
                st.recognizeKind = (RecognizeKind)(((int)st.recognizeKind + 1) % 3);
                st.Save();
                _toast.Show("Nhận dạng: " + KindName(st.recognizeKind), 1.5f);
            });
            if (onTeach != null) _toolbar.AddButton("Teach", "teach", "Dạy mẫu", onTeach);
            if (onToggleAi != null) _aiBtn = _toolbar.AddButton("AiGuess", "ai", "AI đoán", onToggleAi);
            _twoHandsBtn = _toolbar.AddButton("TwoHands", "hand", "2 tay", () =>
            {
                var st = GameSettings.Current;
                st.twoHands = !st.twoHands;
                st.Save();
                ApplyTwoHands();
                _toast.Show(st.twoHands ? "Đã BẬT vẽ hai tay: chụm ngón cái + trỏ ở cả hai tay" : "Đã TẮT vẽ hai tay", 2f);
            });
            _toolbar.AddMenuButton();
            GameSettings.Changed += RefreshRecognitionButtons;
            RefreshRecognitionButtons();
        }

        void OnDestroy() => GameSettings.Changed -= RefreshRecognitionButtons;

        public static string KindName(RecognizeKind k) =>
            k == RecognizeKind.Shapes ? "Hình" : k == RecognizeKind.Letters ? "Chữ" : "Cả hai";

        void RefreshRecognitionButtons()
        {
            if (_autoBtn == null) return;
            var st = GameSettings.Current;
            _autoBtn.Selected = st.autoRecognize;
            if (_aiBtn != null) _aiBtn.Selected = st.aiGuess;
            if (_twoHandsBtn != null) _twoHandsBtn.Selected = st.twoHands;
            UIFactory.SetIcon(_kindBtn, st.recognizeKind == RecognizeKind.Shapes ? "shape"
                : st.recognizeKind == RecognizeKind.Letters ? "letter" : "both");
            _kindBtn.SetLabel(KindName(st.recognizeKind));
        }

        public void Enter()
        {
            Active = true;
            _drawing.ClearAll();
            _drawing.CurrentColor = GameConfig.Palette[GameConfig.DefaultColorIndex];
            _toolbar.SetSelectedColor(GameConfig.DefaultColorIndex);
            _toolbar.SetFillColor(_drawing.FillColor);
            _drawing.InputEnabled = true;
            _drawing.AllowMove = true;   // nhấn giữ kéo nét / nhãn, phóng to nhãn — chỉ ở Tự do
            SetEraser(false);
            SetFill(false);
            SetStamp(false);
            _background.Visible = true;
            _toolbar.SetSelectedBackground(_background.Current);
            ApplyTwoHands();
            _toolbar.SetVisible(true);
            _toast.Show(Application.isMobilePlatform
                ? $"Chạm để vẽ — viết chữ hoặc vẽ hình rồi giữ yên {GameConfig.HoldDuration:0.#}s để nắn"
                : $"Chụm ngón cái + ngón trỏ để vẽ — viết chữ hoặc vẽ hình rồi giữ yên {GameConfig.HoldDuration:0.#}s để nắn", 3f);
        }

        public void Exit()
        {
            Active = false;
            TeachMode = false;
            _drawing.InputEnabled = false;
            _drawing.AllowMove = false;
            SetEraser(false);
            SetFill(false);
            SetStamp(false);
            _background.Visible = false;
            _drawing.MultiHand = false;
            HandInput.WantTwoHands = false;
            _drawing.ClearAll();
            _toolbar.SetVisible(false);
        }

        /// <summary>Bật/tắt vẽ hai tay theo cài đặt (nguồn camera chỉ tìm tay thứ hai khi bật).</summary>
        void ApplyTwoHands()
        {
            bool on = Active && GameSettings.Current.twoHands;
            _drawing.MultiHand = on;
            HandInput.WantTwoHands = on;
        }

        void Update()
        {
            UpdateEraserRing();
            UpdateStampGhost();
            if (!Active) return;
            UpdatePalmClear();
            UpdateHold();
            UpdateGroupTimeout();
        }

        // ------------------------------------------------------------------ cục tẩy + ảnh nền

        /// <summary>Bật/tắt cục tẩy (nút sáng lên; lần đầu hiện hướng dẫn).</summary>
        /// <summary>Bật/tắt chế độ tô màu (tắt cục tẩy; lần đầu hiện hướng dẫn).</summary>
        public void SetFill(bool on)
        {
            if (_drawing == null) return;
            if (on) { SetEraser(false); _drawing.Stamper = false; }
            if (!on)
            {
                // Tắt tô → bỏ "Không màu", đóng bảng màu tô
                _drawing.FillErase = false;
                _toolbar.ClearNoColor();
                _toolbar.SetFillPanelOpen(false);
            }
            _drawing.Filler = on;
            _toolbar.SetFillSelected(on);
            if (on)
            {
                _hold.Reset();
                if (!_fillHinted)
                {
                    _fillHinted = true;
                    _toast.ShowAtScreen("Tô màu: chọn màu tô, rồi chạm vào vùng có nét bao quanh. Muốn vẽ tiếp thì chọn bút sáp",
                        new Vector2(Screen.width * 0.58f, Screen.height * 0.86f), 2.8f);
                }
            }
        }

        /// <summary>Chọn BÚT (bút sáp / bảng màu bút) = quay về VẼ: tắt tô màu, dán nhãn và cục tẩy.</summary>
        void SetColor(Color c)
        {
            _drawing.CurrentColor = c;
            SetFill(false);
            SetEraser(false);
            SetStamp(false);
            _drawing.Deselect();
        }

        // ------------------------------------------------------------------ nhãn dán

        SpriteRenderer _stampGhost;

        void RefreshStickerPanel()
        {
            var all = Play.Stickers.All();
            int stars = Levels.ProgressData.TotalStars(Levels.LevelRepository.Themes);
            for (int i = 0; i < all.Count; i++)
            {
                var st = all[i];
                bool have = Play.Stickers.IsUnlocked(st, stars);
                _toolbar.SetStickerItem(i, Play.Stickers.SpriteOf(st), Play.Stickers.ColorOf(i), have, have ? st.Name : $"Cần {st.Required} sao");
            }
            var mine = new List<Sprite>();
            foreach (var path in Play.UserStickers.All())
            {
                var s = Play.UserStickers.SpriteOf(path);
                if (s != null) mine.Add(s);
            }
            _toolbar.SetUserStickers(mine);
        }

        /// <summary>Chọn nhãn bé đã tải lên → chế độ dán, ảnh giữ màu gốc (không tô màu như nhãn con vật).</summary>
        public void PickUserSticker(int i)
        {
            var all = Play.UserStickers.All();
            if (i < 0 || i >= all.Count) return;
            var s = Play.UserStickers.SpriteOf(all[i]);
            if (s == null)
            {
                _toast.Show("Không mở được nhãn này", 2f, new Color(1f, 0.6f, 0.5f));
                return;
            }
            UseStamp(s, Color.white);
        }

        /// <summary>"Tải lên": chọn ảnh trong thư viện máy → lưu thành nhãn dán của bé → dùng luôn.</summary>
        void UploadSticker()
        {
            if (!NativeImagePicker.IsSupported)
            {
                _toast.Show("Tải ảnh từ máy chỉ có trên điện thoại / máy tính bảng", 2.5f);
                return;
            }
            NativeImagePicker.Pick(path =>
            {
                if (path == null || _drawing == null) return;   // hủy chọn
                string saved = Play.UserStickers.Add(path);
                var s = saved != null ? Play.UserStickers.SpriteOf(saved) : null;
                if (s == null)
                {
                    _toast.Show("Không mở được ảnh này, chọn ảnh khác nhé", 2.5f, new Color(1f, 0.6f, 0.5f));
                    return;
                }
                RefreshStickerPanel();
                UseStamp(s, Color.white);
            }, GameConfig.UserStickerMaxSize, "Chọn ảnh làm nhãn dán");
        }

        /// <summary>Vào chế độ dán với hình `s` (màu tô `tint`), đóng bảng nhãn + nhắc cách dùng.</summary>
        void UseStamp(Sprite s, Color tint)
        {
            _drawing.StampSprite = s;
            _drawing.StampColor = tint;
            _toolbar.SetStickerPanelOpen(false);
            SetStamp(true);
            _toast.ShowAtScreen(Application.isMobilePlatform
                    ? "Chạm lên giấy để dán. Kéo nhãn để di chuyển, hai ngón để phóng to / xoay, kéo vào thùng rác để xóa"
                    : "Bấm lên giấy để dán. Kéo nhãn để di chuyển, kéo chấm tím / lăn chuột để phóng to, kéo vào thùng rác để xóa",
                new Vector2(Screen.width * 0.58f, Screen.height * 0.86f), 3.2f);
        }

        /// <summary>Chọn nhãn: chưa mở → nhắc số sao cần; đã mở → chế độ dán (tắt tô / tẩy).</summary>
        public void PickSticker(int i)
        {
            var all = Play.Stickers.All();
            if (i < 0 || i >= all.Count) return;
            var st = all[i];
            int stars = Levels.ProgressData.TotalStars(Levels.LevelRepository.Themes);
            if (!Play.Stickers.IsUnlocked(st, stars))
            {
                _toast.Show($"Cần {st.Required} sao để mở nhãn này — chơi \"Bé tập vẽ\" để có thêm sao nhé!", 2.4f);
                return;
            }
            UseStamp(Play.Stickers.SpriteOf(st), Play.Stickers.ColorOf(i));
        }

        /// <summary>Bật/tắt chế độ dán nhãn (loại trừ tô màu / cục tẩy).</summary>
        public void SetStamp(bool on)
        {
            if (_drawing == null) return;
            if (on) { SetFill(false); SetEraser(false); }
            _drawing.Stamper = on;
        }

        /// <summary>Bóng mờ của nhãn đi theo con trỏ khi đang ở chế độ dán.</summary>
        void UpdateStampGhost()
        {
            var input = HandInput.Instance;
            bool show = Active && _drawing != null && _drawing.Stamper && _drawing.StampSprite != null && input != null && input.PointerVisible
                        && !_drawing.IsDragging && !_drawing.IsOverTrash(input.WorldPosition);
            if (!show)
            {
                if (_stampGhost != null && _stampGhost.enabled) _stampGhost.enabled = false;
                return;
            }
            if (_stampGhost == null)
            {
                _stampGhost = new GameObject("StampGhost").AddComponent<SpriteRenderer>();
                _stampGhost.transform.SetParent(transform, false);
                _stampGhost.sortingOrder = _drawing.OverlayOrder + 1;
            }
            _stampGhost.enabled = true;
            _stampGhost.sprite = _drawing.StampSprite;
            var c = _drawing.StampColor; c.a = 0.45f;
            _stampGhost.color = c;
            _stampGhost.transform.localScale = Vector3.one * _drawing.StampScale(_drawing.StampSprite);
            Vector2 p = input.WorldPosition;
            _stampGhost.transform.position = new Vector3(p.x, p.y, 0f);
        }

        public void SetEraser(bool on)
        {
            if (_drawing == null) return;
            if (on && _drawing.Filler) SetFill(false);
            if (on) _drawing.Stamper = false;
            _drawing.Eraser = on;
            _toolbar.SetEraserSelected(on);
            if (on)
            {
                _hold.Reset();
                if (!_eraserHinted)
                {
                    _eraserHinted = true;
                    // Hiện ở phía trên (dưới đáy là bảng cỡ tẩy)
                    _toast.ShowAtScreen(Application.isMobilePlatform
                        ? "Cục tẩy: chọn cỡ, rồi chạm và kéo lên nét để xóa"
                        : "Cục tẩy: chọn cỡ, rồi chụm ngón tay và kéo qua nét để xóa",
                        new Vector2(Screen.width * 0.58f, Screen.height * 0.86f), 2.5f);
                }
            }
        }

        /// <summary>Đổi cỡ cục tẩy (chỉ số GameConfig.EraserRadii), lưu vào cài đặt.</summary>
        public void SetEraserSize(int idx, bool save = true) => _toolbar.SetSelectedEraserSize(_drawing.SetEraserSize(idx, save));

        /// <summary>Vòng tròn đầu tẩy bám theo con trỏ (EraserCursor dùng chung); bắt đầu tẩy → thu bảng cỡ tẩy lại cho đỡ che.</summary>
        void UpdateEraserRing()
        {
            if (_drawing != null && _drawing.IsErasing && _toolbar.EraserSizePanelOpen) _toolbar.SetEraserSizePanelOpen(false);
            _eraserCursor ??= new EraserCursor(transform, "EraserRing");
            _eraserCursor.Update(_drawing, Active);
        }

        /// <summary>"Ảnh từ máy": mở thư viện ảnh → dùng làm nền.</summary>
        void PickPhoto()
        {
            if (!NativeImagePicker.IsSupported)
            {
                _toast.Show("Chọn ảnh từ máy chỉ có trên điện thoại / máy tính bảng", 2.5f);
                return;
            }
            NativeImagePicker.Pick(path =>
            {
                if (path == null || _background == null) return;   // hủy chọn
                if (_background.SetPhoto(path))
                {
                    _toolbar.SetSelectedBackground(DrawingBackground.PhotoId);
                    _toast.Show("Đã đổi ảnh nền!", 1.5f, new Color(0.6f, 1f, 0.7f));
                }
                else _toast.Show("Không mở được ảnh này, chọn ảnh khác nhé", 2.5f, new Color(1f, 0.6f, 0.5f));
            });
        }

        // ------------------------------------------------------------------ gom nhóm nét

        void OnStrokeStarted(Stroke s)
        {
            _hold.Reset();
            if (!Active) return;
            // Nét mới đến quá muộn (hoặc hơi muộn mà ở xa nhóm) → nhóm cũ đã xong
            if (!TeachMode && _group.Count > 0 && !SameGroup(Time.time - _lastStrokeEnd, s.Count > 0 ? s.Points[0] : (Vector2?)null))
                FinalizeGroup();
            _group.Add(s);
        }

        void OnStrokeEnded(Stroke s)
        {
            if (!Active || _endingByHold) return;
            _lastStrokeEnd = Time.time;
        }

        void UpdateGroupTimeout()
        {
            if (TeachMode || _drawing.IsDrawing || _group.Count == 0) return;
            if (Time.time - _lastStrokeEnd > GameConfig.StrokeGroupMaxTimeout) FinalizeGroup();
        }

        /// <summary>
        /// Gom nhóm theo THỜI GIAN + VỊ TRÍ: ≤ StrokeGroupTimeout giây → cùng nhóm; ≤ StrokeGroupMaxTimeout giây và điểm đầu nét
        /// mới nằm trong khung bao nhóm (nới StrokeGroupNearRatio × cạnh lớn) → cùng nhóm; còn lại → nhóm mới.
        /// </summary>
        bool SameGroup(float gap, Vector2? start)
        {
            if (gap <= GameConfig.StrokeGroupTimeout) return true;
            if (gap > GameConfig.StrokeGroupMaxTimeout || start == null) return false;
            return NearGroup(RecognitionPipeline.BoundsOf(CollectPoints(_group)), start.Value);
        }

        public static bool NearGroup(Rect groupBounds, Vector2 p)
        {
            float m = GameConfig.StrokeGroupNearRatio * Mathf.Max(groupBounds.width, groupBounds.height);
            return p.x >= groupBounds.xMin - m && p.x <= groupBounds.xMax + m && p.y >= groupBounds.yMin - m && p.y <= groupBounds.yMax + m;
        }

        /// <summary>Nhóm kết thúc mà không giữ yên: chỉ nhận dạng (để thống kê / kiểm thử), không nắn.</summary>
        void FinalizeGroup()
        {
            var result = RecognizeGroup();
            _group.Clear();
            if (result != null) GroupRecognized?.Invoke(result, false);
        }

        RecognitionResult RecognizeGroup()
        {
            var strokes = CollectPoints(_group);
            if (strokes.Count == 0) return null;
            return RecognitionPipeline.Shared.Recognize(strokes, GameSettings.Current.recognizeKind);
        }

        /// <summary>Bỏ nhóm hiện tại (ví dụ sau khi lưu mẫu) mà không nhận dạng.</summary>
        public void DiscardGroup() => _group.Clear();

        // ------------------------------------------------------------------ giữ yên để nắn

        void UpdateHold()
        {
            var input = HandInput.Instance;
            var stroke = _drawing.CurrentStroke;
            // Tay đang vẽ nét gần nhất (hai tay: có thể không phải tay chính)
            var hand = input != null && stroke != null ? input.Hands[_drawing.CurrentStrokeSlot] : null;
            if (TeachMode || !GameSettings.Current.autoRecognize || hand == null || !hand.Drawing)
            {
                _hold.Reset();
                return;
            }
            _hold.Radius = GameConfig.HoldRadius;
            _hold.Duration = GameConfig.HoldDuration;
            bool fired = _hold.Update(hand.WorldPosition, stroke.Count, Time.deltaTime);

            // Chỉ nắn khi nhóm đủ dài (tránh vừa đặt tay xuống đã bị nắn)
            float length = 0f;
            foreach (var s in _group) length += s.Length;
            if (length < GameConfig.HoldMinStrokeLength) return;

            if (_hold.Elapsed > GameConfig.HoldShowDelay)
                CursorView.ReportProgress(_hold.Progress, new Color(0.6f, 1f, 0.5f));
            if (fired) BeautifyGroup();
        }

        void BeautifyGroup()
        {
            var stroke = _drawing.CurrentStroke;
            int slot = _drawing.CurrentStrokeSlot;
            // Cắt bỏ các điểm rung từ lúc bắt đầu giữ yên
            stroke.TrimTo(_hold.HoldStartIndex + 1);
            _endingByHold = true;
            _drawing.EndStroke(slot, requireRelease: true);   // phải thả ngón tay mới vẽ nét mới
            _endingByHold = false;
            _hold.Reset();

            // Nét tay kia đang vẽ dở → không nắn, để sang nhóm sau
            var pending = _group.FindAll(_drawing.IsActive);
            _group.RemoveAll(_drawing.IsActive);
            var result = RecognizeGroup();
            var members = new List<Stroke>(_group);
            _group.Clear();
            _group.AddRange(pending);
            if (result == null) return;

            Rect bounds = RecognitionPipeline.BoundsOf(result.IsRecognized ? result.Canonical : CollectPoints(members));
            Vector2 labelPos = _cam.WorldToScreenPoint(new Vector3(bounds.center.x, bounds.yMax + 0.5f, 0f));
            if (result.IsRecognized)
            {
                var created = _beautifier.MorphGroup(_drawing, members, result.Canonical);
                foreach (var s in created) s.RecognizedAs = result.Id;
                _shapeLabel.ShowAtScreen(result.Display + "!", labelPos, GameConfig.ShapeLabelDuration, new Color(0.6f, 1f, 0.6f));
            }
            else
            {
                _shapeLabel.ShowAtScreen("Chưa nhận ra, thử lại nhé!", labelPos, GameConfig.ShapeLabelDuration, new Color(1f, 0.8f, 0.5f));
            }
            GroupRecognized?.Invoke(result, true);
        }

        public static List<List<Vector2>> CollectPoints(IEnumerable<Stroke> strokes)
        {
            var r = new List<List<Vector2>>();
            foreach (var s in strokes) if (s != null && s.IsAlive && s.Count > 0) r.Add(s.Points);
            return r;
        }

        // ------------------------------------------------------------------ xóa bằng xòe tay, lưu ảnh

        /// <summary>Xòe tay (palm) liên tục GameConfig.PalmClearHold giây → xóa hết.</summary>
        void UpdatePalmClear()
        {
            var input = HandInput.Instance;
            bool palm = input != null && input.Gesture == GestureType.Palm;
            if (!palm)
            {
                _palmTimer = 0f;
                _palmConsumed = false;
                return;
            }
            if (_palmConsumed) return;
            _palmTimer += Time.deltaTime;
            CursorView.ReportProgress(_palmTimer / GameConfig.PalmClearHold, new Color(1f, 0.85f, 0.2f));
            if (_palmTimer >= GameConfig.PalmClearHold)
            {
                _palmConsumed = true;
                ClearAll();
            }
        }

        public void ClearAll()
        {
            _drawing.ClearAll();
            SoundFX.Instance?.Clear();
            _toast.Show("Đã xóa hết", 1.2f);
        }

        void SavePng()
        {
            _drawing.Deselect();   // khung chọn nhãn không lọt vào ảnh
            string path = PngExporter.SaveCameraView(_cam);
            if (path != null) SoundFX.Instance?.Save();
            if (path != null) DrawingSaved?.Invoke(CollectPoints(_drawing.Strokes));
            // Điện thoại: chép tranh vào thư viện Ảnh của máy (GallerySaver) để bố mẹ mở ra xem / gửi đi
            if (path != null && VeCuChiTay.Core.GallerySaver.IsSupported)
                VeCuChiTay.Core.GallerySaver.Save(path, r =>
                {
                    bool ok = r == VeCuChiTay.Core.GallerySaver.Result.Saved;
                    _toast.Show(VeCuChiTay.Core.GallerySaver.Message(r) ?? "Đã lưu tranh vào Bộ sưu tập", ok ? 3f : 5f,
                        ok ? new Color(0.6f, 1f, 0.7f) : new Color(1f, 0.85f, 0.5f));
                });
            else if (path != null) _toast.Show($"Đã lưu ảnh {Screen.width}×{Screen.height}:\n" + path, 5f, new Color(0.6f, 1f, 0.7f));
            else _toast.Show("Lưu ảnh thất bại (xem Console)", 3f, new Color(1f, 0.5f, 0.5f));
        }
    }
}
