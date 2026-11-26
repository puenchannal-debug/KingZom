using System;
using UnityEngine;

namespace CastleDefense
{
    /// เงิน (Gold) และไอเทม: ฆ่าซอมบี้ได้เงิน -> ซื้อทหาร / นักธนู / ไอเทมซ่อมประตู
    /// (ระบบชุบทหารถูกตัดออกแล้ว ทหารตาย = หายไป ต้องซื้อใหม่)
    public class Economy : MonoBehaviour
    {
        public static Economy Instance { get; private set; }

        [Header("Gold")]
        [Tooltip("เงินเริ่มต้นของด่าน")]
        [Min(0)] public int startGold = 80;
        [Tooltip("เงินเริ่มต้นด่าน 3 (ด่าน 1, 2 และ Endless ใช้ startGold)")]
        [Min(0)] public int startGoldLevel2 = 100;
        [Tooltip("เงินเริ่มต้นด่าน 5 (มีบาร์แลกให้สร้าง)")]
        [Min(0)] public int startGoldLevel5 = 150;
        [Tooltip("เงินเริ่มต้นด่าน 2 (สอนบาร์แลก ต้องพอสร้างบาร์แลก 1 หลัง)")]
        [Min(0)] public int startGoldBarrackIntro = 120;

        [Header("Repair Kit (ซ่อมประตู)")]
        [Min(0)] public int repairKitPrice = 30;
        [Min(0)] public int startingRepairKits = 1;
        [Tooltip("ซ่อมกี่ % ของ HP ประตู (1 = เต็ม)")]
        [Range(0.1f, 1f)] public float repairPercent = 1f;

        [Header("Heal Pack (ได้จากรางวัล wave, กดใช้ทีหลัง: ฮีลทหาร/Bomber ทุกตัว)")]
        [Min(0f)] public float healCommonAmount = 30f;
        [Min(0f)] public float healRareAmount = 50f;
        [Tooltip("ราคาซื้อ Heal +30 ในร้าน")]
        [Min(0)] public int healCommonCost = 25;
        [Tooltip("ราคาซื้อ Heal +50 ในร้าน")]
        [Min(0)] public int healRareCost = 40;

        [Header("Metal Door (ใช้กับประตู 1 บาน: HP +100 และ HP สูงสุด +100 ถาวรทั้งด่าน)")]
        [Min(0)] public int metalDoorCost = 80;
        [Min(0f)] public float metalDoorBonus = 100f;

        public int Gold { get; private set; }
        public int RepairKits { get; private set; }
        public int HealCommon { get; private set; }
        public int HealRare { get; private set; }
        public int MetalDoors { get; private set; }

        public event Action OnChanged;

        void Awake()
        {
            Instance = this;
            Gold = startGold;
            RepairKits = startingRepairKits;
        }

        void Start()
        {
            // โหมดถูกเลือกที่หน้าเลือกตัวละคร -> ตั้งเงินตามด่านตอนกด START
            var ls = LoadoutScreen.Instance;
            if (ls != null && !ls.IsConfirmed) ls.OnConfirmed += ApplyStartGold;
            else ApplyStartGold();
        }

        void OnDestroy()
        {
            if (LoadoutScreen.Instance != null) LoadoutScreen.Instance.OnConfirmed -= ApplyStartGold;
        }

        void ApplyStartGold()
        {
            // ด่าน 1 = startGold / ด่าน 2 = พอสร้างบาร์แลก / ด่าน 3, 4 = 150
            var m = GameSession.Mode;
            Gold = m == GameMode.Level2 ? startGoldBarrackIntro : m == GameMode.Level3 || m == GameMode.Level5 ? startGoldLevel5 : startGold;
            OnChanged?.Invoke();
        }

        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            OnChanged?.Invoke();
        }

        public bool CanAfford(int amount) => Gold >= amount;

        /// จ่ายเงิน (ใช้ตอนซื้อทหาร / นักธนู / ไอเทม)
        public bool TrySpend(int amount)
        {
            if (Gold < amount) return false;
            Gold -= amount;
            if (amount > 0) SfxManager.Play(Sfx.Buy);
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

        public void BuyHealPack(bool rare)
        {
            if (!TrySpend(rare ? healRareCost : healCommonCost)) { Debug.Log("เงินไม่พอซื้อ Heal Pack"); return; }
            AddHealPack(rare);
        }

        public void BuyMetalDoor()
        {
            if (!TrySpend(metalDoorCost)) { Debug.Log("เงินไม่พอซื้อ Metal Door"); return; }
            AddMetalDoors(1);
        }

        public void AddMetalDoors(int n)
        {
            if (n <= 0) return;
            MetalDoors += n;
            OnChanged?.Invoke();
        }

        /// ใช้ Metal Door กับประตู (ประตูพังต้องซ่อมก่อน / ใส่ได้บานละครั้ง)
        public bool UseMetalDoor(Door door)
        {
            if (door == null || MetalDoors <= 0) return false;
            if (!door.CanApplyMetal)
            {
                Debug.Log(door.IsMetal ? "ประตูนี้เป็นประตูเหล็กแล้ว" : "ประตูพังอยู่ ต้องซ่อมก่อน");
                return false;
            }
            if (!door.ApplyMetal(metalDoorBonus)) return false;
            SfxManager.Play(Sfx.DoorRepair);
            MetalDoors--;
            OnChanged?.Invoke();
            return true;
        }

        /// ได้ Repair Kit ฟรี (รางวัลหลังผ่าน wave)
        public void AddRepairKits(int n)
        {
            if (n <= 0) return;
            RepairKits += n;
            OnChanged?.Invoke();
        }

        public void AddHealPack(bool rare)
        {
            if (rare) HealRare++; else HealCommon++;
            OnChanged?.Invoke();
        }

        /// ปุ่ม USE HEAL ในร้านค้า (ถ้าไม่มีใครเลือดไม่เต็ม จะไม่เสียของ)
        public bool UseHealPack(bool rare)
        {
            if ((rare ? HealRare : HealCommon) <= 0 || SoldierManager.Instance == null) return false;
            int healed = SoldierManager.Instance.HealAll(rare ? healRareAmount : healCommonAmount);
            if (healed == 0) { Debug.Log("ทหารเลือดเต็มทุกตัว ยังไม่ต้องใช้ Heal Pack"); return false; }
            if (rare) HealRare--; else HealCommon--;
            OnChanged?.Invoke();
            return true;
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
            SfxManager.Play(Sfx.DoorRepair);
            RepairKits--;
            OnChanged?.Invoke();
            return true;
        }
    }
}
