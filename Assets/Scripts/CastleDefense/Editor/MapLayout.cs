using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CastleDefense.EditorTools
{
    /// ตำแหน่ง PathNode ที่วัดจากโมเดล Kingdom.fbx จริง
    /// เก็บเป็นค่า 0-1 เทียบกับขอบเขต (bounds) ของ mesh -> ไม่ว่าจะย้าย/หมุน/ย่อขยายแมพ ก็ยังตรง
    /// (u = แกน X, v = แกน Z: 0 = ฝั่งทางเกิดกลาง, 1 = ฝั่งปราสาท)
    public static class MapLayout
    {
        public const string MapAssetName = "Kingdom.fbx";
        public const string DoorAssetName = "Door.fbx";
        const float FloorV = 0.0632f; // ความสูงพื้นทางเดิน (สัดส่วนของความสูง mesh)

        public static readonly Dictionary<string, Vector2> Nodes = new Dictionary<string, Vector2>
        {
            { "Castle",            new Vector2(0.5000f, 0.8502f) },
            { "CastleGate_Mid",    new Vector2(0.5000f, 0.6981f) },
            { "CastleGate_Left",   new Vector2(0.3359f, 0.8533f) },
            { "CastleGate_Right",  new Vector2(0.6638f, 0.8533f) },
            { "Corner_NearLeft",   new Vector2(0.1323f, 0.8533f) },
            { "Corner_NearRight",  new Vector2(0.8684f, 0.8533f) },
            { "Junction_Left",     new Vector2(0.1323f, 0.5590f) },
            { "Junction_Right",    new Vector2(0.8684f, 0.5590f) },
            { "Corner_FarLeft",    new Vector2(0.1323f, 0.2647f) },
            { "Corner_FarRight",   new Vector2(0.8684f, 0.2647f) },
            { "Junction_Mid",      new Vector2(0.5000f, 0.2647f) },
            { "Spawn_Mid",         new Vector2(0.5000f, 0.0404f) },
            { "Spawn_Left",        new Vector2(0.0250f, 0.5590f) },
            { "Spawn_Right",       new Vector2(0.9748f, 0.5590f) },
        };

        /// หา MeshFilter ของแมพในซีน (mesh ที่มาจาก Kingdom.fbx)
        public static MeshFilter FindMap()
        {
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (mf.sharedMesh == null) continue;
                if (AssetDatabase.GetAssetPath(mf.sharedMesh).EndsWith(MapAssetName)) return mf;
            }
            return null;
        }

        /// แปลงค่า 0-1 เป็นตำแหน่งจริงในโลก
        /// Unity กลับแกน X ตอน import FBX จึงใช้ 1-u
        public static Vector3 ToWorld(MeshFilter map, Vector2 uv)
        {
            Bounds b = map.sharedMesh.bounds;
            var local = new Vector3(
                Mathf.Lerp(b.max.x, b.min.x, uv.x),
                Mathf.Lerp(b.min.y, b.max.y, FloorV),
                Mathf.Lerp(b.min.z, b.max.z, uv.y));
            return map.transform.TransformPoint(local);
        }

        [MenuItem("Tools/Castle Defense/Fit PathNodes To Map")]
        public static void FitExisting()
        {
            var map = FindMap();
            if (map == null) { EditorUtility.DisplayDialog("Castle Defense", "ไม่เจอ Kingdom ในซีน ลากโมเดล Kingdom.fbx ลงซีนก่อน", "OK"); return; }
            int n = 0;
            foreach (var node in Object.FindObjectsByType<PathNode>(FindObjectsSortMode.None))
            {
                if (!Nodes.TryGetValue(node.name, out var uv)) continue;
                Undo.RecordObject(node.transform, "Fit PathNodes");
                node.transform.position = ToWorld(map, uv);
                n++;
            }
            Debug.Log($"[Castle Defense] จัดตำแหน่ง PathNode ให้ตรงแมพแล้ว {n} จุด");
        }
    }
}
