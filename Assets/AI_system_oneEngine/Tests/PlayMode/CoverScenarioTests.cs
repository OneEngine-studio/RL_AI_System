using System;
using System.Collections;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace OneEngine.HybridAI.Tests
{
    public class CoverScenarioTests
    {
        GameObject arena, enemy, target;

        [TearDown]
        public void TearDown()
        {
            foreach (var go in new[] { arena, enemy, target }) if (go != null) UnityEngine.Object.Destroy(go);
            NavMesh.RemoveAllNavMeshData();
        }

        static IEnumerator WaitUntil(Func<bool> condition, float timeout, Func<string> failMessage)
        {
            float end = Time.time + timeout;
            while (!condition() && Time.time < end) yield return null;
            Assert.IsTrue(condition(), failMessage());
        }

        [UnityTest]
        public IEnumerator Enemy_UnderFire_MovesIntoProtectingCover()
        {
            arena = new GameObject("Arena");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(arena.transform);
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); // high cover between enemy and target
            wall.transform.SetParent(arena.transform);
            wall.transform.position = new Vector3(0f, 0.8f, 0f);
            wall.transform.localScale = new Vector3(4f, 1.6f, 0.5f);
            var surface = arena.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.BuildNavMesh();
            var registry = arena.AddComponent<CoverRegistry>();
            Assert.Greater(registry.Bake(), 0, "cover bake found no nodes");

            target = new GameObject("Target");
            target.transform.position = new Vector3(0f, 0f, 9f);
            var col = target.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            target.AddComponent<Health>();
            target.AddComponent<TestTarget>();

            enemy = HybridEnemyFactory.Create(new Vector3(4f, 0f, -3f)); // past the wall's end, in the open
            var brain = enemy.GetComponent<AIBrain>();
            yield return null;

            // The target shoots the enemy: it now knows where the shooter is and should get behind the wall.
            enemy.GetComponent<Health>().ApplyDamage(new DamageInfo
            {
                Amount = 5f,
                Point = brain.EyePosition,
                Direction = (enemy.transform.position - target.transform.position).normalized,
                Instigator = target,
            });

            yield return WaitUntil(() => brain.Blackboard.Tactic == TacticType.HoldCover, 4f, () => $"enemy did not choose cover: tactic {brain.Blackboard.Tactic}, awareness {brain.Blackboard.Awareness:F2}, " +
                $"detected {brain.Blackboard.TargetDetected}, targets {PerceptionSystem.Targets.Count}, pos {enemy.transform.position}, " +
                $"eyeFwd {brain.EyeForward}, eye {brain.EyePosition}, cover nodes {registry.Nodes.Count}");
            yield return WaitUntil(() => brain.Blackboard.InCover, 8f, () => $"enemy never reached its cover node (tactic {brain.Blackboard.Tactic}, pos {enemy.transform.position}, goal {brain.Blackboard.MoveGoal}, " +
                $"onNavMesh {enemy.GetComponent<NavMeshAgent>().isOnNavMesh}, vel {enemy.GetComponent<NavMeshAgent>().velocity}, timeScale {Time.timeScale}, " +
                $"captureDt {Time.captureDeltaTime}, t {Time.time:F1}, suppression {brain.Blackboard.Suppression:F2}, hp {brain.Health.Health01:F2})");

            var node = registry.Nodes[brain.Blackboard.CoverIndex];
            Assert.Greater(node.ProtectionFrom(target.transform.position), 0.3f, "chosen cover does not face the target");
            Assert.Less(Vector3.Distance(enemy.transform.position, node.Position), 1.5f, "enemy is not at its cover node");
            Assert.AreSame(brain, registry.ReservedBy(brain.Blackboard.CoverIndex), "cover node not reserved by the enemy");
        }
    }
}
