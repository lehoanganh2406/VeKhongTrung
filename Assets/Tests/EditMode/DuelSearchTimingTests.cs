using NUnit.Framework;
using VeCuChiTay.Core;
using VeCuChiTay.UI;

namespace VeCuChiTay.Tests
{
    /// <summary>Tìm trận: đồng hồ đếm lên từ 1; mốc ghép bot ngẫu nhiên trong [MatchmakingBotMin, MatchmakingBotMax].</summary>
    public class DuelSearchTimingTests
    {
        [Test]
        public void SearchSeconds_StartsAtOne_AndCountsUp()
        {
            Assert.AreEqual(1, DuelLobbyUI.SearchSeconds(0f));
            Assert.AreEqual(1, DuelLobbyUI.SearchSeconds(0.99f));
            Assert.AreEqual(2, DuelLobbyUI.SearchSeconds(1f));
            Assert.AreEqual(43, DuelLobbyUI.SearchSeconds(42.5f), "không có giới hạn trên");
        }

        [Test]
        public void BotWait_IsRandom_WithinRange()
        {
            var rng = new System.Random(3);
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < 500; i++)
            {
                float w = GameConfig.RandomBotWait(rng);
                Assert.That(w, Is.InRange(GameConfig.MatchmakingBotMin, GameConfig.MatchmakingBotMax));
                min = System.Math.Min(min, w);
                max = System.Math.Max(max, w);
            }
            Assert.Less(min, GameConfig.MatchmakingBotMin + 1f, "phải trải khắp khoảng, không cố định một mốc");
            Assert.Greater(max, GameConfig.MatchmakingBotMax - 1f);
        }

        [Test]
        public void EveryDuelPrompt_HasColorSampleImage()
        {
            string root = System.IO.Path.Combine(UnityEngine.Application.dataPath, "StreamingAssets", "AI", "categories.json");
            var ids = System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText(root), "\"id\"\\s*:\\s*\"([a-z_]+)\"");
            Assert.Greater(ids.Count, 30);
            foreach (System.Text.RegularExpressions.Match m in ids)
            {
                string id = m.Groups[1].Value;
                Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.Texture2D>("AI/Samples/" + id), "thiếu ảnh hình mẫu: " + id);
            }
        }
    }
}
