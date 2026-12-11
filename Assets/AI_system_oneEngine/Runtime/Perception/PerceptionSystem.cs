using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Registry of things AI can see, and the batched vision pass: cheap range/cone checks on the main thread,
    /// then one RaycastCommand job for every line-of-sight test.
    /// </summary>
    public static class PerceptionSystem
    {
        static readonly List<ITargetable> targets = new List<ITargetable>();
        static readonly List<(AIBrain brain, ITargetable target, float rate)> requests = new List<(AIBrain, ITargetable, float)>();

        public static IReadOnlyList<ITargetable> Targets => targets;

        public static void RegisterTarget(ITargetable target) { if (!targets.Contains(target)) targets.Add(target); }
        public static void UnregisterTarget(ITargetable target) => targets.Remove(target);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { targets.Clear(); requests.Clear(); }

        public static bool IsAlive(ITargetable t) => t != null && !(t is Object o && o == null) && !(t.Damageable != null && t.Damageable.IsDead);

        // shortcut: each agent tracks one target (current, else nearest); upgrade to per-target meters for co-op.
        static ITargetable ChooseTarget(AIBrain brain)
        {
            var current = brain.Blackboard.Target;
            if (IsAlive(current)) return current;
            ITargetable best = null;
            float bestSqr = float.MaxValue;
            foreach (var t in targets)
            {
                if (!IsAlive(t)) continue;
                float sqr = (t.AimPoint - brain.EyePosition).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = t; }
            }
            return best;
        }

        public static void Run(List<AIBrain> brains, float now)
        {
            requests.Clear();
            foreach (var brain in brains)
            {
                var bb = brain.Blackboard;
                if (bb.Target != null && !IsAlive(bb.Target)) brain.Perceiver.Forget();

                var target = ChooseTarget(brain);
                float rate = 0f;
                if (target != null)
                {
                    var s = brain.Archetype.Perception;
                    Vector3 to = target.AimPoint - brain.EyePosition;
                    rate = DetectionMath.GainRate(s, Vector3.Angle(brain.EyeForward, to), to.magnitude,
                                                  target.IsCrouched, target.Velocity.sqrMagnitude > 0.25f);
                }
                if (rate > 0f) requests.Add((brain, target, rate));
                else brain.Perceiver.Integrate(target, false, 0f, now);
            }
            if (requests.Count == 0) return;

            var commands = new NativeArray<RaycastCommand>(requests.Count, Allocator.TempJob);
            var hits = new NativeArray<RaycastHit>(requests.Count, Allocator.TempJob);
            try
            {
                for (int i = 0; i < requests.Count; i++)
                {
                    var (brain, target, _) = requests[i];
                    Vector3 eye = brain.EyePosition, to = target.AimPoint - eye;
                    var query = new QueryParameters(brain.Archetype.Perception.SightBlockers, false, QueryTriggerInteraction.Ignore, false);
                    commands[i] = new RaycastCommand(eye, to.normalized, query, to.magnitude);
                }
                RaycastCommand.ScheduleBatch(commands, hits, 8).Complete();

                for (int i = 0; i < requests.Count; i++)
                {
                    var (brain, target, rate) = requests[i];
                    var col = hits[i].collider;
                    bool visible = col == null || col.GetComponentInParent<ITargetable>() == target; // hitting the target itself counts
                    brain.Perceiver.Integrate(target, visible, rate, now);
                }
            }
            finally
            {
                commands.Dispose();
                hits.Dispose();
            }
        }
    }
}
