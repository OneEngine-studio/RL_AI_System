using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace OneEngine.HybridAI
{
    public enum CoverHeight { Low, High }

    [Serializable]
    public struct CoverNode
    {
        public Vector3 Position;
        /// <summary>Horizontal unit direction from the node towards the obstacle that gives cover.</summary>
        public Vector3 Facing;
        public CoverHeight Height;
        public bool CanPeekLeft;
        public bool CanPeekRight;

        public const float PeekOffset = 0.7f;

        /// <summary>Right-hand side while facing the obstacle.</summary>
        public Vector3 Right => Vector3.Cross(Vector3.up, Facing);
        public Vector3 PeekPosition(bool left) => Position + Right * (left ? -PeekOffset : PeekOffset);

        /// <summary>Where to stand to shoot: the node itself for low cover, a peek spot for high cover.</summary>
        public Vector3 FirePosition => Height == CoverHeight.Low ? Position
            : CanPeekRight ? PeekPosition(false) : CanPeekLeft ? PeekPosition(true) : Position;

        /// <summary>0 = no protection from a threat at <paramref name="threat"/>, 1 = the obstacle is squarely between.</summary>
        public float ProtectionFrom(Vector3 threat)
        {
            Vector3 to = threat - Position;
            to.y = 0f;
            if (to.sqrMagnitude < 1e-4f) return 0f;
            return Mathf.Clamp01((Vector3.Dot(Facing, to.normalized) - 0.3f) / 0.7f);
        }
    }

    /// <summary>
    /// Scene cover points baked from the NavMesh: edge points with an obstacle within reach, classified low or high
    /// with the sides you can peek from. Also tracks which agent has claimed which node.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("OneEngine/Hybrid AI/Cover Registry")]
    public class CoverRegistry : MonoBehaviour
    {
        [SerializeField] List<CoverNode> nodes = new List<CoverNode>();

        [Header("Baking")]
        [SerializeField, Min(0.25f)] float sampleSpacing = 0.75f;
        [SerializeField, Min(0.25f)] float minNodeSpacing = 1.2f;
        [Tooltip("How far from a NavMesh edge a sample may be to count as an edge point.")]
        [SerializeField, Min(0.1f)] float maxEdgeDistance = 0.6f;
        [Tooltip("How far past the NavMesh edge to look for the obstacle (agent radius + margin).")]
        [SerializeField, Min(0.1f)] float obstacleReach = 1.2f;
        [SerializeField] float lowProbeHeight = 0.5f;
        [SerializeField] float highProbeHeight = 1.5f;
        [SerializeField] LayerMask obstacleMask = Physics.DefaultRaycastLayers;
        [Tooltip("Cover only this box around the transform (several registries side by side, e.g. training arenas). Off = the whole NavMesh.")]
        [SerializeField] bool limitToArea;
        [SerializeField] Vector3 areaSize = new Vector3(30f, 6f, 30f);

        readonly Dictionary<int, UnityEngine.Object> reservations = new Dictionary<int, UnityEngine.Object>();
        static readonly List<int> scratch = new List<int>();

        static readonly List<CoverRegistry> registries = new List<CoverRegistry>();

        /// <summary>The scene-wide registry (no area limit), or the most recently enabled one.</summary>
        public static CoverRegistry Active
        {
            get
            {
                for (int i = registries.Count - 1; i >= 0; i--) if (!registries[i].limitToArea) return registries[i];
                return registries.Count > 0 ? registries[registries.Count - 1] : null;
            }
        }

        /// <summary>The registry whose area contains <paramref name="position"/>, else the scene-wide one, else null.</summary>
        public static CoverRegistry For(Vector3 position)
        {
            CoverRegistry sceneWide = null;
            foreach (var r in registries)
            {
                if (!r.limitToArea) sceneWide = r;
                else if (r.Area.Contains(new Vector3(position.x, r.Area.center.y, position.z))) return r;
            }
            return sceneWide;
        }

        /// <summary>Drops every reservation held by <paramref name="owner"/> in every registry.</summary>
        public static void ReleaseAll(UnityEngine.Object owner)
        {
            foreach (var r in registries) r.Release(owner);
        }

        public IReadOnlyList<CoverNode> Nodes => nodes;
        public Bounds Area => new Bounds(transform.position, areaSize);

        /// <summary>Restrict this registry (and its bakes) to a box of <paramref name="size"/> around the transform.</summary>
        public void LimitTo(Vector3 size)
        {
            limitToArea = true;
            areaSize = size;
        }

        void OnEnable() { if (!registries.Contains(this)) registries.Add(this); }

        void OnDisable()
        {
            registries.Remove(this);
            reservations.Clear();
        }

        public bool IsReservedByOther(int index, UnityEngine.Object owner) =>
            reservations.TryGetValue(index, out var o) && o != null && o != owner;

        public UnityEngine.Object ReservedBy(int index) => reservations.TryGetValue(index, out var o) ? o : null;

        public void Reserve(int index, UnityEngine.Object owner)
        {
            Release(owner);
            reservations[index] = owner;
        }

        public void Release(UnityEngine.Object owner)
        {
            scratch.Clear();
            foreach (var kv in reservations) if (kv.Value == owner || kv.Value == null) scratch.Add(kv.Key);
            foreach (var k in scratch) reservations.Remove(k);
        }

        public bool AnyWithin(Vector3 position, float radius)
        {
            float sqr = radius * radius;
            foreach (var n in nodes) if ((n.Position - position).sqrMagnitude <= sqr) return true;
            return false;
        }

        /// <summary>Rebuilds the node list from the current NavMesh and physics scene. Returns the node count.</summary>
        public int Bake()
        {
            nodes.Clear();
            reservations.Clear();
            Physics.SyncTransforms(); // colliders moved this frame are otherwise invisible to the probes
            Bounds bounds;
            if (limitToArea) bounds = Area;
            else
            {
                var tri = NavMesh.CalculateTriangulation();
                if (tri.vertices.Length == 0) return 0;
                bounds = new Bounds(tri.vertices[0], Vector3.zero);
                foreach (var v in tri.vertices) bounds.Encapsulate(v);
            }

            // shortcut: samples one NavMesh level per column; stacked floors need per-level sampling.
            float sampleRadius = bounds.extents.y + 1f;
            float minSqr = minNodeSpacing * minNodeSpacing;
            for (float x = bounds.min.x; x <= bounds.max.x; x += sampleSpacing)
            for (float z = bounds.min.z; z <= bounds.max.z; z += sampleSpacing)
            {
                if (!NavMesh.SamplePosition(new Vector3(x, bounds.center.y, z), out var hit, sampleRadius, NavMesh.AllAreas)) continue;
                if (!NavMesh.FindClosestEdge(hit.position, out var edge, NavMesh.AllAreas) || edge.distance > maxEdgeDistance) continue;

                Vector3 facing = -edge.normal; // edge normals point into the walkable area
                facing.y = 0f;
                if (facing.sqrMagnitude < 1e-4f) continue;
                facing.Normalize();
                Vector3 pos = edge.position;

                bool tooClose = false;
                foreach (var n in nodes) if ((n.Position - pos).sqrMagnitude < minSqr) { tooClose = true; break; }
                if (tooClose || !Probe(pos, facing, lowProbeHeight)) continue;

                var node = new CoverNode
                {
                    Position = pos,
                    Facing = facing,
                    Height = Probe(pos, facing, highProbeHeight) ? CoverHeight.High : CoverHeight.Low,
                };
                if (node.Height == CoverHeight.High)
                {
                    node.CanPeekLeft = CanPeek(node, true);
                    node.CanPeekRight = CanPeek(node, false);
                }
                nodes.Add(node);
            }
            return nodes.Count;
        }

        public void Clear()
        {
            nodes.Clear();
            reservations.Clear();
        }

        bool Probe(Vector3 pos, Vector3 facing, float height) =>
            Physics.Raycast(pos + Vector3.up * height, facing, obstacleReach, obstacleMask, QueryTriggerInteraction.Ignore);

        bool CanPeek(in CoverNode node, bool left)
        {
            Vector3 p = node.PeekPosition(left);
            return !Probe(p, node.Facing, highProbeHeight)
                   && NavMesh.SamplePosition(p, out _, 0.3f, NavMesh.AllAreas)
                   && !Physics.Linecast(node.Position + Vector3.up * highProbeHeight, p + Vector3.up * highProbeHeight, obstacleMask, QueryTriggerInteraction.Ignore);
        }
    }
}
