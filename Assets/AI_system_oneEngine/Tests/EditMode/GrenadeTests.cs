using NUnit.Framework;
using UnityEngine;

namespace OneEngine.HybridAI.Tests
{
    public class GrenadeTests
    {
        [Test]
        public void LaunchVelocity_LandsOnTargetAfterFlightTime()
        {
            Vector3 from = new Vector3(0f, 1.6f, 0f), to = new Vector3(3f, 0.9f, 15f), g = new Vector3(0f, -9.81f, 0f);
            const float t = 1.4f;
            Vector3 v = Grenade.LaunchVelocity(from, to, t, g);
            Vector3 landed = from + v * t + 0.5f * t * t * g;
            Assert.That(Vector3.Distance(landed, to), Is.LessThan(1e-3f));
            Assert.That(v.y, Is.GreaterThan(0f), "a lob goes up first");
        }
    }
}
