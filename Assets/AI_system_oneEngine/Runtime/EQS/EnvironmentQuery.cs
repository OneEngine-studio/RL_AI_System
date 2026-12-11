using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace OneEngine.HybridAI
{
    /// <summary>Which candidate positions to consider and how to weigh them. All weights are relative.</summary>
    [Serializable]
    public class PositionQuery
    {
        [Header("Candidates")]
        public bool UseCoverNodes = true;
        [Tooltip("Open points on a ring around the target (flanking, pushing).")]
        public bool UseOpenRing;
        [Min(1f)] public float SearchRadius = 15f;
        [Min(1f)] public float RingRadius = 9f;
        [Range(4, 32)] public int RingPoints = 12;

        [Header("Scoring weights")]
        [Min(0f)] public float Protection = 2f;
        [Min(0f)] public float LineOfSight = 1f;
        [Min(0f)] public float TargetDistance = 0.5f;
        [Min(0f)] public float TravelCost = 0.7f;
        [Min(0f)] public float FlankAngle;
        [Min(0f)] public float Danger = 1f;

        [Header("Distances")]
        [Min(0f)] public float PreferredTargetDistance = 12f;
        [Tooltip("Candidates closer than this to the target are rejected.")]
        [Min(0f)] public float MinTargetDistance = 4f;
    }

    public struct QueryCandidate
    {
        public Vector3 Position;
        /// <summary>Index into CoverRegistry.Nodes, or -1 for an open point.</summary>
        public int CoverIndex;
        public float Score;
    }

    /// <summary>Raw facts about one candidate, gathered by FindBest and turned into a score by Score.</summary>
    public struct CandidateFacts
    {
        public float Protection;      // 0..1
        public bool LineOfSight;      // can shoot the target from the fire position
        public float TargetDistance;  // metres
        public float TravelDistance;  // metres, straight line
        public float FlankAngle;      // degrees from the target's facing, 180 = behind it
        public float Danger;          // 0..1
        public float Crowding;        // 0..1, how close to a squadmate's position or destination
    }

    /// <summary>
    /// Environment Query System: gathers cover nodes and open ring points, checks line of sight in one batched
    /// raycast job, scores them, then confirms the best few are reachable on the NavMesh.
    /// </summary>
    public static class EnvironmentQuery
    {
        const int ReachabilityChecks = 3;
        /// <summary>Squadmates within this distance of a candidate make it less attractive.</summary>
        public const float SquadSpacing = 3f;

        static readonly List<QueryCandidate> candidates = new List<QueryCandidate>();
        static readonly List<CandidateFacts> facts = new List<CandidateFacts>();
        static readonly List<Vector3> firePositions = new List<Vector3>();
        static NavMeshPath path;

        /// <summary>Weighted average of the normalised facts, 0..1. Negative means rejected.</summary>
        public static float Score(PositionQuery q, in CandidateFacts f)
        {
            if (f.TargetDistance < q.MinTargetDistance) return -1f;
            float total = q.Protection + q.LineOfSight + q.TargetDistance + q.TravelCost + q.FlankAngle + q.Danger;
            if (total <= 0f) return 0f;
            float pref = Mathf.Max(0.01f, q.PreferredTargetDistance);
            float s = q.Protection * f.Protection
                      + q.LineOfSight * (f.LineOfSight ? 1f : 0f)
                      + q.TargetDistance * (1f - Mathf.Clamp01(Mathf.Abs(f.TargetDistance - pref) / pref))
                      + q.TravelCost * (1f - Mathf.Clamp01(f.TravelDistance / Mathf.Max(0.01f, q.SearchRadius)))
                      + q.FlankAngle * Mathf.Clamp01(f.FlankAngle / 180f)
                      + q.Danger * (1f - Mathf.Clamp01(f.Danger));
            return s / total * (1f - 0.5f * Mathf.Clamp01(f.Crowding));
        }

        /// <summary>
        /// Best reachable position for <paramref name="brain"/> against a threat at <paramref name="threatPosition"/>
        /// looking along <paramref name="threatLook"/>. Every scored candidate is written to <paramref name="debugOut"/>.
        /// </summary>
        public static bool FindBest(AIBrain brain, PositionQuery q, ITargetable target, Vector3 threatPosition, Vector3 threatLook,
                                    List<QueryCandidate> debugOut, out QueryCandidate best)
        {
            best = default;
            candidates.Clear();
            facts.Clear();
            firePositions.Clear();
            Vector3 self = brain.Position;
            var registry = CoverRegistry.For(self);

            if (q.UseCoverNodes && registry != null)
            {
                float sqr = q.SearchRadius * q.SearchRadius;
                var nodes = registry.Nodes;
                for (int i = 0; i < nodes.Count; i++)
                {
                    var n = nodes[i];
                    if ((n.Position - self).sqrMagnitude > sqr || registry.IsReservedByOther(i, brain)) continue;
                    candidates.Add(new QueryCandidate { Position = n.Position, CoverIndex = i });
                    firePositions.Add(n.FirePosition);
                    facts.Add(new CandidateFacts { Protection = n.ProtectionFrom(threatPosition) });
                }
            }
            if (q.UseOpenRing)
            {
                for (int i = 0; i < q.RingPoints; i++)
                {
                    float a = i * Mathf.PI * 2f / q.RingPoints;
                    Vector3 p = threatPosition + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * q.RingRadius;
                    if (!NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas)) continue;
                    candidates.Add(new QueryCandidate { Position = hit.position, CoverIndex = -1 });
                    firePositions.Add(hit.position);
                    facts.Add(default);
                }
            }
            debugOut?.Clear();
            if (candidates.Count == 0) return false;

            BatchLineOfSight(target, threatPosition, brain.Archetype.Perception.SightBlockers);

            Vector3 look = threatLook;
            look.y = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                var f = facts[i];
                Vector3 fromThreat = candidates[i].Position - threatPosition;
                f.TargetDistance = new Vector2(fromThreat.x, fromThreat.z).magnitude;
                f.TravelDistance = Vector3.Distance(self, candidates[i].Position);
                fromThreat.y = 0f;
                f.FlankAngle = look.sqrMagnitude > 1e-4f && fromThreat.sqrMagnitude > 1e-4f ? Vector3.Angle(look, fromThreat) : 90f;
                f.Danger = DangerMap.Sample(candidates[i].Position);
                f.Crowding = Crowding(brain, candidates[i].Position);
                var c = candidates[i];
                c.Score = Score(q, f);
                candidates[i] = c;
            }

            candidates.Sort((a, b) => b.Score.CompareTo(a.Score));
            debugOut?.AddRange(candidates);

            if (path == null) path = new NavMeshPath();
            for (int i = 0; i < candidates.Count && i < ReachabilityChecks; i++)
            {
                if (candidates[i].Score < 0f) break;
                if (NavMesh.CalculatePath(self, candidates[i].Position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                {
                    best = candidates[i];
                    return true;
                }
            }
            return false;
        }

        static float Crowding(AIBrain brain, Vector3 p)
        {
            if (brain.Squad == null) return 0f;
            float closest = float.MaxValue;
            foreach (var m in brain.Squad.Members)
            {
                if (m == brain) continue;
                closest = Mathf.Min(closest, Vector3.Distance(p, m.Position));
                if (AIBrain.IsCombat(m.Blackboard.Tactic)) closest = Mathf.Min(closest, Vector3.Distance(p, m.Blackboard.MoveGoal));
            }
            return 1f - Mathf.Clamp01(closest / SquadSpacing);
        }

        static void BatchLineOfSight(ITargetable target, Vector3 threatPosition, LayerMask blockers)
        {
            int n = firePositions.Count;
            var commands = new NativeArray<RaycastCommand>(n, Allocator.TempJob);
            var hits = new NativeArray<RaycastHit>(n, Allocator.TempJob);
            try
            {
                var query = new QueryParameters(blockers, false, QueryTriggerInteraction.Ignore, false);
                for (int i = 0; i < n; i++)
                {
                    Vector3 eye = firePositions[i] + Vector3.up * 1.5f, to = threatPosition - eye;
                    commands[i] = new RaycastCommand(eye, to.normalized, query, to.magnitude);
                }
                RaycastCommand.ScheduleBatch(commands, hits, 8).Complete();
                for (int i = 0; i < n; i++)
                {
                    var col = hits[i].collider;
                    var f = facts[i];
                    f.LineOfSight = col == null || (target != null && col.GetComponentInParent<ITargetable>() == target);
                    facts[i] = f;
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
