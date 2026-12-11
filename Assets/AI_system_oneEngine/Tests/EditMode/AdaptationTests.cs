using NUnit.Framework;
using UnityEngine;

namespace OneEngine.HybridAI.Tests
{
    public class AdaptationTests
    {
        static AdaptationRule SprintRule()
        {
            var r = ScriptableObject.CreateInstance<AdaptationRule>();
            r.Stat = PlayerStat.SprintFraction;
            r.Above = true;
            r.Threshold = 0.4f;
            r.Multipliers.Add(new TacticMultiplier { Tactic = TacticType.Suppress, Multiplier = 1.3f });
            r.Multipliers.Add(new TacticMultiplier { Tactic = TacticType.Flank, Multiplier = 0.5f });
            return r;
        }

        static void Fight(PlayerTacticsTracker t, float seconds, float sprintShare)
        {
            for (float s = 0f; s < seconds; s += 0.1f) t.Sample(0.1f, s < seconds * sprintShare, false, 10f);
        }

        [Test]
        public void Tracker_ChangesOnlyAtEncounterEnd_ThenBlendsByEma()
        {
            var t = new PlayerTacticsTracker { Smoothing = 0.5f };
            Fight(t, 10f, 0.8f);
            Assert.AreEqual(0f, t.Get(PlayerStat.SprintFraction), "stats moved mid-encounter");

            Assert.IsTrue(t.CommitEncounter());
            Assert.AreEqual(0.8f, t.Get(PlayerStat.SprintFraction), 0.02f, "first encounter sets the baseline");
            Assert.AreEqual(0.25f, t.Get(PlayerStat.EngagementDistance), 0.01f); // 10 m / 40 m

            Fight(t, 10f, 0f);
            Assert.IsTrue(t.CommitEncounter());
            Assert.AreEqual(0.4f, t.Get(PlayerStat.SprintFraction), 0.02f, "EMA: halfway to the new encounter at smoothing 0.5");
            Assert.IsFalse(t.CommitEncounter(), "an empty encounter must not count");
            Assert.AreEqual(2, t.Encounters);
        }

        [Test]
        public void Rules_ApplyOnlyWhenTheStatCrossesTheThreshold()
        {
            var t = new PlayerTacticsTracker();
            var rules = new[] { SprintRule(), SprintRule() };
            var m = new float[AdaptationRule.TacticCount];

            AdaptationRule.Combine(rules, t, m);
            Assert.AreEqual(1f, m[(int)TacticType.Suppress], "no encounters yet: no adaptation");

            Fight(t, 10f, 0.9f);
            t.CommitEncounter();
            AdaptationRule.Combine(rules, t, m);
            Assert.AreEqual(1.69f, m[(int)TacticType.Suppress], 1e-4f, "matching rules multiply together");
            Assert.AreEqual(0.25f, m[(int)TacticType.Flank], 1e-4f);
            Assert.AreEqual(1f, m[(int)TacticType.Engage]);
        }

        [Test]
        public void Multipliers_ChangeWhichTacticWins()
        {
            var defs = new System.Collections.Generic.List<TacticDefinition>
            {
                new TacticDefinition { Tactic = TacticType.Engage, Weight = 1f },
                new TacticDefinition { Tactic = TacticType.Suppress, Weight = 0.9f },
            };
            var m = new float[AdaptationRule.TacticCount];
            for (int i = 0; i < m.Length; i++) m[i] = 1f;
            Assert.AreEqual(0, UtilityScoring.Pick(defs, null, -1, 1f, null, m));
            m[(int)TacticType.Suppress] = 1.3f;
            Assert.AreEqual(1, UtilityScoring.Pick(defs, null, -1, 1f, null, m));
        }
    }
}
