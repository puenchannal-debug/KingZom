using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// นักธนู: ยืนอยู่บนกำแพงชั้นใน ยิงซอมบี้ที่ใกล้ที่สุดในระยะ
    /// - ซอมบี้ตีไม่ถึง (ไม่มี Health) วางผ่าน ArcherPlacer
    /// - คลิกที่ตัวในแมพ -> อัปเกรด (สูงสุด 3 ขั้น: ยิงแรง / ไกล / เร็วขึ้น) หรือขาย
    public class Archer : MonoBehaviour
    {
        public static readonly List<Archer> All = new List<Archer>();

        [Tooltip("Archer = นักธนูปกติ / FrostArcher = ยิงเบาแต่ทำให้ซอมบี้ช้าลง")]
        public UnitKind kind = UnitKind.Archer;
        [Header("Frost (ใช้เมื่อ kind = FrostArcher)")]
        [Range(0.05f, 1f)] public float slowFactor = 0.5f;
        [Min(0f)] public float slowDuration = 6f;
        public const int MaxLevel = 3;

        [Header("Combat (ขั้น 0)")]
        [Tooltip("ระยะยิง (หน่วยในฉาก)")]
        [Min(0)] public float range = 6f;
        [Tooltip("ดาเมจต่อลูกธนู (25 = ซอมบี้ธรรมดาเลือด 100 ตาย 4 นัด)")]
        [Min(0)] public float damage = 25f;
        [Tooltip("จำนวนลูกที่ยิงต่อวินาที")]
        [Range(0.1f, 10f)] public float attackSpeed = 0.56f;
        [Tooltip("ความเร็วลูกธนู (หน่วย/วินาที)")]
        [Min(1f)] public float arrowSpeed = 30f;

        [Header("Upgrade (ขั้น 1 / 2 / 3)")]
        public int[] upgradeCosts = { 50, 80, 120 };
        [Tooltip("ดาเมจเพิ่ม (0.3 = +30%) ของแต่ละขั้น เทียบกับขั้น 0")]
        public float[] damageBonus = { 0.3f, 0.6f, 1f };
        [Tooltip("ระยะยิงเพิ่ม: ขั้น 1 = x1.25, ขั้น 2 = x1.5, ขั้น 3 = x2")]
        public float[] rangeBonus = { 0.25f, 0.5f, 1f };
        public float[] speedBonus = { 0.15f, 0.3f, 0.5f };
        [Tooltip("ขายได้คืนกี่ % ของเงินที่ลงไปทั้งหมด (ซื้อ + อัปเกรด)")]
        [Range(0f, 1f)] public float sellRefundPercent = 0.5f;

        [Header("Visual")]
        [Min(0)] public float turnSpeed = 720f;
        [Tooltip("ความสูงจุดปล่อยลูกธนู (ก่อนย่อขนาด)")]
        public float shootHeight = 1.5f;
        [Tooltip("ขนาดวงแดงตอนยิง")]
        [Min(0.1f)] public float attackRingRadius = 1.2f;

        public int Level { get; private set; }
        public bool CanUpgrade => Level < MaxLevel && Level < upgradeCosts.Length;
        public int NextUpgradeCost => CanUpgrade ? upgradeCosts[Level] : 0;
        /// เงินที่ลงไปทั้งหมด (ตั้งตอนวาง + บวกตอนอัปเกรด)
        public int TotalSpent { get; set; }
        public int SellValue => Mathf.RoundToInt(TotalSpent * sellRefundPercent);

        float cooldown;
        float baseDamage, baseRange, baseSpeed;
        Vector3 baseScale;

        void Awake() => CaptureBase();

        /// ตั้งเป็นนักธนูน้ำแข็ง: ดาเมจ 1/3 ของปกติ (เรียกตอนวาง ก่อนอัปเกรด)
        public void MakeFrost(float damageRatio)
        {
            kind = UnitKind.FrostArcher;
            damage *= damageRatio;
            CaptureBase();
        }

        void CaptureBase()
        {
            baseDamage = damage;
            baseRange = range;
            baseSpeed = attackSpeed;
        }

        /// คูณระยะยิงพื้นฐาน (เช่น ยืนบนตึกนักธนูในด่าน 4) อัปเกรดทีหลังก็ยังคิดจากค่านี้
        public void ScaleRange(float multiplier)
        {
            range *= multiplier;
            baseRange *= multiplier;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// เรียกหลังตั้งขนาดตอนวาง (ใช้ขยายตัวเล็กน้อยตามขั้นอัปเกรด)
        public void SetBaseScale() => baseScale = transform.localScale;

        public bool TryUpgrade()
        {
            if (!CanUpgrade) return false;
            if (Castle.Instance != null && Castle.Instance.IsEnded) return false;
            int cost = NextUpgradeCost;
            var eco = Economy.Instance;
            if (eco == null || !eco.TrySpend(cost)) { Debug.Log("เงินไม่พออัปเกรดนักธนู"); return false; }
            Level++;
            TotalSpent += cost;
            float dmg = Bonus(damageBonus), rng = Bonus(rangeBonus), spd = Bonus(speedBonus);
            damage = baseDamage * (1f + dmg);
            range = baseRange * (1f + rng);
            attackSpeed = Mathf.Min(10f, baseSpeed * (1f + spd));
            if (baseScale != Vector3.zero) transform.localScale = baseScale * (1f + 0.08f * Level);
            CombatVfx.Ring(transform.position, 0.3f, 2.5f, 0.5f, 0.25f, new Color(1f, 0.85f, 0.2f));
            return true;
        }

        float Bonus(float[] table) => Level > 0 && Level - 1 < table.Length ? table[Level - 1] : 0f;

        public void Sell()
        {
            if (Economy.Instance != null) Economy.Instance.AddGold(SellValue);
            Destroy(gameObject);
        }

        void Update()
        {
            if (Castle.Instance != null && Castle.Instance.IsEnded) return;
            cooldown -= Time.deltaTime;

            // Frost Archer เล็งตัวที่เลือดเหลือมากสุดในระยะ (ชะลอตัวอึดก่อน) / นักธนูปกติยิงตัวที่ใกล้สุด
            Zombie z = kind == UnitKind.FrostArcher ? Zombie.FindHighestHp(transform.position, range) : Zombie.FindNearest(transform.position, range);
            if (z == null) return;
            Face(z.transform.position);
            if (cooldown > 0f) return;

            cooldown = 1f / Mathf.Max(0.01f, attackSpeed);
            Vector3 from = transform.position + Vector3.up * shootHeight * transform.lossyScale.y;
            if (kind == UnitKind.FrostArcher) Arrow.Shoot(from, z, damage, arrowSpeed, slowFactor, slowDuration);
            else Arrow.Shoot(from, z, damage, arrowSpeed);
            UnitAnimator.Attack(this);
            CombatVfx.AttackRing(transform.position, attackRingRadius);
        }

        void Face(Vector3 p)
        {
            Vector3 d = p - transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), turnSpeed * Time.deltaTime);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.55f, 0.15f);
            Gizmos.DrawWireSphere(transform.position, range);
        }
    }
}
