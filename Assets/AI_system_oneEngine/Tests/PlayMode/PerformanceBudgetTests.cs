using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace OneEngine.HybridAI.Tests
{
    public class PerformanceBudgetTests
    {
        readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            NavMesh.RemoveAllNavMeshData();
        }

        // Budget from the plan: 30 active agents under 2 ms on the main thread, no steady-state GC allocations.
        // shortcut: measured in the editor (slower than a player build); profile a player build before shipping.
        [UnityTest]
        public IEnumerator ThirtyFightingAgents_StayInsideTheBudget()
        {
            var arena = new GameObject("Arena");
            spawned.Add(arena);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(arena.transform);
            floor.transform.localScale = new Vector3(8f, 1f, 8f);
            for (int i = 0; i < 12; i++)
            {
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.transform.SetParent(arena.transform);
                block.transform.position = new Vector3(-27f + i * 5f, i % 2 == 0 ? 0.5f : 1f, (i % 3 - 1) * 6f);
                block.transform.localScale = new Vector3(3f, i % 2 == 0 ? 1f : 2f, 0.5f);
            }
            var surface = arena.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.BuildNavMesh();
            Assert.Greater(arena.AddComponent<CoverRegistry>().Bake(), 0);

            var target = new GameObject("Target");
            spawned.Add(target);
            target.transform.position = new Vector3(0f, 0f, 20f);
            var col = target.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            target.AddComponent<Health>().SetMax(1e9f); // the fight must last the whole measurement
            target.AddComponent<TestTarget>();

            var squads = new SquadCoordinator[3];
            for (int s = 0; s < squads.Length; s++)
            {
                var sq = new GameObject("Squad" + s);
                spawned.Add(sq);
                squads[s] = sq.AddComponent<SquadCoordinator>();
            }
            var brains = new List<AIBrain>();
            for (int i = 0; i < 30; i++)
            {
                var e = HybridEnemyFactory.Create(new Vector3(-29f + i * 2f, 0f, -20f + (i % 3) * 2f));
                spawned.Add(e);
                var b = e.GetComponent<AIBrain>();
                squads[i % 3].Join(b);
                brains.Add(b);
            }
            yield return null;
            foreach (var b in brains) // everyone is in the fight from the start
                b.GetComponent<Health>().ApplyDamage(new DamageInfo
                {
                    Amount = 1f, Point = b.EyePosition, Instigator = target,
                    Direction = (b.Position - target.transform.position).normalized,
                });

            for (float warm = Time.time + 3f; Time.time < warm;) yield return null; // trees built, queries and caches warm

            var ms = new List<float>();
            long allocated = 0;
            int fighting = 0;
            for (float end = Time.time + 5f; Time.time < end;)
            {
                yield return null;
                ms.Add(AIManager.LastTickMilliseconds);
                allocated += AIManager.LastTickAllocatedBytes;
            }
            foreach (var b in brains) if (AIBrain.IsCombat(b.Blackboard.Tactic)) fighting++;
            ms.Sort();
            float median = ms[ms.Count / 2], p95 = ms[(int)(ms.Count * 0.95f)];
            Debug.Log($"[Perf] 30 agents ({fighting} in combat), {ms.Count} frames: median {median:F3} ms, p95 {p95:F3} ms, allocated {allocated} B");

            Assert.GreaterOrEqual(fighting, 20, "most agents should be fighting, or the measurement is meaningless");
            Assert.Less(median, 2f, $"median AI tick {median:F3} ms is over the 2 ms budget");
            Assert.AreEqual(0, allocated, $"AI tick allocated {allocated} bytes over {ms.Count} frames in steady state");
        }
    }
}
