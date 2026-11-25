using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// ช่องสร้างตึก (ด่าน 4): คลิกช่องสีฟ้าในฉาก -> เลือกตึกจากแผง Level4PanelUI
    /// ตอนนี้มีตึกเดียว: ตึกนักธนู (จ่าย Gold) ใส่นักธนูได้ archerSlots คน ยืนสูง ยิงไกลขึ้น rangeMultiplier เท่า
    /// นักธนูบนตึก: ใช้ตัวที่ซื้อไว้ในคลัง (การ์ด + BUY) ก่อน ถ้าไม่มีจะซื้อด้วย Gold ตรงนั้นเลย
    /// ตัวอย่าง: สร้างตึก 60 G -> ใส่ Archer 2 คน (คนละ 40 G) -> ระยะยิง 6 กลายเป็น 7.8
    public class BuildSlot : MonoBehaviour
    {
        public static readonly List<BuildSlot> All = new List<BuildSlot>();

        [Tooltip("ชื่อที่แสดงบนแผง")]
        public string displayName = "Build Site";

        [Header("Archer Tower")]
        [Min(0)] public int archerTowerCost = 60;
        [Tooltip("ใส่นักธนูได้กี่คน")]
        [Min(1)] public int archerSlots = 2;
        [Tooltip("ระยะยิงของนักธนูบนตึก คูณเท่านี้")]
        [Min(1f)] public float rangeMultiplier = 1.3f;
        public float towerHeight = 3.5f;
        public float towerWidth = 3f;
        [Tooltip("ระยะห่างระหว่างนักธนูบนตึก")]
        public float archerSpacing = 1.4f;
        public Color towerColor = new Color(0.55f, 0.45f, 0.3f);

        public bool IsBuilt { get; private set; }
        Archer[] archers;

        void Awake() => archers = new Archer[archerSlots];
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        static bool GameEnded => Castle.Instance != null && Castle.Instance.IsEnded;

        public int ArcherCount
        {
            get
            {
                int n = 0;
                foreach (var a in archers) if (a != null) n++; // ตัวที่ถูกขายไปแล้ว = ช่องว่าง
                return n;
            }
        }

        // ---------- สร้างตึก ----------
        public bool CanBuildArcherTower => !IsBuilt && !GameEnded && Economy.Instance != null && Economy.Instance.CanAfford(archerTowerCost);

        public bool BuildArcherTower()
        {
            if (IsBuilt || GameEnded) return false;
            if (Economy.Instance == null || !Economy.Instance.TrySpend(archerTowerCost)) { Debug.Log("เงินไม่พอสร้างตึกนักธนู"); return false; }
            IsBuilt = true;

            // ตึกชั่วคราว (กล่อง) เปลี่ยนเป็นโมเดลจริงทีหลังได้
            var tower = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tower.name = "ArcherTower";
            Destroy(tower.GetComponent<Collider>());
            tower.transform.SetParent(transform, false);
            tower.transform.localPosition = Vector3.up * towerHeight * 0.5f;
            tower.transform.localScale = new Vector3(towerWidth, towerHeight, towerWidth);
            tower.GetComponent<Renderer>().material.color = towerColor;
            CombatVfx.Ring(transform.position, 0.5f, 5f, 0.6f, 0.3f, new Color(1f, 0.85f, 0.2f));
            return true;
        }

        // ---------- ใส่นักธนู ----------
        public bool CanAddArcher(UnitKind kind)
        {
            var ap = ArcherPlacer.Instance;
            if (!IsBuilt || GameEnded || ap == null || ArcherCount >= archerSlots) return false;
            return ap.Stock(kind) > 0 || (Economy.Instance != null && Economy.Instance.CanAfford(ap.Price(kind)));
        }

        public bool AddArcher(UnitKind kind)
        {
            if (!CanAddArcher(kind)) return false;
            var ap = ArcherPlacer.Instance;
            int price = ap.Price(kind);
            if (!ap.TakeFromStock(kind) && !Economy.Instance.TrySpend(price)) return false;

            int slot = 0;
            while (slot < archers.Length && archers[slot] != null) slot++;
            if (slot >= archers.Length) return false;

            float side = (slot - (archers.Length - 1) * 0.5f) * archerSpacing;
            Vector3 spot = transform.position + Vector3.up * towerHeight + transform.right * side;
            var a = ap.SpawnAt(spot, kind, price);
            a.ScaleRange(rangeMultiplier);
            archers[slot] = a;
            return true;
        }
    }
}
