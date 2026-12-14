using System;
using Unity.InferenceEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Sensors;
using UnityEngine;

namespace OneEngine.HybridAI.ML
{
    /// <summary>Per-decision reward shaping. Each weight can be overridden by a trainer environment parameter (w_&lt;name&gt;).</summary>
    [Serializable]
    public struct MicroRewardWeights
    {
        public float DamageDealt, Hit, Miss, DamageTaken, Exposure, CoveredUnderFire, TimePenalty;

        public static MicroRewardWeights Default => new MicroRewardWeights
        {
            DamageDealt = 1f, Hit = 0.02f, Miss = 0.01f, DamageTaken = 1f,
            Exposure = 0.003f, CoveredUnderFire = 0.001f, TimePenalty = 0.0005f,
        };
    }

    /// <summary>
    /// RL micro combat policy. Plugs into AIBrain as its IMicroPolicy: the brain asks for a decision at its decision rate,
    /// the agent requests one from ML-Agents and returns the latest action (one physics step behind).
    /// With no model and no trainer, ML-Agents falls back to <see cref="Heuristic"/>, which is the brain's scripted policy.
    /// </summary>
    [RequireComponent(typeof(AIBrain))]
    [AddComponentMenu("OneEngine/Hybrid AI/Combat Micro Agent (ML-Agents)")]
    public class CombatMicroAgent : Agent, IMicroPolicy
    {
        public const string DefaultBehaviorName = "CombatMicro";
        public const int ObservationSize = 37;
        public const int StackedObservations = 2;
        const float WallProbe = 3f, MaxTargetSpeed = 7f;

        [SerializeField] MicroRewardWeights rewards = MicroRewardWeights.Default;
        [Tooltip("Let trainer environment parameters (w_damage_taken, w_exposure, ...) override the weights each episode.")]
        [SerializeField] bool rewardsFromEnvironment = true;

        AIBrain brain;
        IWeaponHandler hookedWeapon;
        MicroContext ctx;
        bool hasCtx, firedSinceDecision;
        MicroCommand latest;
        ITargetable lastTarget;
        float lastSelfHealth = 1f, lastTargetHealth = 1f;
        readonly float[] cont = new float[MicroActionCodec.ContinuousCount];
        readonly int[] disc = new int[3];
        readonly float[] obs = new float[ObservationSize];

        public AIBrain Brain => brain != null ? brain : brain = GetComponent<AIBrain>();
        public int ShotsFired { get; private set; }
        public int ShotsHit { get; private set; }
        /// <summary>Decisions requested by the brain since enable (debugging, tests).</summary>
        public int Decisions { get; private set; }
        public MicroRewardWeights Rewards { get => rewards; set => rewards = value; }

        /// <summary>Raised at the start of every episode (after the first Academy reset), e.g. to reset a training arena.</summary>
        public event Action<CombatMicroAgent> EpisodeBegan;
        /// <summary>Raised after each observation vector is written (newest frame in <see cref="Observations"/>), e.g. for a network view.</summary>
        public event Action<CombatMicroAgent> ObservationsCollected;
        /// <summary>The newest observation frame (not stacked). Valid until the next decision.</summary>
        public System.Collections.Generic.IReadOnlyList<float> Observations => obs;

        /// <summary>Adds and configures BehaviorParameters + agent on an enemy that already has an AIBrain.</summary>
        public static CombatMicroAgent AddTo(GameObject go, string behaviorName = DefaultBehaviorName, ModelAsset model = null,
                                             BehaviorType type = BehaviorType.Default, int maxStep = 0)
        {
            var bp = go.GetComponent<BehaviorParameters>();
            if (bp == null) bp = go.AddComponent<BehaviorParameters>();
            Configure(bp, behaviorName, model, type);
            var agent = go.AddComponent<CombatMicroAgent>();
            agent.MaxStep = maxStep;
            return agent;
        }

        public static void Configure(BehaviorParameters bp, string behaviorName, ModelAsset model, BehaviorType type)
        {
            bp.BehaviorName = behaviorName;
            bp.BrainParameters.VectorObservationSize = ObservationSize;
            bp.BrainParameters.NumStackedVectorObservations = StackedObservations;
            bp.BrainParameters.ActionSpec = new ActionSpec(MicroActionCodec.ContinuousCount, MicroActionCodec.BranchSizes);
            bp.Model = model;
            bp.InferenceDevice = InferenceDevice.Burst; // small MLP: CPU beats GPU round-trips
            bp.DeterministicInference = true;
            bp.BehaviorType = type;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Brain.MicroPolicy = this;
            hookedWeapon = Brain.Weapon;
            if (hookedWeapon == null) hookedWeapon = GetComponentInChildren<IWeaponHandler>(); // brain not awake yet
            if (hookedWeapon != null) hookedWeapon.Fired += OnFired;
        }

