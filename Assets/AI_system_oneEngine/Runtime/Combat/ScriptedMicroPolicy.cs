using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Hand-written combat micro: strafe, hold preferred range, burst up close, tap at range, reload when empty or out of sight.
    /// Always available; also the RL heuristic, demo source and evaluation baseline.
    /// </summary>
    public sealed class ScriptedMicroPolicy : IMicroPolicy
    {
        readonly System.Random rng;
        float nextStrafeSwitch;
        float strafeDir = 1f;

        public ScriptedMicroPolicy(int seed) { rng = new System.Random(seed); }

        float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);

        public MicroCommand Decide(in MicroContext ctx)
        {
            var cmd = new MicroCommand();
            var bb = ctx.Blackboard;
            var a = ctx.Archetype;
            if (bb.Target == null) return cmd;

            Vector3 to = bb.LastKnownPosition - ctx.Position;
            float dist = new Vector2(to.x, to.z).magnitude;

            if (ctx.Time >= nextStrafeSwitch)
            {
                strafeDir = rng.NextDouble() < 0.5 ? -1f : 1f;
                nextStrafeSwitch = ctx.Time + Range(0.8f, 2f);
            }
            // The body turns to face the aim point, so local forward is roughly towards the target.
            float rangeError = (dist - a.PreferredRange) / Mathf.Max(1f, a.PreferredRange);
            cmd.LocalMove = bb.HoldPosition ? Vector2.zero
                : new Vector2(bb.TargetVisible ? strafeDir : 0f, Mathf.Clamp(rangeError, -1f, 1f) * 0.6f);

            var w = ctx.Weapon;
            if (w != null)
            {
                bool empty = w.Ammo <= 0;
                bool canShoot = bb.FireAllowed && (bb.TargetVisible || bb.SuppressFire);
                // Reload when empty, or top up while we cannot shoot anyway (hidden in cover, target out of sight).
                cmd.Reload = !w.IsReloading && (empty || (!canShoot && w.Ammo < w.MagSize * 0.6f));
                if (canShoot && !empty && !w.IsReloading && dist <= a.MaxEngageRange)
                    cmd.Fire = !bb.TargetVisible || dist > a.PreferredRange ? FireMode.Tap : FireMode.Burst;
                cmd.Crouch = w.IsReloading; // take a knee to reload
            }

            float err = a.AimErrorDegrees * (0.5f + dist / Mathf.Max(1f, a.Perception.SightRange));
            cmd.AimOffset = new Vector2(Range(-err, err), Range(-err, err) * 0.5f);
            cmd.LeadTime = 0f; // lead comes only from projectile travel time (AimSolver)
            return cmd;
        }
    }
}
