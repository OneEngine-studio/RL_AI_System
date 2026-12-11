using UnityEngine;
using UnityEngine.AI;

namespace OneEngine.HybridAI.ML.Training
{
    /// <summary>
    /// Scripted stand-in for the player in training arenas: wanders on the NavMesh at a set speed, turns to face its
    /// opponent and shoots back with a set hit chance. Curriculum parameters drive speed and accuracy.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(NavMeshAgent))]
    public class OpponentBot : MonoBehaviour, ITargetable
    {
        [SerializeField] float damage = 10f;
        [SerializeField, Min(0.1f)] float shotsPerSecond = 4f;
        [SerializeField] float turnRate = 240f;
        [SerializeField] float wanderRadius = 6f;

        NavMeshAgent nav;
        Health health;
        Transform opponent;
        IAIController opponentController;
        float accuracy, nextShot, nextMove;

        public Vector3 AimPoint => transform.position + Vector3.up * 1.2f;
        public Vector3 Velocity => nav != null && nav.enabled ? nav.velocity : Vector3.zero;
        public Vector3 LookDirection => transform.forward;
        public bool IsCrouched => false;
        public IDamageable Damageable => health;
        public Health Health => health;

        void Awake()
        {
            nav = GetComponent<NavMeshAgent>();
            nav.updateRotation = false;
            health = GetComponent<Health>();
        }

        void OnEnable() => PerceptionSystem.RegisterTarget(this);
        void OnDisable() => PerceptionSystem.UnregisterTarget(this);

        public void ResetBot(Vector3 position, Transform opponentTransform, float speed, float hitChance)
        {
            health.ResetHealth();
            opponent = opponentTransform;
            opponentController = opponentTransform.GetComponentInParent<IAIController>();
            accuracy = hitChance;
            nav.Warp(position);
            nav.speed = speed;
            nav.isStopped = speed <= 0.01f;
            nextMove = 0f;
            nextShot = Time.time + Random.Range(0.3f, 1f); // a beat to react
            if (opponent != null) transform.rotation = Quaternion.LookRotation(Flat(opponent.position - position));
        }

        void Update()
        {
            if (health.IsDead || opponent == null) return;
            if (!nav.isStopped && Time.time >= nextMove)
            {
                nextMove = Time.time + Random.Range(1f, 3f);
                Vector2 r = Random.insideUnitCircle * wanderRadius;
                if (NavMesh.SamplePosition(transform.position + new Vector3(r.x, 0f, r.y), out var hit, 2f, NavMesh.AllAreas))
                    nav.SetDestination(hit.position);
            }

            Vector3 to = Flat(opponent.position - transform.position);
            if (to.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), turnRate * Time.deltaTime);

            if (Time.time < nextShot) return;
            nextShot = Time.time + 1f / shotsPerSecond;
            // crouched chest sits below the 1 m low cover, so crouching behind it actually protects
            float chestHeight = opponentController is NavMeshAIController c && c.IsCrouched ? 0.75f : 1.2f;
            Vector3 eye = AimPoint, chest = opponent.position + Vector3.up * chestHeight;
            if (Vector3.Angle(transform.forward, to) > 10f) return; // still turning
            if (!Physics.Linecast(eye, chest, out var los, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || los.collider.transform.root != opponent.root) return; // no clear shot
            DangerMap.ReportShot(eye, chest, gameObject); // near-miss pressure either way
            if (Random.value >= accuracy) return;
            opponent.GetComponentInParent<IDamageable>()?.ApplyDamage(new DamageInfo
            {
                Amount = damage, Point = chest, Direction = (chest - eye).normalized, Instigator = gameObject,
            });
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
