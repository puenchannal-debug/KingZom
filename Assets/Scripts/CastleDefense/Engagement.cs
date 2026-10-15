using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// จัดตำแหน่งรุมล้อม: ตัวที่ตีเป้าเดียวกันจะกระจายไปคนละมุม แทนที่จะยืนต่อแถวกัน
    /// ตัวที่ 1 เข้าหน้าตรง, ตัวที่ 2 อ้อมซ้าย, ตัวที่ 3 อ้อมขวา, ตัวที่ 4-5 อ้อมไปด้านข้างลึกขึ้น ...
    /// ใช้ทั้งทหาร (ตีซอมบี้) และซอมบี้ (ตีทหาร)
    public static class Engagement
    {
        static readonly Dictionary<Component, List<Component>> attackers = new Dictionary<Component, List<Component>>();
        static readonly List<Component> emptyKeys = new List<Component>();
        static readonly float[] SlotAngles = { 0f, 55f, -55f, 110f, -110f, 165f, -165f };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => attackers.Clear();

        /// เปลี่ยนเป้าของ attacker (current = เป้าเดิม จะถูกอัปเดตเป็นเป้าใหม่)
        public static void SetTarget(Component attacker, ref Component current, Component target)
        {
            if (ReferenceEquals(current, target)) return;
            if (!ReferenceEquals(current, null) && attackers.TryGetValue(current, out var old))
            {
                old.Remove(attacker);
                if (old.Count == 0) attackers.Remove(current);
            }
            current = target;
            if (ReferenceEquals(target, null)) return;
            if (!attackers.TryGetValue(target, out var list))
            {
                list = new List<Component>();
                attackers[target] = list;
            }
            if (!list.Contains(attacker)) list.Add(attacker);
        }

        /// เอาตัวนี้ออกจากระบบ (ตาย / เข้าปราสาท) ทั้งในฐานะผู้ตีและเป้า
        public static void Forget(Component unit)
        {
            attackers.Remove(unit);
            emptyKeys.Clear();
            foreach (var kv in attackers)
            {
                kv.Value.Remove(unit);
                if (kv.Value.Count == 0) emptyKeys.Add(kv.Key);
            }
            foreach (var k in emptyKeys) attackers.Remove(k);
        }

        /// ตำแหน่งที่ attacker ควรไปยืนรอบเป้า (ห่าง radius)
        public static Vector3 Slot(Component attacker, Component target, float radius)
        {
            Vector3 tp = target.transform.position;
            Vector3 self = attacker.transform.position;
            int idx = 0;
            Vector3 baseDir = self - tp;
            if (attackers.TryGetValue(target, out var list) && list.Count > 0)
            {
                idx = Mathf.Max(0, list.IndexOf(attacker));
                // มุมอ้างอิง = ทิศของตัวแรกที่เข้าตี ตัวอื่นกระจายรอบทิศนี้
                if (idx > 0 && list[0] != null) baseDir = list[0].transform.position - tp;
            }
            baseDir.y = 0f;
            if (baseDir.sqrMagnitude < 0.0001f) baseDir = Vector3.forward;
            baseDir.Normalize();
            Vector3 dir = Quaternion.Euler(0f, SlotAngles[idx % SlotAngles.Length], 0f) * baseDir;
            return tp + dir * radius;
        }
    }
}