        protected override void OnDisable()
        {
            if (hookedWeapon != null) hookedWeapon.Fired -= OnFired;
            hookedWeapon = null;
            if (brain != null && ReferenceEquals(brain.MicroPolicy, this)) brain.MicroPolicy = null; // back to scripted
            base.OnDisable();
        }

        public override void OnEpisodeBegin()
        {
            hasCtx = firedSinceDecision = false;
            latest = default;
            lastTarget = null;
            lastSelfHealth = lastTargetHealth = 1f;
            ShotsFired = ShotsHit = 0;
            if (rewardsFromEnvironment) ReadRewardOverrides();
            EpisodeBegan?.Invoke(this);
        }

        void ReadRewardOverrides()
        {
            var p = Academy.Instance.EnvironmentParameters;
            rewards.DamageDealt = p.GetWithDefault("w_damage_dealt", rewards.DamageDealt);
            rewards.Miss = p.GetWithDefault("w_miss", rewards.Miss);
            rewards.DamageTaken = p.GetWithDefault("w_damage_taken", rewards.DamageTaken);
            rewards.Exposure = p.GetWithDefault("w_exposure", rewards.Exposure);
        }

        // ---- IMicroPolicy ----

        public MicroCommand Decide(in MicroContext context)
        {
            ctx = context;
            hasCtx = true;
            Decisions++;
            AddStepReward();
            RequestDecision();
            var cmd = latest;
            latest.Fire = FireMode.None; // one-shot actions are used once, even if the next action is late
            latest.Reload = false;
            return cmd;
        }

        void AddStepReward()
        {
            var bb = ctx.Blackboard;
            var w = rewards;
            float selfHp = ctx.Health01;
            float taken = Mathf.Max(0f, lastSelfHealth - selfHp);
            lastSelfHealth = selfHp;

            var target = bb.Target;
            float targetHp = target?.Damageable?.Health01 ?? 1f;
            if (!ReferenceEquals(target, lastTarget)) { lastTarget = target; lastTargetHealth = targetHp; }
            float dealt = Mathf.Max(0f, lastTargetHealth - targetHp);
            lastTargetHealth = targetHp;

            float r = w.DamageDealt * dealt - w.DamageTaken * taken - w.TimePenalty;
            if (bb.TargetVisible && target != null && !firedSinceDecision
                && Vector3.Dot(target.LookDirection.normalized, (Brain.EyePosition - target.AimPoint).normalized) > 0.95f)
                r -= w.Exposure; // standing in their sights without shooting back
            if (bb.InCover && bb.Suppression > 0.3f) r += w.CoveredUnderFire;
            // No "stay near the move goal" term: AIBrain already takes movement back outside the leash,
            // and while a tactic is closing in the goal is the target itself, so distance to it is not a mistake.
            firedSinceDecision = false;
            AddReward(r);
        }

        void OnFired(ShotInfo shot)
        {
            ShotsFired++;
            firedSinceDecision = true;
            var target = Brain.Blackboard.Target;
            bool hit = shot.Hit && shot.HitObject != null && target != null
                       && ReferenceEquals(shot.HitObject.GetComponentInParent<ITargetable>(), target);
            if (hit) ShotsHit++;
            AddReward(hit ? rewards.Hit : -rewards.Miss);
        }

        // ---- ML-Agents ----

        public override void CollectObservations(VectorSensor sensor)
        {
            if (hasCtx) WriteObservations();
            else Array.Clear(obs, 0, obs.Length);
            for (int i = 0; i < obs.Length; i++) sensor.AddObservation(obs[i]);
            ObservationsCollected?.Invoke(this);
        }

