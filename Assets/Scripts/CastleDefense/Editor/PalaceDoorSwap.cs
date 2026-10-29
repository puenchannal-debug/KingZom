using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleDefense.EditorTools
{
    /// Tools > Castle Defense > Attach Palace Doors
    /// ปัญหา: วังใหม่ (Palace.fbx) มีประตูติดมากับตัววัง 3 ชิ้น (Cube.001 / Cube.004 / Cube.005)
    ///        แต่ละชิ้นมีประตู 2 บาน (ซ้าย + ขวา แบบ mirror) -> กด OPEN แล้วประตูวังไม่ขยับ
    ///        เพราะสคริปต์ Door ขยับแค่โมเดลประตูเก่า (Door.fbx)
    /// แก้: ตัดแต่ละชิ้นเป็นบานซ้าย/ขวา -> ได้ 6 บาน ใส่เป็นลูกของ Door ที่อยู่ใกล้ที่สุด
    ///      ซ่อนโมเดลประตูเก่า + ซ่อนชิ้นประตูในวัง -> เปิด/ปิด/พัง จะเห็นประตูใหม่ขยับ
    /// รันเองอัตโนมัติครั้งแรก (ถ้าซีนไม่มีงานค้างที่ยังไม่ save) / รันซ้ำได้จากเมนู
    [InitializeOnLoad]
    public static class PalaceDoorSwap
    {
        const string Marker = "Assets/NewModels/.doors_done"; // ขึ้นต้นด้วยจุด = Unity ไม่ import
        const string OutDir = "Assets/NewModels/Generated";
        static readonly string[] DoorParts = { "Cube.001", "Cube.004", "Cube.005" };

        static PalaceDoorSwap() { EditorApplication.delayCall += AutoRun; }

        static void AutoRun()
        {
            if (File.Exists(Marker)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += AutoRun; return; }
            if (GameObject.Find("Environment_New") == null) return;
            if (EditorSceneManager.GetActiveScene().isDirty)
            {
                Debug.LogWarning("[PalaceDoors] ซีนมีงานที่ยังไม่ save -> save ก่อน แล้วกด Tools > Castle Defense > Attach Palace Doors");
                return;
            }
            Run();
        }

        [MenuItem("Tools/Castle Defense/Attach Palace Doors")]
        public static void Run()
        {
            var palace = FindPalace();
            if (palace == null) { Debug.LogWarning("[PalaceDoors] ไม่เจอ Environment_New/Palace ในซีน"); return; }

            // ต้องอ่าน mesh ได้
            foreach (var name in DoorParts)
            {
                var mf = FindDeep(palace, name)?.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mf.sharedMesh)) is ModelImporter mi && !mi.isReadable)
                {
                    mi.isReadable = true;
                    mi.SaveAndReimport();
                }
            }
            palace = FindPalace(); // reimport แล้วหาใหม่

            if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/NewModels", "Generated");

            // ตำแหน่งประตูเก่า (วัดก่อนซ่อน)
            var doors = new List<Door>(Object.FindObjectsByType<Door>());
            var doorCenter = new Dictionary<Door, Vector3>();
            foreach (var d in doors) doorCenter[d] = VisualCenter(d);
            var used = new HashSet<Door>();
            int attached = 0;

            foreach (var name in DoorParts)
            {
                var part = FindDeep(palace, name);
                var mf = part != null ? part.GetComponent<MeshFilter>() : null;
                var mr = part != null ? part.GetComponent<MeshRenderer>() : null;
                if (mf == null || mr == null || mf.sharedMesh == null) { Debug.LogWarning($"[PalaceDoors] ไม่เจอชิ้น {name} ในวัง"); continue; }

                float splitX = mr.bounds.center.x;
                foreach (int side in new[] { -1, 1 })
                {
                    var mesh = BuildHalf(mf.sharedMesh, part.localToWorldMatrix, splitX, side, out Vector3 pivot);
                    if (mesh == null) continue;
                    string tag = side < 0 ? "L" : "R";
                    string path = $"{OutDir}/PalaceDoor_{name.Replace('.', '_')}_{tag}.asset";
                    var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (old != null) AssetDatabase.DeleteAsset(path);
                    AssetDatabase.CreateAsset(mesh, path);

                    Door door = Nearest(doors, doorCenter, used, pivot);
                    if (door == null) { Debug.LogWarning($"[PalaceDoors] ไม่มี Door ว่างให้ {name} {tag}"); continue; }
                    used.Add(door);

                    // ลบของเดิมที่เคยใส่ (รันซ้ำ)
                    var prev = door.transform.Find("PalaceDoor");
                    if (prev != null) Undo.DestroyObjectImmediate(prev.gameObject);

                    // ซ่อนโมเดลประตูเก่า
                    foreach (var r in door.GetComponentsInChildren<Renderer>(true))
                    {
                        Undo.RecordObject(r, "Hide old door");
                        r.enabled = false;
                    }

                    var go = new GameObject("PalaceDoor");
                    Undo.RegisterCreatedObjectUndo(go, "Attach palace door");
                    go.transform.position = pivot;
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var nr = go.AddComponent<MeshRenderer>();
                    var mats = mr.sharedMaterials;
                    if (mats.Length > mesh.subMeshCount) System.Array.Resize(ref mats, mesh.subMeshCount);
                    nr.sharedMaterials = mats;
                    Undo.SetTransformParent(go.transform, door.transform, "Attach palace door");
                    attached++;
                    Debug.Log($"[PalaceDoors] {name} {tag} -> {door.name} ({door.DisplayName})", door);
                }

                // ซ่อนชิ้นประตูที่ติดกับวัง
                Undo.RecordObject(mr, "Hide palace door part");
                mr.enabled = false;
            }

            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Marker, System.DateTime.Now.ToString("s"));
            Debug.Log($"[PalaceDoors] ใส่ประตูวังใหม่ {attached} บาน (ซ่อนประตูเก่า + ชิ้นประตูในวังแล้ว)");
        }

        // ---------------------------------------------------------------
        static Transform FindPalace()
        {
            var env = GameObject.Find("Environment_New");
            return env != null ? env.transform.Find("Palace") : null;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        static Vector3 VisualCenter(Door d)
        {
            if (d.blockPoint != null) return d.blockPoint.position;
            bool has = false;
            Bounds b = default;
            foreach (var r in d.GetComponentsInChildren<Renderer>(true))
            {
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }
            return has ? b.center : d.transform.position;
        }

        static Door Nearest(List<Door> doors, Dictionary<Door, Vector3> centers, HashSet<Door> used, Vector3 p)
        {
            Door best = null;
            float bestD = float.MaxValue;
            foreach (var d in doors)
            {
                if (used.Contains(d)) continue;
                Vector3 c = centers[d];
                float dist = new Vector2(c.x - p.x, c.z - p.z).sqrMagnitude;
                if (dist < bestD) { bestD = dist; best = d; }
            }
            return best;
        }

        /// ตัดเอาเฉพาะสามเหลี่ยมฝั่ง side (-1 = ซ้ายของ splitX, +1 = ขวา) ในพิกัดโลก -> mesh ใหม่ มีจุดหมุนที่กึ่งกลางล่างของบานนั้น
        static Mesh BuildHalf(Mesh src, Matrix4x4 toWorld, float splitX, int side, out Vector3 pivot)
        {
            pivot = Vector3.zero;
            var v = src.vertices;
            var n = src.normals;
            var uv = src.uv;
            var world = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) world[i] = toWorld.MultiplyPoint3x4(v[i]);

            var map = new Dictionary<int, int>();
            var verts = new List<Vector3>();
            var subTris = new List<List<int>>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tris = src.GetTriangles(s);
                var outTris = new List<int>();
                for (int k = 0; k < tris.Length; k += 3)
                {
                    Vector3 c = (world[tris[k]] + world[tris[k + 1]] + world[tris[k + 2]]) / 3f;
                    if ((c.x - splitX) * side < 0f) continue;
                    for (int j = 0; j < 3; j++)
                    {
                        int idx = tris[k + j];
                        if (!map.TryGetValue(idx, out int ni)) { ni = verts.Count; map[idx] = ni; verts.Add(world[idx]); }
                        outTris.Add(ni);
                    }
                }
                subTris.Add(outTris);
            }
            if (verts.Count == 0) return null;

            var b = new Bounds(verts[0], Vector3.zero);
            foreach (var p in verts) b.Encapsulate(p);
            pivot = new Vector3(b.center.x, b.min.y, b.center.z);

            var mesh = new Mesh { name = "PalaceDoor" };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var local = new Vector3[verts.Count];
            for (int i = 0; i < local.Length; i++) local[i] = verts[i] - pivot;
            mesh.vertices = local;
            if (n != null && n.Length == v.Length)
            {
                var nn = new Vector3[verts.Count];
                foreach (var kv in map) nn[kv.Value] = toWorld.MultiplyVector(n[kv.Key]).normalized;
                mesh.normals = nn;
            }
            if (uv != null && uv.Length == v.Length)
            {
                var nu = new Vector2[verts.Count];
                foreach (var kv in map) nu[kv.Value] = uv[kv.Key];
                mesh.uv = nu;
            }
            // ข้าม submesh ที่ว่าง แต่คงลำดับวัสดุไว้
            mesh.subMeshCount = subTris.Count;
            for (int s = 0; s < subTris.Count; s++) mesh.SetTriangles(subTris[s], s);
            if (n == null || n.Length != v.Length) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
