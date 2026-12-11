using NUnit.Framework;
using UnityEngine;

namespace OneEngine.HybridAI.Tests
{
    public class AimSolverTests
    {
        [Test]
        public void Hitscan_StationaryTarget_AimsAtTarget() =>
            Assert.That(Vector3.Distance(AimSolver.PredictAimPoint(Vector3.zero, new Vector3(0, 0, 10), Vector3.zero, 0f, 0f), new Vector3(0, 0, 10)), Is.LessThan(1e-4f));

        [Test]
        public void Hitscan_ExtraLead_LeadsByVelocityTimesTime()
        {
            var p = AimSolver.PredictAimPoint(Vector3.zero, new Vector3(0, 0, 10), new Vector3(4, 0, 0), 0f, 0.25f);
            Assert.That(Vector3.Distance(p, new Vector3(1, 0, 10)), Is.LessThan(1e-4f));
        }

        [Test]
        public void Projectile_InterceptPoint_IsReachedAtTravelTime()
        {
            Vector3 rel = new Vector3(0, 0, 30), vel = new Vector3(5, 0, -2);
            const float speed = 40f;
            float t = AimSolver.InterceptTime(rel, vel, speed);
            Assert.Greater(t, 0f);
            Assert.AreEqual(speed * t, (rel + vel * t).magnitude, 1e-3f);
        }

        [Test]
        public void Projectile_TargetFasterThanBullet_FallsBackToDistanceOverSpeed()
        {
            float t = AimSolver.InterceptTime(new Vector3(0, 0, 10), new Vector3(0, 0, 50), 20f);
            Assert.AreEqual(0.5f, t, 1e-4f);
        }

        [Test]
        public void ApplyOffset_RotatesByYaw_KeepsDistance()
        {
            Vector3 point = new Vector3(0, 0, 10);
            Vector3 shifted = AimSolver.ApplyOffset(Vector3.zero, point, new Vector2(5f, 0f));
            Assert.AreEqual(5f, Vector3.Angle(point, shifted), 1e-3f);
            Assert.AreEqual(10f, shifted.magnitude, 1e-3f);
            Assert.Greater(shifted.x, 0f); // positive yaw turns right
        }
    }
}
