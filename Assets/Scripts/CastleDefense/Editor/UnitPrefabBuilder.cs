using UnityEditor;
using UnityEngine;

namespace CastleDefense.EditorTools
{
    /// Tools > Castle Defense > Create Unit Prefabs
    /// สร้าง Prefab ซอมบี้/ทหาร จากโมเดลใน Assets/Entity แล้วใส่ให้ WaveManager/SoldierManager ในซีน
    /// โครงสร้าง prefab:  Zombie (Health + Zombie)  └ Model (โมเดล FBX, จัดให้เท้าอยู่ที่จุด 0)
    public static class UnitPrefabBuilder
    {
        public const string ZombiePrefabPath = "Assets/Prefabs/Zombie.prefab";
        public const string SoldierPrefabPath = "Assets/Prefabs/Soldier.prefab";
        const string EntityFolder = "Assets/Entity";

        // ขนาดโมเดลตอนสร้าง (1 = ขนาดตามไฟล์) ปรับทีหลังได้ที่ Scale ของ prefab
        const float ModelScale = 1f;

        [MenuItem("Tools/Castle Defense/Create Unit Prefabs")]
        public static void CreateAll()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");

            var zombie = BuildOrLoad<Zombie>("Zombie", ZombiePrefabPath, 50f);
            var soldier = BuildOrLoad<Soldier>("Soldier", SoldierPrefabPath, 100f);
            AssignToScene();

            if (zombie != null) EditorGUIUtility.PingObject(zombie);
            Selection.activeObject = zombie;
            EditorUtility.DisplayDialog("Castle Defense",
                "สร้าง Prefab แล้วที่ Assets/Prefabs\n\nปรับค่า (HP, ดาเมจ, ความเร็ว, ระยะ) ได้ที่ Inspector ของ prefab\nถ้าโมเดลหันผิดทาง ให้หมุนแกน Y ของ object \"Model\" ใน prefab", "OK");
        }

        /// ใส่ prefab ให้ Manager ในซีนปัจจุบัน
        public static void AssignToScene()
        {
            var z = LoadPrefab<Zombie>(ZombiePrefabPath);
            var s = LoadPrefab<Soldier>(SoldierPrefabPath);
            foreach (var wm in Object.FindObjectsByType<WaveManager>(FindObjectsSortMode.None))
            {
                Undo.RecordObject(wm, "Assign zombie prefab");
                if (z != null) { wm.zombiePrefab = z; wm.unitHeightOffset = 0f; }
                EditorUtility.SetDirty(wm);
            }
            foreach (var sm in Object.FindObjectsByType<SoldierManager>(FindObjectsSortMode.None))
            {
                Undo.RecordObject(sm, "Assign soldier prefab");
                if (s != null) { sm.soldierPrefab = s; sm.unitHeightOffset = 0f; }
                EditorUtility.SetDirty(sm);
            }
        }

        public static T LoadPrefab<T>(string path) where T : Component
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return go != null ? go.GetComponent<T>() : null;
        }

        static GameObject BuildOrLoad<T>(string name, string prefabPath, float hp) where T : Component
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null &&
                !EditorUtility.DisplayDialog("Castle Defense", $"มี {prefabPath} อยู่แล้ว\nสร้างใหม่ทับ? (ค่าที่ปรับไว้ใน Inspector จะหาย)", "สร้างทับ", "ใช้ของเดิม"))
                return existing;

            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{EntityFolder}/{name}.fbx");
            if (model == null) { Debug.LogError($"[Castle Defense] ไม่เจอ {EntityFolder}/{name}.fbx"); return existing; }

            var root = new GameObject(name);
            var vis = (GameObject)PrefabUtility.InstantiatePrefab(model);
            vis.name = "Model";
            vis.transform.SetParent(root.transform, false);
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localScale = vis.transform.localScale * ModelScale;

            // วัสดุ: ใช้ texture ใน Assets/Entity/<name>.png
            var mat = GetOrCreateMaterial(name);
            if (mat != null)
                foreach (var r in vis.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                }

            // จัดให้กึ่งกลางเท้าอยู่ที่จุด 0 ของ root (pivot ใน FBX ไม่ได้อยู่ที่เท้า)
            if (TryGetBounds(vis, out Bounds b))
                vis.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);

            var h = root.AddComponent<Health>();
            h.maxHP = hp;
            root.AddComponent<T>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Material GetOrCreateMaterial(string name)
        {
            string folder = $"{EntityFolder}/Materials";
            string path = $"{folder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(EntityFolder, "Materials");

            mat = new Material(shader);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{EntityFolder}/{name}.png");
            if (tex != null) { mat.SetTexture("_BaseMap", tex); mat.mainTexture = tex; }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // bounds จาก mesh (ใช้ได้แน่นอนใน editor แม้ยังไม่ render)
        static bool TryGetBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            bool has = false;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                Encapsulate(mf.sharedMesh, mf.transform, ref bounds, ref has);
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                Encapsulate(smr.sharedMesh, smr.transform, ref bounds, ref has);
            return has;
        }

        static void Encapsulate(Mesh mesh, Transform t, ref Bounds bounds, ref bool has)
        {
            if (mesh == null) return;
            Bounds lb = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = lb.center + Vector3.Scale(lb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 w = t.TransformPoint(corner);
                if (!has) { bounds = new Bounds(w, Vector3.zero); has = true; }
                else bounds.Encapsulate(w);
            }
        }
    }
}
