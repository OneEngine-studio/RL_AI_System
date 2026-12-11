using UnityEngine;
using UnityEngine.AI;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Optional physical reactions to damage: a knockback when one hit takes a large share of health (grenades, sniper rounds),
    /// and a sideways dodge roll when hit in the open. Both move the body with <see cref="NavMeshAIController.Dash"/> and fire the
    /// Animator triggers Knockback / Roll through <see cref="EnemyAnimator"/> when present.
    /// </summary>
    [RequireComponent(typeof(NavMeshAIController))]
    [AddComponentMenu("OneEngine/Hybrid AI/Hit Reactions")]
    public class HitReactions : MonoBehaviour
    {
        [Header("Knockback")]
        [Tooltip("A single hit removing at least this fraction of max health knocks the body back.")]
        [SerializeField, Range(0.05f, 1f)] float knockbackFraction = 0.25f;
        [SerializeField, Min(0f)] float knockbackDistance = 1.5f;
        [SerializeField, Min(0.05f)] float knockbackSeconds = 0.6f;

        [Header("Dodge roll")]
        [SerializeField, Range(0f, 1f)] float rollChance = 0.3f;
        [SerializeField, Min(0f)] float rollCooldown = 6f;
        [SerializeField, Min(0f)] float rollDistance = 3.5f;
        [SerializeField, Min(0.05f)] float rollSeconds = 1.2f; // matches the demo roll clip

        static readonly int KnockbackId = Animator.StringToHash("Knockback"), RollId = Animator.StringToHash("Roll");

        NavMeshAIController body;
        AIBrain brain;
        IDamageable health;
        EnemyAnimator anim;
        float lastHealth01 = 1f;
        float nextRoll;

        void Awake()
        {
            body = GetComponent<NavMeshAIController>();
            brain = GetComponent<AIBrain>();
            health = GetComponent<IDamageable>();
            anim = GetComponent<EnemyAnimator>();
        }

        void OnEnable()
        {
            if (health == null) return;
            lastHealth01 = health.Health01;
            health.Damaged += OnDamaged;
        }

        void OnDisable()
        {
            if (health != null) health.Damaged -= OnDamaged;
        }

        void OnDamaged(DamageInfo info)
        {
            float drop = lastHealth01 - health.Health01; // works with any IDamageable, no max-health API needed
            lastHealth01 = health.Health01;
            if (health.IsDead || body.IsDashing) return;

            if (drop >= knockbackFraction)
            {
                body.Dash(info.Direction, knockbackDistance, knockbackSeconds, false);
                if (anim != null) anim.Trigger(KnockbackId);
                return;
            }

            bool covered = brain != null && brain.Blackboard.InCover;
            if (Time.time < nextRoll || covered || body.IsCrouched || Random.value >= rollChance) return;
            Vector3 side = Vector3.Cross(Vector3.up, info.Direction);
            if (side.sqrMagnitude < 1e-4f) return;
            side = side.normalized * (Random.value < 0.5f ? 1f : -1f);
            if (!Clear(side)) side = -side;
            if (!Clear(side)) return;
            nextRoll = Time.time + rollCooldown;
            body.Dash(side, rollDistance, rollSeconds, true);
            if (anim != null) anim.Trigger(RollId);
        }

        bool Clear(Vector3 dir) =>
            !NavMesh.Raycast(transform.position, transform.position + dir * rollDistance, out _, NavMesh.AllAreas);
    }
}
