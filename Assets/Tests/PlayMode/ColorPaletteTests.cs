using System.Collections;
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
    /// PlayMode: Tự do → nút "Bảng màu" trong hộp bút mở bảng màu đầy đủ (GameConfig.FullPalette); bấm một ô màu → bảng
    /// đóng, bút vẽ đổi sang màu đó; bấm lại một cây bút sáp → về màu bút sáp.
    /// </summary>
    public class ColorPaletteTests
    {
        [UnityTest]
        public IEnumerator FullPalette_PicksAnyColor()
        {
            FakeAccountBackend.Reset();
            yield return UiTestUtil.LoadMainAsGuest();
            GameSettings.Current.autoRecognize = false;
            GameSettings.Current.aiGuess = false;
            var free = Object.FindAnyObjectByType<FreeDrawMode>();
            GameScene.Instance.Flow.StartFreeDraw();
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(free.Active, "Chưa vào Tự do");

            var toolbar = free.Toolbar;
            var paletteBtn = toolbar.Panel.Find("Palette");
            Assert.IsNotNull(paletteBtn, "Thiếu nút Bảng màu");
            var panel = toolbar.Panel.parent.Find("ColorPalette");
            Assert.IsNotNull(panel, "Thiếu bảng màu");
            Assert.IsFalse(panel.gameObject.activeSelf);

            yield return Click(paletteBtn);
            Assert.IsTrue(panel.gameObject.activeSelf, "Bảng màu chưa mở");
            Assert.AreEqual(GameConfig.FullPalette.Length, 60);
            int pick = 5 * GameConfig.FullPaletteColumns - 6;   // một màu da (hàng trung tính)
            var swatch = panel.Find("Swatch" + pick);
            Assert.IsNotNull(swatch);
            yield return new WaitForSecondsRealtime(0.4f);   // hiệu ứng mở bảng
            yield return Click(swatch);
            Assert.IsFalse(panel.gameObject.activeSelf, "Chọn màu xong bảng phải đóng");
            Assert.AreEqual(GameConfig.FullPalette[pick], free.Drawing.CurrentColor);

            yield return Click(toolbar.Panel.Find("Crayon1"));
            Assert.AreEqual(GameConfig.Palette[1], free.Drawing.CurrentColor);
        }
    }
}
