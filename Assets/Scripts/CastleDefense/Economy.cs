using System;
using UnityEngine;

namespace CastleDefense
{
    /// เงิน (Gold) และไอเทม: ฆ่าซอมบี้ได้เงิน -> ซื้อไอเทมซ่อมประตู / ไอเทมชุบทหาร
    public class Economy : MonoBehaviour
    {
        public static Economy Instance { get; private set; }

        [Header("Gold")]
        [Min(0)] public int startingGold = 50;

        [Header("Repair Kit (ซ่อมประตู)")]
        [Min(0)] public int repairKitPrice = 30;
        [Min(0)] public int startingRepairKits = 1;
        [Tooltip("ซ่อมกี่ % ของ HP ประตู (1 = เต็ม)")]
        [Range(0.1f, 1f)] public float repairPercent = 1f;

        [Header("Revive Item (ชุบทหาร)")]
        [Min(0)] public int revivePrice = 50;
        [Min(0)] public int startingReviveItems = 0;
        [Tooltip("ทหารที่ชุบกลับมาได้ HP กี่ %")]
        [Range(0.1f, 1f)] public float reviveHpPercent = 0.5f;

        public int Gold { get; private set; }
        public int RepairKits { get; private set; }
        public int ReviveItems { get; private set; }

        public event Action OnChanged;

        void Awake()
        {
            Instance = this;
            Gold = startingGold;
            RepairKits = startingRepairKits;
            ReviveItems = startingReviveItems;
        }

        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            OnChanged?.Invoke();
        }

        bool TrySpend(int amount)
        {
            if (Gold < amount) return false;
            Gold -= amount;
            OnChanged?.Invoke();
            return true;
        }

        // ---------- ปุ่มร้านค้า ----------
        public void BuyRepairKit()
        {
            if (!TrySpend(repairKitPrice)) { Debug.Log("เงินไม่พอซื้อ Repair Kit"); return; }
            RepairKits++;
            OnChanged?.Invoke();
        }

        public void BuyReviveItem()
        {
            if (!TrySpend(revivePrice)) { Debug.Log("เงินไม่พอซื้อ Revive"); return; }
            ReviveItems++;
            OnChanged?.Invoke();
        }

        // ---------- ใช้ไอเทม ----------
        /// ใช้ Repair Kit กับประตู (ใช้ได้ทั้งตอนเสียหายและพังแล้ว)
        public bool UseRepairKit(Door door)
        {
            if (door == null || RepairKits <= 0) return false;
            if (!door.CanRepair)
            {
                Debug.Log(door.IsRepairing ? "ประตูกำลังซ่อมอยู่" : door.CooldownLeft > 0f ? $"ประตูติดคูลดาวน์ {door.CooldownLeft:0}s" : "ประตู HP เต็มอยู่แล้ว");
                return false;
            }
            if (!door.Repair(repairPercent)) return false;
            RepairKits--;
            OnChanged?.Invoke();
            return true;
        }

        /// ใช้ไอเทมชุบทหารที่ตายไปแล้ว 1 คน กลับเข้าปราสาท
        public bool UseReviveItem()
        {
            var sm = SoldierManager.Instance;
            if (ReviveItems <= 0 || sm == null) return false;
            if (sm.DeadCount <= 0) { Debug.Log("ไม่มีทหารที่ตาย"); return false; }
            ReviveItems--;
            sm.ReviveSoldier(reviveHpPercent);
            OnChanged?.Invoke();
            return true;
        }
    }
}
