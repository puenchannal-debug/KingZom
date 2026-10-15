using UnityEngine;

namespace CastleDefense
{
    /// ตัวละครที่ถูกเลือกอยู่ (คลิกในแมพ หรือคลิกไอคอนในรายชื่อทหาร) -> แสดงใน UnitPanel
    public static class UnitSelection
    {
        public static Archer Archer { get; private set; }
        public static Soldier Soldier { get; private set; }
        public static bool HasAny => Archer != null || Soldier != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Archer = null; Soldier = null; }

        public static void Select(Archer a) { Archer = a; Soldier = null; }
        public static void Select(Soldier s) { Soldier = s; Archer = null; }
        public static void Clear() { Archer = null; Soldier = null; }
    }
}
