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
        [Header("ราคา (Frost ถูกสุด < Arrow < Bomb แพงสุด)")]
        [Min(0)] public int frostPrice = 40;
        [Min(0)] public int arrowPrice = 50;
        [Min(0)] public int bombPrice = 70;
        [Header("โมเดล (Level5_Barrack_*.fbx มีจุด Stand = ที่ยืนของยูนิตบนหอ)")]
        public GameObject arrowPrefab;
        public GameObject frostPrefab;
        public GameObject bombPrefab;
        [Tooltip("โมเดลสำรอง ถ้าแบบไหนไม่ได้ใส่")]
        public GameObject barrackPrefab;
        [Tooltip("วัสดุไม้ ใส่แทนวัสดุชื่อ Barrack_Wood*")]
        public Material woodMaterial;
        [Tooltip("ขนาดโมเดลบาร์แลก")]
        public float modelScale = 1.25f;
        [Tooltip("ความสูงยูนิตบนหอ (หน่วยในฉาก ก่อนคูณ modelScale) = ขนาดตุ๊กตาในโมเดล Blender")]
        public float unitHeight = 3.7f;

        public int PriceOf(BarrackType t) => t == BarrackType.Frost ? frostPrice : t == BarrackType.Arrow ? arrowPrice : bombPrice;
        public int MinPrice => Mathf.Min(frostPrice, Mathf.Min(arrowPrice, bombPrice));
        GameObject PrefabOf(BarrackType t)
        {
            var p = t == BarrackType.Frost ? frostPrefab : t == BarrackType.Arrow ? arrowPrefab : bombPrefab;
            return p != null ? p : barrackPrefab;
        }

        public Barrack Built { get; private set; }
        public bool IsBuilt => Built != null;

        /// สร้างบาร์แลกได้สูงสุดกี่หลังต่อด่าน (แก้ได้ที่ BarracksController.maxBarracks)
        public static int Limit = 2;
        public static int BuiltCount { get { int n = 0; foreach (var s in All) if (s != null && s.IsBuilt) n++; return n; } }
        public static bool LimitReached => BuiltCount >= Limit;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        bool Ended => Castle.Instance != null && Castle.Instance.IsEnded;
        /// สร้างแบบไหนก็ได้สักแบบไหม (ยังว่าง ไม่เกินลิมิต)
        public bool CanBuildAny => !IsBuilt && !LimitReached && !Ended && AnyTypeAllowed;
        public bool CanBuild(BarrackType t) => CanBuildAny && IsTypeAllowed(t) && Economy.Instance != null && Economy.Instance.CanAfford(PriceOf(t));
        /// สร้างบาร์แลกได้เฉพาะสายที่พายูนิตนั้นมาในทีม
        /// Arrow = ต้องมี Archer / Frost = ต้องมี Frost Archer / Bomb = ต้องมี Bomber
        /// ตัวอย่าง: พามาแค่ Archer -> สร้างได้แค่ Arrow / พามาครบ 3 ตัว -> สร้างได้ครบ 3 แบบ
        public static UnitKind UnitFor(BarrackType t) => t == BarrackType.Arrow ? UnitKind.Archer : t == BarrackType.Frost ? UnitKind.FrostArcher : UnitKind.Bomber;
        public static bool IsTypeAllowed(BarrackType t)
        {
            var ls = LoadoutScreen.Instance;
            return ls == null || ls.Has(UnitFor(t));
        }
        public static bool AnyTypeAllowed => IsTypeAllowed(BarrackType.Arrow) || IsTypeAllowed(BarrackType.Frost) || IsTypeAllowed(BarrackType.Bomb);

        public bool Build(BarrackType type)
        {
            if (!CanBuildAny || !IsTypeAllowed(type)) return false;
            if (Economy.Instance == null || !Economy.Instance.TrySpend(PriceOf(type))) { Debug.Log("เงินไม่พอสร้างบาร์แลก"); return false; }

            GameObject model;
            var prefab = PrefabOf(type);
            if (prefab != null) model = Instantiate(prefab);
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
                    for (int i = 0; i < mats.Length; i++)
                        if (mats[i] != null && mats[i].name.StartsWith("Barrack_Wood")) mats[i] = woodMaterial; // เปลี่ยนแค่ส่วนไม้ ผ้า/ธนู/ระเบิดคงสีเดิม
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

            b.Crew = SpawnCrew(type, model);

            Built = b;
            CombatVfx.Ring(transform.position, 0.5f, 5f, 0.6f, 0.3f, new Color(1f, 0.85f, 0.2f));
            return true;
        }

        /// ยูนิตตามสายยืนบนหอ (แค่ภาพ: ไม่มีเลือด ไม่โดนตี ไม่นับเป็นยูนิตของผู้เล่น)
        Transform SpawnCrew(BarrackType type, GameObject model)
        {
            GameObject src = null;
            if (type == BarrackType.Bomb) { var sm = SoldierManager.Instance; if (sm != null && sm.bomberPrefab != null) src = sm.bomberPrefab.gameObject; }
            else { var ap = ArcherPlacer.Instance; if (ap != null && ap.archerPrefab != null) src = ap.archerPrefab.gameObject; }
            if (src == null) return null;

            Transform stand = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name == "Stand") { stand = t; break; }
            Vector3 pos = stand != null ? stand.position : transform.position + Vector3.up * 10f * modelScale;

            var go = Instantiate(src);
            go.name = "Crew_" + type;
            // เหลือแค่ท่าทาง (UnitAnimator) ลบสคริปต์อื่น/ตัวชน ออก
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (!(mb is UnitAnimator) && !(mb is Health)) DestroyImmediate(mb);
            foreach (var h in go.GetComponentsInChildren<Health>(true)) DestroyImmediate(h);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
            if (type == BarrackType.Frost) UnitLook.ApplyFrostArcher(go);

            go.transform.localScale = Vector3.one;
            float h0 = UnitFactory.MeasureHeight(go);
            float s = h0 > 0.01f ? unitHeight * modelScale / h0 : 1f;
            go.transform.localScale = Vector3.one * s;
            // หันหน้าลงมาทางกล้อง (ฝั่งปราสาท) ก่อน แล้ว Barrack จะหันตามเป้า
            var cam = Camera.main;
            Vector3 face = cam != null ? cam.transform.position - pos : Vector3.back;
            face.y = 0f;
            go.transform.SetPositionAndRotation(pos, face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : Quaternion.identity);
            go.transform.SetParent(transform, true);
            return go.transform;
        }
    }
}
