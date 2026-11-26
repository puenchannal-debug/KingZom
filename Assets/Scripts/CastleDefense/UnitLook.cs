using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// สีเฉพาะของยูนิตบางแบบ (เปลี่ยนเป็นส่วนๆ ไม่ย้อมทั้งตัว เงา/แสงของ shader เดิมยังไล่เฉดเหมือนเดิม)
    /// Frost Archer: เสื้อเขียว -> ฟ้า (เฉดเข้มไล่ตามเดิม) / ผมแดง -> เหลือง
    public static class UnitLook
    {
        // ชื่อวัสดุใน Archer.fbx -> สีใหม่ของ Frost Archer
        static readonly Dictionary<string, Color> FrostArcher = new Dictionary<string, Color>
        {
            { "Material.009", new Color(0.45f, 0.78f, 1f) },   // เสื้อ (เขียวสด -> ฟ้า)
            { "Material.012", new Color(0.18f, 0.38f, 0.6f) }, // ส่วนเข้มกลาง (เขียวหม่น -> ฟ้าหม่น)
            { "Material.014", new Color(0.05f, 0.2f, 0.45f) }, // ส่วนเข้มสุด (เขียวเข้ม -> น้ำเงินเข้ม)
            { "Material.001", new Color(1f, 0.85f, 0.25f) },   // ผม (แดง -> เหลือง)
        };

        static readonly Dictionary<Material, Material> frostCache = new Dictionary<Material, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => frostCache.Clear();

        public static void ApplyFrostArcher(GameObject go)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    if (!frostCache.TryGetValue(m, out var swap) || swap == null)
                    {
                        swap = null;
                        string n = m.name.Replace(" (Instance)", "");
                        if (FrostArcher.TryGetValue(n, out var c))
                        {
                            swap = new Material(m) { name = n + "_Frost" };
                            if (swap.HasProperty("_BaseColor")) swap.SetColor("_BaseColor", c);
                            if (swap.HasProperty("_Color")) swap.SetColor("_Color", c);
                        }
                        frostCache[m] = swap;
                    }
                    if (swap != null) { mats[i] = swap; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
    }
}
