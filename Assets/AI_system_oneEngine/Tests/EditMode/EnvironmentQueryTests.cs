using NUnit.Framework;
using UnityEngine;

namespace OneEngine.HybridAI.Tests
{
    public class EnvironmentQueryTests
    {
        static CandidateFacts Facts(float protection = 0f, bool los = true, float targetDist = 12f, float travel = 5f, float flank = 90f, float danger = 0f) =>
            new CandidateFacts { Protection = protection, LineOfSight = los, TargetDistance = targetDist, TravelDistance = travel, FlankAngle = flank, Danger = danger };

        [Test]
        public void CoverQuery_PrefersProtectedPosition()
        {
            var q = ScriptableObject.CreateInstance<EnemyArchetype>().CoverQuery;
            Assert.Greater(EnvironmentQuery.Score(q, Facts(protection: 1f)), EnvironmentQuery.Score(q, Facts(protection: 0f)));
        }

        [Test]
        public void FlankQuery_PrefersSideAndRearOverFrontal()
        {
            var q = ScriptableObject.CreateInstance<EnemyArchetype>().FlankQuery;
            Assert.Greater(EnvironmentQuery.Score(q, Facts(flank: 150f)), EnvironmentQuery.Score(q, Facts(flank: 10f)));
        }

        [Test]
        public void TooCloseToTarget_IsRejected()
        {
            var q = new PositionQuery { MinTargetDistance = 4f };
            Assert.Less(EnvironmentQuery.Score(q, Facts(targetDist: 2f)), 0f);
        }

        [Test]
        public void Danger_LowersScore()
        {
            var q = new PositionQuery();
            Assert.Less(EnvironmentQuery.Score(q, Facts(danger: 1f)), EnvironmentQuery.Score(q, Facts(danger: 0f)));
        }

        [Test]
        public void Score_IsNormalised()
        {
            var q = new PositionQuery { FlankAngle = 1f };
            float best = EnvironmentQuery.Score(q, Facts(protection: 1f, los: true, targetDist: q.PreferredTargetDistance, travel: 0f, flank: 180f, danger: 0f));
            Assert.AreEqual(1f, best, 1e-4f);
        }

        [Test]
        public void CoverNode_ProtectsOnlyFromTheObstacleSide()
        {
            var node = new CoverNode { Position = Vector3.zero, Facing = Vector3.forward };
            Assert.AreEqual(1f, node.ProtectionFrom(new Vector3(0f, 0f, 10f)), 1e-4f);
            Assert.AreEqual(0f, node.ProtectionFrom(new Vector3(0f, 0f, -10f)));
            Assert.AreEqual(0f, node.ProtectionFrom(new Vector3(10f, 0f, 0f)));
        }

        [Test]
        public void DangerMap_DecaysByHalfPerHalfLife()
        {
            DangerMap.Clear();
            var p = new Vector3(3f, 0f, 3f);
            DangerMap.Add(p, 0.8f, 10f);
            Assert.AreEqual(0.8f, DangerMap.Sample(p, 10f), 1e-4f);
            Assert.AreEqual(0.4f, DangerMap.Sample(p, 10f + DangerMap.HalfLife), 1e-4f);
            Assert.AreEqual(0f, DangerMap.Sample(new Vector3(30f, 0f, 30f), 10f));
            DangerMap.Clear();
        }
    }
}
