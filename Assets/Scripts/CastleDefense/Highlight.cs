using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// ขอบสีขาวรอบโมเดลตอนเอาเมาส์ชี้ + วัสดุโปร่งใส (ghost)
    /// - ขอบขึ้นแค่ mesh ที่ใหญ่ที่สุดของตัวนั้นชิ้นเดียว (ไม่มีเส้นตัดกันระหว่างชิ้นส่วน)
    /// - ความหนาขอบกำหนดต่อชิ้นได้ (Pickable.outlineWidth เช่นประตูหนากว่าตัวละคร)
    /// shader อยู่ที่ Assets/Resources/CastleDefense/*.shader (อยู่ใน Resources จึงติดไปกับ build เว็บด้วย)
    public static class Highlight
    {
        static Shader outlineShader;
        static bool warned;
        static readonly Dictionary<float, Material> outlineMats = new Dictionary<float, Material>();
        static readonly Dictionary<Color, Material> ghostMats = new Dictionary<Color, Material>();
        static GameObject hovered;
        static Renderer hoveredRenderer;
        static Material hoveredMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            outlineShader = null; warned = false;
            outlineMats.Clear(); ghostMats.Clear();
            hovered = null; hoveredRenderer = null; hoveredMat = null;
        }

        static Material OutlineMaterial(float width)
        {
            if (outlineMats.TryGetValue(width, out var m) && m != null) return m;
            if (outlineShader == null) outlineShader = Shader.Find("CastleDefense/OutlineHull");
            if (outlineShader == null)
            {
                if (!warned) Debug.LogWarning("[Highlight] ไม่เจอ shader CastleDefense/OutlineHull (ต้องอยู่ใน Assets/Resources/CastleDefense)");
                warned = true;
                return null;
            }
            m = new Material(outlineShader) { name = "HoverOutline" };
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Width", width);
            outlineMats[width] = m;
            return m;
        }

        /// วัสดุสีเดียวแบบโปร่งใส (alpha ใน color) ถ้าไม่เจอ shader จะใช้วัสดุทึบแทน
        public static Material Ghost(Color c)
        {
            if (ghostMats.TryGetValue(c, out var m) && m != null) return m;
            var sh = Shader.Find("CastleDefense/GhostTint");
            if (sh != null) { m = new Material(sh) { name = "Ghost" }; m.SetColor("_Color", c); }
            else m = UnitFactory.MakeMaterial(c);
            ghostMats[c] = m;
            return m;
        }

        public static GameObject Hovered => hovered;

        /// ตั้งตัวที่เมาส์ชี้อยู่ (null = ไม่มี) เรียกทุกเฟรม
        public static void SetHover(GameObject go, float width = 0.05f)
        {
            if (go != hovered)
            {
                Remove(hoveredRenderer, hoveredMat);
                hovered = go;
                hoveredRenderer = go != null ? LargestRenderer(go) : null;
            }
            if (go == null) return;
            var m = OutlineMaterial(width);
            if (m != hoveredMat) { Remove(hoveredRenderer, hoveredMat); hoveredMat = m; }
            Add(hoveredRenderer, hoveredMat); // เผื่อวัสดุถูกเปลี่ยน (เช่นประตูพัง)
        }

        /// Renderer ของโมเดล (ไม่นับเส้น/เอฟเฟกต์)
        public static Renderer[] ModelRenderers(GameObject go)
        {
            var list = new List<Renderer>();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                if (r is MeshRenderer || r is SkinnedMeshRenderer) list.Add(r);
            return list.ToArray();
        }

        /// ชิ้นที่ใหญ่ที่สุด (ปริมาตรกรอบ)
        static Renderer LargestRenderer(GameObject go)
        {
            Renderer best = null;
            float bestVol = -1f;
            foreach (var r in ModelRenderers(go))
            {
                Vector3 s = r.bounds.size;
                float vol = s.x * s.y * s.z + s.x + s.y + s.z; // + ผลรวมด้าน กันชิ้นแบนได้ 0
                if (vol > bestVol) { bestVol = vol; best = r; }
            }
            return best;
        }

        static void Add(Renderer r, Material m)
        {
            if (r == null || m == null || !r.enabled) return;
            var mats = r.sharedMaterials;
            if (Array.IndexOf(mats, m) >= 0) return;
            var n = new Material[mats.Length + 1];
            mats.CopyTo(n, 0);
            n[mats.Length] = m;
            r.sharedMaterials = n;
        }

        static void Remove(Renderer r, Material m)
        {
            if (r == null || m == null) return;
            var mats = r.sharedMaterials;
            if (Array.IndexOf(mats, m) < 0) return;
            var n = new List<Material>(mats);
            n.RemoveAll(x => x == m);
            r.sharedMaterials = n.ToArray();
        }
    }
}
