using System.Collections;
using NUnit.Framework;
using OneEngine.HybridAI.ML.Training;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace OneEngine.HybridAI.ML.Tests
{
    public class TrainingArenaTests
    {
        GameObject arenaGo;
        float savedTimeScale;

        [SetUp] public void SetUp() => savedTimeScale = Time.timeScale;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = savedTimeScale;
            if (arenaGo != null) Object.Destroy(arenaGo);
            NavMesh.RemoveAllNavMeshData();
        }

        [UnityTest]
        public IEnumerator Arena_RunsHeuristicEpisodes_ThroughTheAgent_AndResets()
        {
            int finished = 0;
            TrainingArena.EpisodeResult last = default;
            void OnFinished(TrainingArena a, TrainingArena.EpisodeResult r) { finished++; last = r; }
            TrainingArena.EpisodeFinished += OnFinished;
            try
            {
                arenaGo = new GameObject("Arena");
                var arena = arenaGo.AddComponent<TrainingArena>(); // no model, no trainer: ML-Agents runs the scripted heuristic
                yield return null;
                Assert.IsNotNull(arena.Agent, "arena did not spawn its agent");
                Assert.AreSame(arena.Agent, arena.Agent.Brain.MicroPolicy, "agent is not the brain's micro policy");

                Time.timeScale = 4f;
                float end = Time.time + 120f;
                while (finished == 0 && Time.time < end) yield return null;
                Assert.Greater(finished, 0, "no episode finished in 120 game seconds");
                Assert.Greater(last.ShotsFired, 0, "the agent never fired: actions are not reaching the weapon");
                Assert.IsTrue(last.Won || last.Died || last.TimedOut);

                yield return null;
                Assert.AreEqual(1f, arena.Agent.Brain.Health.Health01, 1e-4f, "trainee was not reset");
                Assert.AreEqual(1f, arena.Bot.Health.Health01, 1e-4f, "opponent was not reset");
                Assert.IsTrue(arena.Agent.Brain.enabled);
            }
            finally
            {
                TrainingArena.EpisodeFinished -= OnFinished;
            }
        }

        [UnityTest]
        public IEnumerator ForceScripted_BypassesTheAgent_ButKeepsFighting()
        {
            arenaGo = new GameObject("Arena");
            var arena = arenaGo.AddComponent<TrainingArena>();
            float end = Time.time + 2f;
            while (Time.time < end) yield return null;
            Assert.Greater(arena.Agent.Decisions, 0, "agent got no decisions while engaging");

            AIManager.ForceScripted = true;
            try
            {
                int decisions = arena.Agent.Decisions;
                end = Time.time + 3f;
                while (Time.time < end) yield return null;
                Assert.AreEqual(decisions, arena.Agent.Decisions, "agent was still asked to decide");
                Assert.IsTrue(AIBrain.IsCombat(arena.Agent.Brain.Blackboard.Tactic), "brain stopped fighting");
            }
            finally
            {
                AIManager.ForceScripted = false;
            }
        }

        [UnityTest]
        public IEnumerator Arenas_KeepTheirOwnCover_AndTheTraineeTakesIt()
        {
            arenaGo = new GameObject("Arenas");
            var a = new GameObject("A").AddComponent<TrainingArena>();
            var b = new GameObject("B").AddComponent<TrainingArena>();
            a.transform.SetParent(arenaGo.transform, false);
            b.transform.SetParent(arenaGo.transform, false);
            b.transform.position = new Vector3(60f, 0f, 0f);
            for (int i = 0; i < 5; i++) yield return null; // build, move blocks, let carving land, bake

            Assert.Greater(a.CoverRegistry.Nodes.Count, 0, "arena A baked no cover");
            Assert.Greater(b.CoverRegistry.Nodes.Count, 0, "arena B baked no cover");
            Assert.AreSame(a.CoverRegistry, CoverRegistry.For(a.transform.position + new Vector3(5f, 0f, -5f)));
            Assert.AreSame(b.CoverRegistry, CoverRegistry.For(b.transform.position + new Vector3(-5f, 0f, 5f)));
            foreach (var n in b.CoverRegistry.Nodes)
                Assert.Less(Mathf.Abs(n.Position.x - 60f), 13f, "arena B's cover leaked outside its area");

            bool tookCover = false;
            a.Agent.Brain.TacticChanged += (br, t) => { if (t == TacticType.HoldCover) tookCover = true; };
            b.Agent.Brain.TacticChanged += (br, t) => { if (t == TacticType.HoldCover) tookCover = true; };
            Time.timeScale = 4f;
            float end = Time.time + 60f;
            while (!tookCover && Time.time < end) yield return null;
            Assert.IsTrue(tookCover, "the trainee never chose Hold Cover in 60 game seconds");
        }
    }
}
