using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// ซอมบี้: เดินตามเส้นทางไปปราสาท
    /// ลำดับความสำคัญ: รุมตีทหารที่อยู่ใกล้ > ตีประตูที่ขวาง > เดินต่อ
    /// ซอมบี้ระเบิด (explodesOnDoor): ไม่สนทหาร เจอประตูที่ปิดอยู่ -> ระเบิดตัวเอง ประตูพังทันที
    /// Tank: ตั้งค่าเลือด/ความเร็ว/ดาเมจจาก WaveManager ตอนเกิด
    /// ทุกตัวถูกจำกัดให้อยู่ในทางเดิน (LaneMap) เบียดกันได้แต่ไม่ทะลุกำแพง
    [RequireComponent(typeof(Health))]
    public class Zombie : MonoBehaviour
    {
        /// ซอมบี้ทุกตัวที่ยังอยู่ในฉาก (List เพราะจำนวนเปลี่ยนตลอด: เกิดเพิ่ม / ตายหายไป)
        /// ตัวอย่าง: ปล่อยเวฟ 1 ครบ 3 ตัว -> All = [Z1, Z2, Z3] / Z2 ตาย -> All = [Z1, Z3]
        /// ทหาร / ระฆัง / ป้อม วนหาเป้าจาก List นี้ (Zombie.FindNearest())
        public static readonly List<Zombie> All = new List<Zombie>();

        // ค่า HP อยู่ในคอมโพเนนต์ Health (Max HP) บน object เดียวกัน

        [Header("Movement")]
        [Tooltip("ความเร็วเดิน (หน่วย/วินาที)")]
        [Min(0)] public float moveSpeed = 2.5f;
        [Tooltip("ความเร็วหันตัว (องศา/วินาที)")]
        [Min(0)] public float turnSpeed = 540f;
        [Tooltip("ระยะที่นับว่าถึงจุดบนเส้นทางแล้ว")]
        [Min(0.05f)] public float arriveRadius = 0.6f;

        [Header("No Overlap")]
        [Tooltip("ระยะกันชน: ตัวละครที่ใกล้กว่านี้จะถูกดันออก")]
        [Min(0f)] public float separationRadius = 1.2f;
        [Tooltip("แรงดันออก (หน่วย/วินาที)")]
        [Min(0f)] public float separationSpeed = 3f;

        [Header("Reward")]
        [Tooltip("เงินที่ได้เมื่อฆ่าซอมบี้ตัวนี้")]
        [Min(0)] public int goldReward = 10;

        [Header("Combat")]
        [Tooltip("ดาเมจต่อการตี 1 ครั้ง (ใช้กับทั้งทหารและประตู)")]
        [Min(0)] public float attackDamage = 10f;
        [Tooltip("ความเร็วโจมตี (จำนวนครั้งที่ตีต่อวินาที) ยิ่งมากยิ่งตีเร็ว")]
        [Range(0.1f, 10f)] public float attackSpeed = 1f;
        [Tooltip("ระยะตีทหาร")]
        [Min(0)] public float attackRange = 3f;
        [Tooltip("ระยะมองเห็นทหาร (จะอ้อมเข้าไปรุมตี)")]
        [Min(0)] public float soldierDetectRange = 5f;
        [Tooltip("ระยะที่ซอมบี้จะหยุดตีประตู")]
        [Min(0)] public float doorStopDistance = 3f;
        [Tooltip("ขนาดวงแดงตอนตี")]
        [Min(0.1f)] public float attackRingRadius = 1.4f;

        [Header("Bomber")]
        [Tooltip("ซอมบี้ระเบิด: เจอประตูที่ปิดอยู่แล้วระเบิดตัวเอง ประตูพังทันที (ไม่ได้เงิน)")]
        public bool explodesOnDoor = false;

        /// เวลาระหว่างการตีแต่ละครั้ง (วินาที)
        public float AttackCooldown => 1f / Mathf.Max(0.01f, attackSpeed);

        public Health Health { get; private set; }
        /// wave ที่ซอมบี้ตัวนี้เกิด (ใช้นับว่า wave ไหนเคลียร์แล้ว)
        public int Wave { get; set; }
        /// ทหารที่กำลังตีอยู่ (null = ไม่ได้ตีใคร) ใช้จัดตำแหน่งรุมล้อมใน Engagement.SlotAround()
        public Soldier Target { get; private set; }

        // ---------- Slow (ลูกธนูน้ำแข็ง) ----------
        float slowTimer;
        float slowFactor = 1f;
        LineRenderer slowRing;
        public bool IsSlowed => slowTimer > 0f;
        /// ความเร็วเดินตอนนี้ (รวมผลโดนสโลว์)
        public float CurrentSpeed => moveSpeed * (IsSlowed ? slowFactor : 1f);

        /// โดนสโลว์: โดนซ้ำ = รีเซ็ตเวลา ไม่ช้าลงซ้อน (ใช้ค่าที่ช้าที่สุด)
        public void ApplySlow(float factor, float duration)
        {
            slowFactor = IsSlowed ? Mathf.Min(slowFactor, factor) : factor;
            slowTimer = Mathf.Max(slowTimer, duration);
            if (slowRing == null) slowRing = BuildSlowRing();
            slowRing.enabled = true;
        }

        LineRenderer BuildSlowRing()
        {
            var go = new GameObject("SlowRing");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 0.1f;
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 24;
            float r = 1.4f;
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }
            lr.widthMultiplier = 0.15f;
            lr.sharedMaterial = Highlight.Ghost(new Color(0.5f, 0.85f, 1f, 0.9f));
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        // ---------- Stun (ทุ่นระเบิดของบาร์แลก Bomb) ----------
        float stunTimer;
        Transform stunStars;
        public bool IsStunned => stunTimer > 0f;

        /// โดนสตัน: ยืนนิ่ง ไม่เดิน ไม่ตี เป็นเวลา duration วินาที (โดนซ้ำ = ต่อเวลาให้ยาวสุด)
        public void Stun(float duration)
        {
            if (duration <= 0f || Health.IsDead) return;
            stunTimer = Mathf.Max(stunTimer, duration);
            if (stunStars == null) stunStars = BuildStunStars();
            stunStars.gameObject.SetActive(true);
        }

        // ดาวสีเหลือง 3 ดวงหมุนรอบหัว
        Transform BuildStunStars()
        {
            var root = new GameObject("StunStars").transform;
            root.SetParent(transform, false);
            float h = UnitFactory.MeasureHeight(gameObject); // ความสูงตัว (หน่วยก่อนคูณ scale) -> ดาวอยู่เหนือหัว
            if (h <= 0.01f) h = 2.2f;
            h += 0.6f;
            root.localPosition = Vector3.up * h;
            for (int i = 0; i < 3; i++)
            {
                var st = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(st.GetComponent<Collider>());
                st.transform.SetParent(root, false);
                float a = i * Mathf.PI * 2f / 3f;
                st.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (h * 0.15f);
                st.transform.localScale = Vector3.one * (h * 0.07f);
                var r = st.GetComponent<Renderer>();
                r.sharedMaterial = Highlight.Ghost(new Color(1f, 0.9f, 0.2f, 1f));
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }

        Vector3[] path;     // จุดที่ต้องเดินผ่าน (Array: ได้มาครั้งเดียวจาก WaveManager หรือระฆัง ไม่เพิ่มไม่ลด)
        int index;          // กำลังเดินไปจุดที่เท่าไหร่ใน path (เดินถึงแล้ว index++)
        float cooldown;     // เหลือกี่วินาทีถึงจะตีได้อีก
        Soldier lastTarget; // เป้าเดิม (ยึดไว้ ไม่สลับเป้าไปมา)
        bool exploded;

        void Awake()
        {
            Health = GetComponent<Health>();
            Health.OnDied += _ =>
            {
                if (Economy.Instance != null) Economy.Instance.AddGold(goldReward);
                SfxManager.Play(Sfx.ZombieDie);
                Destroy(gameObject);
            };
        }

        // เปิดตัว = เข้า List / ปิดตัวหรือถูกทำลาย = ออกจาก List
        void OnEnable() => All.Add(this);

        void OnDisable()
        {
            All.Remove(this);
            Target = null;
            lastTarget = null;
        }

        // ทางกว้าง (ด่าน 5): แต่ละตัวเดินเยื้องซ้าย/ขวาของกึ่งกลางทางไม่เท่ากัน ไม่เดินแถวเดียว
        float laneBias = float.NaN;
        Vector3 pathStart;
        [Tooltip("ใช้ความกว้างทางกี่ % ตอนเดินเยื้อง (เฉพาะแมพที่กำหนดความกว้างทางไว้)")]
        [Range(0f, 0.9f)] public float laneSpread = 0.6f;

        Vector3 WalkPoint(int i)
        {
            Vector3 p = path[i];
            if (i >= path.Length - 1 || !LaneMap.HasCustomWidths) return p; // จุดสุดท้าย (ในปราสาท) ไม่เยื้อง
            if (float.IsNaN(laneBias)) laneBias = Random.Range(-1f, 1f);
            // จุดแรกของเส้นทาง: ใช้ตำแหน่งตอนเริ่มเส้นทาง (ถ้าใช้ตำแหน่งปัจจุบัน ทิศเยื้องจะหมุนตามตัวซอมบี้ แล้วมันจะเดินวนรอบจุดไม่ถึงสักที)
            Vector3 prev = i > 0 ? path[i - 1] : pathStart;
            Vector3 seg = p - prev; seg.y = 0f;
            if (seg.sqrMagnitude < 0.01f) return p;
            seg.Normalize();
            Vector3 side = new Vector3(seg.z, 0f, -seg.x);
            return p + side * laneBias * laneSpread * LaneMap.HalfWidthAt(p);
        }

        /// ตั้งเส้นทางเดิน: ตอนเกิด (WaveManager ส่ง lanes มา) และตอนโดนกระดิ่งล่อ (Bell ส่งทางใหม่มาทับ)
        /// ตัวอย่าง: ทางกลาง = [Spawn_Mid, Junction_Mid, CastleGate_Mid, Castle] -> เดิน index 0, 1, 2, 3
        public void Init(Vector3[] worldPath)
        {
            if (worldPath == null || worldPath.Length == 0) return; // ไม่มีทาง = ไม่เปลี่ยน
            path = worldPath;
            index = 0;
            pathStart = transform.position;
        }


        void Update()
        {
            if (Health.IsDead || path == null || exploded) return;
            if (stunTimer > 0f) // สตันอยู่: ยืนนิ่ง ไม่ทำอะไร
            {
                stunTimer -= Time.deltaTime;
                if (stunStars != null)
                {
                    stunStars.Rotate(0f, 360f * Time.deltaTime, 0f, Space.Self);
                    if (stunTimer <= 0f) stunStars.gameObject.SetActive(false);
                }
                return;
            }
            cooldown -= Time.deltaTime;
            if (slowTimer > 0f)
            {
                slowTimer -= Time.deltaTime;
                if (slowTimer <= 0f && slowRing != null) slowRing.enabled = false;
            }

            // 1) ทหารในระยะ -> อ้อมเข้าไปรุมตี (ซอมบี้ระเบิดไม่สนทหาร)
            Soldier s = explodesOnDoor ? null : PickTarget();
            Target = s;
            if (s != null)
            {
                Fight(s);
                Separate(Vector3.zero);
                return;
            }

            if (index >= path.Length) { ReachCastle(); return; } // เดินครบทุกจุด = ถึงปราสาท

            Vector3 next = WalkPoint(index);
            Vector3 dir = next - transform.position; dir.y = 0f;

            // 2) ประตูขวาง -> ตีประตู / ระเบิด
            Door door = Door.FindBlocking(transform.position, dir.normalized, doorStopDistance);
            if (door != null)
            {
                if (explodesOnDoor) { Explode(door); return; }
                Face(door.BlockPointFor(transform.position));
                if (cooldown <= 0f)
                {
                    door.Health.TakeDamage(attackDamage);
                    SfxManager.Play(Sfx.DoorHit);
                    UnitAnimator.Attack(this);
                    cooldown = AttackCooldown;
                    CombatVfx.AttackRing(transform.position, attackRingRadius);
                }
                Vector3 toDoor = door.BlockPointFor(transform.position) - transform.position; toDoor.y = 0f;
                Separate(toDoor.normalized); // ห้ามถูกดันทะลุประตู
                return;
            }

            // 3) เดินต่อ
            float step = CurrentSpeed * Time.deltaTime;
            if (dir.magnitude <= Mathf.Max(step, arriveRadius)) index++;
            else { transform.position += dir.normalized * step; Face(next); }
            Separate(Vector3.zero);
        }

        /// ยึดเป้าเดิมไว้ถ้ายังอยู่ใกล้ ไม่งั้นหาทหารใกล้สุด
        Soldier PickTarget()
        {
            if (lastTarget != null && lastTarget.IsDeployed && !lastTarget.Health.IsDead)
            {
                Vector3 d = lastTarget.transform.position - transform.position; d.y = 0f;
                if (d.magnitude <= soldierDetectRange * 1.25f) return lastTarget;
            }
            lastTarget = Soldier.FindNearest(transform.position, soldierDetectRange);
            return lastTarget;
        }

        void Fight(Soldier s)
        {
            Vector3 sp = s.transform.position;
            Vector3 toTarget = sp - transform.position; toTarget.y = 0f;

            // อ้อมไปตำแหน่งรุมล้อมของตัวเอง แต่ห้ามเดินทะลุประตูที่ปิดอยู่
            Vector3 slot = Engagement.SlotAround(this, s, attackRange * 0.8f);
            Vector3 toSlot = slot - transform.position; toSlot.y = 0f;
            if (toSlot.magnitude > 0.3f && Door.FindBlocking(transform.position, toSlot.normalized, doorStopDistance) == null)
                transform.position += toSlot.normalized * Mathf.Min(CurrentSpeed * Time.deltaTime, toSlot.magnitude);
            Face(sp);

            if (toTarget.magnitude <= attackRange && cooldown <= 0f)
            {
                s.Health.TakeDamage(attackDamage);
                UnitAnimator.Attack(this);
                cooldown = AttackCooldown;
                CombatVfx.AttackRing(transform.position, attackRingRadius);
            }
        }

        void Explode(Door door)
        {
            exploded = true;
            // ระเบิดตัวเองไม่ได้ "ตาย" (OnDied ไม่ยิง) -> บอก WaveManager เองว่าเวฟนี้หายไป 1 ตัว
            if (WaveManager.Instance != null) WaveManager.Instance.OnZombieDied(Wave);
            door.Health.TakeDamage(door.Health.CurrentHP + 1f);
            CombatVfx.Explosion(transform.position);
            Destroy(gameObject); // ระเบิดเอง = ไม่ได้เงิน
        }

        /// ดันออกจากตัวอื่น ถ้ามี blockedDir จะตัดแรงที่ดันไปทางนั้นทิ้ง
        void Separate(Vector3 blockedDir)
        {
            if (separationRadius <= 0f || separationSpeed <= 0f) return;
            Vector3 push = UnitSeparation.Push(transform.position, this, separationRadius);
            if (blockedDir != Vector3.zero)
            {
                float into = Vector3.Dot(push, blockedDir);
                if (into > 0f) push -= blockedDir * into;
            }
            transform.position += Vector3.ClampMagnitude(push, 1f) * separationSpeed * Time.deltaTime;
            transform.position = LaneMap.Clamp(transform.position); // ห้ามหลุดออกนอกกำแพง
        }

        void ReachCastle()
        {
            // ซอมบี้เข้าปราสาท = จบเกม
            if (Castle.Instance != null) Castle.Instance.GameOver();
            Destroy(gameObject);
        }

        void Face(Vector3 p)
        {
            Vector3 d = p - transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), turnSpeed * Time.deltaTime);
        }

        /// ซอมบี้ที่ HP เหลือมากที่สุดในระยะ (เท่ากัน = เอาตัวที่ใกล้กว่า)
        public static Zombie FindHighestHp(Vector3 pos, float range)
        {
            Zombie best = null; float bestHp = -1f, bestSq = 0f, rSq = range * range;
            foreach (var z in All)
            {
                if (z.Health.IsDead) continue;
                Vector3 d = z.transform.position - pos; d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq > rSq) continue;
                float hp = z.Health.CurrentHP;
                if (hp > bestHp + 0.01f || (Mathf.Abs(hp - bestHp) <= 0.01f && sq < bestSq)) { best = z; bestHp = hp; bestSq = sq; }
            }
            return best;
        }

        public static Zombie FindNearest(Vector3 pos, float range)
        {
            Zombie best = null; float bestSq = range * range;
            foreach (var z in All)
            {
                if (z.Health.IsDead) continue;
                Vector3 d = z.transform.position - pos; d.y = 0f;
                if (d.sqrMagnitude <= bestSq) { bestSq = d.sqrMagnitude; best = z; }
            }
            return best;
        }
    }
}
