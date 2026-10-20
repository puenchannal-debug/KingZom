using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// ไล่สีแนวตั้ง (บน -> ล่าง) ให้ Text / Image เหมือนตัวอักษรใน Figma (เช่น เหลือง #FFE100 -> ส้ม #FF9602)
    /// ใส่ก่อน UiTextOutline เพื่อให้ขอบไม่โดนไล่สีไปด้วย
    [AddComponentMenu("UI/Effects/Castle Defense Gradient")]
    public class UiGradient : BaseMeshEffect
    {
        public Color top = Color.white;
        public Color bottom = Color.gray;

        static readonly List<UIVertex> verts = new List<UIVertex>();

        public void Set(Color topColor, Color bottomColor)
        {
            if (top == topColor && bottom == bottomColor) return;
            top = topColor;
            bottom = bottomColor;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            verts.Clear();
            vh.GetUIVertexStream(verts);

            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < verts.Count; i++)
            {
                float y = verts[i].position.y;
                if (y < min) min = y;
                if (y > max) max = y;
            }
            float h = Mathf.Max(0.0001f, max - min);
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                Color c = Color.Lerp(bottom, top, (v.position.y - min) / h);
                Color32 src = v.color;
                c.a *= src.a / 255f;
                v.color = c;
                verts[i] = v;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(verts);
        }
    }
}
