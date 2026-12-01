using UnityEngine;

namespace CastleDefense
{
    /// จัดตำแหน่งรุมล้อม: ตัวที่ตีเป้าเดียวกันจะกระจายไปคนละมุม แทนที่จะยืนต่อแถวกัน
    /// ตัวที่ 1 เข้าหน้าตรง, ตัวที่ 2 อ้อมซ้าย, ตัวที่ 3 อ้อมขวา, ตัวที่ 4-5 อ้อมไปด้านข้างลึกขึ้น ...
    /// ตัวอย่าง: ทหาร A, B, C ตีซอมบี้ตัวเดียวกัน -> A ยืนหน้า, B หมุนไป 55°, C หมุนไป -55° รอบซอมบี้
    ///
    /// ไม่ต้องจดว่าใครตีใคร: แค่วนดูใน Soldier.All / Zombie.All ว่ามีใครมี Target เดียวกันบ้าง
    /// (ของเดิมใช้ Dictionary<Component, List<Component>> จดไว้ ซึ่งเกินจำเป็นเพราะคนรุมแต่ละเป้ามีไม่กี่ตัว)
    public static class Engagement
    {
        /// มุมของตัวที่ 1, 2, 3, ... (องศา หมุนรอบเป้า) จำนวนคงที่ -> ใช้ Array
        static readonly float[] SlotAngles = { 0f, 55f, -55f, 110f, -110f, 165f, -165f };

        /// ตำแหน่งที่ทหาร me ควรไปยืนรอบซอมบี้ target
        public static Vector3 SlotAround(Soldier me, Zombie target, float radius)
        {
            // นับว่าก่อนหน้า me มีทหารตีเป้าเดียวกันกี่ตัว -> me เป็นตัวที่เท่าไหร่
            // ตัวอย่าง: Soldier.All = [S1, S2, S3] ทั้ง 3 ตีซอมบี้ Z1 -> S1 = ตัวที่ 0, S2 = 1, S3 = 2
            int order = 0;
            Soldier first = null;
            foreach (var s in Soldier.All)
            {
                if (s.Target != target) continue;
                if (first == null) first = s;
                if (s == me) break;
                order++;
            }
            Transform firstOne = first != null ? first.transform : me.transform;
            return Slot(me.transform, target.transform, firstOne, order, radius);
        }

        /// ตำแหน่งที่ซอมบี้ me ควรไปยืนรอบทหาร target
        public static Vector3 SlotAround(Zombie me, Soldier target, float radius)
        {
            int order = 0;
            Zombie first = null;
            foreach (var z in Zombie.All)
            {
                if (z.Target != target) continue;
                if (first == null) first = z;
                if (z == me) break;
                order++;
            }
            Transform firstOne = first != null ? first.transform : me.transform;
            return Slot(me.transform, target.transform, firstOne, order, radius);
        }

        /// มุมอ้างอิง = ทิศจากเป้าไปหาตัวแรก แล้วหมุนตาม SlotAngles[order]
        /// order เกิน 6 -> ใช้ % วนกลับมาช่องแรก (ตัวที่ 8 ได้ order 7 % 7 = 0)
        static Vector3 Slot(Transform me, Transform target, Transform first, int order, float radius)
        {
            Vector3 tp = target.position;
            Vector3 baseDir = (order == 0 ? me.position : first.position) - tp;
            baseDir.y = 0f;
            if (baseDir.sqrMagnitude < 0.0001f) baseDir = Vector3.forward;
            baseDir.Normalize();
            float angle = SlotAngles[order % SlotAngles.Length];
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * baseDir;
            return tp + dir * radius;
        }
    }
}
