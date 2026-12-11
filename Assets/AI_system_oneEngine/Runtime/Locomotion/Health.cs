using System;
using UnityEngine;
using UnityEngine.Events;

namespace OneEngine.HybridAI
{
    [AddComponentMenu("OneEngine/Hybrid AI/Health")]
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] float maxHealth = 100f;
        [SerializeField] UnityEvent onDeath = new UnityEvent();

        float current;

        public float Max => maxHealth;
        public float Current => current;
        public float Health01 => current / maxHealth;
        public bool IsDead => current <= 0f;

        public event Action<DamageInfo> Damaged;
        public event Action Died;

        void Awake() => current = maxHealth;

        public void ApplyDamage(in DamageInfo info)
        {
            if (IsDead || info.Amount <= 0f) return;
            current = Mathf.Max(0f, current - info.Amount);
            Damaged?.Invoke(info);
            if (!IsDead) return;
            Died?.Invoke();
            onDeath.Invoke();
        }

        public void ResetHealth() => current = maxHealth;

        /// <summary>Sets the maximum and refills to it.</summary>
        public void SetMax(float max)
        {
            maxHealth = Mathf.Max(1f, max);
            current = maxHealth;
        }
    }
}
