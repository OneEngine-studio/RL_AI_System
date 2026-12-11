using UnityEngine;

namespace OneEngine.HybridAI.Tests
{
    /// <summary>Static, damageable stand-in for a player.</summary>
    [RequireComponent(typeof(Health))]
    public class TestTarget : MonoBehaviour, ITargetable
    {
        Health health;
        public Vector3 AimPoint => transform.position + Vector3.up * 0.9f;
        public Vector3 Velocity => Vector3.zero;
        public Vector3 LookDirection => transform.forward;
        public bool IsCrouched => false;
        public IDamageable Damageable => health != null ? health : health = GetComponent<Health>();
        void OnEnable() => PerceptionSystem.RegisterTarget(this);
        void OnDisable() => PerceptionSystem.UnregisterTarget(this);
    }
}
