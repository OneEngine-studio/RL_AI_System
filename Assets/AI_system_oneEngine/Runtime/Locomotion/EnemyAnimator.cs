using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Drives a character Animator from the AI body. Only parameters the controller actually has are written:
    /// float Speed (m/s), MoveX/MoveZ (local m/s, for strafe blend trees), MotionSpeed (=1), bool Grounded (=true),
    /// bool Crouch, bool Reload, trigger Fire, trigger Hit, bool Dead. A controller without Dead is frozen on death instead.
    /// </summary>
    [AddComponentMenu("OneEngine/Hybrid AI/Enemy Animator")]
    public class EnemyAnimator : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField, Min(0f)] float damping = 0.1f;

        static readonly int SpeedId = Animator.StringToHash("Speed"), MoveXId = Animator.StringToHash("MoveX"),
            MoveZId = Animator.StringToHash("MoveZ"), MotionSpeedId = Animator.StringToHash("MotionSpeed"),
            GroundedId = Animator.StringToHash("Grounded"), CrouchId = Animator.StringToHash("Crouch"),
            FireId = Animator.StringToHash("Fire"), ReloadId = Animator.StringToHash("Reload"), HitId = Animator.StringToHash("Hit"), DeadId = Animator.StringToHash("Dead");

        IAIController body;
        NavMeshAIController navBody;
        IWeaponHandler weapon;
        IDamageable health;
        bool hasSpeed, hasMove, hasCrouch, hasReload, hasFire, hasHit, hasDead;

        public void Configure(Animator a) => animator = a;

        /// <summary>True when the controller plays its own death (has a Dead parameter).</summary>
        public bool HasDeathAnimation => hasDead && animator != null && animator.enabled;

        void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null) { enabled = false; return; }
            animator.applyRootMotion = false; // the NavMeshAgent owns movement

            body = GetComponent<IAIController>();
            navBody = body as NavMeshAIController;
            weapon = GetComponentInChildren<IWeaponHandler>();
            health = GetComponent<IDamageable>();

            foreach (var p in animator.parameters)
            {
                if (p.nameHash == SpeedId) hasSpeed = true;
                else if (p.nameHash == MoveXId) hasMove = true;
                else if (p.nameHash == CrouchId) hasCrouch = true;
                else if (p.nameHash == ReloadId) hasReload = true;
                else if (p.nameHash == FireId) hasFire = true;
                else if (p.nameHash == HitId) hasHit = true;
                else if (p.nameHash == DeadId) hasDead = true;
                else if (p.nameHash == MotionSpeedId) animator.SetFloat(MotionSpeedId, 1f);
                else if (p.nameHash == GroundedId) animator.SetBool(GroundedId, true);
            }
        }

        void OnEnable()
        {
            if (weapon != null) weapon.Fired += OnFired;
            if (health != null) health.Damaged += OnDamaged;
        }

        void OnDisable()
        {
            if (weapon != null) weapon.Fired -= OnFired;
            if (health != null) health.Damaged -= OnDamaged;
        }

        void OnFired(ShotInfo _) { if (hasFire) animator.SetTrigger(FireId); }

        void OnDamaged(DamageInfo _)
        {
            if (health.IsDead)
            {
                if (hasDead) animator.SetBool(DeadId, true);
                else animator.enabled = false; // no death clip: keep the last pose for the brain's fall-over
            }
            else if (hasHit) animator.SetTrigger(HitId);
        }

        void Update()
        {
            if (body == null || !animator.enabled) return;
            Vector3 v = body.Velocity;
            v.y = 0f;
            float dt = Time.deltaTime;
            if (hasSpeed) animator.SetFloat(SpeedId, v.magnitude, damping, dt);
            if (hasMove)
            {
                Vector3 local = transform.InverseTransformDirection(v);
                animator.SetFloat(MoveXId, local.x, damping, dt);
                animator.SetFloat(MoveZId, local.z, damping, dt);
            }
            if (hasCrouch && navBody != null) animator.SetBool(CrouchId, navBody.IsCrouched);
            if (hasReload && weapon != null) animator.SetBool(ReloadId, weapon.IsReloading);
        }
    }
}
