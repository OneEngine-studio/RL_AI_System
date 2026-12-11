using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Thrown fragmentation grenade: a physics ball that explodes after its fuse. Damage falls off with distance and is
    /// blocked by anything between the blast and the victim, so cover protects. The blast is heard (gunshot stimulus)
    /// and marks the DangerMap.
    /// </summary>
    public class Grenade : MonoBehaviour
    {
        static readonly Collider[] Hits = new Collider[64];
        static readonly HashSet<IDamageable> Damaged = new HashSet<IDamageable>();

        float damage, radius, explodeAt;
        GameObject instigator;

        public float Radius => radius;

        /// <summary>Velocity that carries a body from <paramref name="from"/> to <paramref name="to"/> in <paramref name="seconds"/> under gravity.</summary>
        public static Vector3 LaunchVelocity(Vector3 from, Vector3 to, float seconds, Vector3 gravity) =>
            (to - from) / seconds - 0.5f * seconds * gravity;

        public static Grenade Spawn(Vector3 from, Vector3 velocity, float fuseSeconds, float damage, float radius,
            GameObject instigator, Material material = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Grenade";
            go.transform.position = from;
            go.transform.localScale = Vector3.one * 0.15f;
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            var col = go.GetComponent<Collider>();
            if (instigator != null)
                foreach (var c in instigator.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(col, c);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = velocity;

            var g = go.AddComponent<Grenade>();
            g.damage = damage;
            g.radius = radius;
            g.instigator = instigator;
            g.explodeAt = Time.time + fuseSeconds;
            return g;
        }

        void Update()
        {
            if (Time.time >= explodeAt) Explode();
        }

        void Explode()
        {
            Vector3 center = transform.position + Vector3.up * 0.2f;
            int n = Physics.OverlapSphereNonAlloc(center, radius, Hits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Damaged.Clear();
            for (int i = 0; i < n; i++)
            {
                var victim = Hits[i].GetComponentInParent<IDamageable>();
                if (victim == null || !Damaged.Add(victim)) continue;
                Vector3 to = Hits[i].bounds.center - center;
                float dist = to.magnitude;
                if (dist > 1e-3f && Physics.Raycast(center, to / dist, out var block, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && block.collider.GetComponentInParent<IDamageable>() != victim)
                    continue; // something solid between blast and victim
                victim.ApplyDamage(new DamageInfo
                {
                    Amount = Mathf.Lerp(damage, damage * 0.2f, dist / radius),
                    Point = Hits[i].bounds.center,
                    Direction = dist > 1e-3f ? to / dist : Vector3.up,
                    Instigator = instigator,
                });
            }

            SoundStimulusBus.Emit(new Stimulus { Type = StimulusType.Gunshot, Position = center, Radius = 50f, Source = instigator });
            DangerMap.Add(center, 1.5f);

            var flash = new GameObject("Grenade Blast").AddComponent<Light>();
            flash.transform.position = center;
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.6f, 0.2f);
            flash.range = radius * 2f;
            flash.intensity = 20f;
            Destroy(flash.gameObject, 0.15f);
            Destroy(gameObject);
        }
    }
}
