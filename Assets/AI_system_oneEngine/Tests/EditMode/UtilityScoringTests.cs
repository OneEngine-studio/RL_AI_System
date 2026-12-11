using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace OneEngine.HybridAI.Tests
{
    public class UtilityScoringTests
    {
        sealed class FakeContext : IUtilityContext
        {
            public readonly Dictionary<ConsiderationInput, float> Values = new Dictionary<ConsiderationInput, float>();
            public float ReadInput(ConsiderationInput input) => Values.TryGetValue(input, out var v) ? v : 0f;
        }

        static TacticDefinition Def(float weight, params ConsiderationInput[] inputs)
        {
            var d = new TacticDefinition { Weight = weight };
            foreach (var i in inputs) d.Considerations.Add(new Consideration(i, AnimationCurve.Linear(0f, 0f, 1f, 1f)));
            return d;
        }

        [Test] public void NoConsiderations_ScoresWeight() => Assert.AreEqual(0.3f, UtilityScoring.Score(Def(0.3f), new FakeContext()), 1e-5f);

        [Test]
        public void SingleConsideration_IsNotCompensated()
        {
            var ctx = new FakeContext { Values = { [ConsiderationInput.Awareness] = 0.5f } };
            Assert.AreEqual(0.5f, UtilityScoring.Score(Def(1f, ConsiderationInput.Awareness), ctx), 1e-5f);
        }

        [Test]
        public void Compensation_LiftsMultiConsiderationProduct()
        {
            var ctx = new FakeContext { Values = { [ConsiderationInput.Awareness] = 0.5f, [ConsiderationInput.Health] = 0.5f, [ConsiderationInput.AmmoFraction] = 0.5f } };
            float s = UtilityScoring.Score(Def(1f, ConsiderationInput.Awareness, ConsiderationInput.Health, ConsiderationInput.AmmoFraction), ctx);
            Assert.Greater(s, 0.125f); // raw product
            Assert.Less(s, 0.5f);
        }

        [Test]
        public void AnyZero_Vetoes()
        {
            var ctx = new FakeContext { Values = { [ConsiderationInput.Awareness] = 1f, [ConsiderationInput.Health] = 0f } };
            Assert.AreEqual(0f, UtilityScoring.Score(Def(1f, ConsiderationInput.Awareness, ConsiderationInput.Health), ctx));
        }

        [Test]
        public void Inertia_KeepsCurrentOnNearTie_ButNotAgainstClearWinner()
        {
            var defs = new List<TacticDefinition> { Def(0.50f), Def(0.52f) };
            Assert.AreEqual(0, UtilityScoring.Pick(defs, new FakeContext(), 0, 1.1f));
            defs[1].Weight = 0.8f;
            Assert.AreEqual(1, UtilityScoring.Pick(defs, new FakeContext(), 0, 1.1f));
        }

        [Test]
        public void DefaultArchetype_EngagesWhenDetected_InvestigatesWhenOnlyHeard()
        {
            var tactics = EnemyArchetype.DefaultTactics();
            var heard = new FakeContext { Values = { [ConsiderationInput.HasInvestigatePoint] = 1f } };
            Assert.AreEqual(TacticType.Investigate, tactics[UtilityScoring.Pick(tactics, heard, -1, 1f)].Tactic);
            var seen = new FakeContext { Values = { [ConsiderationInput.TargetDetected] = 1f, [ConsiderationInput.TimeSinceSeen] = 0f, [ConsiderationInput.HasInvestigatePoint] = 1f } };
            Assert.AreEqual(TacticType.Engage, tactics[UtilityScoring.Pick(tactics, seen, -1, 1f)].Tactic);
            Assert.AreEqual(TacticType.Patrol, tactics[UtilityScoring.Pick(tactics, new FakeContext(), -1, 1f)].Tactic);
        }
    }
}
