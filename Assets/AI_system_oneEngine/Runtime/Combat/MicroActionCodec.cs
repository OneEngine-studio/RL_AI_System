using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Maps MicroCommand to and from the RL action space, so the scripted policy (heuristic, demonstrations)
    /// and a trained policy speak the same format.
    /// Continuous: moveX, moveZ, lead, aimYaw, aimPitch (each -1..1). Discrete: Fire[None, Tap, Burst], Crouch[no, yes], Reload[no, yes].
    /// </summary>
    public static class MicroActionCodec
    {
        public const int ContinuousCount = 5;
        public static readonly int[] BranchSizes = { 3, 2, 2 };
        public const int FireBranch = 0, CrouchBranch = 1, ReloadBranch = 2;
        public const float MaxLeadSeconds = 0.6f;
        /// <summary>Aim correction the policy may apply on top of the lead point. Archetype aim error is added separately by AIBrain.</summary>
        public const float MaxAimOffsetDegrees = 3f;

        public static MicroCommand Decode(float[] continuous, int[] discrete)
        {
            return new MicroCommand
            {
                LocalMove = new Vector2(Clamp(continuous[0]), Clamp(continuous[1])), // the controller caps the length
                LeadTime = (Clamp(continuous[2]) + 1f) * 0.5f * MaxLeadSeconds,
                AimOffset = new Vector2(Clamp(continuous[3]), Clamp(continuous[4])) * MaxAimOffsetDegrees,
                Fire = (FireMode)Mathf.Clamp(discrete[FireBranch], 0, 2),
                Crouch = discrete[CrouchBranch] == 1,
                Reload = discrete[ReloadBranch] == 1,
            };
        }

        public static void Encode(in MicroCommand cmd, float[] continuous, int[] discrete)
        {
            continuous[0] = Clamp(cmd.LocalMove.x);
            continuous[1] = Clamp(cmd.LocalMove.y);
            continuous[2] = Clamp(cmd.LeadTime / MaxLeadSeconds * 2f - 1f);
            continuous[3] = Clamp(cmd.AimOffset.x / MaxAimOffsetDegrees);
            continuous[4] = Clamp(cmd.AimOffset.y / MaxAimOffsetDegrees);
            discrete[FireBranch] = (int)cmd.Fire;
            discrete[CrouchBranch] = cmd.Crouch ? 1 : 0;
            discrete[ReloadBranch] = cmd.Reload ? 1 : 0;
        }

        /// <summary>The macro layer allows a shot and the weapon can take it (fire action mask).</summary>
        public static bool CanFire(in MicroContext ctx)
        {
            var bb = ctx.Blackboard;
            var w = ctx.Weapon;
            return bb.FireAllowed && (bb.TargetVisible || bb.SuppressFire) && w != null && w.Ammo > 0 && !w.IsReloading;
        }

        /// <summary>Reloading would do something (reload action mask).</summary>
        public static bool CanReload(in MicroContext ctx) => ctx.Weapon != null && !ctx.Weapon.IsReloading && ctx.Weapon.Ammo < ctx.Weapon.MagSize;

        static float Clamp(float v) => Mathf.Clamp(v, -1f, 1f);
    }
}
