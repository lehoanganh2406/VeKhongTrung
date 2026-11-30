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
