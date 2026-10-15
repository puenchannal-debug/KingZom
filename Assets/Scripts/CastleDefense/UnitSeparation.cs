using UnityEngine;

namespace CastleDefense
{
    /// กันตัวละครยืนซ้อนกัน: คำนวณแรงผลักออกจากตัวที่อยู่ใกล้กว่า radius
    /// ใช้กับซอมบี้และทหารที่อยู่ข้างนอก (นักธนูอยู่บนกำแพง ไม่นับ)
    public static class UnitSeparation
    {
        public static Vector3 Push(Vector3 pos, Object self, float radius)
        {
            Vector3 push = Vector3.zero;
            foreach (var z in Zombie.All)
                if (z != self && !z.Health.IsDead) Add(ref push, pos, z.transform.position, z.GetHashCode(), radius);
            foreach (var s in Soldier.All)
                if (s != self && s.IsDeployed && !s.Health.IsDead) Add(ref push, pos, s.transform.position, s.GetHashCode(), radius);
            return push;
        }

        static void Add(ref Vector3 push, Vector3 pos, Vector3 other, int id, float radius)
        {
            Vector3 d = pos - other; d.y = 0f;
            float dist = d.magnitude;
            if (dist >= radius) return;
            // ยืนทับจุดเดียวกันพอดี -> ดันไปทิศสุ่มแบบคงที่ตาม id
            Vector3 dir = dist > 0.001f ? d / dist : new Vector3(Mathf.Sin(id), 0f, Mathf.Cos(id));
            push += dir * ((radius - dist) / radius);
        }
    }
}
