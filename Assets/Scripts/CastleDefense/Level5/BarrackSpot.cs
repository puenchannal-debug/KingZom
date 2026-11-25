using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// ช่องสร้างบาร์แลก (พื้นสีเหลืองในแมพด่าน 5)
    /// คลิกช่องว่าง -> วงล้อเลือก Arrow / Frost / Bomb -> จ่าย price -> บาร์แลกขึ้นทันที
    public class BarrackSpot : MonoBehaviour
    {
        public static readonly List<BarrackSpot> All = new List<BarrackSpot>();

        public string displayName = "Barrack Site";
        [Min(0)] public int price = 50;
        [Tooltip("โมเดลบาร์แลก (Level5_Barrack.fbx)")]
        public GameObject barrackPrefab;
        [Tooltip("วัสดุไม้ของบาร์แลก")]
        public Material woodMaterial;
        [Tooltip("ขนาดโมเดลบาร์แลก")]
        public float modelScale = 1f;

        public Barrack Built { get; private set; }
        public bool IsBuilt => Built != null;

        /// สร้างบาร์แลกได้สูงสุดกี่หลังต่อด่าน (แก้ได้ที่ BarracksController.maxBarracks)
        public static int Limit = 2;
        public static int BuiltCount { get { int n = 0; foreach (var s in All) if (s != null && s.IsBuilt) n++; return n; } }
        public static bool LimitReached => BuiltCount >= Limit;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public bool CanBuild => !IsBuilt && !LimitReached && Economy.Instance != null && Economy.Instance.CanAfford(price)
                                && !(Castle.Instance != null && Castle.Instance.IsEnded);

        public bool Build(BarrackType type)
        {
            if (IsBuilt || LimitReached || (Castle.Instance != null && Castle.Instance.IsEnded)) return false;
            if (Economy.Instance == null || !Economy.Instance.TrySpend(price)) { Debug.Log("เงินไม่พอสร้างบาร์แลก"); return false; }

            GameObject model;
            if (barrackPrefab != null) model = Instantiate(barrackPrefab);
            else
            {
                model = GameObject.CreatePrimitive(PrimitiveType.Cube); // สำรอง ถ้าไม่ได้ใส่โมเดล
                Destroy(model.GetComponent<Collider>());
                model.transform.localScale = new Vector3(5f, 8f, 5f);
            }
            model.name = "Barrack_" + type;
            model.transform.position = transform.position;
            model.transform.localScale *= modelScale;
            model.transform.SetParent(transform, true); // คงทิศ/ขนาดของโมเดลไว้ (ช่องเหลืองอาจถูกหมุนตอน import)
            if (woodMaterial != null)
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = woodMaterial;
                    r.sharedMaterials = mats;
                }

            var b = model.AddComponent<Barrack>();
            b.type = type;
            float top = transform.position.y + 6f;
            foreach (var r in model.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
            b.ShootHeight = top - transform.position.y;

            // คลิกได้ที่ตัวบาร์แลก (ขอบขาวตอนชี้) แทนพื้นเหลือง
            var oldPick = GetComponent<Pickable>();
            if (oldPick != null) Destroy(oldPick);
            model.AddComponent<Pickable>().outlineWidth = 0.15f;

            Built = b;
            CombatVfx.Ring(transform.position, 0.5f, 5f, 0.6f, 0.3f, new Color(1f, 0.85f, 0.2f));
            return true;
        }
    }
}
