using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CastleDefense.EditorTools
{
    /// เมนู Tools > Castle Defense > Level 4 > Build Level4 Scene (blockout)
    /// สร้างซีนด่าน 4 (Assets/Scenes/Level4.unity) จากสำเนาของ SampleScene โดยไม่แตะ SampleScene:
    /// - เอาแมพ Kingdom / ประตู / PathNode / กระดิ่งเดิมออก
    /// - วางแมพกล่องหยาบๆ ตามภาพสเก็ตช์: ทางเดิน (เขียว), ทางซอมบี้เกิด 4 ทาง (ม่วง), ประตู 8 บาน (แดง),
    ///   ปราสาท (แดง), บ้านติดเชื้อ 2 หลัง (แดงเข้ม), ช่องสร้างตึก 2 ช่อง (ฟ้า)
    /// - ต่อ PathNode / WaveManager / SoldierManager ให้ใหม่ แล้วเพิ่มซีนเข้า Build Settings
    /// ตำแหน่งทั้งหมดมาจากพิกัดในภาพสเก็ตช์ (px) -> แก้ตัวเลขในตารางด้านล่างแล้วกดสร้างใหม่ได้
    /// หรือเปิดซีน Level4 แล้วลากของในซีนเองได้เลย (กดสร้างใหม่ = ทับของที่ลากไว้)
    public static class Level4Builder
    {
        const string SourceScene = "Assets/Scenes/SampleScene.unity";
        const string TargetScene = "Assets/Scenes/Level4.unity";

        // ภาพสเก็ตช์ 1 px = S หน่วยในฉาก / CenterPx = px ที่ตรงกับ x = 0 / CastlePy = py ของปราสาท
        const float S = 0.1f, CenterPx = 935f, CastlePy = 632f;
        const float LaneWidth = 8f; // ทางเดินกว้างเท่าแมพเดิม (LaneMap ครึ่งความกว้าง = 4)
        const float CameraHeight = 90f, CameraPy = 510f;

        // ---------- จุดบนทางเดิน (ชื่อ, px, py) ----------
        static readonly (string name, float x, float y)[] NodeDefs =
        {
            ("Castle",            1080f, 632f),
            ("CastleGate_Left",    920f, 638f),
            ("CastleGate_TopLeft", 1000f, 577f),
            ("CastleGate_TopRight",1160f, 577f),
            ("CastleGate_Right",  1245f, 606f),
            // ฝั่งซ้าย
            ("L_TopLeft",          330f, 140f),
            ("L_SpawnTopJoin",     478f, 147f),
            ("L_TopRight",         680f, 160f),
            ("L_InnerCorner",      700f, 450f),
            ("C_TopLeftTurn",     1000f, 450f),
            ("L_LowLeft",          330f, 330f),
            ("L_SpawnBotJoin",     420f, 330f),
            ("L_HouseExit",        510f, 330f),
            ("L_LowRight",         557f, 330f),
            ("L_BottomCorner",     560f, 640f),
            // ฝั่งขวา
            ("R_TopLeft",          855f, 130f),
            ("R_SpawnTopJoin",    1092f, 138f),
            ("R_TopRight",        1535f, 150f),
            ("R_SpawnRightJoin",  1527f, 420f),
            ("R_BottomRight",     1515f, 602f),
            ("R_HouseExit",        850f, 240f),
            ("R_LowLeft",          845f, 348f),
            ("R_LowRight",        1255f, 355f),
            ("R_InnerCorner",     1252f, 440f),
            ("C_TopRightTurn",    1160f, 440f),
            // จุดเกิดซอมบี้ (ปลายทางสีม่วง)
            ("Spawn_TopMid",      1092f,  45f),
            ("Spawn_TopLeft",      478f,  45f),
            ("Spawn_Right",       1690f, 420f),
            ("Spawn_BottomLeft",   420f, 760f),
        };

        // ---------- เส้นเชื่อม (ทางเดิน) ----------
        static readonly string[][] Chains =
        {
            // วงซ้าย: ประตูบนซ้ายของปราสาท -> วนบน -> ลงล่าง -> ประตูซ้ายของปราสาท
            new[] { "Castle", "CastleGate_TopLeft", "C_TopLeftTurn", "L_InnerCorner", "L_TopRight", "L_SpawnTopJoin", "L_TopLeft",
                    "L_LowLeft", "L_SpawnBotJoin", "L_HouseExit", "L_LowRight", "L_BottomCorner", "CastleGate_Left", "Castle" },
            // วงขวา: ประตูบนขวาของปราสาท -> ทางใน -> วนบน -> ลงขวา -> ประตูขวาของปราสาท
            new[] { "Castle", "CastleGate_TopRight", "C_TopRightTurn", "R_InnerCorner", "R_LowRight", "R_LowLeft", "R_HouseExit", "R_TopLeft",
                    "R_SpawnTopJoin", "R_TopRight", "R_SpawnRightJoin", "R_BottomRight", "CastleGate_Right", "Castle" },
            // ทางซอมบี้เกิด
            new[] { "Spawn_TopLeft", "L_SpawnTopJoin" },
            new[] { "Spawn_BottomLeft", "L_SpawnBotJoin" },
            new[] { "Spawn_TopMid", "R_SpawnTopJoin" },
            new[] { "Spawn_Right", "R_SpawnRightJoin" },
        };

        // ---------- ประตู (ชื่อ, px, py, ทางเดินช่วงที่ประตูขวาง: จาก -> ไป) ----------
        static readonly (string name, float x, float y, string from, string to)[] DoorDefs =
        {
            ("Left Inner Door",   752f, 452f, "L_InnerCorner", "C_TopLeftTurn"),
            ("Left Outer Door",   620f, 640f, "L_BottomCorner", "CastleGate_Left"),
            ("Right Inner Door", 1213f, 440f, "R_InnerCorner", "C_TopRightTurn"),
            ("Right Outer Door", 1475f, 604f, "R_BottomRight", "CastleGate_Right"),
            ("Castle Left Gate",       920f, 638f, "L_BottomCorner", "CastleGate_Left"),
            ("Castle Top-Left Gate",  1000f, 577f, "C_TopLeftTurn", "CastleGate_TopLeft"),
            ("Castle Top-Right Gate", 1160f, 577f, "C_TopRightTurn", "CastleGate_TopRight"),
            ("Castle Right Gate",     1245f, 606f, "R_BottomRight", "CastleGate_Right"),
        };

        static readonly Color LaneColor = new Color(0.36f, 0.62f, 0.36f);
        static readonly Color SpawnColor = new Color(0.55f, 0.3f, 0.7f);
        static readonly Color DoorColor = new Color(0.85f, 0.15f, 0.15f);
        static readonly Color CastleColor = new Color(0.7f, 0.2f, 0.2f);
        static readonly Color HouseColor = new Color(0.45f, 0.08f, 0.1f);
        static readonly Color SlotColor = new Color(0.2f, 0.55f, 0.95f);
        static readonly Color GroundColor = new Color(0.2f, 0.24f, 0.18f);

        static float castleZ, groundY;
        static Material baseMaterial;
        static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

        [MenuItem("Tools/Castle Defense/Level 4/Build Level4 Scene (blockout)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Castle Defense", "หยุด Play ก่อน แล้วกดใหม่", "OK");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScene) == null)
            {
                EditorUtility.DisplayDialog("Castle Defense", "ไม่เจอ " + SourceScene, "OK");
                return;
            }
            var open = SceneManager.GetSceneByPath(TargetScene);
            if (open.IsValid() && open.isLoaded)
            {
                EditorUtility.DisplayDialog("Castle Defense", "ซีน Level4 เปิดอยู่ เปิดซีนอื่นก่อน (เช่น SampleScene) แล้วกดใหม่", "OK");
                return;
            }
            bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(TargetScene) != null;
            if (exists && !EditorUtility.DisplayDialog("Castle Defense",
                    "มีซีน Level4 อยู่แล้ว สร้างทับไหม?\n(ของที่ปรับด้วยมือในซีน Level4 จะหายหมด)", "สร้างทับ", "ยกเลิก"))
                return;

            if (exists) AssetDatabase.DeleteAsset(TargetScene);
            if (!AssetDatabase.CopyAsset(SourceScene, TargetScene))
            {
                EditorUtility.DisplayDialog("Castle Defense", "คัดลอกซีนไม่สำเร็จ", "OK");
                return;
            }

            materials.Clear();
            baseMaterial = null;
            bool ok = false;
            string summary = "";
            var scene = EditorSceneManager.OpenScene(TargetScene, OpenSceneMode.Additive);
            try
            {
                summary = Populate(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                ok = EditorSceneManager.SaveScene(scene);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Level4Builder] สร้างไม่สำเร็จ: " + e);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            if (!ok)
            {
                AssetDatabase.DeleteAsset(TargetScene);
                EditorUtility.DisplayDialog("Castle Defense", "สร้างซีน Level4 ไม่สำเร็จ ดู Console", "OK");
                return;
            }
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[Level4Builder] สร้าง " + TargetScene + " แล้ว\n" + summary);
            EditorUtility.DisplayDialog("Castle Defense", "สร้างซีน Level4 แล้ว\n" + summary + "\n\nเล่นได้จากหน้าเลือกด่าน (LEVEL 4) หรือเปิด Assets/Scenes/Level4 แล้วกด Play", "OK");
        }

        static string Populate(Scene scene)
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
            var ui = cd.GetComponentInChildren<GameUI>(true);
            if (wm == null || sm == null || castle == null || ui == null) throw new System.Exception("ซีนต้นฉบับไม่ครบ (WaveManager / SoldierManager / Castle / GameUI)");

            Vector3 oldCastle = wm.castleNode != null ? wm.castleNode.transform.position : castle.transform.position;
            groundY = oldCastle.y;
            castleZ = oldCastle.z;

            // ---------- เอาของแมพเดิมออก ----------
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
                foreach (var d in r.GetComponentsInChildren<Door>(true)) Remove(d.gameObject); // ประตูที่หลงเหลือ

            var nodeRoot = cd.transform.Find("PathNodes");
            if (nodeRoot == null) nodeRoot = Child(cd.transform, "PathNodes").transform;
            for (int i = nodeRoot.childCount - 1; i >= 0; i--) Object.DestroyImmediate(nodeRoot.GetChild(i).gameObject);
            var bellRoot = cd.transform.Find("Bells");
            if (bellRoot != null) Object.DestroyImmediate(bellRoot.gameObject);
            ui.bells = new Bell[0];
            ui.bellLabels = new Text[0];
            foreach (Transform c in ui.transform)
                if (c.name.StartsWith("Btn_")) c.gameObject.SetActive(false); // ปุ่มตัวหนังสือแบบเก่าของแมพเดิม

            // ---------- PathNode ----------
            var n = new Dictionary<string, PathNode>();
            foreach (var def in NodeDefs)
            {
                var go = Child(nodeRoot, def.name);
                go.transform.position = W(def.x, def.y);
                n[def.name] = go.AddComponent<PathNode>();
            }
            foreach (var chain in Chains)
                for (int i = 0; i < chain.Length - 1; i++) n[chain[i]].Link(n[chain[i + 1]]);

            // ---------- Manager ----------
            castle.transform.position = n["Castle"].Position;
            wm.castleNode = n["Castle"];
            // ลำดับ: กลาง / ซ้าย / ขวา / extra (ตรงกับ fromMid / fromLeft / fromRight / fromExtra ของ WaveDef)
            wm.lanes = new[] { new ZombieLane("Mid", n["Spawn_TopMid"]), new ZombieLane("Left", n["Spawn_TopLeft"]), new ZombieLane("Right", n["Spawn_Right"]), new ZombieLane("Extra", n["Spawn_BottomLeft"]) };
            wm.level4Waves = WaveManager.DefaultLevel4();
            sm.castleNode = n["Castle"];
            var loopLeft = Nodes(n, Chains[0]);
            var loopRight = Nodes(n, Chains[1]);
            sm.routes = new[]
            {
                new SoldierRoute { name = "Top-Left gate > Left loop",   nodes = loopLeft },
                new SoldierRoute { name = "Left gate > Left loop",       nodes = Reverse(loopLeft) },
                new SoldierRoute { name = "Top-Right gate > Right loop", nodes = loopRight },
                new SoldierRoute { name = "Right gate > Right loop",     nodes = Reverse(loopRight) },
            };
            if (cd.GetComponent<LevelSceneTag>() == null) cd.AddComponent<LevelSceneTag>().mode = GameMode.Level4;

            // ---------- แมพกล่อง ----------
            var block = new GameObject("Level4_Blockout");
            SceneManager.MoveGameObjectToScene(block, scene);
            var bt = block.transform;

            // พื้นรวม
            var groundRoot = Child(bt, "Ground").transform;
            Box(groundRoot, "Base", W(960f, 400f) + Vector3.down * 0.5f, new Vector3(190f, 0.2f, 100f), Quaternion.identity, GroundColor);

            // ทางเดิน
            var laneRoot = Child(bt, "Lanes").transform;
            var seen = new HashSet<string>();
            foreach (var chain in Chains)
                for (int i = 0; i < chain.Length - 1; i++)
                {
                    string a = chain[i], b = chain[i + 1];
                    if (!seen.Add(a + ">" + b) || seen.Contains(b + ">" + a)) continue;
                    bool spawn = a.StartsWith("Spawn_") || b.StartsWith("Spawn_");
                    Slab(laneRoot, (spawn ? "SpawnLane_" : "Lane_") + a + "_" + b, n[a].Position, n[b].Position,
                         spawn ? 0f : LaneWidth, spawn ? -0.03f : 0f, spawn ? SpawnColor : LaneColor);
                }

            // ปราสาท
            Vector3 castlePos = n["Castle"].Position;
            Box(Child(bt, "CastlePad").transform, "Pad", castlePos + Vector3.down * 0.12f, new Vector3(30f, 0.3f, 11f), Quaternion.identity, CastleColor);

            // ประตู
            var doors = Child(bt, "Doors").transform;
            foreach (var def in DoorDefs)
            {
                Vector3 dir = n[def.to].Position - n[def.from].Position; dir.y = 0f;
                Vector3 p = W(def.x, def.y);
                var go = Box(doors, def.name, new Vector3(p.x, groundY + 2f, p.z), new Vector3(LaneWidth, 4f, 1f), Quaternion.LookRotation(dir.normalized), DoorColor, true);
                var h = go.AddComponent<Health>();
                h.maxHP = 200f;
                go.AddComponent<Door>().displayName = def.name;
            }

            // บ้านติดเชื้อ
            var houses = Child(bt, "InfectedHouses").transform;
            MakeHouse(houses, "House Left", W(510f, 240f), n["L_HouseExit"],
                "TOP ROAD", Nodes(n, "L_HouseExit", "L_SpawnBotJoin", "L_LowLeft", "L_TopLeft", "L_SpawnTopJoin", "L_TopRight", "L_InnerCorner", "C_TopLeftTurn", "CastleGate_TopLeft", "Castle"),
                "BOTTOM ROAD", Nodes(n, "L_HouseExit", "L_LowRight", "L_BottomCorner", "CastleGate_Left", "Castle"));
            MakeHouse(houses, "House Right", W(935f, 240f), n["R_HouseExit"],
                "TOP ROAD", Nodes(n, "R_HouseExit", "R_TopLeft", "R_SpawnTopJoin", "R_TopRight", "R_SpawnRightJoin", "R_BottomRight", "CastleGate_Right", "Castle"),
                "INNER ROAD", Nodes(n, "R_HouseExit", "R_LowLeft", "R_LowRight", "R_InnerCorner", "C_TopRightTurn", "CastleGate_TopRight", "Castle"));

            // ช่องสร้างตึก
            var slots = Child(bt, "BuildSlots").transform;
            MakeSlot(slots, "Build Site Left", W(420f, 238f)); // ในภาพสเก็ตช์อยู่ซ้ายสุดนอกทางเดิน แต่ตรงนั้นโดนแถบรายชื่อทหารบัง -> ย้ายมาช่องว่างข้างบ้านซ้าย
            MakeSlot(slots, "Build Site Right", W(1612f, 335f));

            // ---------- ฉากเดิม ----------
            // ฉากของแมพเดิม (กำแพงวัง / พื้นที่มีลายถนนเดิม / ต้นไม้ / หิน) ไม่ตรงกับทางเดินใหม่ -> ปิดไว้ทั้งชุด (เปิดคืนทีละชิ้นได้)
            if (env != null) env.SetActive(false);

            // กล้อง: แมพใหม่กว้างกว่าเดิม -> ยกสูงขึ้นให้เห็นทั้งแมพ
            foreach (var r in scene.GetRootGameObjects())
            {
                var cam = r.GetComponentInChildren<Camera>(true);
                if (cam == null) continue;
                Vector3 c = W(CenterPx, CameraPy);
                cam.transform.position = new Vector3(c.x, groundY + CameraHeight, c.z);
                break;
            }

            EditorUtility.SetDirty(wm);
            EditorUtility.SetDirty(sm);
            EditorUtility.SetDirty(ui);
            return $"- PathNode {n.Count} จุด (จุดเกิดซอมบี้ 4)\n- ประตู {DoorDefs.Length} บาน\n- บ้านติดเชื้อ 2 หลัง / ช่องสร้างตึก 2 ช่อง";
        }

        // ---------- ของในแมพ ----------
        static void MakeHouse(Transform parent, string name, Vector3 pos, PathNode exit, string aName, PathNode[] a, string bName, PathNode[] b)
        {
            var root = Child(parent, name);
            root.transform.position = pos;
            Box(root.transform, "Body", pos + Vector3.up * 2.5f, new Vector3(6f, 5f, 6f), Quaternion.identity, HouseColor);
            var h = root.AddComponent<Health>();
            h.maxHP = 100f;
            h.showHealthBar = false;
            h.flashOnHit = false;
            h.healthBarWidth = 6f;
            h.healthBarHeight = 0.6f;
            var house = root.AddComponent<InfectedHouse>();
            house.displayName = name;
            house.exitNode = exit;
            house.routeAName = aName; house.routeA = a;
            house.routeBName = bName; house.routeB = b;
            root.AddComponent<Pickable>().outlineWidth = 0.15f;
        }

        static void MakeSlot(Transform parent, string name, Vector3 pos)
        {
            var root = Child(parent, name);
            root.transform.position = pos;
            Box(root.transform, "Pad", pos + Vector3.up * 0.25f, new Vector3(4f, 0.5f, 4f), Quaternion.identity, SlotColor);
            root.AddComponent<BuildSlot>().displayName = name;
            root.AddComponent<Pickable>().outlineWidth = 0.15f;
        }

        /// แผ่นพื้นทางเดินจาก a ไป b (extra = ยืดปลายให้คลุมหัวมุม)
        static void Slab(Transform parent, string name, Vector3 a, Vector3 b, float extra, float yShift, Color color)
        {
            Vector3 d = b - a; d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            Vector3 mid = (a + b) * 0.5f;
            Box(parent, name, new Vector3(mid.x, groundY - 0.2f + yShift, mid.z), new Vector3(LaneWidth, 0.4f, d.magnitude + extra),
                Quaternion.LookRotation(d.normalized), color);
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Quaternion rot, Color color, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = size;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = Mat(color, go);
            return go;
        }

        /// วัสดุสีทึบ (ฝังอยู่ในซีน ไม่สร้างไฟล์ .mat)
        static Material Mat(Color c, GameObject sample)
        {
            if (materials.TryGetValue(c, out var m) && m != null) return m;
            if (baseMaterial == null) baseMaterial = sample.GetComponent<Renderer>().sharedMaterial;
            m = new Material(baseMaterial) { name = "L4_" + ColorUtility.ToHtmlStringRGB(c) };
            m.color = c;
            materials[c] = m;
            return m;
        }

        // ---------- helpers ----------
        /// px ในภาพสเก็ตช์ -> ตำแหน่งในฉาก (ขวาของจอ = -x, ล่างของจอ = +z ตามมุมกล้องของเกม)
        static Vector3 W(float px, float py) => new Vector3(-(px - CenterPx) * S, groundY, castleZ + (py - CastlePy) * S);

        static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        static PathNode[] Nodes(Dictionary<string, PathNode> n, params string[] names)
        {
            var arr = new PathNode[names.Length];
            for (int i = 0; i < names.Length; i++) arr[i] = n[names[i]];
            return arr;
        }

        static PathNode[] Reverse(PathNode[] a)
        {
            var l = new List<PathNode>(a);
            l.Reverse();
            return l.ToArray();
        }

        /// ลบ object (ถ้าเป็นลูกข้างใน prefab ที่ลบไม่ได้ -> ปิดแทน)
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
