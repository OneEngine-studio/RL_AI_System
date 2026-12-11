using System;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OneEngine.HybridAI.Integrations
{
    /// <summary>
    /// Makes a Unity Starter Assets FirstPersonController visible, audible and damageable to Hybrid AI,
    /// and gives it a hitscan weapon (left mouse fires, R reloads). Respawns at its start point on death.
    /// Compiled only when the HYBRIDAI_STARTERASSETS scripting define is set.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    [AddComponentMenu("OneEngine/Hybrid AI/Integrations/Starter Assets Player Adapter")]
    public class StarterAssetsPlayerAdapter : MonoBehaviour, ITargetable, ISoundEmitter
    {
        [SerializeField] HitscanWeapon weapon;
        [Tooltip("Where the player looks from. Defaults to the main camera.")]
        [SerializeField] Transform lookSource;

        [Header("Footsteps (AI hearing radius, metres)")]
        [SerializeField] float walkStepRadius = 6f;
        [SerializeField] float sprintStepRadius = 15f;
        [SerializeField] float stepInterval = 0.5f;
        [SerializeField] float sprintSpeedThreshold = 5f;

        [SerializeField] float respawnDelay = 3f;

        CharacterController cc;
        Health health;
        FirstPersonController fpc;
        float nextStepTime;
        Vector3 spawnPosition;
        Quaternion spawnRotation;

        public Vector3 AimPoint => transform.TransformPoint(cc.center);
        public Vector3 Velocity => cc.velocity;
        public Vector3 LookDirection => lookSource != null ? lookSource.forward : transform.forward;
        public bool IsCrouched => false; // Starter Assets have no crouch
        public IDamageable Damageable => health;

        public event Action<Stimulus> Emitted;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            fpc = GetComponent<FirstPersonController>();
            if (lookSource == null && Camera.main != null) lookSource = Camera.main.transform;
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        void OnEnable()
        {
            PerceptionSystem.RegisterTarget(this);
            SoundStimulusBus.Register(this);
            health.Died += OnDied;
            if (weapon != null) weapon.Fired += ReportShot;
        }

        void OnDisable()
        {
            PerceptionSystem.UnregisterTarget(this);
            SoundStimulusBus.Unregister(this);
            health.Died -= OnDied;
            if (weapon != null) weapon.Fired -= ReportShot;
        }

        void ReportShot(ShotInfo shot) => DangerMap.ReportShot(shot.Origin, shot.End, gameObject);

        void Update()
        {
            if (health.IsDead) return;

            Vector3 v = cc.velocity;
            float speed = new Vector2(v.x, v.z).magnitude;
            bool grounded = fpc != null ? fpc.Grounded : cc.isGrounded;
            if (grounded && speed > 0.5f && Time.time >= nextStepTime)
            {
                nextStepTime = Time.time + stepInterval;
                Emitted?.Invoke(new Stimulus
                {
                    Type = StimulusType.Footstep,
                    Position = transform.position,
                    Radius = speed >= sprintSpeedThreshold ? sprintStepRadius : walkStepRadius,
                    Source = gameObject,
                });
            }

            if (weapon == null) return;
            if (Mouse.current != null && Mouse.current.leftButton.isPressed) weapon.TryFire(FireMode.Tap);
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) weapon.Reload();
        }

        void OnDied()
        {
            if (fpc != null) fpc.enabled = false;
            Invoke(nameof(Respawn), respawnDelay);
        }

        void Respawn()
        {
            cc.enabled = false; // CharacterController overrides teleports while enabled
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            cc.enabled = true;
            health.ResetHealth();
            if (fpc != null) fpc.enabled = true;
        }
    }
}
