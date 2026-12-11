using System;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>Instant-hit weapon fired along this transform's forward. Emits gunshot and reload sounds for AI hearing.</summary>
    [AddComponentMenu("OneEngine/Hybrid AI/Hitscan Weapon")]
    public class HitscanWeapon : MonoBehaviour, IWeaponHandler, ISoundEmitter
    {
        [SerializeField] float damage = 12f;
        [SerializeField, Min(0.1f)] float roundsPerSecond = 8f;
        [SerializeField, Min(1)] int magSize = 30;
        [SerializeField, Min(0f)] float reloadSeconds = 2f;
        [SerializeField, Min(1)] int burstCount = 3;
        [SerializeField] float range = 100f;
        [SerializeField, Min(0f)] float spreadDegrees = 1f;
        [SerializeField] LayerMask hitMask = Physics.DefaultRaycastLayers;
        [Tooltip("Hits this close to the top of the hit collider count as headshots (DamageInfo.IsHeadshot).")]
        [SerializeField, Min(0f)] float headZone = 0.3f;

        [Header("Sound (AI hearing radius, metres)")]
        [SerializeField] float gunshotRadius = 40f;
        [SerializeField] float reloadSoundRadius = 8f;
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip fireClip;
        [SerializeField] AudioClip reloadClip;

        [Header("Visuals")]
        [Tooltip("Optional. Created at runtime when empty.")]
        [SerializeField] LineRenderer tracer;
        [SerializeField] float tracerSeconds = 0.04f;

        int ammo;
        int pendingShots;
        float nextShotTime;
        float reloadDoneTime = -1f;
        float tracerOffTime;

        public int Ammo => ammo;
        public int MagSize => magSize;
        public bool IsReloading => reloadDoneTime >= 0f;
        public float ProjectileSpeed => 0f;

        public event Action<ShotInfo> Fired;
        public event Action<Stimulus> Emitted;

        void Awake()
        {
            ammo = magSize;
            if (tracer == null) tracer = CreateTracer();
        }

        void OnEnable() => SoundStimulusBus.Register(this);
        void OnDisable() => SoundStimulusBus.Unregister(this);

        public bool TryFire(FireMode mode)
        {
            if (mode == FireMode.None || IsReloading || pendingShots > 0 || Time.time < nextShotTime) return false;
            if (ammo <= 0) { Reload(); return false; }
            pendingShots = mode == FireMode.Burst ? burstCount : 1;
            FireOne();
            return true;
        }

        public void Reload()
        {
            if (IsReloading || ammo >= magSize) return;
            pendingShots = 0;
            reloadDoneTime = Time.time + reloadSeconds;
            if (audioSource != null && reloadClip != null) audioSource.PlayOneShot(reloadClip);
            Emit(StimulusType.Reload, reloadSoundRadius);
        }

        /// <summary>Set the weapon's stats from code (factories, training arenas). A value of 0 or less keeps the current one.</summary>
        public void Configure(float damagePerShot, float shotsPerSecond, float spread)
        {
            if (damagePerShot > 0f) damage = damagePerShot;
            if (shotsPerSecond > 0f) roundsPerSecond = Mathf.Max(0.1f, shotsPerSecond);
            if (spread > 0f) spreadDegrees = spread;
        }

        /// <summary>Full magazine, no reload or burst in progress.</summary>
        public void Refill()
        {
            ammo = magSize;
            pendingShots = 0;
            reloadDoneTime = -1f;
        }

        void Update()
        {
            if (IsReloading && Time.time >= reloadDoneTime) { ammo = magSize; reloadDoneTime = -1f; }
            if (pendingShots > 0 && Time.time >= nextShotTime) FireOne();
            if (tracer != null && tracer.enabled && Time.time >= tracerOffTime) tracer.enabled = false;
        }

        void FireOne()
        {
            if (ammo <= 0) { pendingShots = 0; return; }
            ammo--;
            pendingShots--;
            nextShotTime = Time.time + 1f / roundsPerSecond;

            Vector3 origin = transform.position;
            Vector2 r = UnityEngine.Random.insideUnitCircle * Mathf.Tan(spreadDegrees * Mathf.Deg2Rad);
            Vector3 dir = (transform.forward + transform.right * r.x + transform.up * r.y).normalized;
            var shot = new ShotInfo { Origin = origin, Direction = dir };
            Vector3 end = origin + dir * range;
            if (Physics.Raycast(origin, dir, out var hit, range, hitMask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                shot.Hit = true;
                shot.HitObject = hit.collider.gameObject;
                hit.collider.GetComponentInParent<IDamageable>()?.ApplyDamage(new DamageInfo
                {
                    Amount = damage,
                    Point = hit.point,
                    Direction = dir,
                    Instigator = transform.root.gameObject,
                    IsHeadshot = hit.point.y >= hit.collider.bounds.max.y - headZone,
                });
            }

            shot.End = end;
            if (tracer != null)
            {
                tracer.SetPosition(0, origin);
                tracer.SetPosition(1, end);
                tracer.enabled = true;
                tracerOffTime = Time.time + tracerSeconds;
            }
            if (audioSource != null && fireClip != null) audioSource.PlayOneShot(fireClip);
            Fired?.Invoke(shot);
            Emit(StimulusType.Gunshot, gunshotRadius);
        }

        void Emit(StimulusType type, float radius) => Emitted?.Invoke(new Stimulus
        {
            Type = type,
            Position = transform.position,
            Radius = radius,
            Source = transform.root.gameObject,
        });

        LineRenderer CreateTracer()
        {
            // A GameObject holds one Renderer, so the tracer lives on its own child.
            var go = new GameObject("Tracer");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.startWidth = lr.endWidth = 0.02f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // shortcut: Shader.Find works in the editor; assign a tracer LineRenderer with a material for player builds.
            var shader = Shader.Find("Sprites/Default");
            if (shader != null) lr.sharedMaterial = new Material(shader) { color = new Color(1f, 0.85f, 0.4f) };
            lr.enabled = false;
            return lr;
        }
    }
}
