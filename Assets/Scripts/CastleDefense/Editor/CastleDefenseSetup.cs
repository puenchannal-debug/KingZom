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
    /// สร้าง PathNode, จุดเกิด, Manager, UI ปุ่มส่งทหาร และใส่ Door ให้ object ที่ชื่อมีคำว่า "Door"
    public static class CastleDefenseSetup
    {
        [MenuItem("Tools/Castle Defense/Setup Scene")]
        static void Setup()
        {
            if (Object.FindFirstObjectByType<WaveManager>() != null &&
                !EditorUtility.DisplayDialog("Castle Defense", "มี WaveManager ในซีนแล้ว สร้างใหม่อีกชุด?", "สร้าง", "ยกเลิก"))
                return;

            Undo.SetCurrentGroupName("Castle Defense Setup");
            var root = new GameObject("CastleDefense");
            Undo.RegisterCreatedObjectUndo(root, "root");

            // ---------- Path nodes (ปรับตำแหน่งให้ตรงแมพใน Scene view) ----------
            var nodeRoot = Child(root, "PathNodes");
            var castle      = Node(nodeRoot, "Castle",        0, -14);
            var castleTop   = Node(nodeRoot, "CastleTopGate", 0,  -9);
            var castleLeft  = Node(nodeRoot, "CastleLeftGate", -5, -14);
            var castleRight = Node(nodeRoot, "CastleRightGate", 5, -14);
            var midTop      = Node(nodeRoot, "MidTopJunction", 0,  12);
            var topLeft     = Node(nodeRoot, "TopLeftCorner", -15, 12);
            var topRight    = Node(nodeRoot, "TopRightCorner", 15, 12);
            var leftMid     = Node(nodeRoot, "LeftJunction",  -15,  0);
            var rightMid    = Node(nodeRoot, "RightJunction",  15,  0);
            var botLeft     = Node(nodeRoot, "BottomLeftCorner", -15, -14);
            var botRight    = Node(nodeRoot, "BottomRightCorner", 15, -14);
            var spawnTop    = Node(nodeRoot, "Spawn_Top",   0, 20);
            var spawnLeft   = Node(nodeRoot, "Spawn_Left", -23, 0);
            var spawnRight  = Node(nodeRoot, "Spawn_Right", 23, 0);

            castle.Link(castleTop); castleTop.Link(midTop); midTop.Link(spawnTop);
            midTop.Link(topLeft); topLeft.Link(leftMid); leftMid.Link(botLeft); botLeft.Link(castleLeft); castleLeft.Link(castle);
            midTop.Link(topRight); topRight.Link(rightMid); rightMid.Link(botRight); botRight.Link(castleRight); castleRight.Link(castle);
            leftMid.Link(spawnLeft); rightMid.Link(spawnRight);

            // ---------- Castle ----------
            var castleGo = Child(root, "Castle");
            castleGo.transform.position = castle.Position;
            castleGo.AddComponent<Health>().maxHP = 500f;
            castleGo.AddComponent<Castle>();

            // ---------- Wave manager ----------
            var wm = Child(root, "WaveManager").AddComponent<WaveManager>();
            wm.spawnPoints = new[] { spawnTop, spawnLeft, spawnRight };
            wm.castleNode = castle;

            // ---------- Soldier manager (4 เส้นทางเท่านั้น) ----------
            var sm = Child(root, "SoldierManager").AddComponent<SoldierManager>();
            sm.castleNode = castle;
            var midToLeft  = new[] { castle, castleTop, midTop, topLeft, leftMid, botLeft, castleLeft, castle };
            var midToRight = new[] { castle, castleTop, midTop, topRight, rightMid, botRight, castleRight, castle };
            sm.routes = new[]
            {
                new SoldierRoute { name = "Mid > Left loop",   nodes = midToLeft },
                new SoldierRoute { name = "Mid > Right loop",  nodes = midToRight },
                new SoldierRoute { name = "Bottom-Left > Mid", nodes = Reverse(midToLeft) },
                new SoldierRoute { name = "Bottom-Right > Mid", nodes = Reverse(midToRight) },
            };

            // ---------- Doors ----------
            int doorCount = 0;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.ToLower().Contains("door")) continue;
                if (t.GetComponentInParent<Door>() != null) continue;
                if (t.parent != null && t.parent.name.ToLower().Contains("door")) continue; // ใส่ที่ตัวบนสุดพอ
                Undo.AddComponent<Health>(t.gameObject).maxHP = 200f;
                Undo.AddComponent<Door>(t.gameObject);
                doorCount++;
            }

            // ---------- UI ----------
            BuildUI(root, wm, sm);

            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = nodeRoot;
            EditorUtility.DisplayDialog("Castle Defense",
                $"สร้างเสร็จแล้ว\n- ใส่ Door ให้ {doorCount} object\n\nต่อไป: ลาก PathNodes (จุดเหลือง) ให้อยู่กลางทางเดินของแมพ แล้วกด Play", "OK");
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

            // ปุ่มส่งทหาร 4 ปุ่ม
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

        static PathNode Node(GameObject parent, string name, float x, float z)
        {
            var go = Child(parent, name);
            go.transform.position = new Vector3(x, 0, z);
            return go.AddComponent<PathNode>();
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
