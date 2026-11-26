using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// จุดบนทางเดิน เชื่อมกันเป็นกราฟ (ลากตำแหน่งใน Scene ให้ตรงกับแมพ)
    public class PathNode : MonoBehaviour
    {
        public List<PathNode> neighbors = new List<PathNode>();
        [Tooltip("ครึ่งความกว้างทางเดินแถวจุดนี้ (0 = ใช้ค่ากลางของแมพ) เส้นทางระหว่าง 2 จุดใช้ค่าที่แคบกว่า")]
        [Min(0f)] public float laneHalfWidth = 0f;

        public Vector3 Position => transform.position;

        public void Link(PathNode other)
        {
            if (other == null || other == this) return;
            if (!neighbors.Contains(other)) neighbors.Add(other);
            if (!other.neighbors.Contains(this)) other.neighbors.Add(this);
        }

        /// หาเส้นทางสั้นที่สุด (Dijkstra) จาก start ไป goal
        public static List<PathNode> FindPath(PathNode start, PathNode goal)
        {
            var dist = new Dictionary<PathNode, float> { [start] = 0f };
            var prev = new Dictionary<PathNode, PathNode>();
            var open = new List<PathNode> { start };
            var closed = new HashSet<PathNode>();

            while (open.Count > 0)
            {
                PathNode cur = open[0];
                foreach (var n in open) if (dist[n] < dist[cur]) cur = n;
                open.Remove(cur);
                if (cur == goal) break;
                closed.Add(cur);

                foreach (var nb in cur.neighbors)
                {
                    if (nb == null || closed.Contains(nb)) continue;
                    float d = dist[cur] + Vector3.Distance(cur.Position, nb.Position);
                    if (!dist.TryGetValue(nb, out float old) || d < old)
                    {
                        dist[nb] = d;
                        prev[nb] = cur;
                        if (!open.Contains(nb)) open.Add(nb);
                    }
                }
            }

            var path = new List<PathNode>();
            if (start != goal && !prev.ContainsKey(goal)) return path; // ไปไม่ถึง
            for (var n = goal; n != null; n = prev.TryGetValue(n, out var p) ? p : null)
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