        void WriteObservations()
        {
            var b = Brain;
            var bb = ctx.Blackboard;
            var a = ctx.Archetype;
            var weapon = ctx.Weapon;
            Quaternion toLocal = Quaternion.Inverse(transform.rotation);
            int i = 0;

            // Self (7)
            obs[i++] = ctx.Health01;
            obs[i++] = weapon != null ? (float)weapon.Ammo / weapon.MagSize : 1f;
            obs[i++] = weapon != null && weapon.IsReloading ? 1f : 0f;
            obs[i++] = b.Controller is NavMeshAIController nc && nc.IsCrouched ? 1f : 0f;
            Vector3 v = toLocal * b.Controller.Velocity / Mathf.Max(0.1f, a.RunSpeed);
            obs[i++] = Clamp(v.x);
            obs[i++] = Clamp(v.z);
            obs[i++] = bb.InCover ? 1f : 0f;

            // Target (10)
            var target = bb.Target;
            float range = Mathf.Max(1f, a.MaxEngageRange);
            Vector3 targetPos = bb.TargetVisible && target != null ? target.AimPoint : bb.LastKnownPosition;
            Vector3 rel = toLocal * (targetPos - b.EyePosition);
            obs[i++] = bb.TargetVisible ? 1f : 0f;
            obs[i++] = bb.TargetDetected ? Mathf.Clamp01(bb.TimeSinceSeen(ctx.Time) / 5f) : 1f;
            obs[i++] = Clamp(rel.x / range);
            obs[i++] = Clamp(rel.y / range);
            obs[i++] = Clamp(rel.z / range);
            obs[i++] = Mathf.Clamp01(rel.magnitude / range);
            Vector3 tv = bb.TargetVisible && target != null ? toLocal * target.Velocity / MaxTargetSpeed : Vector3.zero;
            obs[i++] = Clamp(tv.x);
            obs[i++] = Clamp(tv.z);
            obs[i++] = target != null ? Vector3.Dot(target.LookDirection.normalized, (b.EyePosition - targetPos).normalized) : 0f;
            obs[i++] = target?.Damageable?.Health01 ?? 1f;

            // Aim error to the target (2)
            obs[i++] = Mathf.Atan2(rel.x, rel.z) * Mathf.Rad2Deg / 180f;
            obs[i++] = Mathf.Atan2(rel.y, new Vector2(rel.x, rel.z).magnitude) * Mathf.Rad2Deg / 90f;

            // Macro intent (10)
            var t = bb.Tactic;
            obs[i++] = t == TacticType.Engage ? 1f : 0f;
            obs[i++] = t == TacticType.HoldCover ? 1f : 0f;
            obs[i++] = t == TacticType.Suppress ? 1f : 0f;
            obs[i++] = t == TacticType.Flank ? 1f : 0f;
            obs[i++] = t == TacticType.Retreat ? 1f : 0f;
            obs[i++] = t == TacticType.SquadPush ? 1f : 0f;
            float leash = Mathf.Max(0.5f, bb.LeashRadius);
            Vector3 goal = toLocal * (bb.MoveGoal - b.Position);
            obs[i++] = Clamp(goal.x / leash);
            obs[i++] = Clamp(goal.z / leash);
            obs[i++] = bb.FireAllowed ? 1f : 0f;
            obs[i++] = bb.SuppressFire ? 1f : 0f;

            // Incoming fire (4)
            obs[i++] = bb.Suppression;
            obs[i++] = Mathf.Clamp01((ctx.Time - bb.LastDamagedTime) / 3f);
            Vector3 hitDir = toLocal * bb.LastHitDirection;
            obs[i++] = Clamp(hitDir.x);
            obs[i++] = Clamp(hitDir.z);

            // Nearby walls: forward, right, back, left (4)
            Vector3 origin = b.Position + Vector3.up;
            var blockers = a.Perception.SightBlockers;
            obs[i++] = Probe(origin, transform.forward, blockers);
            obs[i++] = Probe(origin, transform.right, blockers);
            obs[i++] = Probe(origin, -transform.forward, blockers);
            obs[i++] = Probe(origin, -transform.right, blockers);

            Debug.Assert(i == ObservationSize, "CombatMicroAgent observation count changed: update ObservationSize");
        }

        static float Probe(Vector3 origin, Vector3 dir, LayerMask mask) =>
            Physics.Raycast(origin, dir, out var hit, WallProbe, mask, QueryTriggerInteraction.Ignore) ? hit.distance / WallProbe : 1f;

        public override void WriteDiscreteActionMask(IDiscreteActionMask mask)
        {
            if (!hasCtx) return;
            if (!MicroActionCodec.CanFire(ctx))
            {
                mask.SetActionEnabled(MicroActionCodec.FireBranch, (int)FireMode.Tap, false);
                mask.SetActionEnabled(MicroActionCodec.FireBranch, (int)FireMode.Burst, false);
            }
            if (!MicroActionCodec.CanReload(ctx)) mask.SetActionEnabled(MicroActionCodec.ReloadBranch, 1, false);
        }

        public override void OnActionReceived(ActionBuffers actions)
        {
            var c = actions.ContinuousActions;
            var d = actions.DiscreteActions;
            for (int i = 0; i < cont.Length; i++) cont[i] = c[i];
            for (int i = 0; i < disc.Length; i++) disc[i] = d[i];
            latest = MicroActionCodec.Decode(cont, disc);
        }

        /// <summary>The scripted policy, encoded as actions: the no-model fallback and the demonstration source.</summary>
        public override void Heuristic(in ActionBuffers actionsOut)
        {
            var cmd = hasCtx ? Brain.Scripted.Decide(ctx) : default;
            MicroActionCodec.Encode(cmd, cont, disc);
            var c = actionsOut.ContinuousActions;
            var d = actionsOut.DiscreteActions;
            for (int i = 0; i < cont.Length; i++) c[i] = cont[i];
            for (int i = 0; i < disc.Length; i++) d[i] = disc[i];
        }

        static float Clamp(float v) => Mathf.Clamp(v, -1f, 1f);
    }
}
