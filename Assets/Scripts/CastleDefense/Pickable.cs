using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// สิ่งที่คลิก/ชี้ได้ในฉาก (นักธนู, ทหาร, Bomber, ประตู)
    /// ตรวจด้วยกรอบของโมเดลจริง -> คลิกที่ลำตัวได้เลย ไม่ต้องคลิกที่ฐาน
    public class Pickable : MonoBehaviour
    {
        public static readonly List<Pickable> All = new List<Pickable>();

        [Tooltip("ขยายกรอบให้คลิกง่ายขึ้น (หน่วยในฉาก)")]
        public float padding = 0.25f;
        [Tooltip("ความหนาขอบขาวตอนชี้ (หน่วยในฉาก)")]
        public float outlineWidth = 0.05f;

        Renderer[] renderers;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public bool TryGetBounds(out Bounds b)
        {
            if (renderers == null) renderers = Highlight.ModelRenderers(gameObject);
            b = default;
            bool has = false;
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            if (has) b.Expand(padding * 2f);
            return has;
        }

        /// ตัวที่อยู่ใกล้กล้องที่สุดที่เส้นเมาส์ผ่าน
        public static Pickable Raycast(Ray ray)
        {
            Pickable best = null;
            float bestDist = float.MaxValue;
            foreach (var p in All)
            {
                if (!p.TryGetBounds(out var b)) continue;
                if (b.IntersectRay(ray, out float d) && d < bestDist) { bestDist = d; best = p; }
            }
            return best;
        }
    }
}
