using UnityEngine;

namespace CastleDefense
{
    /// สร้างตัวละครชั่วคราว (capsule) ในกรณีที่ยังไม่มี prefab/โมเดล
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

        static GameObject CreateCapsule(string name, Vector3 pos, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().material.color = color;
            return go;
        }
    }
}
