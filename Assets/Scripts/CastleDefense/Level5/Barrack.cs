using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    public enum BarrackType { Arrow, Frost, Bomb }

    /// บาร์แลก (ด่าน 5) สร้างบนช่องสีเหลือง (BarrackSpot)
    /// - Arrow: ยิงอัตโนมัติ ดาเมจ/ความเร็วเท่านักธนู แต่ระยะ 2 เท่า / สกิล "ฝนธนู" วงกลม ดาเมจสูง
    /// - Frost: ยิงอัตโนมัติแบบ Frost Archer (ทำให้ช้า) / สกิล "พื้นน้ำแข็ง" สี่เหลี่ยมยาว ใช้ได้ 2 ครั้ง คูลดาวน์แยกกัน
    /// - Bomb: ไม่ยิง / สกิล "ทุ่นระเบิด" มีวงแดงบนพื้น ใครเข้าวง (ซอมบี้หรือทหารเรา) นับถอยหลัง 2 วิแล้วระเบิดทั้งวง
    /// คลิกบาร์แลก = เล็งสกิล (BarracksController) คลิกซ้ายวาง / คลิกขวาหรือ ESC ยกเลิก
    public class Barrack : MonoBehaviour
    {
        public static readonly List<Barrack> All = new List<Barrack>();

        public BarrackType type;

        [Header("ยิงอัตโนมัติ (Arrow / Frost)")]
        [Tooltip("ระยะยิง: นักธนูปกติ 6 x 2 เท่า = 12 แล้วคูณ 1.5 เพราะแมพด่าน 5 ใหญ่ขึ้นและบาร์แลกอยู่กลางลาน ห่างทางเดินราว 14-17")]
        public float range = 18f;
        [Tooltip("ดาเมจต่อดอก (ลดจาก 25 เพราะแรงเกิน)")]
        public float arrowDamage = 15f;
        [Tooltip("Frost ดาเมจเหลือเท่านี้ของ Arrow")]
        public float frostDamageRatio = 1f / 3f;
        public float attackSpeed = 0.56f;
        public float arrowSpeed = 30f;
        [Range(0.05f, 1f)] public float frostSlowFactor = 0.5f;
        public float frostSlowDuration = 6f;

        [Header("สกิล")]
        [Tooltip("เล็งสกิลได้ไกลจากบาร์แลกเท่านี้")]
        public float skillRange = 24f;
        public float arrowRainCooldown = 35f;
        public float arrowRainRadius = 4f;
        public float arrowRainDamage = 150f;
        public float frostCooldown = 25f;
        [Tooltip("Frost ใช้สกิลได้กี่ครั้ง (แต่ละครั้งนับคูลดาวน์แยกกัน)")]
        [Min(1)] public int frostCharges = 2;
        public Vector2 frostSize = new Vector2(3f, 10f);
        public float frostDuration = 6f;
        [Range(0.05f, 1f)] public float frostFieldSlow = 0.4f;
        public float frostFieldDamage = 20f;
        public float bombCooldown = 45f;
        public float bombDamage = 150f;
        [Tooltip("รัศมีวงระเบิด: ครึ่งหนึ่งของความกว้างทางกลาง (ทางกลางกว้างราว 11.5) วางตรงไหนบนทางก็คลุมทั้งทาง")]
        public float bombRadius = 5.5f;
        [Tooltip("มีคนเข้าวงแล้วนับถอยหลังกี่วินาทีก่อนระเบิด")]
        public float bombFuse = 2f;
        [Min(1)] public int maxTraps = 2;

        float[] charges; // คูลดาวน์ที่เหลือของแต่ละครั้ง (0 = พร้อม)
        public int MaxCharges => type == BarrackType.Frost ? Mathf.Max(1, frostCharges) : 1;
        float[] Charges { get { if (charges == null || charges.Length != MaxCharges) charges = new float[MaxCharges]; return charges; } }
        /// ใช้ได้อีกกี่ครั้งตอนนี้
        public int ReadyCharges { get { int n = 0; foreach (var c in Charges) if (c <= 0f) n++; return n; } }
        /// ครั้งที่ใกล้กลับมาที่สุด เหลืออีกกี่วินาที (0 = ครบทุกครั้งแล้ว)
        public float CooldownLeft { get { float best = 0f; foreach (var c in Charges) if (c > 0f && (best <= 0f || c < best)) best = c; return best; } }
        public bool SkillReady => ReadyCharges > 0;
        public float Cooldown => type == BarrackType.Arrow ? arrowRainCooldown : type == BarrackType.Frost ? frostCooldown : bombCooldown;
        public string TypeName => type == BarrackType.Arrow ? "ARROW BARRACK" : type == BarrackType.Frost ? "FROST BARRACK" : "BOMB BARRACK";
        public Color SkillColor => type == BarrackType.Arrow ? new Color(1f, 0.82f, 0.25f) : type == BarrackType.Frost ? new Color(0.45f, 0.82f, 1f) : new Color(1f, 0.3f, 0.22f);
        public string SkillIcon => type == BarrackType.Arrow ? "skill_arrowrain" : type == BarrackType.Frost ? "skill_frost" : "skill_bomb";
        public string SkillName => type == BarrackType.Arrow ? "ARROW RAIN" : type == BarrackType.Frost ? "ICE FIELD" : "BOMB TRAP";
        public float ShootHeight { get; set; } = 8f;

        readonly List<BombTrap> traps = new List<BombTrap>();
        float shotTimer;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        static bool Ended => Castle.Instance != null && Castle.Instance.IsEnded;

        void Update()
        {
            if (Ended) return;
            var cs = Charges;
            for (int i = 0; i < cs.Length; i++) if (cs[i] > 0f) cs[i] = Mathf.Max(0f, cs[i] - Time.deltaTime);
            if (type == BarrackType.Bomb) return;

            shotTimer -= Time.deltaTime;
            if (shotTimer > 0f) return;
            Vector3 p = transform.position;
            Zombie z = type == BarrackType.Frost ? Zombie.FindHighestHp(p, range) : Zombie.FindNearest(p, range);
            if (z == null) return;
            shotTimer = 1f / Mathf.Max(0.05f, attackSpeed);
            Vector3 from = p + Vector3.up * ShootHeight;
            if (type == BarrackType.Frost) Arrow.Shoot(from, z, arrowDamage * frostDamageRatio, arrowSpeed, frostSlowFactor, frostSlowDuration);
            else Arrow.Shoot(from, z, arrowDamage, arrowSpeed);
        }

        /// จุดนี้อยู่ในระยะเล็งสกิลไหม
        public bool InSkillRange(Vector3 point)
        {
            Vector3 d = point - transform.position; d.y = 0f;
            return d.magnitude <= skillRange;
        }

        /// ใช้สกิลที่จุด point (dir = แนวของพื้นน้ำแข็ง)
        public bool Cast(Vector3 point, Vector3 dir)
        {
            if (!SkillReady || Ended) return false;
            switch (type)
            {
                case BarrackType.Arrow:
                    ArrowRain.Spawn(point, arrowRainRadius, arrowRainDamage);
                    break;
                case BarrackType.Frost:
                    FrostField.Spawn(point, dir, frostSize, frostDuration, frostFieldSlow, frostFieldDamage);
                    break;
                default:
                    traps.RemoveAll(t => t == null);
                    if (traps.Count >= maxTraps) { Destroy(traps[0].gameObject); traps.RemoveAt(0); } // เกินจำนวน -> อันเก่าสุดหายไป
                    traps.Add(BombTrap.Spawn(point, bombDamage, bombRadius, bombFuse));
                    break;
            }
            var cs = Charges;
            for (int i = 0; i < cs.Length; i++) if (cs[i] <= 0f) { cs[i] = Cooldown; break; } // ใช้ครั้งที่พร้อมอยู่ 1 ครั้ง
            return true;
        }
    }
}
