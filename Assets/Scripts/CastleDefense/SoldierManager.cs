using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    [Serializable]
    public class SoldierRoute
    {
        public string name;
        [Tooltip("ลำดับจุดที่ทหารเดิน (เริ่มและจบที่ปราสาท)")]
        public PathNode[] nodes;
    }

    /// จัดการตัวละครฝั่งเราที่เดินบนทาง: ทหาร / Soldier II / Bomber
    /// เก็บในปราสาท (reserve) แล้วส่งออกไปตามเส้นทาง
    /// - ไม่มีการฟื้นเลือดเอง / ไม่มีการชุบ: ตายแล้วต้องซื้อใหม่ (ฮีลได้ด้วย Heal Pack)
    /// - ขายได้ทั้งตอนอยู่ในปราสาทและข้างนอก (SellSoldier)
    /// - ทหาร: ส่งด้วยปุ่ม SEND หลังประตู
    /// - Soldier II / Bomber: ลากการ์ดไปวางที่จุดหลังประตู (BomberDeploy)
    public class SoldierManager : MonoBehaviour
    {
        public static SoldierManager Instance { get; private set; }

        public PathNode castleNode;
        public SoldierRoute[] routes;
        [Tooltip("Prefab ทหาร (สร้างได้จาก Tools > Castle Defense > Create Unit Prefabs) ว่างไว้ = ใช้ capsule สีฟ้า")]
        public Soldier soldierPrefab;
        [Tooltip("Prefab S Soldier (โมเดลของตัวเอง) ว่างไว้ = ใช้ prefab ทหาร + ย้อมสี")]
        public Soldier elitePrefab;
        [Tooltip("Prefab Bomber (โมเดลของตัวเอง) ว่างไว้ = ใช้ prefab ทหาร + ย้อมสี")]
        public Soldier bomberPrefab;

        [Header("Soldier")]
        [Tooltip("จำนวนทหารฟรีตอนเริ่มด่าน")]
        [Min(0)] public int startSoldierCount = 4;
        [Tooltip("ทหารสูงสุด (ในปราสาท + ข้างนอก)")]
        [Min(1)] public int maxSoldiers = 10;
        [Tooltip("ราคาซื้อทหาร 1 ตัว")]
        [Min(0)] public int soldierPrice = 30;
        [Tooltip("ขายได้เงินคืนกี่ % ของราคา")]
        [Range(0f, 1f)] public float sellRefundPercent = 0.3f;

        [Header("Soldier II (ทหารชั้นสูง)")]
        [Min(0)] public int eliteCost = 75;
        [Tooltip("S Soldier ซื้อได้สูงสุดกี่ตัว")]
        [Min(1)] public int sSoldierMax = 1;
        [Min(1f)] public float eliteHP = 200f;
        [Min(0f)] public float eliteDamage = 35f;
        [Tooltip("ขนาดเทียบกับทหาร")]
        [Min(0.1f)] public float eliteSize = 1.2f;
        public Color eliteColor = new Color(1f, 0.8f, 0.2f);

        [Header("Bomber (ฝั่งเรา)")]
        [Min(0)] public int bomberPriceGold = 60;
        [Min(1)] public int bomberLimit = 2;
        [Min(1f)] public float bomberHP = 60f;
        [Tooltip("ช้ากว่าทหาร (0.5 = ครึ่งหนึ่ง) ทั้งเดินและตี")]
        [Range(0.1f, 1f)] public float bomberSlowness = 0.5f;
        [Tooltip("ดาเมจเทียบกับทหาร")]
        [Range(0.1f, 1f)] public float bomberDamageRatio = 0.5f;
        [Tooltip("ดาเมจระเบิดตอนตาย (ซอมบี้ธรรมดาเลือด 100 -> ตายทีเดียว)")]
        [Min(0f)] public float bomberBlastDamage = 120f;
        [Min(0f)] public float bomberExplodeRadius = 4f;
        public Color bomberColor = new Color(0.55f, 0.12f, 0.12f);

        [Header("Size")]
        [Tooltip("ยกตัวละครขึ้นจากพื้น (prefab ที่สร้างจากเมนูตั้งเท้าไว้ที่ 0 แล้ว)")]
        public float unitHeightOffset = 0f;
        [Tooltip("ขนาดทหาร (0.5 = ครึ่งหนึ่งของ prefab)")]
        [Min(0.05f)] public float unitScale = 0.5f;

        // ---------- 2 List: ในปราสาท / ข้างนอก ----------
        // ทุกประเภท (ทหาร / S Soldier / Bomber) อยู่ใน List เดียวกัน แยกด้วย s.kind ของแต่ละตัว
        // ตัวอย่าง: reserve = [Soldier_1, Soldier_2, Bomber_1] / deployed = [Soldier_3]
        //   ส่งทหาร 1 คน -> ย้าย Soldier_1 จาก reserve ไป deployed
        //   กลับถึงปราสาท -> ย้ายกลับ / ตาย -> ลบออก
        // (ของเดิมใช้ Dictionary<UnitKind, List<Soldier>> แยก List ต่อประเภท ซึ่งเกินจำเป็น
        //  เพราะรวมทุกประเภทมีไม่เกินประมาณ 13 ตัว วนนับเอาก็เร็วพอ)
        readonly List<Soldier> reserve = new List<Soldier>();   // อยู่ในปราสาท (ปิดตัวไว้)
        readonly List<Soldier> deployed = new List<Soldier>();  // อยู่ข้างนอก
        // เลขตัวถัดไปของแต่ละประเภท ใช้ตั้งชื่อ Soldier_1, Soldier_2 (Array: ช่อง = ลำดับใน enum UnitKind)
        readonly int[] nextId = new int[System.Enum.GetValues(typeof(UnitKind)).Length];
        bool startingSpawned;

        /// ตัวประเภท k ใน List ที่ให้มา (สร้าง List ใหม่ ไม่แตะ List ต้นฉบับ)
        static List<Soldier> OfKind(List<Soldier> from, UnitKind k)
        {
            var result = new List<Soldier>();
            foreach (var s in from) if (s.kind == k) result.Add(s);
            return result;
        }

        /// นับตัวประเภท k ใน List ที่ให้มา
        static int CountKind(List<Soldier> from, UnitKind k)
        {
            int n = 0;
            foreach (var s in from) if (s.kind == k) n++;
            return n;
        }

        /// ทหารปกติ (ใช้กับรายชื่อทหาร)
        public IReadOnlyList<Soldier> Reserve => OfKind(reserve, UnitKind.Soldier);
        public IReadOnlyList<Soldier> Deployed => OfKind(deployed, UnitKind.Soldier);
        public int TotalCount => Total(UnitKind.Soldier);
        public int BombersReady => Ready(UnitKind.Bomber);
        public int BomberTotal => Total(UnitKind.Bomber);

        /// ตัวประเภท k ที่พร้อมส่ง (อยู่ในปราสาท)
        public int Ready(UnitKind k) => CountKind(reserve, k);
        public IReadOnlyList<Soldier> ReserveOf(UnitKind k) => OfKind(reserve, k);
        public IReadOnlyList<Soldier> DeployedOf(UnitKind k) => OfKind(deployed, k);
        /// ตัวประเภท k ทั้งหมด (ในปราสาท + ข้างนอก) ใช้เช็คว่าซื้อเพิ่มได้อีกไหม
        public int Total(UnitKind k) => CountKind(reserve, k) + CountKind(deployed, k);

        public int Max(UnitKind k) => k == UnitKind.Bomber ? bomberLimit : k == UnitKind.Elite ? sSoldierMax : maxSoldiers;
        public int Price(UnitKind k) => k == UnitKind.Bomber ? bomberPriceGold : k == UnitKind.Elite ? eliteCost : soldierPrice;
        /// ประเภทที่ส่งออกด้วยการลากไปวางหลังประตู
        public static bool IsDragDeployed(UnitKind k) => k == UnitKind.Bomber || k == UnitKind.Elite;

        /// จำนวนที่ตายไปแล้ว (สถิติ)
        public int DeadCount { get; private set; }
        public int SellRefund => Mathf.RoundToInt(soldierPrice * sellRefundPercent);
        public int RefundFor(Soldier s) => s == null ? 0 : Mathf.RoundToInt(Price(s.kind) * sellRefundPercent);
        public event Action OnChanged;

        void Awake() => Instance = this;

        void Start()
        {
            // รอให้กด START ที่หน้าเลือกตัวละครก่อน ค่อยให้ทหารเริ่มต้น
            var ls = LoadoutScreen.Instance;
            if (ls != null && !ls.IsConfirmed) ls.OnConfirmed += SpawnStartingSoldiers;
            else SpawnStartingSoldiers();
        }

        void OnDestroy()
        {
            if (LoadoutScreen.Instance != null) LoadoutScreen.Instance.OnConfirmed -= SpawnStartingSoldiers;
        }

        void SpawnStartingSoldiers()
        {
            if (startingSpawned) return;
            startingSpawned = true;
            // ไม่ได้เลือกทหารลงด่าน -> ไม่ได้ทหารฟรี
            if (LoadoutScreen.Instance != null && !LoadoutScreen.Instance.Has(UnitKind.Soldier)) return;
            for (int i = 0; i < startSoldierCount && TotalCount < maxSoldiers; i++) AddSoldier(UnitKind.Soldier);
        }

        bool GameEnded => Castle.Instance != null && Castle.Instance.IsEnded;

        // ---------- ซื้อ / ขาย ----------
        /// การ์ดซื้อ (ทหาร / Soldier II / Bomber) -> เข้าปราสาท
        public bool BuySoldier(UnitKind k)
        {
            if (GameEnded) return false;
            if (Total(k) >= Max(k)) { Debug.Log($"{UnitCatalog.Name(k)} เต็มแล้ว"); return false; }
            var eco = Economy.Instance;
            if (eco == null || !eco.TrySpend(Price(k))) { Debug.Log($"เงินไม่พอซื้อ {UnitCatalog.Name(k)}"); return false; }
            AddSoldier(k);
            return true;
        }

        public bool BuySoldier() => BuySoldier(UnitKind.Soldier);
        public bool BuyBomber() => BuySoldier(UnitKind.Bomber);

        public bool IsInCastle(Soldier s) => s != null && reserve.Contains(s);

        /// ขาย (ในปราสาทหรือข้างนอกก็ได้)
        public bool SellSoldier(Soldier s)
        {
            if (s == null || GameEnded) return false;
            if (!reserve.Remove(s) && !deployed.Remove(s)) return false;
            int refund = RefundFor(s);
            Destroy(s.gameObject);
            if (Economy.Instance != null) Economy.Instance.AddGold(refund);
            OnChanged?.Invoke();
            return true;
        }

        /// ฮีลทุกตัว (ทั้งในปราสาทและข้างนอก) คืนจำนวนตัวที่ได้รับการฮีล
        public int HealAll(float amount)
        {
            int n = 0;
            n += HealList(reserve, amount);
            n += HealList(deployed, amount);
            OnChanged?.Invoke();
            return n;
        }

        static int HealList(List<Soldier> list, float amount)
        {
            int n = 0;
            foreach (var s in list)
            {
                if (s == null || s.Health.IsDead || s.Health.CurrentHP >= s.Health.maxHP) continue;
                s.Health.Heal(amount);
                n++;
                if (s.gameObject.activeInHierarchy) CombatVfx.Ring(s.transform.position, 0.3f, 1.6f, 0.5f, 0.2f, new Color(0.3f, 1f, 0.4f));
            }
            return n;
        }

        /// สร้างตัวใหม่เข้าปราสาท (เลือดเต็ม)
        Soldier AddSoldier(UnitKind kind)
        {
            Vector3 pos = castleNode.Position + Vector3.up * unitHeightOffset;
            Soldier own = kind == UnitKind.Elite ? elitePrefab : kind == UnitKind.Bomber ? bomberPrefab : null;
            Soldier prefab = own != null ? own : soldierPrefab;
            Soldier s = prefab != null ? Instantiate(prefab, pos, Quaternion.identity)
                                       : UnitFactory.CreateSoldier(pos);
            var h = s.GetComponent<Health>();
            s.kind = kind;
            int id = ++nextId[(int)kind]; // ตัวแรก = 1
            float size = 1f;
            switch (kind)
            {
                case UnitKind.Bomber:
                    s.name = $"Bomber_{id}";
                    s.moveSpeed *= bomberSlowness;
                    s.attackSpeed *= bomberSlowness;
                    s.attackDamage *= bomberDamageRatio;
                    s.explodeDamage = bomberBlastDamage;
                    s.explodeRadius = bomberExplodeRadius;
                    h.maxHP = bomberHP;
                    if (own == null) Tint(s, bomberColor);
                    break;
                case UnitKind.Elite:
                    s.name = $"S Soldier_{id}";
                    s.attackDamage = eliteDamage;
                    h.maxHP = eliteHP;
                    if (own == null) Tint(s, eliteColor);
                    size = eliteSize;
                    break;
                default:
                    s.name = $"Soldier_{id}";
                    break;
            }
            h.ResetHP();
            reserve.Add(s);
            UnitFactory.ApplyScale(s.transform, h, unitScale * size);
            if (s.GetComponent<Pickable>() == null) s.gameObject.AddComponent<Pickable>();
            s.gameObject.SetActive(false);
            OnChanged?.Invoke();
            return s;
        }

        /// ดัมมี่จากสกิล Soldier II: เลือดเท่าทหาร ตีเบาลง (damageRatio) ไม่นับในรายชื่อทหาร คลิก/ขายไม่ได้
        public Soldier SpawnDummy(Vector3 pos, float damageRatio, float guardRange, Color color)
        {
            pos.y = castleNode != null ? castleNode.Position.y + unitHeightOffset : pos.y;
            Soldier s = soldierPrefab != null ? Instantiate(soldierPrefab, pos, Quaternion.identity)
                                              : UnitFactory.CreateSoldier(pos);
            var h = s.GetComponent<Health>();
            s.kind = UnitKind.Soldier;
            s.name = "Dummy";
            s.attackDamage *= damageRatio;
            h.ResetHP();
            Tint(s, color);
            UnitFactory.ApplyScale(s.transform, h, unitScale * 0.9f);
            var pick = s.GetComponent<Pickable>();
            if (pick != null) Destroy(pick);
            s.GuardAt(pos, guardRange);
            return s;
        }

        static void Tint(Soldier s, Color c)
        {
            foreach (var r in s.GetComponentsInChildren<Renderer>()) r.material.color = c;
        }

        // ---------- ส่งออก ----------
        public List<Vector3> RoutePath(int routeIndex)
        {
            var path = new List<Vector3>();
            if (routes == null || routeIndex < 0 || routeIndex >= routes.Length) return path;
            foreach (var n in routes[routeIndex].nodes)
                if (n != null) path.Add(n.Position + Vector3.up * unitHeightOffset);
            return path;
        }

        /// ปุ่ม SEND: ส่งทหาร 1 คน (HP มากสุด) ไปตามเส้นทาง routeIndex
        public void SendSoldier(int routeIndex) => SendSoldier(UnitKind.Soldier, routeIndex);

        /// ลาก Bomber ไปวางบนเส้นทาง routeIndex
        public bool SendBomber(int routeIndex) => SendSoldier(UnitKind.Bomber, routeIndex);

        /// ส่งตัวประเภท k ที่เลือดมากสุดในปราสาทออกไปเส้นทาง routeIndex
        public bool SendSoldier(UnitKind k, int routeIndex)
        {
            if (GameEnded) return false;
            if (routes == null || routeIndex < 0 || routeIndex >= routes.Length) return false;
            Soldier best = BestInCastle(k);
            if (best == null) { Debug.Log($"ไม่มี {UnitCatalog.Name(k)} เหลือในปราสาท"); return false; }

            var path = RoutePath(routeIndex);
            if (path.Count < 2) { Debug.LogError($"Route {routeIndex} ยังไม่ได้ตั้งค่า nodes"); return false; }

            // ย้ายจาก List ในปราสาท -> List ข้างนอก แล้วเปิดตัว (OnEnable -> เข้า Soldier.All)
            reserve.Remove(best);
            deployed.Add(best);
            best.gameObject.SetActive(true);
            best.Deploy(path);
            OnChanged?.Invoke();
            return true;
        }

        /// ส่งตัวที่เลือดมากสุดในปราสาทเดินตาม path ที่กำหนดเอง ถึงปลายทางแล้วเรียก onArrive (ไม่กลับเข้าปราสาทเอง)
        /// ใช้กับด่าน 4: ส่งทหารเข้าบ้าน (ตัวนั้นยังนับเป็น "ข้างนอก" อยู่)
        public Soldier SendAlong(UnitKind k, List<Vector3> path, Action<Soldier> onArrive)
        {
            if (GameEnded || path == null || path.Count < 2) return null;
            Soldier best = BestInCastle(k);
            if (best == null) return null;
            reserve.Remove(best);
            deployed.Add(best);
            best.gameObject.SetActive(true);
            best.RouteEndOverride = onArrive;
            best.Deploy(path);
            OnChanged?.Invoke();
            return best;
        }

        /// ให้ตัวที่อยู่ข้างนอกอยู่แล้ว (เช่น ประจำบ้านในด่าน 4) เดินตาม path ใหม่ สุดทางแล้วกลับเข้าปราสาทตามปกติ
        public bool Redeploy(Soldier s, List<Vector3> path)
        {
            if (s == null || GameEnded || path == null || path.Count < 2) return false;
            s.RouteEndOverride = null;
            s.gameObject.SetActive(true);
            s.Deploy(path);
            OnChanged?.Invoke();
            return true;
        }

        /// ตัวประเภท k ในปราสาทที่เลือดมากสุด (ไล่ดูทีละตัว) ไม่มีเลย = null
        Soldier BestInCastle(UnitKind k)
        {
            Soldier best = null;
            foreach (var s in reserve)
            {
                if (s.kind != k) continue;
                if (best == null || s.Health.CurrentHP > best.Health.CurrentHP) best = s;
            }
            return best;
        }

        public void NotifyChanged() => OnChanged?.Invoke();

        public void OnSoldierReturned(Soldier s)
        {
            deployed.Remove(s);
            reserve.Add(s);
            s.gameObject.SetActive(false); // ปิดตัว -> OnDisable -> ออกจาก Soldier.All
            OnChanged?.Invoke();
        }

        public void OnSoldierDied(Soldier s)
        {
            DeadCount++;
            deployed.Remove(s);
            reserve.Remove(s);
            OnChanged?.Invoke();
        }
    }
}
