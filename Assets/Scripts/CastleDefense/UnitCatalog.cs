using UnityEngine;

namespace CastleDefense
{
    /// ประเภทตัวละครที่เลือกลงด่านได้ (เพิ่มประเภทใหม่ต่อท้ายได้เลย สูงสุดพาไปได้ 4 ประเภทต่อด่าน)
    public enum UnitKind
    {
        Soldier,
        Archer,
        Bomber,
        Elite,   // Soldier II
        FrostArcher,
    }

    /// ข้อมูลแสดงผลของแต่ละประเภท (ชื่อ / คำอธิบาย / สี / ราคา)
    public static class UnitCatalog
    {
        public static string Name(UnitKind k)
        {
            switch (k)
            {
                case UnitKind.Soldier: return "Soldier";
                case UnitKind.Archer: return "Archer";
                case UnitKind.Bomber: return "Bomber";
                case UnitKind.Elite: return "Soldier II";
                case UnitKind.FrostArcher: return "Frost Archer";
                default: return k.ToString();
            }
        }

        public static string Description(UnitKind k)
        {
            switch (k)
            {
                case UnitKind.Soldier: return "Walks a route\nand fights zombies";
                case UnitKind.Archer: return "Stands on an inner wall\nand shoots arrows";
                case UnitKind.Bomber: return "Slow fighter that\nexplodes when killed";
                case UnitKind.Elite: return "Tough elite soldier\n(max 2)";
                case UnitKind.FrostArcher: return "Weak arrows that slow\nzombies 50% for 6s";
                default: return "";
            }
        }

        public static Color Tint(UnitKind k)
        {
            switch (k)
            {
                case UnitKind.Soldier: return new Color(0.25f, 0.5f, 1f);
                case UnitKind.Archer: return new Color(1f, 0.55f, 0.15f);
                case UnitKind.Bomber: return new Color(0.55f, 0.12f, 0.12f);
                case UnitKind.Elite: return new Color(1f, 0.8f, 0.2f);
                case UnitKind.FrostArcher: return new Color(0.5f, 0.85f, 1f);
                default: return Color.gray;
            }
        }

        /// ราคาอ่านจาก Manager ในซีน (ปรับได้ที่ Inspector)
        public static int Price(UnitKind k)
        {
            switch (k)
            {
                case UnitKind.Soldier: return SoldierManager.Instance != null ? SoldierManager.Instance.soldierPrice : 0;
                case UnitKind.Archer:
                case UnitKind.FrostArcher: return ArcherPlacer.Instance != null ? ArcherPlacer.Instance.Price(k) : 0;
                case UnitKind.Bomber:
                case UnitKind.Elite: return SoldierManager.Instance != null ? SoldierManager.Instance.Price(k) : 0;
                default: return 0;
            }
        }
    }
}
