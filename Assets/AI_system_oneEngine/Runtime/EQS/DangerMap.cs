using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Shared, decaying grid of where incoming fire lands. Positions scored by queries avoid hot cells, and rounds passing
    /// close to an agent raise its suppression.
    /// </summary>
    public static class DangerMap
    {
        public const float CellSize = 2f;
        /// <summary>Seconds for danger to halve.</summary>
        public static float HalfLife = 4f;
        public const float SuppressionRadius = 2.5f;

        static readonly Dictionary<Vector2Int, (float value, float time)> cells = new Dictionary<Vector2Int, (float, float)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear() => cells.Clear();

        static Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.z / CellSize));

        public static float Sample(Vector3 position) => Sample(position, Time.time);
        public static float Sample(Vector3 position, float now) =>
            cells.TryGetValue(Cell(position), out var e) ? e.value * Mathf.Pow(0.5f, (now - e.time) / HalfLife) : 0f;

        public static void Add(Vector3 position, float amount) => Add(position, amount, Time.time);
        public static void Add(Vector3 position, float amount, float now) =>
            cells[Cell(position)] = (Mathf.Min(1f, Sample(position, now) + amount), now);

        /// <summary>
        /// Report a shot fired by a threat (the player). Marks the impact cell and suppresses agents the round passed near.
        /// Built-in adapters call this; custom player controllers should call it from their weapon.
        /// </summary>
        public static void ReportShot(Vector3 origin, Vector3 end, GameObject shooter)
        {
            Add(end, 0.35f);
            var shooterRoot = shooter != null ? shooter.transform.root : null;
            var brains = AIManager.Brains;
            for (int i = 0; i < brains.Count; i++)
            {
                var b = brains[i];
                if (shooterRoot != null && b.transform.root == shooterRoot) continue;
                float d = DistanceToSegment(b.EyePosition, origin, end);
                if (d >= SuppressionRadius) continue;
                var bb = b.Blackboard;
                bb.Suppression = Mathf.Min(1f, bb.Suppression + 0.25f * (1f - d / SuppressionRadius));
                Add(b.Position, 0.15f);
            }
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }
    }
}
