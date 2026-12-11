using NUnit.Framework;

namespace OneEngine.HybridAI.Tests
{
    public class DetectionMathTests
    {
        readonly PerceptionSettings s = new PerceptionSettings();

        [Test] public void OutsidePeripheralCone_IsZero() => Assert.AreEqual(0f, DetectionMath.GainRate(s, s.PeripheralHalfAngle + 1f, 5f, false, false));
        [Test] public void BeyondSightRange_IsZero() => Assert.AreEqual(0f, DetectionMath.GainRate(s, 0f, s.SightRange + 1f, false, false));

        [Test]
        public void Central_IsFasterThanPeripheral() =>
            Assert.Greater(DetectionMath.GainRate(s, 10f, 5f, false, false), DetectionMath.GainRate(s, 50f, 5f, false, false));

        [Test]
        public void Closer_IsFaster() =>
            Assert.Greater(DetectionMath.GainRate(s, 0f, 2f, false, false), DetectionMath.GainRate(s, 0f, 25f, false, false));

        [Test]
        public void Crouching_IsSlower_Moving_IsFaster()
        {
            float baseRate = DetectionMath.GainRate(s, 0f, 5f, false, false);
            Assert.Less(DetectionMath.GainRate(s, 0f, 5f, true, false), baseRate);
            Assert.Greater(DetectionMath.GainRate(s, 0f, 5f, false, true), baseRate);
        }
    }
}
