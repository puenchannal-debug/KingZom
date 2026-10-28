using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleDefense.EditorTools
{
    /// Tools > Castle Defense > Apply New Models
    /// ใส่โมเดลใหม่จาก Assets/NewModels (export จาก Blender: ZombieStrikeMap.blend)
    /// - ตัวละคร: เปลี่ยน "Model" ใน prefab (script/ค่าเดิมอยู่ครบ) + สร้าง prefab ของ S Soldier / Bomber / Archer / ซอมบี้ Bomber
    /// - แมพ: Palace / Trees / Rocks / Ground เป็น prefab แยกกัน วางทับตำแหน่ง Kingdom เดิม (ซ่อนแค่ภาพของ Kingdom เดิม)
    /// รันเองอัตโนมัติครั้งแรกหลัง import (ถ้าซีนไม่มีงานค้างที่ยังไม่ save)
    [InitializeOnLoad]
    public static class NewModelSwap
    {
        const string Root = "Assets/NewModels";
        const string PrefabDir = "Assets/Prefabs";
        const string EnvPrefabDir = "Assets/Prefabs/Environment";
        const string MarkerFile = "Assets/NewModels/.swap_done"; // ขึ้นต้นด้วยจุด = Unity ไม่ import
        const string MainScene = "Assets/Scenes/SampleScene.unity";

        static NewModelSwap() { EditorApplication.delayCall += AutoRun; }

        static void AutoRun()
        {
            if (File.Exists(MarkerFile)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += AutoRun; return; }
            if (!File.Exists($"{Root}/Characters/Soldier.fbx")) return;
            if (EditorSceneManager.GetActiveScene().isDirty)
            {
                Debug.LogWarning("[NewModels] ซีนมีงานที่ยังไม่ save -> save ก่อน แล้วกด Tools > Castle Defense > Apply New Models");
                return;
            }
            Run();
        }

        [MenuItem("Tools/Castle Defense/Apply New Models")]
        public static void Run()
        {
            AssetDatabase.Refresh();
            ConfigureImporters();
            MakeMaterialsDoubleSided();
            var grass = MakeGroundMaterial("Ground_Grass", $"{Root}/Textures/Grass_Albedo.png");
            var gravel = MakeGroundMaterial("Ground_Gravel", $"{Root}/Textures/Gravel_Albedo.png");
            RemapMaterial($"{Root}/Environment/Ground.fbx", "Ground_Grass", grass);
            RemapMaterial($"{Root}/Environment/Ground.fbx", "Ground_Gravel", gravel);

            // ---------- ตัวละคร ----------
            SwapModel($"{PrefabDir}/Soldier.prefab", $"{Root}/Characters/Soldier.fbx");
            var sSoldier = CopyAndSwap($"{PrefabDir}/Soldier.prefab", $"{PrefabDir}/SSoldier.prefab", $"{Root}/Characters/SSoldier.fbx");
            var bomber = CopyAndSwap($"{PrefabDir}/Soldier.prefab", $"{PrefabDir}/Bomber.prefab", $"{Root}/Characters/Bomber.fbx");
            var archer = MakeArcherPrefab($"{PrefabDir}/Archer.prefab", $"{Root}/Characters/Archer.fbx");

            SwapModel($"{PrefabDir}/Zombie.prefab", $"{Root}/Enemies/NormalZom.fbx");
            var bomberZom = CopyAndSwap($"{PrefabDir}/Zombie.prefab", $"{PrefabDir}/BomberZombie.prefab", $"{Root}/Enemies/BomberZom.fbx");
            CopyAndSwap($"{PrefabDir}/Zombie.prefab", $"{PrefabDir}/BossZombie.prefab", $"{Root}/Enemies/BossZom.fbx"); // เก็บไว้ใช้ทีหลัง ยังไม่ผูกกับเกม

            // ---------- prefab ฉาก ----------
            if (!AssetDatabase.IsValidFolder(EnvPrefabDir)) AssetDatabase.CreateFolder(PrefabDir, "Environment");
            var palace = ModelPrefab("Palace");
            var trees = ModelPrefab("Trees");
            var rocks = ModelPrefab("Rocks");
            var ground = ModelPrefab("Ground");
            foreach (var single in new[] { "Tree", "Rock1", "Rock2", "Rock3" }) ModelPrefab(single);

            // ---------- ซีน ----------
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != MainScene)
            {
                if (scene.isDirty) { Debug.LogWarning("[NewModels] prefab เสร็จแล้ว แต่ซีนปัจจุบันยังไม่ save -> save แล้วกดเมนูอีกครั้ง"); return; }
                scene = EditorSceneManager.OpenScene(MainScene);
            }

            foreach (var sm in Object.FindObjectsByType<SoldierManager>())
            {
                Undo.RecordObject(sm, "Assign new unit prefabs");
                sm.soldierPrefab = Load<Soldier>($"{PrefabDir}/Soldier.prefab");
                sm.elitePrefab = sSoldier != null ? sSoldier.GetComponent<Soldier>() : null;
                sm.bomberPrefab = bomber != null ? bomber.GetComponent<Soldier>() : null;
                EditorUtility.SetDirty(sm);
            }
            // ArcherPlacer ปกติถูกเพิ่มตอนเล่น (GameUI) -> ใส่ไว้ในซีนก่อน จะได้ผูก prefab ได้
            foreach (var ui in Object.FindObjectsByType<GameUI>())
                if (ui.GetComponent<ArcherPlacer>() == null) Undo.AddComponent<ArcherPlacer>(ui.gameObject);
            foreach (var ap in Object.FindObjectsByType<ArcherPlacer>())
            {
                Undo.RecordObject(ap, "Assign archer prefab");
                ap.archerPrefab = archer != null ? archer.GetComponent<Archer>() : null;
                EditorUtility.SetDirty(ap);
            }
            foreach (var wm in Object.FindObjectsByType<WaveManager>())
            {
                Undo.RecordObject(wm, "Assign zombie prefabs");
                wm.zombiePrefab = Load<Zombie>($"{PrefabDir}/Zombie.prefab");
                wm.bomberZombiePrefab = bomberZom != null ? bomberZom.GetComponent<Zombie>() : null;
                EditorUtility.SetDirty(wm);
            }

            PlaceEnvironment(palace, trees, rocks, ground);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(MarkerFile, System.DateTime.Now.ToString("s"));
            Debug.Log("[NewModels] ใส่โมเดลใหม่เรียบร้อย: Soldier, S Soldier, Bomber, Archer, Zombie, Bomber Zombie + Palace/Trees/Rocks/Ground");
        }

        // ---------------------------------------------------------------
        static void ConfigureImporters()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
                bool changed = mi.animationType != ModelImporterAnimationType.None || mi.importAnimation || mi.importCameras || mi.importLights;
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.importCameras = false;
                mi.importLights = false;
                if (changed) mi.SaveAndReimport();
            }
        }

        /// face ที่ normal กลับด้านจะไม่หาย: ดึง material ออกจาก FBX เป็นไฟล์ .mat แล้วตั้ง Render Face = Both
        [MenuItem("Tools/Castle Defense/Make New Models Double-Sided")]
        public static void MakeMaterialsDoubleSided()
        {
            string dir = $"{Root}/Materials";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Root, "Materials");
            var lit = Shader.Find("Universal Render Pipeline/Lit");

            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
            {
                string fbx = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(fbx) is ModelImporter mi)) continue;
                var remaps = mi.GetExternalObjectMap();
                bool changed = false;
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(fbx))
                {
                    if (!(sub is Material embedded)) continue;
                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name);
                    if (remaps.ContainsKey(id)) continue; // ใช้ .mat อยู่แล้ว (เช่นพื้นหญ้า/กรวด)
                    string safe = string.Join("_", embedded.name.Split(Path.GetInvalidFileNameChars()));
                    string path = $"{dir}/{safe}.mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null)
                    {
                        mat = new Material(embedded);
                        if (lit != null && mat.shader != lit)
                        {
                            Color c = embedded.HasProperty("_BaseColor") ? embedded.GetColor("_BaseColor") : embedded.color;
                            Texture t = embedded.HasProperty("_BaseMap") ? embedded.GetTexture("_BaseMap") : embedded.mainTexture;
                            mat.shader = lit;
                            mat.SetColor("_BaseColor", c);
                            if (t != null) mat.SetTexture("_BaseMap", t);
                        }
                        AssetDatabase.CreateAsset(mat, path);
                    }
                    mi.AddRemap(id, mat);
                    changed = true;
                }
                if (changed) mi.SaveAndReimport();
            }

            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { dir }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null) continue;
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);          // 0 = Both (Off), 2 = Front
                if (mat.HasProperty("_CullMode")) mat.SetFloat("_CullMode", 0f);
                mat.doubleSidedGI = true;
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[NewModels] ตั้ง material ของโมเดลใหม่เป็น Render Face = Both แล้ว");
        }

        static Material MakeGroundMaterial(string name, string texPath)
        {
            string dir = $"{Root}/Materials";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Root, "Materials");
            string path = $"{dir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            mat.color = Color.white;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void RemapMaterial(string fbxPath, string materialName, Material mat)
        {
            if (mat == null || !(AssetImporter.GetAtPath(fbxPath) is ModelImporter mi)) return;
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), materialName), mat);
            mi.SaveAndReimport();
        }

        static T Load<T>(string path) where T : Component
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return go != null ? go.GetComponent<T>() : null;
        }

        /// เปลี่ยนโมเดลใน prefab (ลบลูกชื่อ Model เดิม ใส่ FBX ใหม่ ตั้งเท้าไว้ที่ 0)
        static GameObject SwapModel(string prefabPath, string fbxPath)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) { Debug.LogError($"[NewModels] ไม่เจอ {fbxPath}"); return null; }
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            var old = root.transform.Find("Model");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            AddModel(root, model);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            return saved;
        }

        static GameObject CopyAndSwap(string fromPrefab, string toPrefab, string fbxPath)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(toPrefab) == null && !AssetDatabase.CopyAsset(fromPrefab, toPrefab))
            {
                Debug.LogError($"[NewModels] copy {fromPrefab} -> {toPrefab} ไม่สำเร็จ");
                return null;
            }
            return SwapModel(toPrefab, fbxPath);
        }

        static GameObject MakeArcherPrefab(string prefabPath, string fbxPath)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) return SwapModel(prefabPath, fbxPath);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) { Debug.LogError($"[NewModels] ไม่เจอ {fbxPath}"); return null; }
            var root = new GameObject("Archer");
            root.AddComponent<Archer>();
            AddModel(root, model);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        static void AddModel(GameObject root, GameObject model)
        {
            var vis = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            vis.name = "Model";
            vis.transform.localPosition = Vector3.zero;
            vis.transform.SetAsFirstSibling();
            if (TryGetBounds(vis, out Bounds b))
            {
                Vector3 rootPos = root.transform.position;
                vis.transform.position += new Vector3(rootPos.x - b.center.x, rootPos.y - b.min.y, rootPos.z - b.center.z);
            }
        }

        static GameObject ModelPrefab(string name)
        {
            string fbx = $"{Root}/Environment/{name}.fbx";
            string path = $"{EnvPrefabDir}/{name}.prefab";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (model == null) { Debug.LogError($"[NewModels] ไม่เจอ {fbx}"); return null; }
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.name = name;
            var saved = PrefabUtility.SaveAsPrefabAsset(inst, path);
            Object.DestroyImmediate(inst);
            return saved;
        }

        /// วางฉากใหม่ให้ตัววัง (mesh "Cube" ใน Palace) ทับตำแหน่ง Kingdom เดิมพอดี -> PathNode / ประตู / จุดวางธนู ยังตรง
        static void PlaceEnvironment(params GameObject[] prefabs)
        {
            var oldRoot = GameObject.Find("Environment_New");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);
            var env = new GameObject("Environment_New");
            Undo.RegisterCreatedObjectUndo(env, "Place new environment");

            GameObject palaceInst = null;
            foreach (var p in prefabs)
            {
                if (p == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(p, env.transform);
                inst.transform.localPosition = Vector3.zero;
                if (p.name == "Palace") palaceInst = inst;
            }

            var map = MapLayout.FindMap();
            if (map == null || palaceInst == null)
            {
                Debug.LogWarning("[NewModels] ไม่เจอ Kingdom เดิมในซีน -> วางฉากใหม่ไว้ที่ 0,0,0 (ขยับ Environment_New เองได้)");
                return;
            }
            var mainPart = palaceInst.transform.Find("Cube");
            var oldR = map.GetComponent<Renderer>();
            if (mainPart == null || oldR == null ||
                !TryGetBounds(map.gameObject, out Bounds ob) || !TryGetBounds(mainPart.gameObject, out Bounds nb))
            { Debug.LogWarning("[NewModels] หา mesh หลักของวังไม่เจอ -> ยังไม่ได้จัดตำแหน่ง"); return; }

            env.transform.position += new Vector3(ob.center.x - nb.center.x, ob.min.y - nb.min.y, ob.center.z - nb.center.z);
            if (Mathf.Abs(ob.size.x - nb.size.x) > ob.size.x * 0.05f || Mathf.Abs(ob.size.z - nb.size.z) > ob.size.z * 0.05f)
                Debug.LogWarning($"[NewModels] ขนาดวังใหม่ {nb.size} ไม่ตรงกับเดิม {ob.size} -> เช็คการหมุน/ขนาดของ Environment_New");

            // ซ่อนแค่ภาพของ Kingdom เดิม (GameObject ยังอยู่ เพราะเครื่องมือ Fit PathNodes ใช้วัดตำแหน่ง)
            Undo.RecordObject(oldR, "Hide old Kingdom");
            oldR.enabled = false;
            Debug.Log($"[NewModels] วางฉากใหม่ที่ {env.transform.position} (ซ่อน Kingdom เดิมแล้ว)");
        }

        static bool TryGetBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            bool has = false;
            foreach (var r in go.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = r.sharedMesh;
                if (mesh == null) continue;
                Bounds lb = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 w = r.transform.TransformPoint(c);
                    if (!has) { bounds = new Bounds(w, Vector3.zero); has = true; }
                    else bounds.Encapsulate(w);
                }
            }
            return has;
        }
    }
}
