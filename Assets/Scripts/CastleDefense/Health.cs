using System;
using UnityEngine;

namespace CastleDefense
{
    public class Health : MonoBehaviour
    {
        [Tooltip("HP สูงสุด")]
        [Min(1)] public float maxHP = 100f;
        [SerializeField] float currentHP = -1f;

        [Header("Health Bar")]
        [Tooltip("แสดงหลอดเลือดเหนือหัว")]
        public bool showHealthBar = true;
        [Tooltip("ความกว้างหลอดเลือด (หน่วยในฉาก)")]
        [Min(0.1f)] public float healthBarWidth = 3f;
        [Tooltip("ความสูงหลอดเลือด (หน่วยในฉาก)")]
        [Min(0.05f)] public float healthBarHeight = 0.35f;
        [Tooltip("ระยะเหนือหัวโมเดล")]
        public float healthBarOffset = 0.8f;

        public float CurrentHP => currentHP;
        public bool IsDead => currentHP <= 0f;
        public float Percent => maxHP > 0 ? currentHP / maxHP : 0f;

        public event Action<Health> OnChanged;
        public event Action<Health> OnDied;

        void Awake()
        {
            if (currentHP < 0f) currentHP = maxHP;
        }

        void Start()
        {
            if (showHealthBar) HealthBar.Create(this);
        }

        public void ResetHP() => SetHP(maxHP);

        public void SetHP(float value)
        {
            currentHP = Mathf.Clamp(value, 0f, maxHP);
            OnChanged?.Invoke(this);
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f) return;
            currentHP = Mathf.Max(0f, currentHP - amount);
            OnChanged?.Invoke(this);
            if (IsDead) OnDied?.Invoke(this);
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f || currentHP >= maxHP) return;
            currentHP = Mathf.Min(maxHP, currentHP + amount);
            OnChanged?.Invoke(this);
        }
    }
}
