using System;
using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using Unity.InferenceEngine;
using Unity.MLAgents;
using Unity.MLAgents.Demonstrations;
using Unity.MLAgents.Policies;
using UnityEngine;
using UnityEngine.AI;

namespace OneEngine.HybridAI.ML.Training
{
    /// <summary>
    /// Self-building 1v1 arena: a walled floor, movable cover blocks, one Hybrid enemy with a CombatMicroAgent and an OpponentBot.
    /// Each episode re-rolls cover and spawns from the curriculum parameters target_speed, opp_accuracy and cover_density.
    /// Place several (60 m apart: beyond sight and hearing range) in one scene for parallel training.
    /// </summary>
    [AddComponentMenu("OneEngine/Hybrid AI/Training/Training Arena")]
    public class TrainingArena : MonoBehaviour
    {
        public struct EpisodeResult
        {
            public bool Won, Died, TimedOut;
            public float DamageTaken, DamageDealt, Seconds;
            public int ShotsFired, ShotsHit;
        }

        /// <summary>Every finished episode in every arena (evaluation, tests).</summary>
        public static event Action<TrainingArena, EpisodeResult> EpisodeFinished;

        [SerializeField] float size = 24f;
        [SerializeField, Range(0, 16)] int coverBlocks = 10;
        [Header("Agent")]
        [SerializeField] string behaviorName = CombatMicroAgent.DefaultBehaviorName;
        [SerializeField] ModelAsset model;
        [SerializeField] BehaviorType behaviorType = BehaviorType.Default;
        [Tooltip("Optional. Empty = the default Grunt tactics (cover, suppress, flank, retreat) with the demo Grunt's aim.")]
        [SerializeField] EnemyArchetype archetype;
        [Tooltip("Decision steps (50 per second) before an episode times out.")]
        [SerializeField, Min(100)] int maxStep = 3000;
        [Header("Difficulty without a trainer (a trainer's curriculum overrides these)")]
        [SerializeField, Min(0f)] float targetSpeed = 3f;
        [SerializeField, Range(0f, 1f)] float opponentAccuracy = 0.35f; // = the curriculum's final lesson
        [SerializeField, Range(0f, 1f)] float coverDensity = 0.45f;
        [Header("Demonstrations (scripted heuristic)")]
        [SerializeField] bool recordDemonstrations;
        [SerializeField] int demonstrationSteps = 5000;
        [SerializeField] string demonstrationDirectory = "Assets/AI_system_oneEngine/Training/Demos~";

        static EnemyArchetype trainingArchetype;
        readonly List<Transform> cover = new List<Transform>();
        CombatMicroAgent agent;
        AIBrain brain;
        OpponentBot bot;
        CoverRegistry coverRegistry;
        Coroutine rebake;
        float episodeStart;
        bool finishing;

        public CombatMicroAgent Agent => agent;
        public OpponentBot Bot => bot;

        void Start()
        {
            BuildLevel();
            var enemy = HybridEnemyFactory.Create(transform.position, archetype != null ? archetype : TrainingArchetype());
            enemy.name = "Trainee";
            enemy.transform.SetParent(transform, true);
            brain = enemy.GetComponent<AIBrain>();
            if (archetype == null) enemy.GetComponentInChildren<HitscanWeapon>().Configure(6f, 6f, 2f); // same rifle as the demo Grunt
            agent = CombatMicroAgent.AddTo(enemy, behaviorName, model, behaviorType, maxStep);
            agent.EpisodeBegan += _ => BeginEpisode();
            enemy.GetComponent<Health>().Died += () => Finish(won: false);
            if (recordDemonstrations)
            {
                var rec = enemy.AddComponent<DemonstrationRecorder>();
                rec.DemonstrationName = "ScriptedCombat"; // ML-Agents strips symbols and keeps 16 characters
                rec.DemonstrationDirectory = demonstrationDirectory;
                rec.NumStepsToRecord = demonstrationSteps;
                rec.Record = true;
            }

            bot = CreateBot();
            bot.Health.Died += () => Finish(won: true);
            BeginEpisode(); // agents skip OnEpisodeBegin until the Academy's first reset
        }

        static EnemyArchetype TrainingArchetype()
        {
            if (trainingArchetype != null) return trainingArchetype;
            trainingArchetype = ScriptableObject.CreateInstance<EnemyArchetype>();
            trainingArchetype.name = "TrainingArchetype";
            // MemorySeconds stays at the Grunt's 8 s: the tactic timing curves are scaled by it.
            trainingArchetype.AimErrorDegrees = 6f; // as the demo Grunt: the policy must win by positioning, not aimbot
            return trainingArchetype; // default tactics: the full macro layer, so the policy trains under cover/suppress/flank/retreat
        }

        void BuildLevel()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.SetParent(transform, false);
            floor.transform.localScale = new Vector3(size / 10f, 1f, size / 10f);
            float h = size * 0.5f;
            Wall(new Vector3(0f, 1.25f, h), new Vector3(size, 2.5f, 0.5f));
            Wall(new Vector3(0f, 1.25f, -h), new Vector3(size, 2.5f, 0.5f));
            Wall(new Vector3(h, 1.25f, 0f), new Vector3(0.5f, 2.5f, size));
            Wall(new Vector3(-h, 1.25f, 0f), new Vector3(0.5f, 2.5f, size));

