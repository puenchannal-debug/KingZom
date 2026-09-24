using UnityEngine;

namespace CastleDefense
{
    /// สร้างตัวละครชั่วคราว (capsule) ในกรณีที่ยังไม่ได้ใส่ prefab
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
            var go = CreateCapsule("Soldier", pos, new Color(0.25f, 0.5f, 1f));
            var h = go.AddComponent<Health>(); h.maxHP = 100f; h.ResetHP();
            return go.AddComponent<Soldier>();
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
