using NUnit.Framework;
using UnityEngine;

namespace OneEngine.HybridAI.Tests
{
    public class MicroActionCodecTests
    {
        readonly float[] c = new float[MicroActionCodec.ContinuousCount];
        readonly int[] d = new int[MicroActionCodec.BranchSizes.Length];

        MicroCommand RoundTrip(MicroCommand cmd)
        {
            MicroActionCodec.Encode(cmd, c, d);
            return MicroActionCodec.Decode(c, d);
        }

        [Test]
        public void ScriptedCommands_SurviveRoundTrip()
        {
            var cmd = new MicroCommand { LocalMove = new Vector2(-1f, 0.42f), LeadTime = 0.25f, AimOffset = new Vector2(1.5f, -0.75f), Fire = FireMode.Burst, Crouch = true, Reload = false };
            var back = RoundTrip(cmd);
            Assert.AreEqual(cmd.LocalMove.x, back.LocalMove.x, 1e-5f);
            Assert.AreEqual(cmd.LocalMove.y, back.LocalMove.y, 1e-5f);
            Assert.AreEqual(cmd.LeadTime, back.LeadTime, 1e-5f);
            Assert.AreEqual(cmd.AimOffset.x, back.AimOffset.x, 1e-5f);
            Assert.AreEqual(cmd.AimOffset.y, back.AimOffset.y, 1e-5f);
            Assert.AreEqual(cmd.Fire, back.Fire);
            Assert.AreEqual(cmd.Crouch, back.Crouch);
            Assert.AreEqual(cmd.Reload, back.Reload);
        }

        [Test]
        public void EveryDiscreteValue_RoundTrips()
        {
            foreach (FireMode f in System.Enum.GetValues(typeof(FireMode)))
                Assert.AreEqual(f, RoundTrip(new MicroCommand { Fire = f }).Fire);
            Assert.IsTrue(RoundTrip(new MicroCommand { Reload = true }).Reload);
        }

        [Test]
        public void PolicyOutputs_AreClampedToSafeRanges()
        {
            var cmd = MicroActionCodec.Decode(new[] { 5f, 5f, 9f, -9f, 9f }, new[] { 7, 1, 0 });
            Assert.AreEqual(new Vector2(1f, 1f), cmd.LocalMove);
            Assert.AreEqual(MicroActionCodec.MaxLeadSeconds, cmd.LeadTime, 1e-5f);
            Assert.AreEqual(-MicroActionCodec.MaxAimOffsetDegrees, cmd.AimOffset.x, 1e-5f);
            Assert.AreEqual(FireMode.Burst, cmd.Fire);
        }

        sealed class FakeWeapon : IWeaponHandler
        {
            public int Ammo { get; set; } = 30;
            public int MagSize => 30;
            public bool IsReloading { get; set; }
            public float ProjectileSpeed => 0f;
            public bool TryFire(FireMode m) => true;
            public void Reload() { }
            public event System.Action<ShotInfo> Fired { add { } remove { } }
        }

        static MicroContext Ctx(Blackboard bb, IWeaponHandler w) => new MicroContext(bb, Vector3.zero, Vector3.forward, 1f, w, null, 0f);

        [Test]
        public void Masks_FollowMacroPermissionAndWeaponState()
        {
            var bb = new Blackboard { FireAllowed = true, TargetVisible = true };
            var w = new FakeWeapon();
            Assert.IsTrue(MicroActionCodec.CanFire(Ctx(bb, w)));
            Assert.IsFalse(MicroActionCodec.CanReload(Ctx(bb, w)), "full magazine");

            bb.TargetVisible = false;
            Assert.IsFalse(MicroActionCodec.CanFire(Ctx(bb, w)), "no sight and no suppress order");
            bb.SuppressFire = true;
            Assert.IsTrue(MicroActionCodec.CanFire(Ctx(bb, w)));

            w.Ammo = 0;
            Assert.IsFalse(MicroActionCodec.CanFire(Ctx(bb, w)));
            Assert.IsTrue(MicroActionCodec.CanReload(Ctx(bb, w)));
            w.IsReloading = true;
            Assert.IsFalse(MicroActionCodec.CanReload(Ctx(bb, w)));

            bb.FireAllowed = false;
            w.Ammo = 30;
            w.IsReloading = false;
            Assert.IsFalse(MicroActionCodec.CanFire(Ctx(bb, w)), "macro layer holds fire");
        }
    }
}