            var surface = gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh(); // before the cover: blocks carve the NavMesh as they move
            coverRegistry = gameObject.AddComponent<CoverRegistry>();
            coverRegistry.LimitTo(new Vector3(size, 6f, size));

            for (int i = 0; i < coverBlocks; i++)
            {
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = "Cover";
                block.transform.SetParent(transform, false);
                var obstacle = block.AddComponent<NavMeshObstacle>();
                obstacle.carving = true;
                obstacle.carveOnlyStationary = false;
                cover.Add(block.transform);
            }
        }

        void Wall(Vector3 localPos, Vector3 scale)
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.name = "Wall";
            w.transform.SetParent(transform, false);
            w.transform.localPosition = localPos;
            w.transform.localScale = scale;
        }

        OpponentBot CreateBot()
        {
            var go = new GameObject("Opponent");
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            col.radius = 0.4f;
            var nav = go.AddComponent<NavMeshAgent>();
            nav.radius = 0.4f;
            nav.height = 1.8f;
            nav.acceleration = 20f;
            go.AddComponent<Health>();
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
            var b = go.AddComponent<OpponentBot>();
            go.SetActive(true);
            return b;
        }

        void BeginEpisode()
        {
            if (brain == null || bot == null) return;
            // Not ended by a death: ML-Agents hit MaxStep. (The 1 s guard skips the Academy's first reset right after Start.)
            if (!finishing && Time.time - episodeStart > 1f) Report(new EpisodeResult { TimedOut = true });
            finishing = false;
            episodeStart = Time.time;
            var p = Academy.Instance.EnvironmentParameters;
            float cover01 = Mathf.Clamp01(p.GetWithDefault("cover_density", coverDensity));
            float speed = p.GetWithDefault("target_speed", targetSpeed);
            float accuracy = p.GetWithDefault("opp_accuracy", opponentAccuracy);

            float half = size * 0.5f - 2f;
            int active = Mathf.RoundToInt(cover01 * cover.Count);
            for (int i = 0; i < cover.Count; i++)
            {
                var c = cover[i];
                c.gameObject.SetActive(i < active);
                if (i >= active) continue;
                bool high = UnityEngine.Random.value < 0.5f;
                c.localScale = new Vector3(UnityEngine.Random.Range(1.5f, 4f), high ? 2f : 1f, 0.5f);
                c.localPosition = new Vector3(UnityEngine.Random.Range(-half, half), c.localScale.y * 0.5f, UnityEngine.Random.Range(-half, half));
                c.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 180f), 0f);
            }
            Physics.SyncTransforms();
            coverRegistry.Clear(); // stale until the NavMesh carving catches up; the macro layer fights in the open meanwhile
            if (rebake != null) StopCoroutine(rebake);
            rebake = StartCoroutine(RebakeCover());

            Vector3 a = FreePoint(half), b = a;
            for (int tries = 0; tries < 20; tries++)
            {
                b = FreePoint(half);
                float d = Vector3.Distance(a, b);
                if (d >= 8f && d <= 22f) break;
            }
            Vector3 look = b - a;
            look.y = 0f;
            brain.ResetForEpisode(a, Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look : Vector3.forward));
            bot.ResetBot(b, brain.transform, speed, accuracy);
            brain.Perceiver.ForceDetect(bot, bot.AimPoint, Time.time); // the fight starts now; the macro layer goes straight to Engage
        }

        IEnumerator RebakeCover()
        {
            yield return null; // NavMeshObstacle carving applies at the end of the frame the blocks moved
            yield return null;
            coverRegistry.Bake();
            rebake = null;
        }

        public CoverRegistry CoverRegistry => coverRegistry;

        Vector3 FreePoint(float half)
        {
            for (int tries = 0; tries < 30; tries++)
            {
                Vector3 p = transform.TransformPoint(new Vector3(UnityEngine.Random.Range(-half, half), 0f, UnityEngine.Random.Range(-half, half)));
                if (Physics.CheckSphere(p + Vector3.up, 0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (NavMesh.SamplePosition(p, out var hit, 1.5f, NavMesh.AllAreas)) return hit.position;
            }
            return transform.position;
        }

        void Finish(bool won)
        {
            if (finishing || agent == null) return;
            finishing = true;
            agent.AddReward(won ? 1f : -1f);
            Report(new EpisodeResult { Won = won, Died = !won });
            agent.EndEpisode(); // calls OnEpisodeBegin -> BeginEpisode
        }

        void Report(EpisodeResult r)
        {
            r.Seconds = Time.time - episodeStart;
            r.DamageTaken = 1f - (brain.Health?.Health01 ?? 1f);
            r.DamageDealt = 1f - bot.Health.Health01;
            r.ShotsFired = agent.ShotsFired;
            r.ShotsHit = agent.ShotsHit;
            var stats = Academy.Instance.StatsRecorder;
            stats.Add("Combat/WinRate", r.Won ? 1f : 0f);
            stats.Add("Combat/DeathRate", r.Died ? 1f : 0f);
            stats.Add("Combat/EpisodeSeconds", r.Seconds);
            stats.Add("Combat/DamageTaken", r.DamageTaken);
            if (r.ShotsFired > 0) stats.Add("Combat/Accuracy", (float)r.ShotsHit / r.ShotsFired);
            EpisodeFinished?.Invoke(this, r);
        }
    }
}
