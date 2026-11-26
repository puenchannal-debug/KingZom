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

        [Header("Hit Flash")]
        [Tooltip("กะพริบแดงตอนโดนตี")]
        public bool flashOnHit = true;

        public float CurrentHP => currentHP;
        public bool IsDead => currentHP <= 0f;
        public float Percent => maxHP > 0 ? currentHP / maxHP : 0f;

        public event Action<Health> OnChanged;
        public event Action<Health> OnDied;
        /// โดนดาเมจ (Health, จำนวนดาเมจ)
        public event Action<Health, float> OnDamaged;

        void Awake()
        {
            if (currentHP < 0f) currentHP = maxHP;
        }

        void Start()
        {
            if (showHealthBar) HealthBar.Create(this);
            if (flashOnHit && GetComponent<HitFlash>() == null) gameObject.AddComponent<HitFlash>();
        }

        public void ResetHP() => SetHP(maxHP);

        public void SetHP(float value)
        {
            currentHP = Mathf.Clamp(value, 0f, maxHP);
            OnChanged?.Invoke(this);
        }

        // สถานะ "เปราะ" (จากธนูน้ำแข็ง / ทุ่งน้ำแข็งของบาร์แลก Frost): รับดาเมจจากทุกอย่างเพิ่ม
        float vulnerableBonus, vulnerableUntil;
        public bool IsVulnerable => vulnerableBonus > 0f && Time.time < vulnerableUntil;

        /// ทำให้รับดาเมจเพิ่ม bonus (0.3 = +30%) เป็นเวลา duration วินาที (ซ้อนกัน = เอาค่าที่มากกว่า ต่อเวลา)
        public void MakeVulnerable(float bonus, float duration)
        {
            if (bonus <= 0f || duration <= 0f) return;
            vulnerableBonus = IsVulnerable ? Mathf.Max(vulnerableBonus, bonus) : bonus;
            vulnerableUntil = Mathf.Max(vulnerableUntil, Time.time + duration);
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f) return;
            if (IsVulnerable) amount *= 1f + vulnerableBonus;
            currentHP = Mathf.Max(0f, currentHP - amount);
            OnDamaged?.Invoke(this, amount);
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
