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
    }
}
