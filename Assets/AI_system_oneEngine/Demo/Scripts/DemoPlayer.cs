using System;
using UnityEngine;

namespace OneEngine.HybridAI.Demo
{
    /// <summary>
    /// Minimal first/third-person player for the demo scenes (V toggles the view): WASD, mouse look, Shift sprint, Ctrl/C crouch, Space jump,
    /// left mouse fire, R reload. Seen, heard (footsteps) and damaged by Hybrid AI; respawns at its start point.
    /// Replace it with your own controller plus an ITargetable adapter (see Integrations).
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    [AddComponentMenu("OneEngine/Hybrid AI/Demo/Demo Player")]
    public partial class DemoPlayer : MonoBehaviour, ITargetable, ISoundEmitter
    {
        [SerializeField] Transform cameraPivot;
        [SerializeField] HitscanWeapon weapon;
        [SerializeField] float walkSpeed = 4f, sprintSpeed = 6.5f, crouchSpeed = 2f, jumpHeight = 1f;
        [SerializeField] float lookSensitivity = 2f;
        [SerializeField] float standHeight = 1.8f, crouchHeight = 1.1f;

        [Header("Footsteps (AI hearing radius, metres)")]
        [SerializeField] float walkStepRadius = 6f;
        [SerializeField] float sprintStepRadius = 15f;
        [SerializeField] float stepInterval = 0.5f;
        [SerializeField] float respawnDelay = 3f;
        [Tooltip("On respawn, bring every enemy back alive at its start point (a fresh round).")]
        [SerializeField] bool resetEnemiesOnRespawn = true;

        [Header("Sounds (optional)")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip footstepClip, hurtClip;

        CharacterController cc;
        Health health;
        float pitch, verticalSpeed, nextStepTime;
        bool crouched;
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        (AIBrain brain, Vector3 position, Quaternion rotation)[] enemyStarts;

        public Vector3 AimPoint => transform.TransformPoint(cc.center);
        public Vector3 Velocity => cc.velocity;
        public Vector3 LookDirection => cameraPivot != null ? cameraPivot.forward : transform.forward;
        public bool IsCrouched => crouched;
        public IDamageable Damageable => health;
        public event Action<Stimulus> Emitted;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            if (cameraPivot == null && Camera.main != null) cameraPivot = Camera.main.transform;
            if (weapon == null) weapon = GetComponentInChildren<HitscanWeapon>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            AwakeThirdPerson();
        }

        void OnEnable()
        {
            PerceptionSystem.RegisterTarget(this);
            SoundStimulusBus.Register(this);
            health.Died += OnDied;
            health.Damaged += OnHudDamaged;
            health.Damaged += BodyDamaged;
            if (weapon != null) { weapon.Fired += ReportShot; weapon.Fired += BodyFired; }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void OnDisable()
        {
            PerceptionSystem.UnregisterTarget(this);
            SoundStimulusBus.Unregister(this);
            health.Died -= OnDied;
            health.Damaged -= OnHudDamaged;
            health.Damaged -= BodyDamaged;
            if (weapon != null) { weapon.Fired -= ReportShot; weapon.Fired -= BodyFired; }
        }

        void ReportShot(ShotInfo shot) => DangerMap.ReportShot(shot.Origin, shot.End, gameObject);

        void Update()
        {
            if (GameMenu.IsOpen) return;
            if (GameMenu.Instance == null && DemoInput.Pressed(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (DemoInput.Click && Cursor.lockState != CursorLockMode.Locked && !SandboxSpawner.IsOverPanel(DemoInput.MousePosition)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; return; }
            if (health.IsDead) return;

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 look = DemoInput.Look * lookSensitivity;
                transform.Rotate(0f, look.x, 0f);
                pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
                if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }

            SetCrouch(DemoInput.Crouch);
            Vector2 input = Vector2.ClampMagnitude(DemoInput.Move, 1f);
            bool sprinting = DemoInput.Sprint && !crouched && input.y > 0.1f;
            float speed = crouched ? crouchSpeed : sprinting ? sprintSpeed : walkSpeed;
            Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;

            if (cc.isGrounded)
            {
                verticalSpeed = -1f;
                if (DemoInput.Jump && !crouched) verticalSpeed = Mathf.Sqrt(2f * jumpHeight * -Physics.gravity.y);
            }
            verticalSpeed += Physics.gravity.y * Time.deltaTime;
            move.y = verticalSpeed;
            cc.Move(move * Time.deltaTime);

            float planar = new Vector2(cc.velocity.x, cc.velocity.z).magnitude;
            if (cc.isGrounded && planar > 0.5f && !crouched && Time.time >= nextStepTime) // crouch-walking is silent
            {
                nextStepTime = Time.time + stepInterval;
                if (audioSource != null && footstepClip != null) audioSource.PlayOneShot(footstepClip, sprinting ? 0.5f : 0.3f);
                Emitted?.Invoke(new Stimulus
                {
                    Type = StimulusType.Footstep, Position = transform.position, Source = gameObject,
                    Radius = sprinting ? sprintStepRadius : walkStepRadius,
                });
            }

            if (weapon == null || Cursor.lockState != CursorLockMode.Locked) return;
            if (DemoInput.Fire) weapon.TryFire(FireMode.Tap);
            if (DemoInput.Pressed(KeyCode.R)) weapon.Reload();
        }

        void SetCrouch(bool crouch)
        {
            if (crouch == crouched) return;
            if (!crouch && Physics.SphereCast(transform.position + Vector3.up * crouchHeight * 0.5f, cc.radius * 0.9f, Vector3.up,
                    out _, standHeight - crouchHeight * 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return; // no room to stand up
            crouched = crouch;
            float h = crouch ? crouchHeight : standHeight;
            cc.height = h;
            cc.center = new Vector3(0f, h * 0.5f, 0f);
        }

        void Start()
        {
            var brains = FindObjectsByType<AIBrain>();
            enemyStarts = new (AIBrain, Vector3, Quaternion)[brains.Length];
            for (int i = 0; i < brains.Length; i++) enemyStarts[i] = (brains[i], brains[i].transform.position, brains[i].transform.rotation);
        }

        void OnDied() => Invoke(nameof(Respawn), respawnDelay);

        void Respawn()
        {
            cc.enabled = false; // CharacterController overrides teleports while enabled
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            cc.enabled = true;
            health.ResetHealth();
            if (weapon != null) weapon.Refill();
            pitch = 0f;
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.identity;
            BodyRespawned();
            if (!resetEnemiesOnRespawn) return;
            foreach (var e in enemyStarts) if (e.brain != null) e.brain.ResetForEpisode(e.position, e.rotation);
        }
    }
}
