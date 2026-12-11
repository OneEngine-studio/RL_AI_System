using System.Collections.Generic;
using System.Linq;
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

        static TacticType PickDefault(FakeContext ctx)
        {
            var tactics = EnemyArchetype.DefaultTactics();
            return tactics[UtilityScoring.Pick(tactics, ctx, -1, 1f)].Tactic;
        }

        static FakeContext Healthy(params (ConsiderationInput, float)[] values)
        {
            var ctx = new FakeContext { Values = { [ConsiderationInput.Health] = 1f, [ConsiderationInput.AmmoFraction] = 1f, [ConsiderationInput.FlankCooldown] = 1f } };
            foreach (var (i, v) in values) ctx.Values[i] = v;
            return ctx;
        }

        [Test] public void Default_PatrolsWhenNothingIsGoingOn() => Assert.AreEqual(TacticType.Patrol, PickDefault(Healthy()));

        [Test]
        public void Default_InvestigatesWhenOnlyHeard() =>
            Assert.AreEqual(TacticType.Investigate, PickDefault(Healthy((ConsiderationInput.HasInvestigatePoint, 1f))));

        [Test]
        public void Default_EngagesInOpen_TakesCoverWhenAvailable()
        {
            var seen = new[] { (ConsiderationInput.TargetDetected, 1f), (ConsiderationInput.TargetVisible, 1f), (ConsiderationInput.TimeSinceSeen, 0f) };
            Assert.AreEqual(TacticType.Engage, PickDefault(Healthy(seen)));
            var withCover = new List<(ConsiderationInput, float)>(seen) { (ConsiderationInput.CoverAvailable, 1f) };
            Assert.AreEqual(TacticType.HoldCover, PickDefault(Healthy(withCover.ToArray())));
        }

        [Test]
        public void Default_SuppressesJustAfterLosingSight_ThenFlanks()
        {
            Assert.AreEqual(TacticType.Suppress, PickDefault(Healthy((ConsiderationInput.TargetDetected, 1f), (ConsiderationInput.TimeSinceSeen, 0.15f))));
            Assert.AreEqual(TacticType.Flank, PickDefault(Healthy((ConsiderationInput.TargetDetected, 1f), (ConsiderationInput.TimeSinceSeen, 0.5f))));
        }

        [Test]
        public void Roles_FlankerFlanksInSight_SuppressorPinsAfterLosingIt_RusherPushes()
        {
            var seen = new[] { (ConsiderationInput.TargetDetected, 1f), (ConsiderationInput.TargetVisible, 1f), (ConsiderationInput.CoverAvailable, 1f) };
            Assert.AreEqual(TacticType.HoldCover, PickDefault(Healthy(seen)), "no role: take cover");
            Assert.AreEqual(TacticType.Flank, PickDefault(Healthy(seen.Append((ConsiderationInput.RoleFlanker, 1f)).ToArray())));
            Assert.AreEqual(TacticType.SquadPush, PickDefault(Healthy(seen.Append((ConsiderationInput.RoleRusher, 1f)).ToArray())));
            Assert.AreEqual(TacticType.Suppress, PickDefault(Healthy((ConsiderationInput.RoleSuppressor, 1f), (ConsiderationInput.TargetDetected, 1f),
                                                                     (ConsiderationInput.TimeSinceSeen, 0.5f))), "suppressor keeps pinning instead of flanking");
        }

        [Test]
        public void SquadPush_EveryoneHealthyPushes_HurtStillRetreats()
        {
            var push = new[] { (ConsiderationInput.TargetDetected, 1f), (ConsiderationInput.TargetVisible, 1f), (ConsiderationInput.CoverAvailable, 1f), (ConsiderationInput.SquadPush, 1f) };
            Assert.AreEqual(TacticType.SquadPush, PickDefault(Healthy(push)));
            Assert.AreEqual(TacticType.Retreat, PickDefault(Healthy(push.Append((ConsiderationInput.Health, 0.2f)).ToArray())));
        }

        [Test]
        public void Default_RetreatsWhenHurt() =>
            Assert.AreEqual(TacticType.Retreat, PickDefault(Healthy((ConsiderationInput.TargetDetected, 1f), (ConsiderationInput.TargetVisible, 1f),
                                                                    (ConsiderationInput.CoverAvailable, 1f), (ConsiderationInput.Health, 0.2f))));
    }
}
