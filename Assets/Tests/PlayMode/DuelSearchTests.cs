using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VeCuChiTay.AI;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.Online;
using VeCuChiTay.UI;

using static VeCuChiTay.Tests.UiTestUtil;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// PlayMode Thách đấu: màn tìm trận ĐẾM LÊN từ 1 giây (không đếm ngược), tới mốc ngẫu nhiên thì ghép BOT; trong trận
    /// có hai nút Bút / Tẩy (bấm để chọn công cụ, Tẩy mở bảng cỡ tẩy) và thẻ "Hình mẫu" ở góc.
    /// </summary>
    public class DuelSearchTests
    {
        [UnityTest]
        public IEnumerator Search_CountsUp_ThenBot_WithEraserAndSample()
        {
            FakeAccountBackend.Reset();
            yield return UiTestUtil.LoadMainAsGuest();
            var clf = DrawingClassifier.Instance;
            yield return UiTestUtil.WaitUntil(() => clf != null && clf.IsReady, 30f, "Model AI chưa sẵn sàng (cần cho bot offline)");
            GameScene.Instance.Flow.StartMode("duel");
            yield return new WaitForSecondsRealtime(0.8f);
            var duel = GameScene.Instance.Duel;
            var lobby = Object.FindAnyObjectByType<DuelLobbyUI>();
            Assert.AreEqual(DuelController.State.Lobby, duel.Current);
            StringAssert.Contains("Điểm hạng", lobby.RankText, "Sảnh Thách đấu phải hiện điểm hạng hiện có");

            yield return UiTestUtil.Click("DuelLobbyScreen/DuelLobby/ProfileCard/OfflineBotButton");
            Assert.AreEqual(DuelController.State.Searching, duel.Current);
            Assert.That(duel.BotWaitSeconds, Is.InRange(GameConfig.OfflineSearchMin, GameConfig.OfflineSearchMax));
            StringAssert.Contains("1s", lobby.SearchText, "Bắt đầu đếm từ 1 giây");
            yield return new WaitForSecondsRealtime(1.1f);
            if (duel.Current == DuelController.State.Searching)
                StringAssert.Contains("2s", lobby.SearchText, "Đồng hồ phải ĐẾM LÊN");

            yield return UiTestUtil.WaitUntil(() => duel.Current == DuelController.State.Playing, 10f, "Hết mốc chờ phải ghép với bot");
            Assert.GreaterOrEqual(duel.SearchTime, duel.BotWaitSeconds - 0.05f, "Không vào trận trước mốc ngẫu nhiên");
            var ui = Object.FindAnyObjectByType<TimedDrawUI>();
            Assert.IsTrue(ui.EraserButton.gameObject.activeInHierarchy, "Thách đấu phải có nút Cục tẩy");
            yield return UiTestUtil.WaitUntil(() => ui.SampleCard.gameObject.activeInHierarchy, 5f, "Phải hiện thẻ Hình mẫu ở góc");
            Assert.IsTrue(ui.SampleIsPhoto, "Hình mẫu là ảnh minh họa màu của đề (Resources/AI/Samples)");

            var drawing = Object.FindAnyObjectByType<DrawingManager>();
            yield return UiTestUtil.WaitUntil(() => drawing.InputEnabled, 8f, "Đếm ngược xong phải vẽ được");
            Assert.IsTrue(ui.PenButton.Selected, "Vào trận: đang dùng Bút");
            yield return Click(ui.EraserButton.transform);
            Assert.IsTrue(drawing.Eraser, "Bấm Tẩy → chuyển sang tẩy");
            Assert.IsTrue(ui.EraserButton.Selected && !ui.PenButton.Selected);
            Assert.IsTrue(ui.EraserSizePanelOpen, "Bấm Tẩy → mở bảng cỡ tẩy");
            int last = GameConfig.EraserRadii.Length - 1;
            yield return Click(ui.EraserSizePanel.Find("EraserSize" + last));
            Assert.AreEqual(GameConfig.EraserRadii[last], drawing.EraserRadius, 1e-4f, "Chọn cỡ tẩy lớn nhất");
            Assert.IsFalse(ui.EraserSizePanelOpen, "Chọn cỡ xong bảng tự đóng");
            yield return Click(ui.EraserButton.transform);
            Assert.IsTrue(drawing.Eraser, "Bấm Tẩy lần nữa KHÔNG tắt tẩy (chỉ mở lại bảng cỡ)");
            yield return Click(ui.PenButton.transform);
            Assert.IsFalse(drawing.Eraser, "Bấm Bút → quay về vẽ");
            Assert.IsTrue(ui.PenButton.Selected && !ui.EraserButton.Selected);
            Assert.IsFalse(ui.EraserSizePanelOpen);

            yield return Click(ui.TopBar.Find("BackButton"));
            Assert.AreEqual(DuelController.State.Lobby, duel.Current);
            Assert.IsFalse(drawing.Eraser);
        }
    }
}
