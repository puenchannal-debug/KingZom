using UnityEngine;

namespace CastleDefense
{
    /// ตัวละครที่ถูกเลือกอยู่ (คลิกในแมพ หรือคลิกไอคอนในรายชื่อทหาร) -> แสดงใน UnitPanel
    public static class UnitSelection
    {
        public static Archer Archer { get; private set; }
        public static Soldier Soldier { get; private set; }
        /// บาร์แลก (ด่าน 5) ที่เลือกอยู่ -> แผงเดียวกับนักธนู มีปุ่ม UPGRADE
        public static Barrack Barrack { get; private set; }
        public static bool HasAny => Archer != null || Soldier != null || Barrack != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Archer = null; Soldier = null; Barrack = null; }

        public static void Select(Archer a) { Archer = a; Soldier = null; Barrack = null; }
        public static void Select(Soldier s) { Soldier = s; Archer = null; Barrack = null; }
        public static void Select(Barrack b) { Barrack = b; Archer = null; Soldier = null; }
        public static void Clear() { Archer = null; Soldier = null; Barrack = null; }
    }
}
