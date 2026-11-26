using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CastleDefense.EditorTools
{
    /// เมนู Tools > Castle Defense > Level 5 > Build Level5 Scene
    /// สร้างซีนด่าน 5 (Assets/Scenes/Level5.unity) จากสำเนาของ SampleScene โดยไม่แตะ SampleScene:
    /// - ปิดแมพเดิม (Environment_New / Kingdom / ประตูเดิม) แล้ววางแมพขยายจาก Blender (Assets/NewModels/Level5/Level5_Map.fbx)
    /// - ย้าย PathNode / กระดิ่ง / ปราสาท ไปตามจุด Node_* ที่ export มาจาก Blender (ชื่อเดิม เส้นทางเดิม)
    /// - ประตู 8 บานจากโมเดล (Door_*) / ช่องบาร์แลก 4 ช่อง (Pad_*) / บัลลังก์ + ราชายืนที่ KingSpot
    /// กดสร้างใหม่ได้เรื่อยๆ (ของที่ปรับด้วยมือในซีน Level5 จะถูกทับ)
    public static class Level5Builder
    {
        const string SourceScene = "Assets/Scenes/SampleScene.unity";
        const string TargetScene = "Assets/Scenes/Level5.unity";
        const string Dir = "Assets/NewModels/Level5/";
        const string MapPath = Dir + "Level5_Map.fbx";
        const string BarrackPath = Dir + "Level5_Barrack.fbx";
        const string BarrackArrowPath = Dir + "Level5_Barrack_Arrow.fbx";
        const string BarrackFrostPath = Dir + "Level5_Barrack_Frost.fbx";
        const string BarrackBombPath = Dir + "Level5_Barrack_Bomb.fbx";
        const string WoodTexPath = Dir + "Wood.png";
        const string WoodMatPath = Dir + "Barrack_Wood.mat";
        const string KingPath = "Assets/Prefabs/King.prefab";

        static readonly Dictionary<string, string> DoorNames = new Dictionary<string, string>
        {
            { "Door_CastleLeft", "Castle Left Gate" }, { "Door_CastleRight", "Castle Right Gate" }, { "Door_CastleMid", "Castle Gate" },
            { "Door_TopMid", "Top Gate" }, { "Door_TopLeft", "Top-Left Gate" }, { "Door_TopRight", "Top-Right Gate" },
            { "Door_SideLeft", "Left Gate" }, { "Door_SideRight", "Right Gate" },
        };

        [MenuItem("Tools/Castle Defense/Level 5/Build Level5 Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog("Castle Defense", "หยุด Play ก่อน แล้วกดใหม่", "OK"); return; }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(MapPath) == null) { EditorUtility.DisplayDialog("Castle Defense", "ไม่เจอ " + MapPath, "OK"); return; }
            var open = SceneManager.GetSceneByPath(TargetScene);
            if (open.IsValid() && open.isLoaded) { EditorUtility.DisplayDialog("Castle Defense", "ซีน Level5 เปิดอยู่ เปิดซีนอื่นก่อน (เช่น SampleScene) แล้วกดใหม่", "OK"); return; }
            // ใช้ SampleScene ตามที่เซฟไว้ในไฟล์ (ของที่ยังไม่เซฟใน SampleScene จะไม่ติดมา)

            bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(TargetScene) != null;
            if (exists) AssetDatabase.DeleteAsset(TargetScene);
            if (!AssetDatabase.CopyAsset(SourceScene, TargetScene)) { EditorUtility.DisplayDialog("Castle Defense", "คัดลอกซีนไม่สำเร็จ", "OK"); return; }

            var wood = WoodMaterial();
            bool ok = false;
            string summary = "";
            var scene = EditorSceneManager.OpenScene(TargetScene, OpenSceneMode.Additive);
            try
            {
                summary = Populate(scene, wood);
                EditorSceneManager.MarkSceneDirty(scene);
                ok = EditorSceneManager.SaveScene(scene);
            }
            catch (System.Exception e) { Debug.LogError("[Level5Builder] สร้างไม่สำเร็จ: " + e); }
            finally { EditorSceneManager.CloseScene(scene, true); }

            if (!ok)
            {
                AssetDatabase.DeleteAsset(TargetScene);
                EditorUtility.DisplayDialog("Castle Defense", "สร้างซีน Level5 ไม่สำเร็จ ดู Console", "OK");
                return;
            }
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[Level5Builder] สร้าง " + TargetScene + " แล้ว\n" + summary);
            EditorUtility.DisplayDialog("Castle Defense", "สร้างซีน Level5 แล้ว\n" + summary + "\n\nเล่นได้จากหน้าเลือกด่าน (LEVEL 5) หรือเปิด Assets/Scenes/Level5 แล้วกด Play", "OK");
        }

        static Material WoodMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(WoodMatPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(WoodTexPath);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                var sample = AssetDatabase.LoadAssetAtPath<Material>("Assets/NewModels/Materials/Material.001.mat");
                if (sample != null) sh = sample.shader;
                if (sh == null) sh = Shader.Find("Standard");
                m = new Material(sh) { name = "Barrack_Wood" };
                AssetDatabase.CreateAsset(m, WoodMatPath);
            }
            if (tex != null) { m.mainTexture = tex; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); }
            m.color = Color.white;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static string Populate(Scene scene, Material wood)
        {
            GameObject cd = null, env = null, doorRoot = null;
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r.name == "CastleDefense") cd = r;
                else if (r.name == "Environment_New") env = r;
                else if (r.name == "Door") doorRoot = r;
            }
            if (cd == null) throw new System.Exception("ไม่เจอ CastleDefense ในซีน");
            var wm = cd.GetComponentInChildren<WaveManager>(true);
            var sm = cd.GetComponentInChildren<SoldierManager>(true);
            var castle = cd.GetComponentInChildren<Castle>(true);
            if (wm == null || sm == null || castle == null) throw new System.Exception("ซีนต้นฉบับไม่ครบ (WaveManager / SoldierManager / Castle)");

            // ขนาดแมพเดิม (ใช้ปรับกล้อง)
            Bounds oldB = RendererBounds(env != null ? env : null);

            // ---------- เอาแมพเดิมออก ----------
            var kill = new List<GameObject>();
            foreach (var r in scene.GetRootGameObjects())
                foreach (var mf in r.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !AssetDatabase.GetAssetPath(mf.sharedMesh).EndsWith(MapLayout.MapAssetName)) continue;
                    var pr = PrefabUtility.GetOutermostPrefabInstanceRoot(mf.gameObject);
                    var target = pr != null ? pr : mf.gameObject;
                    if (!kill.Contains(target)) kill.Add(target);
                }
            if (doorRoot != null) kill.Add(doorRoot);
            foreach (var go in kill) Remove(go);
            foreach (var r in scene.GetRootGameObjects())
                foreach (var d in r.GetComponentsInChildren<Door>(true)) Remove(d.gameObject);
            if (env != null) env.SetActive(false);

            // ---------- แมพใหม่ ----------
            var mapAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
            var map = (GameObject)PrefabUtility.InstantiatePrefab(mapAsset, scene);
            PrefabUtility.UnpackPrefabInstance(map, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            map.name = "Level5_Map";
            if (env != null) { map.transform.SetPositionAndRotation(env.transform.position, env.transform.rotation); map.transform.localScale = env.transform.lossyScale; }
            else map.transform.position = new Vector3(0f, -2.014551f, 0f);

            var marks = new Dictionary<string, Transform>();
            foreach (var t in map.GetComponentsInChildren<Transform>(true)) if (t != map.transform && !marks.ContainsKey(t.name)) marks[t.name] = t;

            // ---------- PathNode (ชื่อเดิม เส้นทาง/WaveManager/SoldierManager ใช้ต่อได้เลย) ----------
            int moved = 0;
            var nodes = new Dictionary<string, PathNode>();
            foreach (var n in cd.GetComponentsInChildren<PathNode>(true)) nodes[n.name] = n;
            foreach (var kv in marks)
            {
                if (!kv.Key.StartsWith("Node_")) continue;
                string nodeName = kv.Key.Substring(5);
                if (!nodes.TryGetValue(nodeName, out var node)) { Debug.LogWarning("[Level5Builder] ไม่เจอ PathNode " + nodeName); continue; }
                node.transform.position = kv.Value.position;
                moved++;
            }
            if (nodes.TryGetValue("Castle", out var castleNode)) castle.transform.position = castleNode.Position;

            // กระดิ่ง: ประตูซ้าย/ขวาของปราสาท + 2 อันข้างประตูกลาง
            foreach (var bell in cd.GetComponentsInChildren<Bell>(true))
            {
                Vector3? p = null;
                if (bell.displayName == "Left Gate" && nodes.ContainsKey("CastleGate_Left")) p = nodes["CastleGate_Left"].Position;
                else if (bell.displayName == "Right Gate" && nodes.ContainsKey("CastleGate_Right")) p = nodes["CastleGate_Right"].Position;
                else if (nodes.ContainsKey("CastleGate_Mid") && nodes.ContainsKey("CastleGate_Left") && nodes.ContainsKey("CastleGate_Right"))
                {
                    Vector3 mid = nodes["CastleGate_Mid"].Position;
                    if (bell.displayName == "Mid Left") p = mid + (nodes["CastleGate_Left"].Position - mid).normalized * 3f;
                    else if (bell.displayName == "Mid Right") p = mid + (nodes["CastleGate_Right"].Position - mid).normalized * 3f;
                }
                if (p.HasValue) bell.transform.position = p.Value;
            }

            // ---------- ความกว้างทางเดินจริงของแมพใหม่ (วัดจากกำแพงใน Blender) ----------
            // ทางกลางกว้างราว 11.5 / ทางล่าง 8 / ทางข้าง 7.4 / ทางบน 7 -> ครึ่งความกว้าง (เผื่อตัวซอมบี้ไม่ชนกำแพง)
            var laneHalf = new Dictionary<string, float>
            {
                { "Spawn_Mid", 3.3f }, { "Junction_Mid", 5.3f }, { "CastleGate_Mid", 5.3f },
                { "Spawn_Left", 3f }, { "Spawn_Right", 3f }, { "Junction_Left", 3.4f }, { "Junction_Right", 3.4f },
                { "Corner_FarLeft", 3.2f }, { "Corner_FarRight", 3.2f }, { "Corner_NearLeft", 3.4f }, { "Corner_NearRight", 3.4f },
                { "CastleGate_Left", 3.7f }, { "CastleGate_Right", 3.7f },
            };
            foreach (var kv in nodes) kv.Value.laneHalfWidth = laneHalf.TryGetValue(kv.Key, out float lh) ? lh : 0f;

            // ---------- แนวกำแพงที่วางนักธนู (กำแพงในของแมพใหม่ ไม่เท่ากันทุกด้าน) ----------
            var ap = cd.GetComponentInChildren<ArcherPlacer>(true);
            if (ap != null)
            {
                ap.insetNear = 5.15f;  // ทางล่าง -> กำแพงล่างของลาน
                ap.insetFar = 4.4f;    // ทางบน -> กำแพงบนของลาน
                ap.insetSide = 4.7f;   // ทางข้าง -> กำแพงข้างของลาน
                ap.insetMid = 7f;      // ทางกลาง -> กำแพงข้างทางกลาง
                ap.wallHeight = 5.3f;  // สันกำแพงสูงจากพื้นทาง
                ap.laneHalfOverride = 3.6f;
                EditorUtility.SetDirty(ap);
            }

            // ---------- ประตู ----------
            int doors = 0;
            foreach (var kv in marks)
            {
                if (!DoorNames.TryGetValue(kv.Key, out string nice)) continue;
                var go = kv.Value.gameObject;
                var h = go.GetComponent<Health>(); if (h == null) h = go.AddComponent<Health>();
                h.maxHP = 200f;
                var d = go.GetComponent<Door>(); if (d == null) d = go.AddComponent<Door>();
                d.displayName = nice;
                doors++;
            }

            // ---------- ช่องบาร์แลก ----------
            var barrack = AssetDatabase.LoadAssetAtPath<GameObject>(BarrackPath);
            int pads = 0;
            foreach (var kv in marks)
            {
                if (!kv.Key.StartsWith("Pad_")) continue;
                var go = kv.Value.gameObject;
                var s = go.GetComponent<BarrackSpot>(); if (s == null) s = go.AddComponent<BarrackSpot>();
                s.displayName = "Barrack " + kv.Key.Substring(4);
                s.barrackPrefab = barrack;
                s.arrowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BarrackArrowPath);
                s.frostPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BarrackFrostPath);
                s.bombPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BarrackBombPath);
                s.modelScale = 1.25f;
                s.woodMaterial = wood;
                if (go.GetComponent<Pickable>() == null) go.AddComponent<Pickable>().outlineWidth = 0.15f;
                pads++;
            }

            // ---------- ราชายืนที่บัลลังก์ ----------
            string kingNote = "ไม่เจอ King.prefab";
            var kingAsset = AssetDatabase.LoadAssetAtPath<GameObject>(KingPath);
            if (kingAsset != null && marks.TryGetValue("KingSpot", out var spot))
            {
                var king = (GameObject)PrefabUtility.InstantiatePrefab(kingAsset, scene);
                PrefabUtility.UnpackPrefabInstance(king, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                king.name = "King_OnThrone";
                // เป็นแค่ฉากประดับ ไม่ใช่ทหาร: ลบสคริปต์ทั้งหมดยกเว้นท่าทาง (ลบ Health ทีหลัง เพราะสคริปต์อื่นต้องใช้)
                foreach (var mb in king.GetComponentsInChildren<MonoBehaviour>(true))
                    if (!(mb is UnitAnimator) && !(mb is Health)) Object.DestroyImmediate(mb);
                foreach (var h in king.GetComponentsInChildren<Health>(true)) Object.DestroyImmediate(h);
                foreach (var c in king.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                king.transform.position = spot.position;
                Vector3 look = nodes.ContainsKey("CastleGate_Mid") ? nodes["CastleGate_Mid"].Position - spot.position : Vector3.forward;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) king.transform.rotation = Quaternion.LookRotation(look.normalized);
                king.transform.localScale = Vector3.one * sm.unitScale * 1.15f;
                king.transform.SetParent(map.transform, true);
                kingNote = "ราชายืนที่บัลลังก์";
            }

            // ตัวช่วยตำแหน่งจาก Blender ไม่ต้องใช้แล้ว
            foreach (var kv in marks)
                if (kv.Key.StartsWith("Node_") || kv.Key.StartsWith("Ref_") || kv.Key == "KingSpot")
                    if (kv.Value != null) Object.DestroyImmediate(kv.Value.gameObject);

            // ---------- Manager ----------
            wm.level5Waves = WaveManager.DefaultLevel5();
            var tag = cd.GetComponent<LevelSceneTag>(); if (tag == null) tag = cd.AddComponent<LevelSceneTag>();
            tag.mode = GameMode.Level5;

            // ---------- กล้อง: แมพใหญ่ขึ้นเท่าไหร่ ถอยกล้องตามสัดส่วน ----------
            Bounds newB = RendererBounds(map);
            if (oldB.size.sqrMagnitude > 0.01f && newB.size.sqrMagnitude > 0.01f)
            {
                float k = Mathf.Max(newB.size.x / oldB.size.x, newB.size.z / oldB.size.z);
                foreach (var r in scene.GetRootGameObjects())
                {
                    var cam = r.GetComponentInChildren<Camera>(true);
                    if (cam == null) continue;
                    Vector3 rel = cam.transform.position - oldB.center;
                    cam.transform.position = newB.center + rel * Mathf.Max(1f, k);
                    EditorUtility.SetDirty(cam.transform);
                    break;
                }
            }

            EditorUtility.SetDirty(wm);
            EditorUtility.SetDirty(sm);
            return $"- PathNode ย้ายตามแมพใหม่ {moved} จุด\n- ประตู {doors} บาน\n- ช่องบาร์แลก {pads} ช่อง\n- {kingNote}";
        }

        static Bounds RendererBounds(GameObject root)
        {
            var b = new Bounds();
            if (root == null) return b;
            bool has = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is LineRenderer || r is ParticleSystemRenderer) continue;
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        static void Remove(GameObject go)
        {
            if (go == null) return;
            var pr = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
            if (pr != null && pr != go) { go.SetActive(false); return; }
            Object.DestroyImmediate(go);
        }

        static void AddToBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in list) if (s.path == TargetScene) return;
            list.Add(new EditorBuildSettingsScene(TargetScene, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
