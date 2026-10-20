using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// ขอบตัวอักษรหนา 8 ทิศ + เงาด้านล่าง (เลียนแบบตัวเลขใน Figma: ขอบ #242424 และชั้นซ้อนเยื้องลงล่าง)
    /// Outline ของ Unity มีแค่ 4 มุมทแยง ขอบหนาๆ จะแหว่ง จึงเขียนเอง
    [AddComponentMenu("UI/Effects/Castle Defense Text Outline")]
    public class UiTextOutline : BaseMeshEffect
    {
        public Color color = new Color32(0x24, 0x24, 0x24, 0xFF);
        [Min(0f)] public float size = 3f;
        [Tooltip("เงาเยื้องลงล่าง (0 = ไม่มี)")]
        public Vector2 shadow = new Vector2(0f, -3.5f);

        static readonly List<UIVertex> src = new List<UIVertex>();
        static readonly List<UIVertex> dst = new List<UIVertex>();
        static readonly Vector2[] dirs =
        {
            new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
            new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, 0.7071f), new Vector2(0.7071f, -0.7071f), new Vector2(-0.7071f, -0.7071f),
        };

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            src.Clear();
            dst.Clear();
            vh.GetUIVertexStream(src);

            // ชั้นล่างสุด: เงา (เป็นขอบหนาเยื้องลง) -> ขอบ -> ตัวอักษรจริง
            if (shadow != Vector2.zero)
            {
                AddCopy(shadow);
                foreach (var d in dirs) AddCopy(shadow + d * size);
            }
            foreach (var d in dirs) AddCopy(d * size);
            dst.AddRange(src);

            vh.Clear();
            vh.AddUIVertexTriangleStream(dst);
        }

        void AddCopy(Vector2 offset)
        {
            for (int i = 0; i < src.Count; i++)
            {
                var v = src[i];
                v.position += (Vector3)offset;
                Color32 a = v.color;
                Color c = color;
                c.a *= a.a / 255f;
                v.color = c;
                dst.Add(v);
            }
        }
    }
}
