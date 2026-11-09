using System.IO;
using UnityEditor;
using UnityEngine;

namespace CastleDefense.EditorTools
{
    /// เรนเดอร์ภาพตัวละครทุกตัวในแต่ละท่า (ไว้เช็คริก/ท่า) -> "Claude outputs/unity_<ท่า>.png"
    public static class RigPreview
    {
        static readonly string[] Prefabs = { "Soldier", "SSoldier", "Bomber", "Archer", "King", "Zombie", "BomberZombie", "WarpZombie", "BossZombie" };

        /// เล่นเกมอยู่: เลื่อนกล้อง Scene ไปดูตัวที่เลือก (หรือซอมบี้/ทหารตัวแรก) ใกล้ๆ จากด้านหน้าเฉียง
        [MenuItem("Tools/Castle Defense/Debug/Look At Unit (Scene View)")]
        public static void LookAtUnit()
        {
            Transform t = Selection.activeTransform;
            if (t == null) { var z = Object.FindFirstObjectByType<Zombie>(); if (z != null) t = z.transform; }
            if (t == null) { var s = Object.FindFirstObjectByType<Soldier>(); if (s != null) t = s.transform; }
            var sv = SceneView.lastActiveSceneView;
            if (t == null || sv == null) return;
            Selection.activeTransform = t;
            sv.orthographic = false;
            sv.LookAt(t.position + Vector3.up * 2f, Quaternion.LookRotation(-t.forward + -t.right * 0.6f + Vector3.down * 0.35f), 6f);
            sv.Repaint();
        }

