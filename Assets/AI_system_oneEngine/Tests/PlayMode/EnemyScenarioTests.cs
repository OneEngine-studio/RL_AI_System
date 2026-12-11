using System;
using System.Collections;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace OneEngine.HybridAI.Tests
{
    public class EnemyScenarioTests
    {
        GameObject floor, enemy, target;

        [TearDown]
        public void TearDown()
        {
            foreach (var go in new[] { floor, enemy, target }) if (go != null) UnityEngine.Object.Destroy(go);
            NavMesh.RemoveAllNavMeshData();
        }

        static IEnumerator WaitUntil(Func<bool> condition, float timeout, string failMessage)
        {
            float end = Time.time + timeout;
            while (!condition() && Time.time < end) yield return null;
            Assert.IsTrue(condition(), failMessage);
        }

        [UnityTest]
        public IEnumerator Enemy_InvestigatesGunshot_ThenEngagesAndKillsVisibleTarget()
        {
            floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = new Vector3(3f, 1f, 3f); // 30 x 30 m
            var surface = floor.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.BuildNavMesh();

            enemy = HybridEnemyFactory.Create(new Vector3(0f, 0f, -4f)); // faces +Z
            var brain = enemy.GetComponent<AIBrain>();
            yield return null;

            // A gunshot behind the enemy, out of its view: it should go and investigate.
            SoundStimulusBus.Emit(new Stimulus { Type = StimulusType.Gunshot, Position = new Vector3(0f, 0f, -12f), Radius = 30f });
            yield return WaitUntil(() => brain.Blackboard.Tactic == TacticType.Investigate, 2f, "enemy did not investigate the gunshot");

            // A target near the gunshot comes into view as the enemy turns: it should engage and kill it.
            target = new GameObject("Target");
            target.transform.position = new Vector3(1.5f, 0f, -11f);
            var col = target.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            var health = target.AddComponent<Health>();
            target.AddComponent<TestTarget>();

            yield return WaitUntil(() => brain.Blackboard.Tactic == TacticType.Engage, 6f, "enemy did not engage the visible target");
            yield return WaitUntil(() => health.IsDead, 15f, $"target survived with {health.Current} hp");
        }
    }
}
