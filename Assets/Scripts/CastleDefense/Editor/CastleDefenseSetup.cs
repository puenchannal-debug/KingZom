using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CastleDefense.EditorTools
{
    /// เมนู Tools > Castle Defense > Setup Scene
    /// ต้องวาง Kingdom.fbx ในซีนก่อน -> สร้าง PathNode ตรงทางเดินของแมพ, Manager, UI และใส่ Door ให้ประตู
    public static class CastleDefenseSetup
    {
        [MenuItem("Tools/Castle Defense/Setup Scene")]
        static void Setup()
        {
            var map = MapLayout.FindMap();
            if (map == null)
            {
                EditorUtility.DisplayDialog("Castle Defense", "ไม่เจอ Kingdom ในซีน\nลากโมเดล Assets/Map/Kingdom.fbx ลงซีนก่อน แล้วกดใหม่", "OK");
                return;
            }
            if (Object.FindFirstObjectByType<WaveManager>() != null &&
                !EditorUtility.DisplayDialog("Castle Defense", "มี WaveManager ในซีนแล้ว สร้างใหม่อีกชุด?", "สร้าง", "ยกเลิก"))
                return;

            Undo.SetCurrentGroupName("Castle Defense Setup");
            var root = new GameObject("CastleDefense");
            Undo.RegisterCreatedObjectUndo(root, "root");

            // ---------- Path nodes (วัดจากโมเดลแมพ) ----------
            var nodeRoot = Child(root, "PathNodes");
            var n = new Dictionary<string, PathNode>();
            foreach (var kv in MapLayout.Nodes)
            {
                var go = Child(nodeRoot, kv.Key);
                go.transform.position = MapLayout.ToWorld(map, kv.Value);
                n[kv.Key] = go.AddComponent<PathNode>();
            }
            // ทางกลาง
            Link(n, "Castle", "CastleGate_Mid", "Junction_Mid", "Spawn_Mid");
            // วนซ้าย
            Link(n, "Castle", "CastleGate_Left", "Corner_NearLeft", "Junction_Left", "Corner_FarLeft", "Junction_Mid");
            // วนขวา
            Link(n, "Castle", "CastleGate_Right", "Corner_NearRight", "Junction_Right", "Corner_FarRight", "Junction_Mid");
            // ทางแยกข้าง
            Link(n, "Junction_Left", "Spawn_Left");
            Link(n, "Junction_Right", "Spawn_Right");

            // ---------- Castle ----------
            var castleGo = Child(root, "Castle");
            castleGo.transform.position = n["Castle"].Position;
            castleGo.AddComponent<Castle>();

            // ---------- Wave manager ----------
            var wm = Child(root, "WaveManager").AddComponent<WaveManager>();
            wm.spawnPoints = new[] { n["Spawn_Mid"], n["Spawn_Left"], n["Spawn_Right"] };
            wm.castleNode = n["Castle"];

            // ---------- Soldier manager (4 เส้นทางเท่านั้น) ----------
            var sm = Child(root, "SoldierManager").AddComponent<SoldierManager>();
            sm.castleNode = n["Castle"];
            var midToLeft = Nodes(n, "Castle", "CastleGate_Mid", "Junction_Mid", "Corner_FarLeft", "Junction_Left",
                                     "Corner_NearLeft", "CastleGate_Left", "Castle");
            var midToRight = Nodes(n, "Castle", "CastleGate_Mid", "Junction_Mid", "Corner_FarRight", "Junction_Right",
                                      "Corner_NearRight", "CastleGate_Right", "Castle");
            sm.routes = new[]
            {
                new SoldierRoute { name = "Mid > Left loop",    nodes = midToLeft },
                new SoldierRoute { name = "Mid > Right loop",   nodes = midToRight },
                new SoldierRoute { name = "Left gate > Mid",    nodes = Reverse(midToLeft) },
                new SoldierRoute { name = "Right gate > Mid",   nodes = Reverse(midToRight) },
            };

            // ---------- Unit prefabs (ถ้าสร้างไว้แล้ว) ----------
            wm.zombiePrefab = UnitPrefabBuilder.LoadPrefab<Zombie>(UnitPrefabBuilder.ZombiePrefabPath);
            sm.soldierPrefab = UnitPrefabBuilder.LoadPrefab<Soldier>(UnitPrefabBuilder.SoldierPrefabPath);

            // ---------- Doors ----------
            int doorCount = AddDoors();

            // ---------- UI ----------
            BuildUI(root, wm, sm, GetOrCreateEconomy(root), GetOrCreateBells(root));

            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = nodeRoot;
            EditorUtility.DisplayDialog("Castle Defense",
                $"สร้างเสร็จแล้ว\n- PathNode วางตามแมพ {n.Count} จุด\n- ใส่ Door ให้ {doorCount} ประตู\n\nถ้าย้ายแมพทีหลัง กด Tools > Castle Defense > Fit PathNodes To Map", "OK");
        }

        /// ใส่ Door ให้ประตูทุกบานในซีน (โมเดลจาก Door.fbx หรือชื่อมีคำว่า door)
        [MenuItem("Tools/Castle Defense/Add Door Component To Doors")]
        static void AddDoorsMenu()
        {
            int c = AddDoors();
            EditorUtility.DisplayDialog("Castle Defense", $"ใส่ Door ให้ {c} ประตู", "OK");
        }

        static int AddDoors()
        {
            var targets = new HashSet<GameObject>();
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (mf.sharedMesh == null || !AssetDatabase.GetAssetPath(mf.sharedMesh).EndsWith(MapLayout.DoorAssetName)) continue;
                var rootGo = PrefabUtility.GetOutermostPrefabInstanceRoot(mf.gameObject);
                targets.Add(rootGo != null ? rootGo : mf.gameObject);
            }
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.ToLower().Contains("door")) continue;
                if (t.parent != null && t.parent.name.ToLower().Contains("door")) continue;
                targets.Add(t.gameObject);
            }

            int count = 0;
            foreach (var go in targets)
            {
                if (go.GetComponentInParent<Door>() != null || go.GetComponentInChildren<Door>() != null) continue;
                var h = go.GetComponent<Health>();
                if (h == null) h = Undo.AddComponent<Health>(go);
                h.maxHP = 200f;
                Undo.AddComponent<Door>(go);
                count++;
            }
            return count;
        }

        /// อัปเดตซีนที่ Setup ไปแล้ว: เพิ่ม Economy, ใส่ Door ให้ประตูใหม่ และสร้าง UI ใหม่ทั้งชุด
        [MenuItem("Tools/Castle Defense/Update Scene (Add New Systems + Rebuild UI)")]
        static void UpdateScene()
        {
            var wm = Object.FindFirstObjectByType<WaveManager>();
            var sm = Object.FindFirstObjectByType<SoldierManager>();
            if (wm == null || sm == null)
            {
                EditorUtility.DisplayDialog("Castle Defense", "ยังไม่มี WaveManager/SoldierManager ในซีน\nกด Setup Scene ก่อน", "OK");
                return;
            }
            Undo.SetCurrentGroupName("Castle Defense Update");
            GameObject root = wm.transform.parent != null ? wm.transform.parent.gameObject : wm.gameObject;

            // ลบ UI เก่า
            foreach (var old in Object.FindObjectsByType<GameUI>(FindObjectsSortMode.None))
                Undo.DestroyObjectImmediate(old.gameObject);

            BuildUI(root, wm, sm, GetOrCreateEconomy(root), GetOrCreateBells(root));
            int doors = AddDoors();
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorUtility.DisplayDialog("Castle Defense", $"อัปเดตแล้ว\n- สร้าง UI ใหม่ (รวมปุ่มกระดิ่ง)\n- ใส่ Door เพิ่ม {doors} ประตู", "OK");
        }

        // เส้นทางล่อของกระดิ่งแต่ละอัน: (ชื่อ, จำนวนช่วงที่เป็นโซนล่อ, ลำดับจุด)
        static readonly (string name, int zone, string[] chain)[] BellConfigs =
        {
            // ประตูซ้ายในสุด: ล่อตั้งแต่ CastleGate_Mid -> Junction_Mid -> FarLeft -> Junction_Left -> NearLeft ไปประตูซ้าย
            ("Left Gate", 5, new[] { "CastleGate_Mid", "Junction_Mid", "Corner_FarLeft", "Junction_Left", "Corner_NearLeft", "CastleGate_Left", "Castle" }),
            // ประตูขวาในสุด
            ("Right Gate", 5, new[] { "CastleGate_Mid", "Junction_Mid", "Corner_FarRight", "Junction_Right", "Corner_NearRight", "CastleGate_Right", "Castle" }),
            // กลาง-ซ้าย: ล่อ Junction_Left -> FarLeft เข้าเลนกลางไปประตู Mid
            ("Mid Left", 2, new[] { "Junction_Left", "Corner_FarLeft", "Junction_Mid", "CastleGate_Mid", "Castle" }),
            // กลาง-ขวา
            ("Mid Right", 2, new[] { "Junction_Right", "Corner_FarRight", "Junction_Mid", "CastleGate_Mid", "Castle" }),
        };

        /// สร้างกระดิ่ง 4 อัน (ถ้ามีอยู่แล้วจะอัปเดตเส้นทางล่อให้ตรงค่าล่าสุด โดยไม่แตะค่าเวลา/จำนวนครั้ง)
        static Bell[] GetOrCreateBells(GameObject root)
        {
            var n = new Dictionary<string, PathNode>();
            foreach (var p in Object.FindObjectsByType<PathNode>(FindObjectsSortMode.None)) n[p.name] = p;
            foreach (var cfg in BellConfigs)
                foreach (var k in cfg.chain)
                    if (!n.ContainsKey(k)) { Debug.LogError($"[Castle Defense] ไม่เจอ PathNode \"{k}\" สร้างกระดิ่งไม่ได้"); return new Bell[0]; }

            var existing = Object.FindObjectsByType<Bell>(FindObjectsSortMode.None);
            if (existing.Length > 0)
            {
                System.Array.Sort(existing, (x, y) => x.transform.GetSiblingIndex().CompareTo(y.transform.GetSiblingIndex()));
                foreach (var bell in existing)
                    foreach (var cfg in BellConfigs)
                        if (bell.displayName == cfg.name)
                        {
                            Undo.RecordObject(bell, "Update bell");
                            bell.zoneSegments = cfg.zone;
                            bell.lureChain = Nodes(n, cfg.chain);
                            EditorUtility.SetDirty(bell);
                        }
                return existing;
            }

            var bellRoot = Child(root, "Bells");
            Undo.RegisterCreatedObjectUndo(bellRoot, "Bells");
            Vector3 mid = n["CastleGate_Mid"].Position;
            Vector3 toLeft = (n["CastleGate_Left"].Position - mid).normalized * 3f;
            Vector3 toRight = (n["CastleGate_Right"].Position - mid).normalized * 3f;
            Vector3[] positions = { n["CastleGate_Left"].Position, n["CastleGate_Right"].Position, mid + toLeft, mid + toRight };

            var bells = new Bell[BellConfigs.Length];
            for (int i = 0; i < BellConfigs.Length; i++)
                bells[i] = MakeBell(bellRoot, BellConfigs[i].name, positions[i], BellConfigs[i].zone, n, BellConfigs[i].chain);
            return bells;
        }

        static Bell MakeBell(GameObject parent, string name, Vector3 pos, int zoneSegments, Dictionary<string, PathNode> n, params string[] chain)
        {
            var go = Child(parent, "Bell_" + name.Replace(" ", ""));
            go.transform.position = pos;
            var bell = go.AddComponent<Bell>();
            bell.displayName = name;
            bell.zoneSegments = zoneSegments;
            bell.lureChain = Nodes(n, chain);
            return bell;
        }

        static Economy GetOrCreateEconomy(GameObject root)
        {
            var eco = Object.FindFirstObjectByType<Economy>();
            if (eco != null) return eco;
            var go = Child(root, "Economy");
            Undo.RegisterCreatedObjectUndo(go, "Economy");
            return go.AddComponent<Economy>();
        }

        static void BuildUI(GameObject root, WaveManager wm, SoldierManager sm, Economy eco, Bell[] bells)
        {
            var canvasGo = Child(root, "UI");
            Undo.RegisterCreatedObjectUndo(canvasGo, "UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasGo.AddComponent<GraphicRaycaster>();
            var ui = canvasGo.AddComponent<GameUI>();
            ui.waveManager = wm; ui.soldierManager = sm; ui.economy = eco;

            // สถานะมุมซ้ายบน
            var info = MakeText(canvasGo, "InfoText", 28, TextAnchor.UpperLeft);
            SetRect(info.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -20), new Vector2(1400, 160), new Vector2(0, 1));
            ui.infoText = info;

            var over = MakeText(canvasGo, "GameOverText", 90, TextAnchor.MiddleCenter);
            over.text = "GAME OVER";
            over.color = Color.red;
            SetRect(over.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 200), new Vector2(0.5f, 0.5f));
            over.gameObject.SetActive(false);
            ui.gameOverText = over;

            // ปุ่มส่งทหาร (ล่างกลาง)
            for (int i = 0; i < sm.routes.Length; i++)
            {
                var btn = MakeButton(canvasGo, "Btn_" + sm.routes[i].name, "Send: " + sm.routes[i].name,
                    new Vector2(0.5f, 0), new Vector2((i - 1.5f) * 330f, 30), new Vector2(310, 80), new Vector2(0.5f, 0), out _);
                UnityEventTools.AddIntPersistentListener(btn.onClick, sm.SendSoldier, i);
            }

            // ปุ่มกระดิ่ง (ซ้ายกลาง)
            ui.bells = bells;
            ui.bellLabels = new Text[bells.Length];
            for (int i = 0; i < bells.Length; i++)
            {
                var bb = MakeButton(canvasGo, "Btn_Bell_" + bells[i].displayName, "Bell " + bells[i].displayName,
                    new Vector2(0, 0.5f), new Vector2(20, 120 - i * 80f), new Vector2(340, 65), new Vector2(0, 0.5f), out ui.bellLabels[i]);
                UnityEventTools.AddIntPersistentListener(bb.onClick, ui.OnRingBell, i);
            }

            // ร้านค้า (ขวาบน)
            var shop = MakePanel(canvasGo, "ShopPanel", new Vector2(1, 1), new Vector2(-20, -20), new Vector2(360, 380), new Vector2(1, 1));
            var shopTitle = MakeText(shop, "Title", 30, TextAnchor.UpperCenter);
            shopTitle.text = "SHOP / ITEMS";
            SetRect(shopTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -10), new Vector2(0, 40), new Vector2(0.5f, 1));
            var shopText = MakeText(shop, "Items", 26, TextAnchor.UpperLeft);
            SetRect(shopText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -55), new Vector2(-40, 70), new Vector2(0, 1));
            ui.shopText = shopText;
            var b1 = MakeButton(shop, "Btn_BuyRepair", "Buy Repair Kit", new Vector2(0.5f, 1), new Vector2(0, -135), new Vector2(320, 65), new Vector2(0.5f, 1), out ui.buyRepairLabel);
            UnityEventTools.AddVoidPersistentListener(b1.onClick, ui.OnBuyRepairKit);
            var b2 = MakeButton(shop, "Btn_BuyRevive", "Buy Revive", new Vector2(0.5f, 1), new Vector2(0, -210), new Vector2(320, 65), new Vector2(0.5f, 1), out ui.buyReviveLabel);
            UnityEventTools.AddVoidPersistentListener(b2.onClick, ui.OnBuyRevive);
            var b3 = MakeButton(shop, "Btn_UseRevive", "Use Revive (dead soldier)", new Vector2(0.5f, 1), new Vector2(0, -285), new Vector2(320, 65), new Vector2(0.5f, 1), out _);
            UnityEventTools.AddVoidPersistentListener(b3.onClick, ui.OnUseRevive);

            // แผงประตู (ขวากลาง) — แสดงเมื่อคลิกประตู
            var door = MakePanel(canvasGo, "DoorPanel", new Vector2(1, 0.5f), new Vector2(-20, -80), new Vector2(360, 300), new Vector2(1, 0.5f));
            var doorTitle = MakeText(door, "Title", 26, TextAnchor.UpperCenter);
            SetRect(doorTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -10), new Vector2(-20, 80), new Vector2(0.5f, 1));
            ui.doorPanel = door; ui.doorTitleText = doorTitle;
            var d1 = MakeButton(door, "Btn_ToggleDoor", "Open Door", new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(320, 60), new Vector2(0.5f, 1), out ui.doorOpenButtonLabel);
            UnityEventTools.AddVoidPersistentListener(d1.onClick, ui.OnToggleDoor);
            var d2 = MakeButton(door, "Btn_RepairDoor", "Repair", new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(320, 60), new Vector2(0.5f, 1), out ui.doorRepairButtonLabel);
            UnityEventTools.AddVoidPersistentListener(d2.onClick, ui.OnRepairDoor);
            var d3 = MakeButton(door, "Btn_CloseDoorPanel", "Close", new Vector2(0.5f, 1), new Vector2(0, -240), new Vector2(320, 50), new Vector2(0.5f, 1), out _);
            UnityEventTools.AddVoidPersistentListener(d3.onClick, ui.OnCloseDoorPanel);
            door.SetActive(false);

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                Undo.RegisterCreatedObjectUndo(es, "EventSystem");
            }
            EditorUtility.SetDirty(ui);
        }

        static GameObject MakePanel(GameObject parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            var go = Child(parent, name);
            var img = go.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.6f);
            SetRect((RectTransform)go.transform, anchor, anchor, pos, size, pivot);
            return go;
        }

        static Button MakeButton(GameObject parent, string name, string text, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot, out Text label)
        {
            var go = Child(parent, name);
            var img = go.AddComponent<Image>();
            img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            img.type = Image.Type.Sliced;
            var btn = go.AddComponent<Button>();
            SetRect((RectTransform)go.transform, anchor, anchor, pos, size, pivot);
            label = MakeText(go, "Label", 24, TextAnchor.MiddleCenter);
            label.text = text;
            label.color = Color.black;
            SetRect(label.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            return btn;
        }

        // ---------- helpers ----------
        static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        static void Link(Dictionary<string, PathNode> n, params string[] chain)
        {
            for (int i = 0; i < chain.Length - 1; i++) n[chain[i]].Link(n[chain[i + 1]]);
        }

        static PathNode[] Nodes(Dictionary<string, PathNode> n, params string[] names)
        {
            var arr = new PathNode[names.Length];
            for (int i = 0; i < names.Length; i++) arr[i] = n[names[i]];
            return arr;
        }

        static PathNode[] Reverse(PathNode[] a)
        {
            var l = new List<PathNode>(a); l.Reverse(); return l.ToArray();
        }

        static Text MakeText(GameObject parent, string name, int size, TextAnchor anchor)
        {
            var go = Child(parent, name);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size; t.alignment = anchor; t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        static void SetRect(RectTransform r, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            r.anchorMin = aMin; r.anchorMax = aMax; r.pivot = pivot;
            r.anchoredPosition = pos; r.sizeDelta = size;
        }
    }
}
