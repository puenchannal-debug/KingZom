using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// บ้านชาวบ้านติดเชื้อ (ด่าน 4)
    /// - ติดเชื้อ: ทุกต้น wave ปล่อยซอมบี้เพิ่ม zombiesPerWave ตัว จากจุด exitNode
    /// - รักษา: ส่งทหารจากปราสาทเข้าไป soldiersNeeded คน -> หลอดเลือดโผล่แล้วลดเองจนหมดใน cureDuration วินาที
    /// - หายแล้ว: กลายเป็นศูนย์ทหาร ทหารที่อยู่ข้างในกดส่งออกได้ 2 ทาง (routeA / routeB) เดินกลับเข้าปราสาท
    ///   และเรียกทหารจากปราสาทมาเติมได้ (สูงสุด capacity คน)
    /// คลิกที่บ้านในฉาก -> แผง Level4PanelUI
    /// ตัวอย่าง: wave 1 บ้านปล่อยซอมบี้ 2 ตัว -> ส่งทหาร 2 คนเข้าบ้าน -> 20 วิ หาย -> wave 2 ไม่ปล่อยซอมบี้แล้ว กดส่งทหาร 2 คนนั้นออกไปดักได้
    [RequireComponent(typeof(Health))]
    public class InfectedHouse : MonoBehaviour
    {
        public enum HouseState { Infected, Curing, Cured }

        public static readonly List<InfectedHouse> All = new List<InfectedHouse>();

        [Tooltip("ชื่อที่แสดงบนแผง")]
        public string displayName = "Village House";

        [Header("Path")]
        [Tooltip("จุดบนทางเดินหน้าบ้าน (ทหารเดินมาถึงจุดนี้ = เข้าบ้าน / ซอมบี้และทหารออกจากจุดนี้)")]
        public PathNode exitNode;
        public string routeAName = "ROAD A";
        [Tooltip("เส้นทางส่งทหารออกทางที่ 1: เริ่มที่ exitNode จบที่ปราสาท")]
        public PathNode[] routeA;
        public string routeBName = "ROAD B";
        [Tooltip("เส้นทางส่งทหารออกทางที่ 2: เริ่มที่ exitNode จบที่ปราสาท")]
        public PathNode[] routeB;

        [Header("Cure")]
        [Tooltip("ต้องมีทหารเข้าไปกี่คน กระบวนการรักษาถึงจะเริ่ม")]
        [Min(1)] public int soldiersNeeded = 2;
        [Tooltip("เวลาที่หลอดเลือดลดจนหมด (วินาทีในเกม)")]
        [Min(0.5f)] public float cureDuration = 20f;

        [Header("Infected")]
        [Tooltip("ซอมบี้ที่บ้านปล่อยเพิ่มทุกต้น wave ระหว่างที่ยังไม่หาย")]
        [Min(0)] public int zombiesPerWave = 2;
        [Min(0.05f)] public float zombieSpawnGap = 1.2f;

        [Header("Outpost (หลังหายติดเชื้อ)")]
        [Tooltip("ทหารประจำบ้านได้สูงสุดกี่คน")]
        [Min(1)] public int capacity = 6;

        [Header("Visual")]
        public Color infectedColor = new Color(0.45f, 0.08f, 0.1f);
        public Color curingColor = new Color(0.9f, 0.6f, 0.2f);
        public Color curedColor = new Color(0.2f, 0.6f, 0.45f);

        public HouseState State { get; private set; }
        /// ทหารที่อยู่ในบ้าน
        public int GarrisonCount { get { Prune(); return garrison.Count; } }
        /// ทหารที่กำลังเดินมา
        public int IncomingCount { get { Prune(); return walking.Count; } }
        /// เวลารักษาที่เหลือ (วินาที)
        public float CureTimeLeft => State == HouseState.Curing ? Mathf.Clamp01(health.Percent) * cureDuration : 0f;

        Health health;
        HealthBar bar;
        Renderer[] renderers;
        int lastWave;
        readonly List<Soldier> garrison = new List<Soldier>();
        readonly List<Soldier> walking = new List<Soldier>();

        void Awake()
        {
            health = GetComponent<Health>();
            health.showHealthBar = false; // หลอดเลือดโผล่ตอนเริ่มรักษาเท่านั้น
            health.flashOnHit = false;
            renderers = GetComponentsInChildren<MeshRenderer>();
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            health.ResetHP();
            SetColor(infectedColor);
            if (exitNode == null) Debug.LogError($"[InfectedHouse] {name} ยังไม่ได้ตั้ง exitNode");
        }

        void Update()
        {
            // ต้น wave ใหม่ + ยังไม่หาย -> ปล่อยซอมบี้เพิ่ม
            var wm = WaveManager.Instance;
            if (wm != null && wm.CurrentWave != lastWave)
            {
                lastWave = wm.CurrentWave;
                if (State != HouseState.Cured && lastWave > 0 && zombiesPerWave > 0 && exitNode != null)
                    StartCoroutine(SpawnInfected());
            }

            if (State != HouseState.Curing) return;
            float hp = health.CurrentHP - health.maxHP / cureDuration * Time.deltaTime;
            if (hp > 0f) health.SetHP(hp);
            else FinishCure();
        }

        IEnumerator SpawnInfected()
        {
            yield return new WaitForSeconds(1f);
            for (int i = 0; i < zombiesPerWave; i++)
            {
                if (State == HouseState.Cured) yield break;
                var wm = WaveManager.Instance;
                if (wm == null || !wm.SpawnExtra(exitNode, ZombieType.Normal)) yield break;
                CombatVfx.Ring(exitNode.Position, 0.5f, 3f, 0.5f, 0.25f, infectedColor);
                yield return new WaitForSeconds(zombieSpawnGap);
            }
        }

        // ---------- รักษา ----------
        void BeginCure()
        {
            State = HouseState.Curing;
            health.ResetHP();
            if (bar == null) bar = HealthBar.Create(health);
            else bar.gameObject.SetActive(true);
            SetColor(curingColor);
        }

        void FinishCure()
        {
            State = HouseState.Cured;
            if (bar != null) bar.gameObject.SetActive(false);
            SetColor(curedColor);
            CombatVfx.Ring(transform.position, 1f, 8f, 0.8f, 0.4f, curedColor);
            Debug.Log($"[InfectedHouse] {displayName} หายติดเชื้อแล้ว -> ศูนย์ทหาร");
        }

        void SetColor(Color c)
        {
            foreach (var r in renderers) if (r != null) r.material.color = c;
        }

        // ---------- ทหารเข้าบ้าน ----------
        /// เรียกทหารจากปราสาทมาที่บ้านได้ไหม (ติดเชื้อ: จนครบ soldiersNeeded / หายแล้ว: จนเต็ม capacity)
        public bool CanCallSoldier
        {
            get
            {
                var sm = SoldierManager.Instance;
                if (sm == null || exitNode == null || sm.castleNode == null || sm.Ready(UnitKind.Soldier) == 0) return false;
                if (Castle.Instance != null && Castle.Instance.IsEnded) return false;
                Prune();
                int have = garrison.Count + walking.Count;
                if (State == HouseState.Infected) return have < soldiersNeeded;
                return State == HouseState.Cured && have < capacity;
            }
        }

        /// ส่งทหาร 1 คนจากปราสาทเดินทางสั้นสุดมาเข้าบ้าน
        public bool CallSoldier()
        {
            if (!CanCallSoldier) return false;
            var sm = SoldierManager.Instance;
            var path = ToPath(PathNode.FindPath(sm.castleNode, exitNode), sm.unitHeightOffset);
            var s = sm.SendAlong(UnitKind.Soldier, path, OnSoldierArrived);
            if (s == null) return false;
            walking.Add(s);
            return true;
        }

        void OnSoldierArrived(Soldier s)
        {
            walking.Remove(s);
            if (s == null || s.Health.IsDead) return;
            Prune();
            int room = State == HouseState.Infected ? soldiersNeeded : State == HouseState.Cured ? capacity : 0;
            var sm = SoldierManager.Instance;
            if (garrison.Count >= room)
            {
                // ไม่มีที่ว่าง (เช่น กำลังรักษาอยู่) -> เดินกลับปราสาท
                if (sm != null && routeA != null) sm.Redeploy(s, ToPath(routeA, sm.unitHeightOffset));
                return;
            }
            garrison.Add(s);
            s.gameObject.SetActive(false);
            CombatVfx.Ring(transform.position, 0.5f, 4f, 0.5f, 0.25f, curingColor);
            if (sm != null) sm.NotifyChanged();
            if (State == HouseState.Infected && garrison.Count >= soldiersNeeded) BeginCure();
        }

        // ---------- ส่งทหารออก ----------
        /// ส่งทหารในบ้าน 1 คน (เลือดมากสุด) ออกไปทาง 0 = routeA, 1 = routeB แล้วเดินกลับเข้าปราสาท
        public bool SendOut(int route)
        {
            Prune();
            if (State != HouseState.Cured || garrison.Count == 0) return false;
            var nodes = route == 0 ? routeA : routeB;
            var sm = SoldierManager.Instance;
            if (sm == null || nodes == null || nodes.Length < 2) return false;
            Soldier best = garrison[0];
            foreach (var s in garrison) if (s.Health.CurrentHP > best.Health.CurrentHP) best = s;
            if (!sm.Redeploy(best, ToPath(nodes, sm.unitHeightOffset))) return false;
            garrison.Remove(best);
            return true;
        }

        void Prune()
        {
            garrison.RemoveAll(s => s == null || s.Health.IsDead); // ถูกขายไประหว่างอยู่ในบ้าน
            walking.RemoveAll(s => s == null || s.Health.IsDead);  // ตายกลางทาง
        }

        static List<Vector3> ToPath(IEnumerable<PathNode> nodes, float heightOffset)
        {
            var path = new List<Vector3>();
            if (nodes == null) return path;
            foreach (var n in nodes)
                if (n != null) path.Add(n.Position + Vector3.up * heightOffset);
            return path;
        }

        void OnDrawGizmos()
        {
            if (exitNode == null) return;
            Gizmos.color = new Color(0.8f, 0.1f, 0.1f);
            Gizmos.DrawLine(transform.position + Vector3.up, exitNode.Position + Vector3.up);
        }
    }
}
