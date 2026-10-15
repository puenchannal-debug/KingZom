using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// แนวทางเดินจาก PathNode (ทุกเส้นที่เชื่อมกัน) ใช้กันตัวละครหลุดออกนอกกำแพง
    /// ตัวอย่าง: ซอมบี้ 5 ตัวรุมทหาร ตัวที่อ้อมข้างจะเบียดชิดกำแพง แต่ไม่ทะลุออกไป
    public static class LaneMap
    {
        static readonly List<Vector3> segA = new List<Vector3>();
        static readonly List<Vector3> segB = new List<Vector3>();
        static bool built;
        static float halfWidth = 4f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { segA.Clear(); segB.Clear(); built = false; halfWidth = 4f; }

        /// ให้คำนวณใหม่ (เรียกตอนโหลดซีนใหม่ / Restart)
        public static void Invalidate() => built = false;

        /// ครึ่งหนึ่งของความกว้างทางเดิน (คำนวณจากแนวกำแพงใน)
        public static float HalfWidth { get { Build(); return halfWidth; } }

        static void Build()
        {
            if (built) return;
            built = true;
            segA.Clear(); segB.Clear();
            var seen = new HashSet<(PathNode, PathNode)>();
            foreach (var n in Object.FindObjectsByType<PathNode>())
                foreach (var m in n.neighbors)
                {
                    if (m == null) continue;
                    // เส้นเชื่อมเก็บแค่ครั้งเดียว (n-m กับ m-n คือเส้นเดียวกัน)
                    if (seen.Contains((m, n)) || !seen.Add((n, m))) continue;
                    segA.Add(n.Position);
                    segB.Add(m.Position);
                }
            if (ArcherPlacer.Instance != null && ArcherPlacer.Instance.LaneHalfWidth > 0.5f)
                halfWidth = ArcherPlacer.Instance.LaneHalfWidth;
        }

        static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a; ab.y = 0f;
            Vector3 ap = p - a; ap.y = 0f;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(ap, ab) / ab.sqrMagnitude) : 0f;
            return a + (b - a) * t;
        }

        /// ระยะแนวราบจากจุดถึงกึ่งกลางทางเดินที่ใกล้ที่สุด + ทิศของทางเส้นนั้น
        public static float DistanceToLane(Vector3 p, out Vector3 closest, out Vector3 laneDir)
        {
            Build();
            closest = p; laneDir = Vector3.forward;
            float bestSq = float.MaxValue;
            for (int i = 0; i < segA.Count; i++)
            {
                Vector3 q = Closest(p, segA[i], segB[i]);
                float dx = p.x - q.x, dz = p.z - q.z;
                float d = dx * dx + dz * dz;
                if (d < bestSq)
                {
                    bestSq = d; closest = q;
                    laneDir = segB[i] - segA[i]; laneDir.y = 0f;
                }
            }
            if (laneDir.sqrMagnitude > 0f) laneDir.Normalize();
            return bestSq < float.MaxValue ? Mathf.Sqrt(bestSq) : 0f;
        }

        /// ดึงตำแหน่งกลับเข้ามาในทางเดิน
        public static Vector3 Clamp(Vector3 p)
        {
            Build();
            if (segA.Count == 0) return p;
            float d = DistanceToLane(p, out Vector3 q, out _);
            if (d <= halfWidth || d < 0.0001f) return p;
            float k = halfWidth / d;
            return new Vector3(q.x + (p.x - q.x) * k, p.y, q.z + (p.z - q.z) * k);
        }
    }
}
