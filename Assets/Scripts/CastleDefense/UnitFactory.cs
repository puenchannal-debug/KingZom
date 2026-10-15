using UnityEngine;

namespace CastleDefense
{
    /// สร้างตัวละครชั่วคราว (capsule) ในกรณีที่ยังไม่ได้ใส่ prefab + ตัวช่วยเรื่องขนาด/วัสดุ
    public static class UnitFactory
    {
        public static Zombie CreateZombie(Vector3 pos)
        {
            var go = CreateCapsule("Zombie", pos, new Color(0.3f, 0.8f, 0.3f));
            var h = go.AddComponent<Health>(); h.maxHP = 50f; h.ResetHP();
            return go.AddComponent<Zombie>();
        }

        public static Soldier CreateSoldier(Vector3 pos)
        {
            var go = CreateCapsule("Soldier", pos, UnitCatalog.Tint(UnitKind.Soldier));
            var h = go.AddComponent<Health>(); h.maxHP = 100f; h.ResetHP();
            return go.AddComponent<Soldier>();
        }

        public static Archer CreateArcher(Vector3 pos, UnitKind kind = UnitKind.Archer)
        {
            var go = CreateCapsule(UnitCatalog.Name(kind), pos, UnitCatalog.Tint(kind));
            return go.AddComponent<Archer>();
        }

        /// ย่อ/ขยายตัวละคร พร้อมปรับหลอดเลือดให้เข้ากับขนาดใหม่
        /// (ต้องเรียกก่อน Health.Start เพราะหลอดเลือดสร้างตอน Start)
        public static void ApplyScale(Transform t, Health h, float scale)
        {
            if (Mathf.Approximately(scale, 1f)) return;
            t.localScale *= scale;
            if (h == null) return;
            h.healthBarWidth *= scale;
            h.healthBarHeight *= scale;
            h.healthBarOffset *= scale;
        }

        /// ความสูงของโมเดล (วัดจาก mesh ใช้ได้กับ prefab และ object ที่ปิดอยู่)
        public static float MeasureHeight(GameObject go)
        {
            if (go == null) return 0f;
            bool has = false;
            float minY = 0f, maxY = 0f;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                Encapsulate(mf.sharedMesh, mf.transform, ref has, ref minY, ref maxY);
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Encapsulate(smr.sharedMesh, smr.transform, ref has, ref minY, ref maxY);
            if (!has) return 0f;
            // เทียบกับ scale ของ root -> ได้ความสูงที่ scale = 1
            float rootScale = Mathf.Max(0.0001f, go.transform.lossyScale.y);
            return (maxY - minY) / rootScale;
        }

        static void Encapsulate(Mesh mesh, Transform t, ref bool has, ref float minY, ref float maxY)
        {
            if (mesh == null) return;
            Bounds b = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                float y = t.TransformPoint(corner).y;
                if (!has) { minY = maxY = y; has = true; }
                else { minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
            }
        }

        static Material baseMaterial;

        /// วัสดุสีทึบ (ใช้วัสดุตั้งต้นของ render pipeline)
        public static Material MakeMaterial(Color color)
        {
            if (baseMaterial == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseMaterial = tmp.GetComponent<Renderer>().sharedMaterial;
                Object.Destroy(tmp);
            }
            var m = new Material(baseMaterial);
            m.color = color;
            return m;
        }

        // root อยู่ที่เท้า, capsule เป็นลูกยกขึ้น 1 หน่วย
        static GameObject CreateCapsule(string name, Vector3 pos, Color color)
        {
            var root = new GameObject(name);
            root.transform.position = pos;
            var vis = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            vis.transform.SetParent(root.transform, false);
            vis.transform.localPosition = Vector3.up;
            vis.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            Object.Destroy(vis.GetComponent<Collider>());
            vis.GetComponent<Renderer>().material.color = color;
            return root;
        }
    }
}
