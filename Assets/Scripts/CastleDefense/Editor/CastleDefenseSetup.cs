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
            BuildUI(root, wm, sm);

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

        static void BuildUI(GameObject root, WaveManager wm, SoldierManager sm)
        {
            var canvasGo = Child(root, "UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasGo.AddComponent<GraphicRaycaster>();

            var info = MakeText(canvasGo, "InfoText", 28, TextAnchor.UpperLeft);
            SetRect(info.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -20), new Vector2(1400, 140), new Vector2(0, 1));

            var over = MakeText(canvasGo, "GameOverText", 90, TextAnchor.MiddleCenter);
            over.text = "GAME OVER";
            over.color = Color.red;
            SetRect(over.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 200), new Vector2(0.5f, 0.5f));
            over.gameObject.SetActive(false);

            var ui = canvasGo.AddComponent<GameUI>();
            ui.waveManager = wm; ui.soldierManager = sm; ui.infoText = info; ui.gameOverText = over;

            var sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            for (int i = 0; i < sm.routes.Length; i++)
            {
                var btnGo = Child(canvasGo, "Btn_" + sm.routes[i].name);
                var img = btnGo.AddComponent<Image>();
                img.sprite = sprite; img.type = Image.Type.Sliced;
                var btn = btnGo.AddComponent<Button>();
                SetRect((RectTransform)btnGo.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                    new Vector2((i - 1.5f) * 330f, 30), new Vector2(310, 80), new Vector2(0.5f, 0));
                var label = MakeText(btnGo, "Label", 26, TextAnchor.MiddleCenter);
                label.text = "Send: " + sm.routes[i].name;
                label.color = Color.black;
                SetRect(label.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
                UnityEventTools.AddIntPersistentListener(btn.onClick, sm.SendSoldier, i);
            }

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                Undo.RegisterCreatedObjectUndo(es, "EventSystem");
            }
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
