using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    public class PathNode : MonoBehaviour
    {
        // List: จุดที่เดินต่อไปได้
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

        public static List<PathNode> FindPath(PathNode start, PathNode goal)
        {
            var path = new List<PathNode>();
            if (start == null || goal == null) return path;

            // Queue: จุดที่รอตรวจ (BFS)
            var queue = new Queue<PathNode>();
            // Dictionary: จุดนี้มาจากจุดไหน
            var cameFrom = new Dictionary<PathNode, PathNode>();

            queue.Enqueue(start);
            cameFrom[start] = null;

            while (queue.Count > 0)
            {
                PathNode current = queue.Dequeue();
                if (current == goal) break;

                foreach (PathNode next in current.neighbors)
                {
                    if (next == null || cameFrom.ContainsKey(next)) continue;
                    cameFrom[next] = current;
                    queue.Enqueue(next);
                }
            }

            if (!cameFrom.ContainsKey(goal)) return path;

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
