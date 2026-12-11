using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace OneEngine.HybridAI.Tests
{
    public class SquadScenarioTests
    {
        readonly List<GameObject> spawned = new List<GameObject>();
        readonly List<CalloutType> callouts = new List<CalloutType>();

        void OnCallout(AIBrain speaker, CalloutType type, string text) => callouts.Add(type);

        [TearDown]
        public void TearDown()
        {
            SquadCoordinator.CalloutRaised -= OnCallout;
            foreach (var go in spawned) if (go != null) UnityEngine.Object.Destroy(go);
            spawned.Clear();
            NavMesh.RemoveAllNavMeshData();
        }

        [UnityTest]
        public IEnumerator SquadSharesContact_SplitsRoles_FlanksAndNeverSharesCover()
        {
            var arena = new GameObject("Arena");
            spawned.Add(arena);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(arena.transform);
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); // hides the target from the whole squad
            wall.transform.SetParent(arena.transform);
            wall.transform.position = new Vector3(0f, 1f, 0f);
            wall.transform.localScale = new Vector3(8f, 2f, 0.5f);
            var surface = arena.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.BuildNavMesh();
            Assert.Greater(arena.AddComponent<CoverRegistry>().Bake(), 0);

            var target = new GameObject("Target");
            spawned.Add(target);
            target.transform.SetPositionAndRotation(new Vector3(0f, 0f, 8f), Quaternion.LookRotation(Vector3.back));
            var col = target.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            target.AddComponent<Health>();
            target.AddComponent<TestTarget>();

            var squadGo = new GameObject("Squad");
            spawned.Add(squadGo);
            var squad = squadGo.AddComponent<SquadCoordinator>();
            SquadCoordinator.CalloutRaised += OnCallout;
            var brains = new List<AIBrain>();
            foreach (float x in new[] { -3f, -1f, 1f, 3f })
            {
                var e = HybridEnemyFactory.Create(new Vector3(x, 0f, -6f));
                spawned.Add(e);
                var b = e.GetComponent<AIBrain>();
                squad.Join(b);
                brains.Add(b);
            }
            var tacticsSeen = new HashSet<(SquadRole, TacticType)>();
            foreach (var b in brains) b.TacticChanged += (br, t) => tacticsSeen.Add((br.Role, t));
            yield return null;

            // The target shoots one squad member through a gap: only that one knows where it is.
            brains[0].GetComponent<Health>().ApplyDamage(new DamageInfo
            {
                Amount = 5f, Point = brains[0].EyePosition, Instigator = target,
                Direction = (brains[0].Position - target.transform.position).normalized,
            });

            float end = Time.time + 1.5f;
            while (Time.time < end && !brains.All(b => b.Blackboard.TargetDetected)) yield return null;
            Assert.IsTrue(brains.All(b => b.Blackboard.TargetDetected), "contact was not shared with the whole squad");
            Assert.Contains(CalloutType.Contact, callouts);

            var roles = brains.Select(b => b.Role).ToList();
            Assert.AreEqual(1, roles.Count(r => r == SquadRole.Suppressor), string.Join(",", roles));
            Assert.AreEqual(1, roles.Count(r => r == SquadRole.Flanker), string.Join(",", roles));
            Assert.AreEqual(1, roles.Count(r => r == SquadRole.Rusher), string.Join(",", roles));

            end = Time.time + 6f;
            while (Time.time < end)
            {
                var claimed = brains.Where(b => b.Blackboard.CoverIndex >= 0).Select(b => b.Blackboard.CoverIndex).ToList();
                Assert.AreEqual(claimed.Count, claimed.Distinct().Count(), "two squad members claimed the same cover node");
                if (tacticsSeen.Contains((SquadRole.Flanker, TacticType.Flank)) && tacticsSeen.Contains((SquadRole.Suppressor, TacticType.Suppress))) break;
                yield return null;
            }
            Assert.IsTrue(tacticsSeen.Contains((SquadRole.Flanker, TacticType.Flank)), "flanker never flanked: " + string.Join(", ", tacticsSeen));
            Assert.IsTrue(tacticsSeen.Contains((SquadRole.Suppressor, TacticType.Suppress)), "suppressor never suppressed: " + string.Join(", ", tacticsSeen));
        }
    }
}
