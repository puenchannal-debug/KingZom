using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// ประตูกั้นซอมบี้ ซอมบี้ต้องตีให้พังก่อนถึงจะเดินผ่านได้ (ทหารเดินผ่านได้เลย)
    [RequireComponent(typeof(Health))]
    public class Door : MonoBehaviour
    {
        public static readonly List<Door> All = new List<Door>();

        [Tooltip("จุดที่ใช้เช็คการขวางทาง (ว่าง = ใช้ตำแหน่งของ object นี้)")]
        public Transform blockPoint;

        public Health Health { get; private set; }
        public bool IsBroken => Health.IsDead;
        public Vector3 BlockPosition => blockPoint ? blockPoint.position : transform.position;

        Renderer[] renderers;
        Collider[] colliders;

        void Awake()
        {
            Health = GetComponent<Health>();
            renderers = GetComponentsInChildren<Renderer>();
            colliders = GetComponentsInChildren<Collider>();
            Health.OnDied += _ => SetVisible(false);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// ซ่อมประตู (ใช้ต่อยอดระบบทรัพยากรได้)
        public void Repair()
        {
            Health.ResetHP();
            SetVisible(true);
        }

        void SetVisible(bool v)
        {
            foreach (var r in renderers) r.enabled = v;
            foreach (var c in colliders) c.enabled = v;
        }

        /// หาประตูที่ยังไม่พังซึ่งขวางอยู่ด้านหน้า
        public static Door FindBlocking(Vector3 pos, Vector3 moveDir, float range)
        {
            Door best = null;
            float bestDist = range;
            foreach (var d in All)
            {
                if (d.IsBroken) continue;
                Vector3 to = d.BlockPosition - pos;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist > bestDist) continue;
                if (dist > 0.01f && Vector3.Dot(to / dist, moveDir) < 0.3f) continue; // ไม่ได้อยู่ข้างหน้า
                best = d;
                bestDist = dist;
            }
            return best;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(BlockPosition, new Vector3(1.5f, 2f, 1.5f));
        }
    }
}
