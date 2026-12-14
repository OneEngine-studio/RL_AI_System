using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Drives a character Animator from the AI body. Only parameters the controller actually has are written:
    /// float Speed (m/s), MoveX/MoveZ (local m/s, for directional blend trees), AimPitch (degrees, up positive),
    /// MotionSpeed (=1), bool Grounded (=true), bool Crouch, bool Reload, bool FullBody (a roll or knockback owns the body),
    /// trigger Fire, trigger Hit, trigger HitHead (headshot; falls back to Hit), bool Dead.
    /// A controller without Dead is frozen on death instead. Other components fire extra triggers through <see cref="Trigger"/>.
    /// </summary>
    [AddComponentMenu("OneEngine/Hybrid AI/Enemy Animator")]
    public class EnemyAnimator : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField, Min(0f)] float damping = 0.1f;

        static readonly int SpeedId = Animator.StringToHash("Speed"), MoveXId = Animator.StringToHash("MoveX"),
            MoveZId = Animator.StringToHash("MoveZ"), AimPitchId = Animator.StringToHash("AimPitch"),
            MotionSpeedId = Animator.StringToHash("MotionSpeed"), GroundedId = Animator.StringToHash("Grounded"),
            CrouchId = Animator.StringToHash("Crouch"), ReloadId = Animator.StringToHash("Reload"),
            FullBodyId = Animator.StringToHash("FullBody"), FireId = Animator.StringToHash("Fire"),
            HitId = Animator.StringToHash("Hit"), HitHeadId = Animator.StringToHash("HitHead"), DeadId = Animator.StringToHash("Dead");

        readonly HashSet<int> parameters = new HashSet<int>();
        IAIController body;
        NavMeshAIController navBody;
        IWeaponHandler weapon;
        IDamageable health;

        public Animator Animator => animator;

        public void Configure(Animator a) => animator = a;

        /// <summary>True when the controller plays its own death (has a Dead parameter).</summary>
        public bool HasDeathAnimation => parameters.Contains(DeadId) && animator != null && animator.enabled;

        /// <summary>Back to the default pose and state (leaves a death or any other clip), e.g. when the agent respawns.</summary>
        public void ResetPose()
        {
            if (animator == null) return;
            animator.enabled = true;
            animator.Rebind();
            if (parameters.Contains(MotionSpeedId)) animator.SetFloat(MotionSpeedId, 1f);
            if (parameters.Contains(GroundedId)) animator.SetBool(GroundedId, true);
            animator.Update(0f);
        }

        /// <summary>Sets a trigger if the controller has it. Returns false otherwise.</summary>
        public bool Trigger(int id)
        {
            if (!enabled || !parameters.Contains(id)) return false;
            animator.SetTrigger(id);
            return true;
        }

        void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null) { enabled = false; return; }
            animator.applyRootMotion = false; // the NavMeshAgent owns movement

            body = GetComponent<IAIController>();
            navBody = body as NavMeshAIController;
            weapon = GetComponentInChildren<IWeaponHandler>();
            health = GetComponent<IDamageable>();

            foreach (var p in animator.parameters) parameters.Add(p.nameHash);
            if (parameters.Contains(MotionSpeedId)) animator.SetFloat(MotionSpeedId, 1f);
            if (parameters.Contains(GroundedId)) animator.SetBool(GroundedId, true);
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

        void OnFired(ShotInfo _) => Trigger(FireId);

        void OnDamaged(DamageInfo info)
        {
            if (health.IsDead)
            {
                if (parameters.Contains(DeadId)) animator.SetBool(DeadId, true);
                else animator.enabled = false; // no death clip: keep the last pose for the brain's fall-over
            }
            else if (!info.IsHeadshot || !Trigger(HitHeadId)) Trigger(HitId);
        }

        void Update()
        {
            if (body == null || !animator.enabled) return;
            Vector3 v = body.Velocity;
            v.y = 0f;
            float dt = Time.deltaTime;
            if (parameters.Contains(SpeedId)) animator.SetFloat(SpeedId, v.magnitude, damping, dt);
            if (parameters.Contains(MoveXId))
            {
                Vector3 local = transform.InverseTransformDirection(v);
                animator.SetFloat(MoveXId, local.x, damping, dt);
                animator.SetFloat(MoveZId, local.z, damping, dt);
            }
            if (navBody == null) return;
            if (parameters.Contains(CrouchId)) animator.SetBool(CrouchId, navBody.IsCrouched);
            if (parameters.Contains(FullBodyId)) animator.SetBool(FullBodyId, navBody.IsDashing);
            if (parameters.Contains(AimPitchId) && navBody.AimPivot != null)
                animator.SetFloat(AimPitchId, -Mathf.DeltaAngle(0f, navBody.AimPivot.localEulerAngles.x), damping, dt);
            if (parameters.Contains(ReloadId) && weapon != null) animator.SetBool(ReloadId, weapon.IsReloading);
        }
    }
}
