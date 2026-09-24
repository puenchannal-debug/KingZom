using System;
using UnityEngine;

namespace CastleDefense
{
    public class Health : MonoBehaviour
    {
        [Tooltip("HP สูงสุด")]
        [Min(1)] public float maxHP = 100f;
        [SerializeField] float currentHP = -1f;

        public float CurrentHP => currentHP;
        public bool IsDead => currentHP <= 0f;
        public float Percent => maxHP > 0 ? currentHP / maxHP : 0f;

        public event Action<Health> OnChanged;
        public event Action<Health> OnDied;

        void Awake()
        {
            if (currentHP < 0f) currentHP = maxHP;
        }

        public void ResetHP()
        {
            currentHP = maxHP;
            OnChanged?.Invoke(this);
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f) return;
            currentHP = Mathf.Max(0f, currentHP - amount);
            OnChanged?.Invoke(this);
            if (IsDead) OnDied?.Invoke(this);
        }

        /// ใช้กับไอเทมฮีลในอนาคต
        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            currentHP = Mathf.Min(maxHP, currentHP + amount);
            OnChanged?.Invoke(this);
        }
    }
}
