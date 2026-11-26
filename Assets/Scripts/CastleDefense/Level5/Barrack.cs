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
        [Tooltip("Arrow: ดาเมจต่อดอก (สายฆ่าตัวอึดตัวเดียว)")]
        public float arrowDamage = 22f;
        [Tooltip("Arrow: ยิงกี่ดอกต่อวินาที")]
        public float arrowAttackSpeed = 1f;
        [Tooltip("Frost ดาเมจเหลือเท่านี้ของ Arrow")]
        public float frostDamageRatio = 1f / 3f;
        [Tooltip("Frost: ยิงกี่ดอกต่อวินาที")]
        public float attackSpeed = 0.56f;
        public float arrowSpeed = 30f;
        [Range(0.05f, 1f)] public float frostSlowFactor = 0.5f;
        public float frostSlowDuration = 6f;
        [Tooltip("Frost: ซอมบี้ที่โดนธนู/ทุ่งน้ำแข็ง \"เปราะ\" รับดาเมจจากทุกอย่างเพิ่มเท่านี้ (0.3 = +30%)")]
        public float brittleBonus = 0.3f;
        [Tooltip("Frost ขั้น 3: เปราะเพิ่มเป็นเท่านี้")]
        public float brittleBonusLv3 = 0.5f;
        public float brittleDuration = 4f;

        [Header("Bomb ยิงอัตโนมัติ: โยนระเบิดลูกเล็ก ระเบิดเป็นวง")]
        public float bombAutoDamage = 35f;
        public float bombAutoRadius = 2f;
        [Tooltip("Bomb ขั้น 2: วงระเบิดลูกโยนกว้างเท่านี้")]
        public float bombAutoRadiusLv2 = 3f;
        [Tooltip("โยนทุกกี่วินาที")]
        public float bombAutoInterval = 3f;

        [Header("สกิล")]
        [Tooltip("เล็งสกิลได้ไกลจากบาร์แลกเท่านี้")]
        public float skillRange = 24f;
        public float arrowRainCooldown = 35f;
        public float arrowRainRadius = 4f;
        [Tooltip("ดาเมจรวมของฝนธนู = 75% ของเลือดซอมบี้ปกติ (50)")]
        public float arrowRainDamage = 37.5f;
        public float frostCooldown = 25f;
        [Tooltip("Frost ใช้สกิลได้กี่ครั้ง (แต่ละครั้งนับคูลดาวน์แยกกัน)")]
        [Min(1)] public int frostCharges = 2;
        public Vector2 frostSize = new Vector2(3f, 10f);
        [Tooltip("พื้นน้ำแข็งอยู่กี่วินาที (ซอมบี้บนพื้นเดินช้าลง)")]
        public float frostDuration = 6f;
        [Tooltip("ความเร็วซอมบี้บนพื้นน้ำแข็ง 0.5 = เดินช้าลงครึ่งหนึ่ง (ไม่หยุดนิ่ง)")]
        [Range(0.02f, 1f)] public float frostFieldSlow = 0.5f;
        [Tooltip("ดาเมจตอนลงพื้น = 35% ของเลือดซอมบี้ปกติ (50)")]
        public float frostFieldDamage = 17.5f;
        public float bombCooldown = 45f;
        [Tooltip("ดาเมจทุ่นระเบิด (เบากว่ายูนิต Bomber ที่ระเบิด 120) แต่ได้สตันแทน")]
        public float bombDamage = 90f;
        [Tooltip("ซอมบี้ที่โดนทุ่นระเบิด ยืนนิ่งกี่วินาที")]
        public float bombStun = 2.5f;
        [Tooltip("รัศมีวงระเบิด: ครึ่งหนึ่งของความกว้างทางกลาง (ทางกลางกว้างราว 11.5) วางตรงไหนบนทางก็คลุมทั้งทาง")]
        public float bombRadius = 5.5f;
        [Tooltip("มีคนเข้าวงแล้วนับถอยหลังกี่วินาทีก่อนระเบิด")]
        public float bombFuse = 2f;
        [Min(1)] public int maxTraps = 2;

        [Header("อัปเกรด (ขั้น 1 -> 2 -> 3)")]
        [Tooltip("ราคาอัปเป็นขั้น 2 / ขั้น 3")]
        public int[] arrowUpgradeCost = { 40, 70 };
        public int[] frostUpgradeCost = { 30, 60 };
        public int[] bombUpgradeCost = { 50, 90 };
        [Tooltip("Arrow ขั้น 3: ฝนธนูวงใหญ่ขึ้นเท่านี้ และคูลดาวน์เหลือเท่านี้")]
        public float arrowRainRadiusLv3 = 5.5f;
        public float arrowRainCooldownLv3 = 25f;
        [Tooltip("ตัวหอใหญ่ขึ้นทุกครั้งที่อัป")]
        public float upgradeGrow = 1.08f;

        public const int MaxLevel = 3;
        /// ขั้นของบาร์แลก (1 = เพิ่งสร้าง)
        public int Level { get; private set; } = 1;
        public bool IsMaxLevel => Level >= MaxLevel;
        int[] Costs => type == BarrackType.Arrow ? arrowUpgradeCost : type == BarrackType.Frost ? frostUpgradeCost : bombUpgradeCost;
        /// ราคาอัปขั้นถัดไป (-1 = เต็มแล้ว)
        public int UpgradeCost => IsMaxLevel || Costs == null || Costs.Length < Level ? -1 : Costs[Level - 1];
        public bool CanUpgrade => !IsMaxLevel && UpgradeCost >= 0 && !Ended && Economy.Instance != null && Economy.Instance.CanAfford(UpgradeCost);
        // สีตัวเลขในแผง: ตอนนี้ = แดง / หลังอัปเกรด = เขียว (ค่าที่จะเพิ่มขึ้น)
        static string Now(object v) => $"<color=#FF5A4A>{v}</color>";
        static string Up(object v) => $"<color=#6CE36C>{v}</color>";
        const string Dot = "\u2022 ";

        /// ค่าพลังตอนนี้ เป็นข้อๆ ตัวเลขสีแดง
        public string InfoNow
        {
            get
            {
                if (type == BarrackType.Arrow)
                    return Dot + $"Damage {Now($"{arrowDamage:0}")} per arrow\n"
                         + Dot + $"Shoots {Now(Level >= 2 ? 2 : 1)} zombie{(Level >= 2 ? "s" : "")} at a time\n"
                         + Dot + $"Arrow Rain: size {Now($"{RainRadius:0.#}")}, every {Now($"{Cooldown:0}s")}";
                if (type == BarrackType.Frost)
                    return Dot + $"Damage {Now($"{arrowDamage * frostDamageRatio:0}")}, slow {Now($"{Mathf.RoundToInt((1f - frostSlowFactor) * 100f)}%")}\n"
                         + Dot + $"Hit zombies take +{Now($"{Mathf.RoundToInt(BrittleBonus * 100f)}%")} damage\n"
                         + Dot + $"Ice Field: {Now(MaxCharges)} uses, slow {Now($"{Mathf.RoundToInt((1f - frostFieldSlow) * 100f)}%")} for {Now($"{frostDuration:0}s")}";
                return Dot + $"Bomb damage {Now($"{bombAutoDamage:0}")}, size {Now($"{AutoBombRadius:0.#}")}\n"
                     + Dot + $"Throws every {Now($"{bombAutoInterval:0.#}s")}\n"
                     + Dot + $"Bomb Trap: damage {Now($"{bombDamage:0}")}, stun {Now($"{bombStun:0.#}s")}, max {Now(TrapLimit)}";
            }
        }

        /// อัปเกรดแล้วได้อะไร (หัวข้อ + ค่าใหม่สีเขียว) / เต็มแล้ว = MAX LEVEL
        public string InfoAfterUpgrade
        {
            get
            {
                if (IsMaxLevel) return "<color=#FFD23A>MAX LEVEL</color>";
                string head = $"<color=#FFD23A>AFTER UPGRADE (Lv {Level + 1})</color>\n";
                if (type == BarrackType.Arrow)
                    return head + (Level == 1 ? Dot + $"Shoots {Up(2)} zombies at a time"
                                              : Dot + $"Arrow Rain: size {Up($"{arrowRainRadiusLv3:0.#}")}, every {Up($"{arrowRainCooldownLv3:0}s")}");
                if (type == BarrackType.Frost)
                    return head + (Level == 1 ? Dot + $"Ice Field: {Up(MaxCharges + 1)} uses"
                                              : Dot + $"Hit zombies take +{Up($"{Mathf.RoundToInt(brittleBonusLv3 * 100f)}%")} damage");
                return head + (Level == 1 ? Dot + $"Bomb size {Up($"{bombAutoRadiusLv2:0.#}")}"
                                          : Dot + $"Bomb Trap: max {Up(maxTraps + 1)}");
            }
        }

        public bool TryUpgrade()
        {
            if (!CanUpgrade) return false;
            if (!Economy.Instance.TrySpend(UpgradeCost)) return false;
            Level++;
            transform.localScale *= upgradeGrow;
            if (Crew != null) // หอสูงขึ้น -> ยูนิตบนหอขยับขึ้น/ใหญ่ขึ้นตาม
            {
                Vector3 b = transform.position;
                Crew.position = b + (Crew.position - b) * upgradeGrow;
                Crew.localScale *= upgradeGrow;
            }
            CombatVfx.Ring(transform.position, 0.5f, 6f, 0.6f, 0.35f, SkillColor);
            return true;
        }

        // ค่าที่เปลี่ยนตามขั้น
        public float RainRadius => type == BarrackType.Arrow && Level >= 3 ? arrowRainRadiusLv3 : arrowRainRadius;
        public float BrittleBonus => Level >= 3 ? brittleBonusLv3 : brittleBonus;
        public float AutoBombRadius => Level >= 2 ? bombAutoRadiusLv2 : bombAutoRadius;
        public int TrapLimit => Level >= 3 ? maxTraps + 1 : maxTraps;

        float[] charges; // คูลดาวน์ที่เหลือของแต่ละครั้ง (0 = พร้อม)
        public int MaxCharges => type == BarrackType.Frost ? Mathf.Max(1, frostCharges) + (Level >= 2 ? 1 : 0) : 1;
        float[] Charges
        {
            get
            {
                if (charges == null || charges.Length != MaxCharges)
                {
                    var n = new float[MaxCharges]; // อัปแล้วจำนวนครั้งเพิ่ม: คูลดาวน์เดิมยังนับต่อ
                    if (charges != null) for (int i = 0; i < Mathf.Min(n.Length, charges.Length); i++) n[i] = charges[i];
                    charges = n;
                }
                return charges;
            }
        }
        /// ใช้ได้อีกกี่ครั้งตอนนี้
        public int ReadyCharges { get { int n = 0; foreach (var c in Charges) if (c <= 0f) n++; return n; } }
        /// ครั้งที่ใกล้กลับมาที่สุด เหลืออีกกี่วินาที (0 = ครบทุกครั้งแล้ว)
        public float CooldownLeft { get { float best = 0f; foreach (var c in Charges) if (c > 0f && (best <= 0f || c < best)) best = c; return best; } }
        public bool SkillReady => ReadyCharges > 0;
        public float Cooldown => type == BarrackType.Arrow ? (Level >= 3 ? arrowRainCooldownLv3 : arrowRainCooldown) : type == BarrackType.Frost ? frostCooldown : bombCooldown;
        public string TypeName => type == BarrackType.Arrow ? "ARROW BARRACK" : type == BarrackType.Frost ? "FROST BARRACK" : "BOMB BARRACK";
        public Color SkillColor => type == BarrackType.Arrow ? new Color(1f, 0.82f, 0.25f) : type == BarrackType.Frost ? new Color(0.45f, 0.82f, 1f) : new Color(1f, 0.3f, 0.22f);
        public string SkillIcon => type == BarrackType.Arrow ? "skill_arrowrain" : type == BarrackType.Frost ? "skill_frost" : "skill_bomb";
        public string SkillName => type == BarrackType.Arrow ? "ARROW RAIN" : type == BarrackType.Frost ? "ICE FIELD" : "BOMB TRAP";
        public float ShootHeight { get; set; } = 8f;
        /// ยูนิตที่ยืนบนหอ (แค่ภาพ) หันตามเป้า + เล่นท่ายิงตอนยิง
        public Transform Crew { get; set; }
        Zombie lastTarget;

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
            FaceTarget();

            shotTimer -= Time.deltaTime;
            if (shotTimer > 0f) return;
            Vector3 p = transform.position;
            Zombie z = type == BarrackType.Frost ? Zombie.FindHighestHp(p, range) : Zombie.FindNearest(p, range);
            if (z == null) return;
            lastTarget = z;
            Vector3 from = Crew != null ? Crew.position + Vector3.up * 2f * Crew.lossyScale.y : p + Vector3.up * ShootHeight;
            UnitAnimator.Attack(Crew);
            switch (type)
            {
                case BarrackType.Frost:
                    shotTimer = 1f / Mathf.Max(0.05f, attackSpeed);
                    Arrow.Shoot(from, z, arrowDamage * frostDamageRatio, arrowSpeed, frostSlowFactor, frostSlowDuration)
                         .WithBrittle(BrittleBonus, brittleDuration);
                    break;
                case BarrackType.Arrow:
                    shotTimer = 1f / Mathf.Max(0.05f, arrowAttackSpeed);
                    Arrow.Shoot(from, z, arrowDamage, arrowSpeed);
                    if (Level >= 2) // ขั้น 2: ยิงตัวที่ 2 พร้อมกัน
                    {
                        Zombie z2 = SecondNearest(p, z);
                        if (z2 != null) Arrow.Shoot(from, z2, arrowDamage, arrowSpeed);
                    }
                    break;
                default:
                    shotTimer = Mathf.Max(0.2f, bombAutoInterval);
                    ThrownBomb.Throw(from, z.transform.position, bombAutoDamage, AutoBombRadius);
                    break;
            }
        }

        Zombie SecondNearest(Vector3 p, Zombie skip)
        {
            Zombie best = null; float bestD = range;
            foreach (var z in Zombie.All)
            {
                if (z == null || z == skip || z.Health.IsDead) continue;
                Vector3 d = z.transform.position - p; d.y = 0f;
                float m = d.magnitude;
                if (m <= bestD) { bestD = m; best = z; }
            }
            return best;
        }

        // ยูนิตบนหอค่อยๆ หันไปทางเป้า
        void FaceTarget()
        {
            if (Crew == null || lastTarget == null || lastTarget.Health.IsDead) return;
            Vector3 d = lastTarget.transform.position - Crew.position; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            Crew.rotation = Quaternion.Slerp(Crew.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-8f * Time.deltaTime));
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
                    ArrowRain.Spawn(point, RainRadius, arrowRainDamage);
                    break;
                case BarrackType.Frost:
                    FrostField.Spawn(point, dir, frostSize, frostDuration, frostFieldSlow, frostFieldDamage, BrittleBonus);
                    break;
                default:
                    traps.RemoveAll(t => t == null);
                    if (traps.Count >= TrapLimit) { Destroy(traps[0].gameObject); traps.RemoveAt(0); } // เกินจำนวน -> อันเก่าสุดหายไป
                    traps.Add(BombTrap.Spawn(point, bombDamage, bombRadius, bombFuse, bombStun));
                    break;
            }
            SfxManager.Play(Sfx.Skill);
            var cs = Charges;
            for (int i = 0; i < cs.Length; i++) if (cs[i] <= 0f) { cs[i] = Cooldown; break; } // ใช้ครั้งที่พร้อมอยู่ 1 ครั้ง
            return true;
        }
    }
}
