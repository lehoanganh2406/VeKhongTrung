using NUnit.Framework;
using VeCuChiTay.Online;

namespace VeCuChiTay.Tests
{
    /// <summary>Luật thắng thua phải TRÙNG với server (server/nakama/src/match.ts decideWinner).</summary>
    public class DuelRulesTests
    {
        static SideScore S(float ms, float p) => new SideScore { FirstRecognizedMs = ms, FinalProb = p };

        [Test]
        public void RecognizedBeatsNotRecognized()
        {
            Assert.AreEqual(0, DuelRules.Decide(S(9000, 0.6f), S(-1, 0.9f)));
            Assert.AreEqual(1, DuelRules.Decide(S(-1, 0.9f), S(15000, 0.55f)));
        }

        [Test]
        public void EarlierRecognitionWins()
        {
            Assert.AreEqual(0, DuelRules.Decide(S(3000, 0.6f), S(5000, 0.99f)));
            Assert.AreEqual(1, DuelRules.Decide(S(8000, 0.9f), S(4000, 0.7f)));
        }

        [Test]
        public void NearSimultaneous_ComparesProbability()
        {
            Assert.AreEqual(1, DuelRules.Decide(S(4000, 0.6f), S(4250, 0.9f)), "chênh ≤ 300 ms → so xác suất");
            Assert.AreEqual(-1, DuelRules.Decide(S(4000, 0.80f), S(4100, 0.81f)), "xác suất gần bằng → hòa");
        }

        [Test]
        public void NobodyRecognized_ComparesProbabilityOrDraw()
        {
            Assert.AreEqual(0, DuelRules.Decide(S(-1, 0.4f), S(-1, 0.2f)));
            Assert.AreEqual(-1, DuelRules.Decide(S(-1, 0.10f), S(-1, 0.12f)));
        }

        [Test, Category("UnityOnly")]
        public void ParseResult_NullRecognizedBecomesMinusOne()
        {
            string json = "{\"matchId\":\"m\",\"prompt\":{\"id\":\"cat\",\"vi\":\"con mèo\"},\"winner\":\"a\",\"draw\":false," +
                          "\"reason\":\"ai\",\"players\":[{\"userId\":\"a\",\"name\":\"A\",\"firstRecognizedMs\":3250,\"finalProb\":0.9," +
                          "\"strokes\":[{\"x\":[1,2],\"y\":[3,4],\"t\":[0,10]}]},{\"userId\":\"b\",\"name\":\"B\",\"firstRecognizedMs\":null,\"finalProb\":0.1}]}";
            var r = DuelJson.ParseResult(json);
            Assert.IsTrue(r.Find("a").recognized);
            Assert.IsFalse(r.Find("b").recognized);
            Assert.AreEqual(-1f, r.Find("b").firstRecognizedMs);
            Assert.AreEqual(2, DuelJson.ToPoints(r.Find("a").strokes)[0].Count);
            Assert.AreEqual("b", r.Other("a").userId);
        }
    }
}
