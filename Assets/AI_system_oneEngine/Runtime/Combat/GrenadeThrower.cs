using System.Collections;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Optional: lobs a grenade at the target's last known position when it has been hiding for a while, to flush it out
    /// of cover. Holds the throw if a squadmate is inside the blast radius. Fires the Animator trigger Throw and a Grenade callout.
    /// </summary>
    [RequireComponent(typeof(AIBrain))]
    [AddComponentMenu("OneEngine/Hybrid AI/Grenade Thrower")]
    public class GrenadeThrower : MonoBehaviour
    {
        [SerializeField, Min(0f)] float damage = 60f;
        [SerializeField, Min(0.5f)] float radius = 5f;
        [SerializeField, Min(0.1f)] float fuseSeconds = 2.5f;
        [SerializeField, Min(0f)] float minRange = 6f;
        [SerializeField, Min(0f)] float maxRange = 22f;
        [SerializeField, Min(0f)] float cooldown = 15f;
        [Tooltip("Throw only after the target has been out of sight this long, and not after it has been gone for maxHiddenSeconds.")]
        [SerializeField, Min(0f)] float hiddenSeconds = 1.5f;
        [SerializeField, Min(0f)] float maxHiddenSeconds = 8f;
        [Tooltip("Seconds from the start of the throw animation to the release.")]
        [SerializeField, Min(0f)] float releaseDelay = 0.45f;
        [SerializeField] Material grenadeMaterial;

        static readonly int ThrowId = Animator.StringToHash("Throw");
        static readonly Collider[] Nearby = new Collider[32];

        AIBrain brain;
        NavMeshAIController body;
        EnemyAnimator anim;
        Transform hand;
        float nextThrow, nextCheck;

        public bool IsThrowing { get; private set; }

        void Awake()
        {
            brain = GetComponent<AIBrain>();
            body = GetComponent<NavMeshAIController>();
            anim = GetComponent<EnemyAnimator>();
            nextThrow = Time.time + Random.Range(2f, cooldown * 0.5f); // squads don't all throw at once
        }

        void Start()
        {
            var a = anim != null ? anim.Animator : null;
            if (a != null && a.isHuman) hand = a.GetBoneTransform(HumanBodyBones.RightHand);
        }

        void Update()
        {
            float now = Time.time;
            if (now < nextCheck) return;
            nextCheck = now + 0.5f;
            if (IsThrowing || now < nextThrow || !brain.enabled || (body != null && body.IsDashing)) return;

            var bb = brain.Blackboard;
            if (bb.Target == null || !AIBrain.IsCombat(bb.Tactic)) return;
            float hidden = bb.TimeSinceSeen(now);
            if (hidden < hiddenSeconds || hidden > maxHiddenSeconds) return;
            Vector3 at = bb.LastKnownPosition;
            Vector3 flat = at - transform.position;
            flat.y = 0f;
            float d = flat.magnitude;
            if (d < minRange || d > maxRange || AllyNear(at)) return;

            nextThrow = now + cooldown;
            StartCoroutine(Throw(at, d));
        }

        bool AllyNear(Vector3 at)
        {
            int n = Physics.OverlapSphereNonAlloc(at, radius, Nearby, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var other = Nearby[i].GetComponentInParent<AIBrain>();
                if (other != null && other != brain) return true;
            }
            return false;
        }

        IEnumerator Throw(Vector3 at, float distance)
        {
            IsThrowing = true;
            if (anim != null) anim.Trigger(ThrowId);
            if (brain.Squad != null) brain.Squad.Callout(brain, CalloutType.Grenade);
            DangerMap.Add(at, 1f); // squadmates' position queries avoid the landing zone
            yield return new WaitForSeconds(releaseDelay);
            IsThrowing = false;
            if (!brain.enabled) yield break; // died mid-throw

            Vector3 from = hand != null ? hand.position : transform.position + Vector3.up * 1.6f;
            float flight = Mathf.Lerp(0.9f, 1.6f, Mathf.InverseLerp(minRange, maxRange, distance)); // higher lob further out, clears walls
            Grenade.Spawn(from, Grenade.LaunchVelocity(from, at, flight, Physics.gravity), fuseSeconds, damage, radius, gameObject, grenadeMaterial);
        }
    }
}
