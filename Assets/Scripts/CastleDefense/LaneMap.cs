using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// แนวทางเดินจาก PathNode (ทุกเส้นที่เชื่อมกัน) ใช้กันตัวละครหลุดออกนอกกำแพง
    /// ตัวอย่าง: ซอมบี้ 5 ตัวรุมทหาร ตัวที่อ้อมข้างจะเบียดชิดกำแพง แต่ไม่ทะลุออกไป
    ///
    /// เก็บทางเป็น "ช่วงเส้นตรง" 3 List ที่ index ตรงกัน:
    ///   ช่วงที่ i = เส้นจาก segA[i] ไป segB[i] กว้างครึ่งละ segHalf[i]
    ///   ตัวอย่าง: segA[0] = Spawn_Mid, segB[0] = Junction_Mid
    /// ใช้ List เพราะตอนเริ่มยังไม่รู้ว่าแมพมีกี่ช่วง (นับตอน Build)
    public static class LaneMap
    {
        static readonly List<Vector3> segA = new List<Vector3>();
        static readonly List<Vector3> segB = new List<Vector3>();
        static readonly List<float> segHalf = new List<float>(); // 0 = ใช้ halfWidth กลาง
        static bool custom;
        static bool built;
        static float halfWidth = 4f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { segA.Clear(); segB.Clear(); segHalf.Clear(); custom = false; built = false; halfWidth = 4f; }

        /// แมพนี้กำหนดความกว้างทางแยกแต่ละช่วงไว้ไหม (ด่าน 5)
        public static bool HasCustomWidths { get { Build(); return custom; } }

        /// ให้คำนวณใหม่ (เรียกตอนโหลดซีนใหม่ / Restart)
        public static void Invalidate() => built = false;

        /// ครึ่งหนึ่งของความกว้างทางเดิน (คำนวณจากแนวกำแพงใน)
        public static float HalfWidth { get { Build(); return halfWidth; } }

        static void Build()
        {
            if (built) return;
            built = true;
            segA.Clear(); segB.Clear(); segHalf.Clear(); custom = false;
            // วนทุกจุด แล้ววนทุกเพื่อนบ้านของจุดนั้น -> ได้ทุกช่วงทาง
            // ช่วง A-B จะถูกใส่ 2 รอบ (จาก A และจาก B) ไม่เป็นไร ผลการหาระยะใกล้สุดเหมือนเดิม
            // (ของเดิมใช้ HashSet กันซ้ำ ซึ่งไม่จำเป็น)
            foreach (var n in Object.FindObjectsByType<PathNode>())
                foreach (var m in n.neighbors)
                {
                    if (m == null) continue;
                    segA.Add(n.Position);
                    segB.Add(m.Position);
                    float hw = 0f;
                    if (n.laneHalfWidth > 0f && m.laneHalfWidth > 0f) hw = Mathf.Min(n.laneHalfWidth, m.laneHalfWidth);
                    else hw = Mathf.Max(n.laneHalfWidth, m.laneHalfWidth);
                    if (hw > 0f) custom = true;
                    segHalf.Add(hw);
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
        public static float DistanceToLane(Vector3 p, out Vector3 closest, out Vector3 laneDir) => DistanceToLane(p, out closest, out laneDir, out _);

        /// ครึ่งความกว้างของทางช่วงที่ใกล้จุด p ที่สุด
        public static float HalfWidthAt(Vector3 p)
        {
            DistanceToLane(p, out _, out _, out float hw);
            return hw;
        }

        public static float DistanceToLane(Vector3 p, out Vector3 closest, out Vector3 laneDir, out float laneHalf)
        {
            Build();
            laneHalf = halfWidth;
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
                    laneHalf = segHalf.Count > i && segHalf[i] > 0f ? segHalf[i] : halfWidth;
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
            float d = DistanceToLane(p, out Vector3 q, out _, out float hw);
            if (d <= hw || d < 0.0001f) return p;
            float k = hw / d;
            return new Vector3(q.x + (p.x - q.x) * k, p.y, q.z + (p.z - q.z) * k);
        }
    }
}
