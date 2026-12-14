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
        ScriptedMicroPolicy scripted;
        Vector2 aimNoise;

        internal float NextPerceptionTime;
        float nextUtilityTime, nextDecisionTime;
        bool coverNearby;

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
        /// <summary>Every candidate of the most recent position query, best first (debug heatmap).</summary>
        public List<QueryCandidate> LastQuery { get; } = new List<QueryCandidate>();

        /// <summary>Raised when the utility layer switches tactic (callouts, analytics, debugging).</summary>
        public event Action<AIBrain, TacticType> TacticChanged;
        /// <summary>Raised when this agent starts a reload.</summary>
        public event Action<AIBrain> ReloadStarted;

        /// <summary>Squad this agent belongs to; set by SquadCoordinator.Join/Leave.</summary>
        public SquadCoordinator Squad { get; internal set; }
        public SquadRole Role { get; internal set; }
        public string LastCallout { get; internal set; }
        public float LastCalloutTime { get; internal set; } = float.NegativeInfinity;

        /// <summary>Tactics after Investigate are fights: the micro layer aims and shoots.</summary>
        public static bool IsCombat(TacticType t) => t >= TacticType.Engage;

        /// <summary>Micro combat layer. Defaults to <see cref="ScriptedMicroPolicy"/>; an RL agent replaces it.</summary>
        public IMicroPolicy MicroPolicy
        {
            get => microPolicy;
            set => microPolicy = value != null ? value : Scripted;
        }

        /// <summary>This brain's scripted fallback, used when no other policy is set or AIManager.ForceScripted is on.</summary>
        public ScriptedMicroPolicy Scripted => scripted ??= new ScriptedMicroPolicy(UnityEngine.Random.Range(int.MinValue, int.MaxValue));

        public Vector3 Position => transform.position;
        /// <summary>The cover registry for where this agent stands (see CoverRegistry.For), or null.</summary>
        public CoverRegistry Cover => CoverRegistry.For(transform.position);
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
            ApplyArchetypeStats();
            RebuildTrees();
        }

        void ApplyArchetypeStats()
        {
            var a = Archetype;
            if (a.MaxHealth > 0f && Health is Health h) h.SetMax(a.MaxHealth);
            if (Weapon is HitscanWeapon w) w.Configure(a.WeaponDamage, a.RoundsPerSecond, a.SpreadDegrees);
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
            if (Squad == null) GetComponentInParent<SquadCoordinator>()?.Join(this); // enemies under a squad join it
        }

        void OnDisable()
        {
            AIManager.Unregister(this);
            if (Health is Health h) h.Damaged -= OnDamaged;
            if (Squad != null) Squad.Leave(this);
        }

        internal void ManagerTick(float now, float dt)
        {
            if (Health != null && Health.IsDead) { Die(); return; }
            Blackboard.Suppression = Mathf.Max(0f, Blackboard.Suppression - dt * 0.35f);

            if (now >= nextUtilityTime)
            {
                nextUtilityTime = now + Archetype.UtilityInterval;
                var registry = Cover;
                coverNearby = registry != null && registry.AnyWithin(Position, Archetype.CoverQuery.SearchRadius);
                int pick = UtilityScoring.Pick(Archetype.Tactics, this, tacticIndex, Archetype.TacticInertia, TacticScores,
                    EncounterManager.Multipliers);
                if (pick != tacticIndex && (tacticIndex < 0 || now - tacticStartTime >= Archetype.MinCommitTime))
                    SwitchTactic(pick, now);
            }

            activeTree?.Tick();

            if (now >= nextDecisionTime)
            {
                nextDecisionTime = now + Archetype.DecisionInterval;
                if (IsCombat(Blackboard.Tactic))
                {
                    var policy = AIManager.ForceScripted ? Scripted : microPolicy;
                    LastCommand = policy.Decide(new MicroContext(Blackboard, Position, transform.forward, Health?.Health01 ?? 1f, Weapon, Archetype, now));
                    // Human aim error, re-rolled per decision and grown with distance. Applied outside the policy so a trained one can't learn it away.
                    float dist = Vector3.Distance(Position, Blackboard.LastKnownPosition);
                    float err = Archetype.AimErrorDegrees * (0.5f + dist / Mathf.Max(1f, Archetype.Perception.SightRange));
                    aimNoise = new Vector2(UnityEngine.Random.Range(-err, err), UnityEngine.Random.Range(-err, err) * 0.5f);
                }
                else LastCommand = default;
            }

            ApplyMicro();
        }

        void SwitchTactic(int index, float now)
        {
            var tactic = Archetype.Tactics[index].Tactic;
            if (tacticIndex >= 0 && tactic == Blackboard.Tactic)
            {
                tacticIndex = index; // another entry for the same tactic (e.g. a role variant): keep the running tree
                return;
            }
            activeTree?.Reset();
            Controller.Stop();
            Controller.SetCrouch(false);
            tacticIndex = index;
            tacticStartTime = now;
            var bb = Blackboard;
            bb.Tactic = tactic;
            bb.FireAllowed = bb.SuppressFire = bb.HoldPosition = bb.WantsCrouch = bb.InCover = false;
            bb.CoverIndex = -1;
            CoverRegistry.ReleaseAll(this);
            if (!trees.TryGetValue(tactic, out activeTree))
                Debug.LogWarning($"{name}: no behaviour tree for tactic {tactic}.", this);
            TacticChanged?.Invoke(this, tactic);
        }

        void ApplyMicro()
        {
            var bb = Blackboard;
            var a = Archetype;
            if (!IsCombat(bb.Tactic) || bb.Target == null)
            {
                if (bb.TargetVisible) Controller.AimAt(bb.Target.AimPoint, a.TurnRate * 0.5f);
                return;
            }

            var cmd = LastCommand;
            if (bb.HoldPosition || FlatDistance(Position, bb.MoveGoal) > bb.LeashRadius) Controller.MoveTo(bb.MoveGoal, a.RunSpeed);
            else Controller.SetLocalMove(cmd.LocalMove, a.StrafeSpeed);
            Controller.SetCrouch(bb.WantsCrouch || cmd.Crouch);

            bool canShoot = bb.FireAllowed && (bb.TargetVisible || bb.SuppressFire);
            if (!canShoot && !bb.TargetVisible) return; // running somewhere unseen: face the way we move

            Vector3 origin = muzzle != null ? muzzle.position : EyePosition;
            Vector3 targetPos = bb.TargetVisible ? bb.Target.AimPoint : bb.LastKnownPosition;
            Vector3 targetVel = bb.TargetVisible ? bb.Target.Velocity : Vector3.zero;
            Vector3 aim = AimSolver.PredictAimPoint(origin, targetPos, targetVel, Weapon?.ProjectileSpeed ?? 0f, cmd.LeadTime);
            aim = AimSolver.ApplyOffset(origin, aim, cmd.AimOffset + aimNoise);
            LastAimPoint = aim;
            Controller.AimAt(aim, a.TurnRate);

            if (Weapon == null) return;
            if (cmd.Reload || (Weapon.Ammo <= 0 && !Weapon.IsReloading)) // an empty magazine always reloads
            {
                bool wasReloading = Weapon.IsReloading;
                Weapon.Reload();
                if (!wasReloading && Weapon.IsReloading) ReloadStarted?.Invoke(this);
                cmd.Reload = false;
            }
            if (cmd.Fire != FireMode.None && canShoot && muzzle != null
                && Vector3.Angle(muzzle.forward, aim - origin) <= a.FireConeDegrees
                && Weapon.TryFire(cmd.Fire))
                cmd.Fire = FireMode.None; // one trigger pull per decision
            LastCommand = cmd;
        }

        /// <summary>Runs a position query against the current target. Results also go to <see cref="LastQuery"/>.</summary>
        public bool FindPosition(PositionQuery query, out QueryCandidate best)
        {
            var bb = Blackboard;
            var target = PerceptionSystem.IsAlive(bb.Target) ? bb.Target : null;
            Vector3 look = target != null ? target.LookDirection : Position - bb.LastKnownPosition;
            return EnvironmentQuery.FindBest(this, query, target, bb.LastKnownPosition, look, LastQuery, out best);
        }

        void OnDamaged(DamageInfo info)
        {
            var bb = Blackboard;
            bb.LastDamagedTime = Time.time;
            bb.LastHitDirection = -info.Direction;
            bb.Suppression = Mathf.Min(1f, bb.Suppression + 0.3f);
            DangerMap.Add(Position, 0.3f);
            var shooter = info.Instigator != null ? info.Instigator.GetComponentInParent<ITargetable>() : null;
            if (shooter != null) Perceiver.ForceDetect(shooter, info.Instigator.transform.position, Time.time);
            else { bb.HasInvestigatePoint = true; bb.InvestigatePoint = Position - info.Direction * 5f; }
        }

        void Die()
        {
            if (dead) return;
            dead = true;
            CoverRegistry.ReleaseAll(this);
            if (Squad != null) Squad.OnMemberDied(this);
            Controller.Stop();
            if (Controller is Behaviour body) body.enabled = false;
            if (TryGetComponent(out NavMeshAgent agent)) agent.enabled = false;
            if (TryGetComponent(out Collider col)) col.enabled = false;
            if (!TryGetComponent(out EnemyAnimator anim) || !anim.HasDeathAnimation)
                transform.Rotate(-90f, 0f, 0f, Space.Self); // placeholder fall-over; hook Health.onDeath for ragdolls
            enabled = false;
        }

        /// <summary>
        /// Brings the agent back as if freshly spawned at <paramref name="position"/>: alive, full health and ammo, no knowledge.
        /// Used by training arenas and pooling.
        /// </summary>
        public void ResetForEpisode(Vector3 position, Quaternion rotation)
        {
            dead = false;
            if (Health is Health h) h.ResetHealth();
            if (Weapon is HitscanWeapon w) w.Refill();
            if (TryGetComponent(out Collider col)) col.enabled = true;
            if (TryGetComponent(out EnemyAnimator anim)) anim.ResetPose();
            if (Controller is Behaviour body) body.enabled = true;
            if (TryGetComponent(out NavMeshAgent agent))
            {
                agent.enabled = true;
                agent.Warp(position);
            }
            transform.SetPositionAndRotation(position, rotation);
            activeTree?.Reset();
            activeTree = null;
            tacticIndex = -1;
            nextUtilityTime = nextDecisionTime = 0f;
            LastCommand = default;
            aimNoise = Vector2.zero;
            CoverRegistry.ReleaseAll(this);
            Blackboard.Clear();
            Controller.Stop();
            Controller.SetCrouch(false);
            home = position;
            enabled = true;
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
                case ConsiderationInput.CoverAvailable: return coverNearby ? 1f : 0f;
                case ConsiderationInput.FlankCooldown:
                    return Mathf.Clamp01((Time.time - bb.LastFlankTime) / Mathf.Max(0.01f, Archetype.FlankCooldownSeconds));
                case ConsiderationInput.Suppression: return bb.Suppression;
                case ConsiderationInput.InCover: return bb.InCover ? 1f : 0f;
                case ConsiderationInput.RoleRusher: return Role == SquadRole.Rusher ? 1f : 0f;
                case ConsiderationInput.RoleSuppressor: return Role == SquadRole.Suppressor ? 1f : 0f;
                case ConsiderationInput.RoleFlanker: return Role == SquadRole.Flanker ? 1f : 0f;
                case ConsiderationInput.RoleSniper: return Role == SquadRole.Sniper ? 1f : 0f;
                case ConsiderationInput.SquadPush: return Squad != null && Squad.PushActive ? 1f : 0f;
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
