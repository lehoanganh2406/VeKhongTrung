using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.UI;

using static VeCuChiTay.Tests.UiTestUtil;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// PlayMode (Tự do): nút Cục tẩy bật chế độ tẩy + mở bảng cỡ tẩy (chọn cỡ → bán kính đổi) → quét qua giữa nét → nét
    /// tách đôi; Hoàn tác khôi phục nét gốc;
    /// chọn bút sáp → tắt tẩy. Ngăn "…" → Ảnh nền → chọn "Kẻ ô" → ảnh nền hiện phủ vùng vẽ; "Giấy trắng" → ẩn.
    /// </summary>
    public class EraserBackgroundTests
    {
        static IEnumerator EnterFree()
        {
            FakeAccountBackend.Reset();
            yield return UiTestUtil.LoadMainAsGuest();
            GameSettings.Current.autoRecognize = false;
            GameSettings.Current.aiGuess = false;
            GameScene.Instance.Flow.StartFreeDraw();
            yield return new WaitForSecondsRealtime(0.5f);
        }

        [UnityTest]
        public IEnumerator Eraser_SplitsStroke_AndUndoRestores()
        {
            yield return EnterFree();
            var free = Object.FindAnyObjectByType<FreeDrawMode>();
            Assert.IsTrue(free.Active);
            var drawing = free.Drawing;
            var area = PlayArea.Instance.ContentRect;
            Vector2 a = new Vector2(area.xMin + area.width * 0.2f, area.center.y), b = new Vector2(area.xMax - area.width * 0.2f, area.center.y);
            var pts = new List<Vector2>();
            for (int i = 0; i <= 40; i++) pts.Add(Vector2.Lerp(a, b, i / 40f));
            drawing.AddStroke(pts, Color.red, 0.12f);
            Assert.AreEqual(1, drawing.Strokes.Count);

            var toolbar = free.Toolbar;
            yield return Click(toolbar.Panel.Find("Eraser"));
            Assert.IsTrue(drawing.Eraser, "Bấm Cục tẩy phải bật chế độ tẩy");

            // Bảng cỡ tẩy mở cạnh nút → chọn cỡ "Rất to" → bảng đóng, bán kính đổi + được lưu
            var sizes = toolbar.Panel.parent.Find("EraserSizes");
            Assert.IsNotNull(sizes, "Thiếu bảng cỡ tẩy");
            Assert.IsTrue(sizes.gameObject.activeSelf, "Bật cục tẩy phải mở bảng cỡ tẩy");
            yield return new WaitForSecondsRealtime(0.4f);
            int big = GameConfig.EraserRadii.Length - 1;
            yield return Click(sizes.Find("EraserSize" + big));
            Assert.IsFalse(sizes.gameObject.activeSelf, "Chọn cỡ xong bảng phải đóng");
            Assert.AreEqual(GameConfig.EraserRadii[big], drawing.EraserRadius, 1e-5f);
            Assert.AreEqual(big, GameSettings.Current.eraserSize);
            free.SetEraserSize(GameConfig.DefaultEraserSize);

            Vector2 mid = area.center;
            drawing.EraseSegment(mid + Vector2.up, mid + Vector2.down);
            drawing.EndErase();
            Assert.AreEqual(2, drawing.Strokes.Count, "Tẩy giữa nét → còn 2 khúc");
            foreach (var s in drawing.Strokes) Assert.AreEqual(Color.red, s.Color);

            drawing.Undo();
            Assert.AreEqual(1, drawing.Strokes.Count, "Hoàn tác phải khôi phục nét gốc");
            Assert.AreEqual(41, drawing.Strokes[0].Count);

            // Tẩy rồi vẽ nét mới: Hoàn tác xóa nét mới trước, lần sau mới khôi phục lần tẩy
            drawing.EraseSegment(mid + Vector2.up, mid + Vector2.down);
            drawing.EndErase();
            drawing.AddStroke(new List<Vector2> { a + Vector2.up * 2, b + Vector2.up * 2 }, Color.blue, 0.12f);
            Assert.AreEqual(3, drawing.Strokes.Count);
            drawing.Undo();
            Assert.AreEqual(2, drawing.Strokes.Count);
            drawing.Undo();
            Assert.AreEqual(1, drawing.Strokes.Count);

            yield return Click(toolbar.Panel.Find("Crayon2"));
            Assert.IsFalse(drawing.Eraser, "Chọn bút sáp phải tắt cục tẩy");
            Assert.AreEqual(GameConfig.Palette[2], drawing.CurrentColor);
        }

        [UnityTest]
        public IEnumerator Popups_CloseWhenTappingOutside()
        {
            yield return EnterFree();
            var free = Object.FindAnyObjectByType<FreeDrawMode>();
            var toolbar = free.Toolbar;
            var root = toolbar.Panel.parent;
            var backdrop = root.Find("Backdrop");
            Assert.IsNotNull(backdrop, "Thiếu lớp Backdrop");
            Vector2 outside = new Vector2(Screen.width * 0.8f, Screen.height * 0.5f);
            int strokes = free.Drawing.Strokes.Count;

            foreach (var open in new System.Action[] {
                () => toolbar.SetColorPanelOpen(true), () => toolbar.SetBackgroundPanelOpen(true), () => { } })
            {
                if (toolbar.AnyPopupOpen) toolbar.CloseAllPopups();
                yield return null;
                open();
                if (!toolbar.AnyPopupOpen) yield return Click(toolbar.Panel.Find("More"));   // ngăn "…"
                yield return null;
                Assert.IsTrue(toolbar.AnyPopupOpen);
                Assert.IsTrue(backdrop.gameObject.activeSelf, "Bảng mở thì Backdrop phải bật");
                yield return new WaitForSecondsRealtime(0.3f);
                // Điểm ngoài bảng đang mở: bên phải bảng nếu còn chỗ, không thì phía dưới
                foreach (var name in new[] { "MoreTools", "ColorPalette", "BackgroundPicker" })
                {
                    var pnl = root.Find(name);
                    if (pnl == null || !pnl.gameObject.activeSelf) continue;
                    Rect rr = UIFactory.ScreenRect((RectTransform)pnl);
                    outside = rr.xMax + 60f < Screen.width
                        ? new Vector2((rr.xMax + Screen.width) * 0.5f, rr.center.y)
                        : new Vector2(rr.center.x, rr.yMin * 0.5f);
                }
                UiTestUtil.ClickAt(outside, backdrop.gameObject);   // Backdrop phải là thứ trên cùng ở ngoài bảng
                yield return null;
                yield return null;
                Assert.IsFalse(toolbar.AnyPopupOpen, "Chạm ra ngoài phải đóng bảng");
                Assert.IsFalse(backdrop.gameObject.activeSelf);
            }
            Assert.AreEqual(strokes, free.Drawing.Strokes.Count, "Chạm ra ngoài để đóng không được vẽ thêm nét");
        }

        [UnityTest]
        public IEnumerator BackgroundPicker_ChangesBackground()
        {
            yield return EnterFree();
            var free = Object.FindAnyObjectByType<FreeDrawMode>();
            var toolbar = free.Toolbar;
            var root = toolbar.Panel.parent;
            yield return Click(toolbar.Panel.Find("More"));
            var btn = root.Find("MoreTools/Background");
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Click(btn);
            var picker = root.Find("BackgroundPicker");
            Assert.IsNotNull(picker, "Thiếu bảng Ảnh nền");
            Assert.IsTrue(picker.gameObject.activeSelf, "Bảng Ảnh nền chưa mở");
            Assert.IsNotNull(picker.Find("Bg_photo"), "Thiếu ô Ảnh từ máy");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Click(picker.Find("Bg_grid"));
            Assert.IsFalse(picker.gameObject.activeSelf, "Chọn xong bảng phải đóng");
            yield return null;
            var bg = free.Background;
            Assert.AreEqual("grid", bg.Current);
            Assert.AreEqual("grid", GameSettings.Current.freeBackground, "Lựa chọn phải được lưu");
            var sr = bg.GetComponent<SpriteRenderer>();
            Assert.IsTrue(sr.enabled && sr.sprite != null, "Ảnh nền chưa hiện");
            var area = PlayArea.Instance.ContentRect;
            Assert.AreEqual(area.width, sr.bounds.size.x, 0.05f);
            Assert.AreEqual(area.height, sr.bounds.size.y, 0.05f);

            bg.Set(DrawingBackground.None);
            yield return null;
            Assert.IsFalse(sr.enabled);
            GameScene.Instance.Flow.ShowMainMenu();
            yield return null;
            Assert.IsFalse(sr.enabled, "Ra khỏi Tự do thì ảnh nền ẩn");
        }
    }
}
