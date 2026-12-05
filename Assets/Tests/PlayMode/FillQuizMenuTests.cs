using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.Levels;
using VeCuChiTay.Play;
using VeCuChiTay.UI;

using static VeCuChiTay.Tests.UiTestUtil;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// PlayMode: tô màu vùng kín (Tự do) + Hoàn tác; Kiểm tra: chưa qua màn nào → ở lại menu; đã qua → 5 câu, có thẻ hình mẫu
    /// ở góc, không có nét mờ / nút Xem mẫu, vẽ lại (to nhỏ, chỗ khác) → đúng; menu mới có thẻ Kiểm tra.
    /// </summary>
    public class FillQuizMenuTests
    {
        static IEnumerator Load()
        {
            FakeAccountBackend.Reset();
            yield return UiTestUtil.LoadMainAsGuest();
            GameSettings.Current.autoRecognize = false;
            GameSettings.Current.aiGuess = false;
        }

        [UnityTest]
        public IEnumerator Fill_PaintsClosedRegion_AndUndoRemovesIt()
        {
            yield return Load();
            GameScene.Instance.Flow.StartFreeDraw();
            yield return new WaitForSecondsRealtime(0.4f);
            var free = Object.FindAnyObjectByType<FreeDrawMode>();
            var drawing = free.Drawing;
            var c = PlayArea.Instance.ContentRect.center;
            float h = Mathf.Min(PlayArea.Instance.ContentRect.width, PlayArea.Instance.ContentRect.height) * 0.25f;
            drawing.AddStroke(new List<Vector2> { c + new Vector2(-h, -h), c + new Vector2(-h, h), c + new Vector2(h, h), c + new Vector2(h, -h), c + new Vector2(-h, -h) },
                Color.black, 0.12f);

            var fillBtn = free.Toolbar.Panel.Find("Fill").GetComponent<DwellButton>();
            var toolsRoot = free.Toolbar.Panel.parent;
            Assert.IsFalse(fillBtn.Selected);
            Color penColor = drawing.CurrentColor;
            yield return Click(fillBtn.transform);
            Assert.IsTrue(drawing.Filler, "Bấm Tô màu phải bật chế độ tô");
            Assert.IsTrue(free.Toolbar.FillPanelOpen, "Bấm Tô màu phải mở bảng màu tô riêng");
            yield return Click(toolsRoot.Find("FillPalette/FillSwatch14"));
            Assert.IsFalse(free.Toolbar.FillPanelOpen, "Chọn màu tô xong bảng đóng");
            Assert.AreEqual((Color32)GameConfig.FullPalette[14], (Color32)drawing.FillColor, "Màu tô = ô vừa chọn");
            Assert.AreEqual((Color32)penColor, (Color32)drawing.CurrentColor, "Màu tô KHÔNG đổi màu bút");
            Assert.IsTrue(fillBtn.Selected, "Nút Tô màu phải đổi trạng thái khi bật");
            Assert.AreEqual((Color32)drawing.FillColor, (Color32)fillBtn.SelectedColor, "Nút Tô màu bật mang màu đang tô");
            Assert.AreNotEqual((Color32)fillBtn.NormalColor, (Color32)fillBtn.SelectedColor, "Bật / tắt phải khác màu");
            Assert.IsTrue(drawing.FillAt(c), "Chạm giữa hình vuông phải tô được");
            Assert.IsTrue(drawing.HasFill);
            Assert.AreEqual(1, drawing.Strokes.Count, "Tô màu không được tạo nét mới");
            yield return null;

            // "Không màu" trong bảng màu tô → chạm vào vùng đã tô = xóa màu vùng đó
            yield return Click(fillBtn.transform);
            Assert.IsTrue(free.Toolbar.FillPanelOpen, "Đang tô, bấm Tô màu lần nữa → mở lại bảng màu tô");
            yield return Click(toolsRoot.Find("FillPalette/NoColorButton"));
            Assert.IsTrue(drawing.FillErase && drawing.Filler, "Không màu → chế độ tô-xóa");
            Assert.IsTrue(free.Toolbar.NoColor);
            Assert.IsTrue(drawing.FillAt(c));
            yield return null;   // FillLayer cập nhật ở LateUpdate
            Assert.IsFalse(drawing.HasFill, "Tô Không màu phải xóa màu vùng đó");
            drawing.Undo();
            yield return null;
            Assert.IsTrue(drawing.HasFill, "Hoàn tác lần xóa màu → màu quay lại");

            // Chọn bút sáp = quay về vẽ
            yield return Click(free.Toolbar.Panel.Find("Crayon1"));
            Assert.IsFalse(drawing.Filler, "Chọn bút sáp → tắt tô, về vẽ");
            Assert.IsFalse(drawing.FillErase);
            Assert.IsFalse(fillBtn.Selected);
            Assert.AreEqual((Color32)GameConfig.Palette[1], (Color32)drawing.CurrentColor);
            yield return Click(fillBtn.transform);
            yield return Click(toolsRoot.Find("FillPalette/CloseButton"));
            Assert.IsTrue(drawing.Filler);

            drawing.Undo();
            yield return null;
            Assert.IsFalse(drawing.HasFill, "Hoàn tác phải bỏ màu tô");
            Assert.AreEqual(1, drawing.Strokes.Count, "Hoàn tác lần tô không được xóa nét");

            yield return Click(free.Toolbar.Panel.Find("Eraser"));
            Assert.IsFalse(drawing.Filler, "Bật cục tẩy phải tắt chế độ tô");
            Assert.IsFalse(fillBtn.Selected);
            Assert.IsTrue(drawing.Eraser);
        }

        [UnityTest]
        public IEnumerator Quiz_LockedWithoutProgress_ThenRunsWithCornerSample()
        {
            yield return Load();
            ProgressData.ResetAll();   // thư mục dữ liệu test giữ lại giữa các lần chạy → xóa tiến độ cũ (lần chạy trước đã qua màn)
            var menu = Object.FindAnyObjectByType<MainMenuUI>();
            var quizBtn = menu.Entry("quiz");
            Assert.IsNotNull(quizBtn, "Menu phải có thẻ Kiểm tra");
            yield return Click(quizBtn.transform);
            Assert.AreEqual(GameScreen.MainMenu, GameScene.Instance.Flow.CurrentScreen, "Chưa qua màn nào → ở lại menu");

            // Qua 6 màn ở 2 chủ đề
            int k = 0;
            foreach (var t in LevelRepository.Themes)
            {
                for (int i = 0; i < 3 && i < t.Levels.Count; i++) { ProgressData.SaveIfBetter(t.Levels[i].Id, 2); k++; }
                if (k >= 6) break;
            }
            yield return Click(quizBtn.transform);
            var play = Object.FindAnyObjectByType<KidPlayController>();
            Assert.IsTrue(play.InQuiz, "Phải vào bài kiểm tra");
            Assert.AreEqual(GameScreen.Challenge, GameScene.Instance.Flow.CurrentScreen);
            Assert.GreaterOrEqual(ProgressData.GetStars(play.Level.Id), 1, "Chỉ hỏi màn đã qua");
            var ui = Object.FindAnyObjectByType<PlayUI>();
            Assert.IsTrue(ui.SampleCard.gameObject.activeSelf, "Phải có thẻ hình mẫu ở góc");
            Assert.IsFalse(ui.Hud.Find("DemoButton").gameObject.activeSelf, "Kiểm tra không có nút Xem mẫu");
            var guide = Object.FindAnyObjectByType<GuideRenderer>();
            Assert.IsFalse(guide.HasGuide && guide.isActiveAndEnabled && GuideVisible(guide), "Không có nét mờ trên giấy");

            // Vẽ lại hình mẫu nhỏ hơn, lệch chỗ → đúng
            var level = play.Level;
            var drawing = Object.FindAnyObjectByType<DrawingManager>();
            Vector2 at = PlayArea.Instance.ContentRect.center + new Vector2(1.5f, -0.5f);
            Rect b = level.Bounds;
            float s = 2.5f / Mathf.Max(b.width, b.height);
            foreach (var st in level.Strokes)
            {
                var pts = new List<Vector2>();
                foreach (var p in st) pts.Add(at + (p - b.center) * s);
                drawing.AddStroke(pts.Count == 1 ? new List<Vector2> { pts[0], pts[0] + Vector2.right * 0.02f } : pts, Color.blue, 0.12f);
            }
            yield return Click(ui.Hud.Find("CheckButton"));
            yield return new WaitForSecondsRealtime(2.4f);
            Assert.IsTrue(play.InQuiz);
            Assert.AreEqual(1, play.QuizCorrect, "Vẽ lại đúng hình mẫu (nhỏ hơn, chỗ khác) phải được tính đúng");
            StringAssert.Contains("câu 2/", FindTitle(ui), "Chấm xong sang câu 2");
            Assert.AreEqual(1, play.QuizResult(0));
            Assert.AreEqual(0, drawing.Strokes.Count, "Câu 2 bắt đầu với giấy trắng");

            // Công cụ: Tẩy (+ chọn cỡ) / Bút / màu
            Assert.IsTrue(ui.QuizTools.gameObject.activeInHierarchy && ui.QuizNav.gameObject.activeInHierarchy);
            yield return Click(ui.QuizEraserButton.transform);
            Assert.IsTrue(drawing.Eraser, "Bấm Tẩy → tẩy");
            Assert.IsTrue(ui.QuizEraserSizesOpen, "Bấm Tẩy → mở bảng cỡ tẩy");
            yield return Click(ui.QuizEraserSizes.Find("EraserSize2"));
            Assert.AreEqual(GameConfig.EraserRadii[2], drawing.EraserRadius, 1e-4f);
            Assert.IsFalse(ui.QuizEraserSizesOpen);
            yield return Click(ui.QuizPenButton.transform);
            Assert.IsFalse(drawing.Eraser, "Bấm Bút → vẽ");
            yield return Click(ui.QuizTools.Find("Color1"));
            Assert.AreEqual((Color32)GameConfig.Palette[1], (Color32)drawing.CurrentColor, "Chọn màu đỏ");

            // Vẽ dở câu 2 → quay lại câu 1 (bài vẽ câu 1 còn nguyên) → sang lại câu 2 (nét dở còn nguyên)
            drawing.AddStroke(new List<Vector2> { at, at + Vector2.one }, drawing.CurrentColor, 0.12f);
            Assert.IsFalse(ui.QuizSubmitButton.gameObject.activeSelf, "Chưa làm hết → chưa có nút Nộp bài");
            yield return Click(ui.QuizPrevButton.transform);
            StringAssert.Contains("câu 1/", FindTitle(ui), "Câu trước → câu 1");
            Assert.AreEqual(level.Strokes.Count, drawing.Strokes.Count, "Bài vẽ câu 1 được giữ lại");
            yield return Click(ui.QuizNav.Find("Dot1"));
            StringAssert.Contains("câu 2/", FindTitle(ui), "Bấm chấm số 2 → câu 2");
            Assert.AreEqual(1, drawing.Strokes.Count, "Nét vẽ dở của câu 2 vẫn còn");
            Assert.AreEqual((Color32)GameConfig.Palette[1], (Color32)drawing.CurrentColor, "Màu đã chọn giữ cho các câu");

            // Thoát về menu
            yield return Click(ui.Hud.Find("BackButton"));
            Assert.AreEqual(GameScreen.MainMenu, GameScene.Instance.Flow.CurrentScreen);
            Assert.IsFalse(play.InQuiz);
        }

        [UnityTest]
        public IEnumerator KidLevel_HasPenAndEraser_WithSizes()
        {
            yield return Load();
            var theme = LevelRepository.Themes[0];
            GameScene.Instance.Flow.StartLevel(theme.Levels[0]);
            yield return new WaitForSecondsRealtime(0.5f);
            var ui = Object.FindAnyObjectByType<PlayUI>();
            var drawing = Object.FindAnyObjectByType<DrawingManager>();
            var play = Object.FindAnyObjectByType<KidPlayController>();
            Assert.IsFalse(play.InQuiz);
            Assert.IsTrue(ui.QuizTools.gameObject.activeInHierarchy, "Bé tập vẽ phải có cột Bút / Tẩy");
            Assert.IsFalse(ui.QuizTools.Find("Color0").gameObject.activeSelf, "Màn thường không có ô màu (vẽ màu chủ đề)");
            Assert.IsFalse(ui.QuizNav.gameObject.activeInHierarchy, "Màn thường không có thanh chuyển câu");
            Assert.IsTrue(ui.QuizPenButton.Selected, "Vào màn: đang dùng Bút");

            // Vẽ một nét rồi tẩy bằng cục tẩy cỡ lớn nhất
            var c = PlayArea.Instance.ContentRect.center;
            drawing.AddStroke(new List<Vector2> { c + Vector2.left, c + Vector2.right }, Color.blue, 0.12f);
            yield return Click(ui.QuizEraserButton.transform);
            Assert.IsTrue(drawing.Eraser, "Bấm Tẩy → tẩy");
            Assert.IsTrue(ui.QuizEraserSizesOpen, "Bấm Tẩy → mở bảng cỡ tẩy");
            int last = GameConfig.EraserRadii.Length - 1;
            yield return Click(ui.QuizEraserSizes.Find("EraserSize" + last));
            Assert.AreEqual(GameConfig.EraserRadii[last], drawing.EraserRadius, 1e-4f);
            drawing.EraseSegment(c + Vector2.left * 1.2f, c + Vector2.right * 1.2f);
            drawing.EndErase();
            Assert.AreEqual(0, drawing.Strokes.Count, "Cục tẩy xóa được nét");
            yield return Click(ui.QuizPenButton.transform);
            Assert.IsFalse(drawing.Eraser, "Bấm Bút → vẽ tiếp");

            yield return Click(ui.Hud.Find("BackButton"));
            Assert.IsFalse(drawing.Eraser);
        }

        [UnityTest]
        public IEnumerator FreeDraw_Stickers_PlaceUndoAndLocked()
        {
            yield return Load();
            ProgressData.ResetAll();
            var all = Stickers.All();
            Assert.Greater(all.Count, 1);
            ProgressData.UnlockSticker(all[0].Id);   // mở nhãn đầu, nhãn cuối còn khóa (cần nhiều sao)
            GameScene.Instance.Flow.StartFreeDraw();
            yield return new WaitForSecondsRealtime(0.4f);
            var free = Object.FindAnyObjectByType<FreeDrawMode>();
            var drawing = free.Drawing;
            var root = free.Toolbar.Panel.parent;
            yield return Click(free.Toolbar.Panel.Find("More"));
            yield return Click(root.Find("MoreTools/Stickers"));
            Assert.IsTrue(free.Toolbar.StickerPanelOpen, "Bấm Nhãn dán → mở bảng nhãn");
            int last = all.Count - 1;
            Assert.IsTrue(root.Find("StickerPicker/Sticker" + last + "/Lock").gameObject.activeSelf, "Nhãn chưa đủ sao có ổ khóa");
            yield return Click(root.Find("StickerPicker/Sticker" + last));
            Assert.IsFalse(drawing.Stamper, "Nhãn còn khóa → không vào chế độ dán");
            yield return Click(root.Find("StickerPicker/Sticker0"));
            Assert.IsTrue(drawing.Stamper, "Chọn nhãn đã mở → chế độ dán");
            Assert.IsFalse(free.Toolbar.StickerPanelOpen);

            var c = PlayArea.Instance.ContentRect.center;
            Assert.IsTrue(drawing.PlaceSticker(c));
            Assert.AreEqual(1, drawing.StickerCount);
            Assert.AreEqual(0, drawing.Strokes.Count, "Dán nhãn không tạo nét");
            drawing.Undo();
            Assert.AreEqual(0, drawing.StickerCount, "Hoàn tác bỏ nhãn vừa dán");
            Assert.IsTrue(drawing.PlaceSticker(c));
            yield return Click(free.Toolbar.Panel.Find("Crayon2"));
            Assert.IsFalse(drawing.Stamper, "Chọn bút sáp → về vẽ");
            drawing.ClearAll();
            Assert.AreEqual(0, drawing.StickerCount, "Xóa hết bỏ cả nhãn");
        }

        [UnityTest]
        public IEnumerator FreeDraw_MoveResizeSticker_AndDragConnectedStrokes_WithUndo()
        {
            yield return Load();
            ProgressData.ResetAll();
            ProgressData.UnlockSticker(Stickers.All()[0].Id);
            GameScene.Instance.Flow.StartFreeDraw();
            yield return new WaitForSecondsRealtime(0.4f);
            var free = Object.FindAnyObjectByType<FreeDrawMode>();
            var d = free.Drawing;
            Assert.IsTrue(d.AllowMove, "Tự do cho phép kéo / phóng to");
            Vector2 c = PlayArea.Instance.ContentRect.center;

            // --- Nhãn: dán → chọn → kéo → phóng to; Hoàn tác lùi từng bước
            free.PickSticker(0);
            Assert.IsTrue(d.PlaceSticker(c));
            d.SelectLastSticker();
            var st = d.SelectedSticker;
            Assert.IsNotNull(st, "Nhãn vừa dán được chọn");
            Assert.IsTrue(d.PickUpAt(c), "Nhấc được nhãn");
            d.DragTo(c + new Vector2(1f, 0.5f));
            d.Drop();
            Assert.AreEqual(c.x + 1f, st.transform.position.x, 0.01f, "Kéo nhãn sang phải");
            Assert.AreEqual(c.y + 0.5f, st.transform.position.y, 0.01f);
            float s0 = st.transform.localScale.x;
            d.ScaleSelected(1.5f);
            Assert.AreEqual(s0 * 1.5f, st.transform.localScale.x, 0.001f, "Phóng to nhãn");
            d.Undo();
            Assert.AreEqual(s0, st.transform.localScale.x, 0.001f, "Hoàn tác phóng to");
            d.Undo();
            Assert.AreEqual(c.x, st.transform.position.x, 0.01f, "Hoàn tác di chuyển");
            d.Undo();
            Assert.AreEqual(0, d.StickerCount, "Hoàn tác dán");
            free.SetStamp(false);

            // --- Nét: hai nét dính nhau (một hình) + một nét ở xa; nhấc một nét → kéo cả hình, nét xa đứng yên
            var a = d.AddStroke(new[] { c + new Vector2(-2f, 0f), c + new Vector2(-1.5f, 0f), c + new Vector2(-1f, 0f) }, Color.red, 0.12f);
            var b = d.AddStroke(new[] { c + new Vector2(-1f, 0f), c + new Vector2(-1f, 0.5f), c + new Vector2(-1f, 1f) }, Color.blue, 0.12f);
            var far = d.AddStroke(new[] { c + new Vector2(2f, 1.5f), c + new Vector2(2.5f, 1.5f) }, Color.green, 0.12f);
            Assert.IsTrue(d.PickUpAt(c + new Vector2(-1.5f, 0.02f)), "Nhấc được nét");
            d.DragTo(c + new Vector2(-1.5f, -0.98f));
            d.Drop();
            Assert.AreEqual(c.y - 1f, a.Points[0].y, 0.01f, "Nét được nhấc đã dời xuống");
            Assert.AreEqual(c.y - 1f, b.Points[0].y, 0.01f, "Nét dính vào cũng đi theo (cùng hình)");
            Assert.AreEqual(c.y + 1.5f, far.Points[0].y, 0.001f, "Nét ở xa không bị kéo");
            Assert.AreEqual(3, d.Strokes.Count, "Kéo không tạo / xóa nét");
            d.Undo();
            Assert.AreEqual(c.y, a.Points[0].y, 0.01f, "Hoàn tác trả hình về chỗ cũ");
            Assert.AreEqual(3, d.Strokes.Count);
            Assert.IsFalse(d.PickUpAt(c + new Vector2(0.5f, -2f)), "Chạm chỗ trống → không nhấc gì");

            // --- Thùng rác: kéo hình vào → xóa; Hoàn tác → về đúng chỗ cũ
            Vector2 trash = d.TrashPosition;
            Assert.IsTrue(d.PickUpAt(c + new Vector2(-1.5f, 0.02f)));
            Assert.IsTrue(d.TrashVisible, "Đang kéo → hiện thùng rác");
            d.DragTo(trash);
            Assert.IsTrue(d.OverTrash, "Kéo tới thùng rác");
            d.Drop();
            Assert.AreEqual(1, d.Strokes.Count, "Hình (2 nét dính nhau) bị xóa, nét xa còn lại");
            d.Undo();
            Assert.AreEqual(3, d.Strokes.Count, "Hoàn tác lấy lại hình");
            bool back = false;
            foreach (var s in d.Strokes) if (Vector2.Distance(s.Points[0], c + new Vector2(-2f, 0f)) < 0.01f) back = true;
            Assert.IsTrue(back, "Hình về đúng chỗ cũ (trước khi kéo vào thùng)");

            // --- Thùng rác: kéo nhãn vào → xóa; chạm thùng khi đang chọn → xóa; Hoàn tác
            free.PickSticker(0);
            Assert.IsTrue(d.PlaceSticker(c + new Vector2(1f, 1f)));
            d.SelectLastSticker();
            Assert.IsTrue(d.Stamper);
            Assert.IsTrue(d.TrashVisible, "Đang dán → thùng rác hiện (để thôi dán)");
            Assert.IsTrue(d.TapTrash());
            Assert.IsFalse(d.Stamper, "Đang dán + chạm thùng rác → THÔI DÁN");
            Assert.AreEqual(1, d.StickerCount, "…và KHÔNG xóa nhãn vừa dán");
            Assert.IsFalse(d.HasSelection);
            Assert.IsTrue(d.PickUpAt(c + new Vector2(1f, 1f)));
            d.DragTo(trash);
            d.Drop();
            Assert.AreEqual(0, d.StickerCount, "Nhãn kéo vào thùng rác bị xóa");
            Assert.IsFalse(d.HasSelection);
            d.Undo();
            Assert.AreEqual(1, d.StickerCount, "Hoàn tác lấy lại nhãn");
            d.SelectLastSticker();
            Assert.IsFalse(d.Stamper);
            Assert.IsTrue(d.TapTrash(), "Không ở chế độ dán: chạm thùng rác khi đang chọn → xóa nhãn");
            Assert.AreEqual(0, d.StickerCount);
            Assert.IsFalse(d.TrashVisible, "Hết chọn / kéo → ẩn thùng rác");
            d.ClearAll();
        }

        [UnityTest]
        public IEnumerator FreeDraw_DoubleTapSelects_ThenScaleRotateMoveDelete_WithUndo()
        {
            yield return Load();
            ProgressData.ResetAll();
            GameScene.Instance.Flow.StartFreeDraw();
            yield return new WaitForSecondsRealtime(0.4f);
            var free = Object.FindAnyObjectByType<FreeDrawMode>();
            var d = free.Drawing;
            d.ClearAll();
            Vector2 c = PlayArea.Instance.ContentRect.center;

            // Hình chữ L (2 nét dính nhau) + một nét ở xa
            var a = d.AddStroke(new[] { c + new Vector2(-1f, 0f), c + new Vector2(0f, 0f), c + new Vector2(1f, 0f) }, Color.red, 0.12f);
            var b = d.AddStroke(new[] { c + new Vector2(1f, 0f), c + new Vector2(1f, 1f) }, Color.blue, 0.12f);
            var far = d.AddStroke(new[] { c + new Vector2(-3f, 2f), c + new Vector2(-2.5f, 2f) }, Color.green, 0.12f);

            // Chạm 1 lần lên nét = vẽ chấm như thường, chưa chọn
            d.SimulateTap(c + new Vector2(0f, 0.02f));
            Assert.IsFalse(d.HasSelection, "Chạm 1 lần không chọn");
            Assert.AreEqual(4, d.Strokes.Count, "Chạm 1 lần vẽ ra một chấm");
            // Chạm lần 2 ngay sau, cùng chỗ → chọn cả hình, chấm của lần đầu bị xóa
            d.SimulateTap(c + new Vector2(0.05f, 0f));
            Assert.IsTrue(d.HasSelection, "Chạm 2 lần → chọn");
            Assert.AreEqual(2, d.SelectedStrokeCount, "Chọn cả hình (2 nét dính nhau), không gồm nét xa");
            Assert.AreEqual(3, d.Strokes.Count, "Chấm của lần chạm đầu bị xóa");
            Assert.IsTrue(d.TrashVisible, "Đang chọn → hiện thùng rác");

            // Phóng to ×2 quanh tâm hình (tâm = (c.x, c.y + 0.5)), độ dày nét cũng ×2
            d.ScaleSelected(2f);
            Assert.AreEqual(c.x - 2f, a.Points[0].x, 0.01f, "Phóng to hình");
            Assert.AreEqual(c.y - 0.5f, a.Points[0].y, 0.01f);
            Assert.AreEqual(0.24f, a.Width, 0.001f, "Nét dày lên theo");
            Assert.AreEqual(c.x - 3f, far.Points[0].x, 0.001f, "Nét xa không đổi");
            // Xoay 90° quanh tâm
            d.RotateSelected(90f);
            Assert.AreEqual(c.x + 1f, a.Points[0].x, 0.01f, "Xoay hình 90°");
            Assert.AreEqual(c.y - 1.5f, a.Points[0].y, 0.01f);
            d.Undo();
            Assert.AreEqual(c.x - 2f, a.Points[0].x, 0.01f, "Hoàn tác xoay");
            d.Undo();
            Assert.AreEqual(c.x - 1f, a.Points[0].x, 0.01f, "Hoàn tác phóng to");
            Assert.AreEqual(0.12f, a.Width, 0.001f);

            // Đang chọn: chạm vào hình = kéo luôn (không cần giữ)
            Assert.IsTrue(d.PickUpAt(c + new Vector2(0.5f, 0.02f)));
            d.DragTo(c + new Vector2(0.5f, -0.98f));
            d.Drop();
            Assert.AreEqual(c.y - 1f, b.Points[0].y, 0.01f, "Kéo hình đang chọn");
            Assert.IsTrue(d.HasSelection, "Thả ra vẫn chọn");

            // Chạm ra ngoài = bỏ chọn, KHÔNG vẽ chấm
            int n = d.Strokes.Count;
            d.SimulateTap(c + new Vector2(-3f, -0.5f));
            Assert.IsFalse(d.HasSelection, "Chạm ra ngoài → bỏ chọn");
            Assert.AreEqual(n, d.Strokes.Count, "…và không vẽ chấm");

            // Chọn lại → chạm thùng rác = xóa cả hình; Hoàn tác lấy lại
            Assert.IsTrue(d.SelectAt(c + new Vector2(1f, -0.5f)));
            Assert.IsTrue(d.TapTrash(), "Đang chọn hình + chạm thùng rác → xóa");
            Assert.AreEqual(1, d.Strokes.Count, "Chỉ còn nét xa");
            Assert.IsFalse(d.HasSelection);
            d.Undo();
            Assert.AreEqual(3, d.Strokes.Count, "Hoàn tác lấy lại hình");

            // Nhãn: chạm 2 lần vào nhãn (đang ở chế độ vẽ) → chọn nhãn
            ProgressData.UnlockSticker(Stickers.All()[0].Id);
            free.PickSticker(0);
            Vector2 sp = c + new Vector2(-2f, -1.2f);
            Assert.IsTrue(d.PlaceSticker(sp));
            free.SetStamp(false);
            d.Deselect();
            d.SimulateTap(sp);
            d.SimulateTap(sp);
            Assert.IsNotNull(d.SelectedSticker, "Chạm 2 lần vào nhãn → chọn nhãn");

            // Lớp: nét có TRƯỚC nhãn nằm dưới nhãn, nét vẽ SAU nhãn nằm trên nhãn
            int stickerOrder = d.SelectedSticker.GetComponent<SpriteRenderer>().sortingOrder;
            Assert.Less(d.Strokes[0].Line.sortingOrder, stickerOrder, "Nét cũ nằm dưới nhãn");
            d.Deselect();
            var after = d.AddStroke(new[] { sp + new Vector2(-0.5f, 0f), sp + new Vector2(0.5f, 0f) }, Color.black, 0.12f);
            Assert.Greater(after.Line.sortingOrder, stickerOrder, "Nét vẽ sau nhãn nằm TRÊN nhãn");

            // Nút Lên trên cùng (bấm như chạm thật) → nhãn trên nét vẽ sau; Hoàn tác → về dưới
            var stSr = (d.SelectAt(sp) ? d.SelectedSticker : null)?.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(stSr, "Chọn lại nhãn");
            d.SimulateTap(d.FrontButtonPosition);
            Assert.Greater(stSr.sortingOrder, after.Line.sortingOrder, "Lên trên cùng: nhãn đè lên nét vẽ sau");
            Assert.IsTrue(d.HasSelection, "Bấm nút đổi lớp không bỏ chọn");
            var newer = d.AddStroke(new[] { sp + new Vector2(0f, -0.5f), sp + new Vector2(0f, 0.5f) }, Color.black, 0.12f);
            Assert.Greater(newer.Line.sortingOrder, stSr.sortingOrder, "Nét vẽ sau đó vẫn nằm trên");
            d.Undo();   // xóa nét mới
            d.Undo();   // hoàn tác Lên trên cùng
            Assert.Less(stSr.sortingOrder, after.Line.sortingOrder, "Hoàn tác đổi lớp");
            // Xuống dưới cùng: nhãn dưới mọi nét
            Assert.IsTrue(d.SendSelectedToBack());
            foreach (var s in d.Strokes) Assert.Less(stSr.sortingOrder, s.Line.sortingOrder, "Xuống dưới cùng: nhãn dưới mọi nét");
            // Hình cũng đưa lên trên nhãn được
            Assert.IsTrue(d.SelectAt(c + new Vector2(1f, -0.5f)));
            Assert.IsTrue(d.BringSelectedToFront());
            d.ClearAll();
        }

        [UnityTest]
        public IEnumerator FreeDraw_UserSticker_UploadedAppearsAndPlacesImageOnly()
        {
            yield return Load();
            UserStickers.Clear();
            // Ảnh PNG 64×32 (giả lập ảnh bé chọn từ thư viện)
            var tex = new Texture2D(64, 32);
            var px = new Color[64 * 32];
            for (int i = 0; i < px.Length; i++) px[i] = Color.red;
            tex.SetPixels(px);
            tex.Apply();
            string src = System.IO.Path.Combine(Application.temporaryCachePath, "test_sticker.png");
            System.IO.File.WriteAllBytes(src, tex.EncodeToPNG());
            Object.Destroy(tex);
            Assert.IsNotNull(UserStickers.Add(src), "Thêm ảnh hợp lệ thành nhãn");
            Assert.AreEqual(1, UserStickers.All().Count);

            GameScene.Instance.Flow.StartFreeDraw();
            yield return new WaitForSecondsRealtime(0.4f);
            var free = Object.FindAnyObjectByType<FreeDrawMode>();
            var drawing = free.Drawing;
            var root = free.Toolbar.Panel.parent;
            yield return Click(free.Toolbar.Panel.Find("More"));
            yield return Click(root.Find("MoreTools/Stickers"));
            Assert.IsNotNull(root.Find("StickerPicker/UploadSticker"), "Bảng Nhãn dán có ô Tải lên");
            var mine = root.Find("StickerPicker/UserSticker0");
            Assert.IsNotNull(mine, "Nhãn đã tải lên hiện trong bảng");
            yield return Click(mine);
            Assert.IsTrue(drawing.Stamper, "Chọn nhãn của bé → chế độ dán");

            Assert.IsTrue(drawing.PlaceSticker(PlayArea.Instance.ContentRect.center));
            var placed = drawing.transform.Find("Sticker");
            Assert.IsNotNull(placed);
            Assert.AreEqual(1, placed.GetComponentsInChildren<SpriteRenderer>().Length, "Chỉ dán hình nhãn, không có đế tròn");
            var b = placed.GetComponent<SpriteRenderer>().bounds.size;
            Assert.AreEqual(drawing.StampSize, Mathf.Max(b.x, b.y), 0.01f, "Cạnh dài của nhãn = StampSize");
            drawing.ClearAll();
            UserStickers.Clear();
            Assert.AreEqual(0, UserStickers.All().Count);
        }

        static bool GuideVisible(GuideRenderer g)
        {
            foreach (var r in g.GetComponentsInChildren<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy) return true;
            return false;
        }

        static string FindTitle(PlayUI ui)
        {
            var t = ui.Hud.Find("PromptBubble/LevelTitleText");
            return t != null ? t.GetComponent<UnityEngine.UI.Text>().text : "";
        }
    }
}
