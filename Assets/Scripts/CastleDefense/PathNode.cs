using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// จุดบนทางเดิน (วางใน Scene ให้ตรงกับแมพ) แต่ละจุดจำว่า "เดินต่อไปจุดไหนได้บ้าง" ไว้ใน neighbors
    /// ตัวอย่างแมพด่านหลัก: Spawn_Mid -> Junction_Mid -> CastleGate_Mid -> Castle
    ///   Junction_Mid มี neighbors = { CastleGate_Mid, Spawn_Mid, Corner_FarLeft, Corner_FarRight }
    public class PathNode : MonoBehaviour
    {
        /// จุดที่เชื่อมกับจุดนี้ (List เพราะแต่ละจุดมีทางแยกไม่เท่ากัน: 1 ถึง 4 ทาง)
        public List<PathNode> neighbors = new List<PathNode>();
        [Tooltip("ครึ่งความกว้างทางเดินแถวจุดนี้ (0 = ใช้ค่ากลางของแมพ) เส้นทางระหว่าง 2 จุดใช้ค่าที่แคบกว่า")]
        [Min(0f)] public float laneHalfWidth = 0f;

        public Vector3 Position => transform.position;

        /// เชื่อม 2 จุดเข้าหากันทั้งไปและกลับ (ใช้ตอนสร้างแมพจากเมนู Editor)
        public void Link(PathNode other)
        {
            if (other == null || other == this) return;
            if (!neighbors.Contains(other)) neighbors.Add(other);
            if (!other.neighbors.Contains(this)) other.neighbors.Add(this);
        }

        /// หาเส้นทางจาก start ไป goal ด้วย BFS (ค้นทีละชั้น ใช้ Queue)
        /// คืน List ของจุดเรียงจาก start ถึง goal (ไปไม่ถึง = List ว่าง)
        ///
        /// วิธีคิด: เหมือนน้ำไหลออกจาก start ทีละชั้น
        ///   ชั้น 0: Spawn_Mid
        ///   ชั้น 1: Junction_Mid
        ///   ชั้น 2: CastleGate_Mid, Corner_FarLeft, Corner_FarRight
        ///   ชั้น 3: Castle  <- เจอแล้ว หยุด
        /// แล้วย้อนรอยจาก cameFrom: Castle <- CastleGate_Mid <- Junction_Mid <- Spawn_Mid
        ///
        /// ใช้ได้เพราะแมพนี้ทางที่ผ่านจุดน้อยที่สุดก็คือทางที่สั้นที่สุดด้วย (ตรวจกับทั้ง 3 ทางเกิดแล้ว)
        public static List<PathNode> FindPath(PathNode start, PathNode goal)
        {
            var path = new List<PathNode>();
            if (start == null || goal == null) return path;

            // Queue = คิวจุดที่รอเข้าไปดู (เข้าก่อน ออกก่อน -> ดูชั้นใกล้ก่อนชั้นไกล)
            var queue = new Queue<PathNode>();
            // Dictionary: key = จุดที่เจอแล้ว -> value = มาจากจุดไหน (ใช้ย้อนรอย และกันดูจุดเดิมซ้ำ)
            var cameFrom = new Dictionary<PathNode, PathNode>();

            queue.Enqueue(start);
            cameFrom[start] = null;

            while (queue.Count > 0)
            {
                PathNode current = queue.Dequeue();
                if (current == goal) break;

                foreach (PathNode next in current.neighbors)
                {
                    if (next == null || cameFrom.ContainsKey(next)) continue; // เคยเจอแล้ว ข้าม
                    cameFrom[next] = current;
                    queue.Enqueue(next);
                }
            }

            if (!cameFrom.ContainsKey(goal)) return path; // ไปไม่ถึง

            // ย้อนรอยจาก goal กลับไป start แล้วแทรกไว้หน้าสุดทุกครั้ง -> ได้ลำดับ start ... goal
            for (PathNode n = goal; n != null; n = cameFrom[n])
                path.Insert(0, n);
            return path;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(Position, 0.4f);
            Gizmos.color = new Color(1f, 0.8f, 0f, 0.8f);
            foreach (var n in neighbors)
                if (n != null) Gizmos.DrawLine(Position, n.Position);
#if UNITY_EDITOR
            UnityEditor.Handles.Label(Position + Vector3.up, name);
#endif
        }
    }
}
