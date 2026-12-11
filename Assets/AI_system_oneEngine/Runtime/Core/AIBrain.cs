using System;
using System.Collections.Generic;
using OneEngine.HybridAI.BehaviorTree;
using UnityEngine;
using UnityEngine.AI;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Per-enemy hub. Utility AI picks a tactic, the tactic's behaviour tree sets movement and intent,
    /// and while engaging the micro policy (RL or scripted) strafes, aims and fires inside the tactic's leash.
    /// Needs an IAIController on the same GameObject; IWeaponHandler (children) and IDamageable are optional.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("OneEngine/Hybrid AI/AI Brain")]
    public class AIBrain : MonoBehaviour, IUtilityContext
    {
        [SerializeField] EnemyArchetype archetype;
        [Tooltip("Eye / aim pivot. Defaults to the transform raised by the archetype's eye height.")]
        [SerializeField] Transform eye;
        [Tooltip("Visited in order. Empty = wander around the spawn point.")]
        [SerializeField] Transform[] patrolPoints = Array.Empty<Transform>();
        [SerializeField, Min(1f)] float wanderRadius = 8f;

        public static readonly Func<float> Clock = () => Time.time;

        static EnemyArchetype defaultArchetype;
        Dictionary<TacticType, BTNode> trees;
        BTNode activeTree;
        int tacticIndex = -1;
        float tacticStartTime;
        int patrolIndex;
        Vector3 home;
        Transform muzzle;
        bool dead;
        IMicroPolicy microPolicy;

        internal float NextPerceptionTime;
        float nextUtilityTime, nextDecisionTime;

        /// <summary>Assigned archetype, or a shared default so an unconfigured brain still works.</summary>
        public EnemyArchetype Archetype
        {
            get
            {
                if (archetype != null) return archetype;
                if (defaultArchetype == null) defaultArchetype = ScriptableObject.CreateInstance<EnemyArchetype>();
                return defaultArchetype;
            }
            set { archetype = value; if (trees != null) RebuildTrees(); }
        }

        public Blackboard Blackboard { get; } = new Blackboard();
        public Perceiver Perceiver { get; private set; }
        public IAIController Controller { get; private set; }
        public IWeaponHandler Weapon { get; private set; }
        public IDamageable Health { get; private set; }
        public MicroCommand LastCommand { get; private set; }
        public Vector3 LastAimPoint { get; private set; }
        /// <summary>Latest raw utility score per archetype tactic (debug views).</summary>
        public float[] TacticScores { get; private set; } = Array.Empty<float>();

        /// <summary>Micro combat layer. Defaults to <see cref="ScriptedMicroPolicy"/>; an RL agent replaces it.</summary>
        public IMicroPolicy MicroPolicy
        {
            get => microPolicy;
            set => microPolicy = value != null ? value : new ScriptedMicroPolicy(UnityEngine.Random.Range(int.MinValue, int.MaxValue));
        }

        public Vector3 Position => transform.position;
        public Vector3 EyePosition => eye != null ? eye.position : transform.position + Vector3.up * Archetype.Perception.EyeHeight;
        public Vector3 EyeForward => eye != null ? eye.forward : transform.forward;

        internal void Configure(EnemyArchetype archetypeAsset, Transform eyeTransform)
        {
            archetype = archetypeAsset;
            eye = eyeTransform;
        }

        void Awake()
        {
            Controller = GetComponent<IAIController>();
            Weapon = GetComponentInChildren<IWeaponHandler>();
            Health = GetComponent<IDamageable>();
            muzzle = (Weapon as Component)?.transform;
            if (microPolicy == null) MicroPolicy = null; // installs the scripted default
            Perceiver = new Perceiver(this);
            home = transform.position;
            RebuildTrees();
        }

        void RebuildTrees()
        {
            trees = TacticLibrary.Build(this);
            TacticScores = new float[Archetype.Tactics.Count];
            activeTree = null;
            tacticIndex = -1;
        }

        void OnEnable()
        {
            if (Controller == null)
            {
                Debug.LogError($"{name}: AIBrain needs an IAIController (for example NavMeshAIController) on the same GameObject.", this);
                enabled = false;
                return;
            }
            AIManager.Register(this);
            if (Health is Health h) h.Damaged += OnDamaged;
        }

        void OnDisable()
        {
            AIManager.Unregister(this);
            if (Health is Health h) h.Damaged -= OnDamaged;
        }

        internal void ManagerTick(float now, float dt)
        {
            if (Health != null && Health.IsDead) { Die(); return; }

            if (now >= nextUtilityTime)
            {
                nextUtilityTime = now + Archetype.UtilityInterval;
                int pick = UtilityScoring.Pick(Archetype.Tactics, this, tacticIndex, Archetype.TacticInertia, TacticScores);
                if (pick != tacticIndex && (tacticIndex < 0 || now - tacticStartTime >= Archetype.MinCommitTime))
                    SwitchTactic(pick, now);
            }

            activeTree?.Tick();

            if (now >= nextDecisionTime)
            {
                nextDecisionTime = now + Archetype.DecisionInterval;
                LastCommand = Blackboard.Tactic == TacticType.Engage
                    ? microPolicy.Decide(new MicroContext(Blackboard, Position, transform.forward, Health?.Health01 ?? 1f, Weapon, Archetype, now))
                    : default;
            }

            ApplyMicro();
        }

        void SwitchTactic(int index, float now)
        {
            activeTree?.Reset();
            Controller.Stop();
            Controller.SetCrouch(false);
            tacticIndex = index;
            tacticStartTime = now;
            var tactic = Archetype.Tactics[index].Tactic;
            Blackboard.Tactic = tactic;
            Blackboard.FireAllowed = false;
            if (!trees.TryGetValue(tactic, out activeTree))
                Debug.LogWarning($"{name}: no behaviour tree for tactic {tactic}.", this);
        }

        void ApplyMicro()
        {
            var bb = Blackboard;
            var a = Archetype;
            if (bb.Tactic != TacticType.Engage || bb.Target == null)
            {
                if (bb.TargetVisible) Controller.AimAt(bb.Target.AimPoint, a.TurnRate * 0.5f);
                return;
            }

            var cmd = LastCommand;
            if (FlatDistance(Position, bb.MoveGoal) > bb.LeashRadius) Controller.MoveTo(bb.MoveGoal, a.RunSpeed);
            else Controller.SetLocalMove(cmd.LocalMove, a.StrafeSpeed);
            Controller.SetCrouch(cmd.Crouch);

            Vector3 origin = muzzle != null ? muzzle.position : EyePosition;
            Vector3 targetPos = bb.TargetVisible ? bb.Target.AimPoint : bb.LastKnownPosition;
            Vector3 targetVel = bb.TargetVisible ? bb.Target.Velocity : Vector3.zero;
            Vector3 aim = AimSolver.PredictAimPoint(origin, targetPos, targetVel, Weapon?.ProjectileSpeed ?? 0f, cmd.LeadTime);
            aim = AimSolver.ApplyOffset(origin, aim, cmd.AimOffset);
            LastAimPoint = aim;
            Controller.AimAt(aim, a.TurnRate);

            if (Weapon == null) return;
            if (cmd.Reload)
            {
                Weapon.Reload();
                cmd.Reload = false;
            }
            if (cmd.Fire != FireMode.None && bb.FireAllowed && bb.TargetVisible && muzzle != null
                && Vector3.Angle(muzzle.forward, aim - origin) <= a.FireConeDegrees
                && Weapon.TryFire(cmd.Fire))
                cmd.Fire = FireMode.None; // one trigger pull per decision
            LastCommand = cmd;
        }

        void OnDamaged(DamageInfo info)
        {
            var bb = Blackboard;
            bb.LastDamagedTime = Time.time;
            bb.LastHitDirection = -info.Direction;
            var shooter = info.Instigator != null ? info.Instigator.GetComponentInParent<ITargetable>() : null;
            if (shooter != null) Perceiver.ForceDetect(shooter, info.Instigator.transform.position, Time.time);
            else { bb.HasInvestigatePoint = true; bb.InvestigatePoint = Position - info.Direction * 5f; }
        }

        void Die()
        {
            if (dead) return;
            dead = true;
            Controller.Stop();
            if (Controller is Behaviour body) body.enabled = false;
            if (TryGetComponent(out NavMeshAgent agent)) agent.enabled = false;
            if (TryGetComponent(out Collider col)) col.enabled = false;
            transform.Rotate(-90f, 0f, 0f, Space.Self); // placeholder fall-over; hook Health.onDeath for ragdolls
            enabled = false;
        }

        public float ReadInput(ConsiderationInput input)
        {
            var bb = Blackboard;
            switch (input)
            {
                case ConsiderationInput.Constant: return 1f;
                case ConsiderationInput.Awareness: return bb.Awareness;
                case ConsiderationInput.TargetDetected: return bb.TargetDetected ? 1f : 0f;
                case ConsiderationInput.TargetVisible: return bb.TargetVisible ? 1f : 0f;
                case ConsiderationInput.TimeSinceSeen:
                    return Mathf.Clamp01(bb.TimeSinceSeen(Time.time) / Mathf.Max(0.01f, Archetype.MemorySeconds));
                case ConsiderationInput.HasInvestigatePoint: return bb.HasInvestigatePoint ? 1f : 0f;
                case ConsiderationInput.Health: return Health?.Health01 ?? 1f;
                case ConsiderationInput.AmmoFraction: return Weapon != null ? (float)Weapon.Ammo / Weapon.MagSize : 1f;
                case ConsiderationInput.TargetDistance:
                    return bb.Target == null ? 1f
                        : Mathf.Clamp01(Vector3.Distance(Position, bb.LastKnownPosition) / Mathf.Max(0.01f, Archetype.Perception.SightRange));
                default: return 0f;
            }
        }

        public Vector3 NextPatrolPoint()
        {
            for (int tries = 0; tries < patrolPoints.Length; tries++)
            {
                var p = patrolPoints[patrolIndex++ % patrolPoints.Length];
                if (p != null) return p.position;
            }
            Vector2 r = UnityEngine.Random.insideUnitCircle * wanderRadius;
            return NavMesh.SamplePosition(home + new Vector3(r.x, 0f, r.y), out var hit, 2f, NavMesh.AllAreas) ? hit.position : home;
        }

        public bool Arrived(Vector3 point, float tolerance) => FlatDistance(Position, point) <= tolerance;

        static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