        static int snap;
        /// ตอนเล่นเกม: ถ่ายรูปตัวละครในฉากใกล้ๆ (ซอมบี้ + ทหาร) -> "Claude outputs/play_snap_N.png"
        [MenuItem("Tools/Castle Defense/Debug/Snapshot Units (Play)")]
        public static void SnapshotUnits()
        {
            var list = new System.Collections.Generic.List<Transform>();
            foreach (var z in Object.FindObjectsByType<Zombie>()) if (list.Count < 4) list.Add(z.transform);
            foreach (var s in Object.FindObjectsByType<Soldier>()) if (s.gameObject.activeInHierarchy && list.Count < 8) list.Add(s.transform);
            foreach (var a in Object.FindObjectsByType<Archer>()) if (list.Count < 10) list.Add(a.transform);
            foreach (var c in Object.FindObjectsByType<Animator>()) if (c.transform.parent != null && c.transform.parent.name.EndsWith("_Corpse") && list.Count < 12) list.Add(c.transform.parent);
            if (list.Count == 0) { Debug.Log("[Snap] ไม่มีตัวละคร"); return; }
            var go = new GameObject("__snapcam") { hideFlags = HideFlags.DontSave };
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = 35f; cam.nearClipPlane = 0.1f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.8f, 0.85f, 0.9f);
            int cell = 400; int cols = 4; int rows = (list.Count + cols - 1) / cols;
            var sheet = new Texture2D(cell * cols, cell * rows, TextureFormat.RGB24, false);
            var rt = new RenderTexture(cell, cell, 24); cam.targetTexture = rt;
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i]; float sc = Mathf.Max(0.2f, t.lossyScale.y);
                Vector3 target = t.position + Vector3.up * 2.2f * sc;
                cam.transform.position = target + (t.forward * 1.0f + t.right * 0.7f + Vector3.up * 0.5f).normalized * 9f * sc;
                cam.transform.LookAt(target);
                cam.Render(); RenderTexture.active = rt;
                var tmp = new Texture2D(cell, cell, TextureFormat.RGB24, false); tmp.ReadPixels(new Rect(0, 0, cell, cell), 0, 0); tmp.Apply();
                sheet.SetPixels((i % cols) * cell, (rows - 1 - i / cols) * cell, cell, cell, tmp.GetPixels());
                Object.DestroyImmediate(tmp); RenderTexture.active = null;
            }
            sheet.Apply();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Claude outputs"));
            File.WriteAllBytes(Path.Combine(dir, $"play_snap_{snap++}.png"), sheet.EncodeToPNG());
            cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(sheet); Object.DestroyImmediate(go);
            Debug.Log("[Snap] " + list.Count + " units");
        }

        [MenuItem("Tools/Castle Defense/Debug/Log Weapon Curves")]
        public static void LogWeaponCurves()
        {
            var sb = new System.Text.StringBuilder("[WeaponCurves] ");
            foreach (var ch in new[] { "Soldier", "Archer", "Bomber", "SSoldier", "King" })
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"Assets/NewModels/Rigged/{ch}.fbx"))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview__"))
                    {
                        int n = 0; float sample = float.NaN;
                        foreach (var b in AnimationUtility.GetCurveBindings(c))
                            if (b.path.Contains("Weapon")) { n++; if (b.propertyName == "m_LocalRotation.x" && float.IsNaN(sample)) sample = AnimationUtility.GetEditorCurve(c, b).Evaluate(0f); }
                        sb.Append($"{ch}/{c.name}:{n}({sample:0.###}) ");
                    }
            Debug.Log(sb.ToString());
        }

        [MenuItem("Tools/Castle Defense/Debug/Render Rig Preview")]
        public static void Render()
        {
            var root = new GameObject("__RigPreview") { hideFlags = HideFlags.DontSave };
            Vector3 o = new Vector3(0f, -500f, 0f);
            try
            {
                var cam = new GameObject("cam").AddComponent<Camera>(); cam.transform.SetParent(root.transform);
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.85f, 0.88f, 0.9f);
                cam.fieldOfView = 30f; cam.nearClipPlane = 1f; cam.farClipPlane = 400f;
                var lt = new GameObject("light").AddComponent<Light>(); lt.transform.SetParent(root.transform);
                lt.type = LightType.Directional; lt.intensity = 1.2f; lt.transform.rotation = Quaternion.Euler(45f, 160f, 0f);

                var units = new GameObject[Prefabs.Length];
                for (int i = 0; i < Prefabs.Length; i++)
                {
                    var p = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{Prefabs[i]}.prefab");
                    if (p == null) continue;
                    var u = (GameObject)Object.Instantiate(p, root.transform);
                    foreach (var mb in u.GetComponentsInChildren<MonoBehaviour>()) mb.enabled = false;
                    u.transform.position = o + new Vector3(i * 10f, 0f, 0f);
                    u.transform.rotation = Quaternion.identity; // หันไป +Z (ทิศเดียวกับที่สคริปต์หมุนตัว)
                    units[i] = u;
                }
                float cx = (Prefabs.Length - 1) * 5f;
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Claude outputs"));
                Directory.CreateDirectory(dir);
                var rt = new RenderTexture(2400, 700, 24);
                cam.targetTexture = rt;
                foreach (var (clipName, frac) in new[] { ("Idle", 0.5f), ("Walk", 0.0f), ("Walk", 0.25f), ("Attack", 0.3f), ("Attack", 0.46f), ("Die", 0.99f) })
                {
                    foreach (var u in units)
                    {
                        if (u == null) continue;
                        var anim = u.GetComponentInChildren<Animator>();
                        if (anim == null || anim.runtimeAnimatorController == null) continue;
                        anim.Rebind();
                        anim.SetFloat("Speed", clipName == "Walk" ? 1f : 0f);
                        anim.Play(clipName, 0, frac);
                        anim.Update(0f);
                    }
                    cam.transform.position = o + new Vector3(cx - 40f, 22f, 70f);
                    cam.transform.LookAt(o + new Vector3(cx, 3f, 0f));
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                    File.WriteAllBytes(Path.Combine(dir, $"unity_{clipName}_{(int)(frac * 100)}.png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    RenderTexture.active = null;
                }
                cam.targetTexture = null; Object.DestroyImmediate(rt);
                Debug.Log("[RigPreview] saved to " + dir);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
