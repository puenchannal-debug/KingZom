using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// ซอมบี้: เดินตามเส้นทางไปปราสาท
    /// ลำดับความสำคัญ: ตีทหารที่อยู่ใกล้ > ตีประตูที่ขวาง > เดินต่อ
    [RequireComponent(typeof(Health))]
    public class Zombie : MonoBehaviour
    {
        public static readonly List<Zombie> All = new List<Zombie>();

        public float moveSpeed = 2f;
        public float attackDamage = 10f;
        public float attackInterval = 1f;
        public float attackRange = 1.5f;
        [Tooltip("ระยะที่ซอมบี้จะหยุดตีประตู")]
        public float doorStopDistance = 1.5f;
        [Tooltip("ดาเมจที่ทำกับปราสาทเมื่อเดินถึง")]
        public float castleDamage = 10f;

        public Health Health { get; private set; }

        List<Vector3> path;
        int index;
        float cooldown;

        void Awake()
        {
            Health = GetComponent<Health>();
            Health.OnDied += _ => Destroy(gameObject);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void Init(List<Vector3> worldPath)
        {
            path = worldPath;
            index = 0;
        }

        void Update()
        {
            if (Health.IsDead || path == null) return;
            cooldown -= Time.deltaTime;

            // 1) ทหารในระยะ -> ตี
            Soldier s = Soldier.FindNearest(transform.position, attackRange);
            if (s != null)
            {
                Face(s.transform.position);
                if (cooldown <= 0f) { s.Health.TakeDamage(attackDamage); cooldown = attackInterval; }
                return;
            }

            if (index >= path.Count) { ReachCastle(); return; }

            Vector3 target = path[index];
            Vector3 dir = target - transform.position; dir.y = 0f;

            // 2) ประตูขวาง -> ตีประตู
            Door door = Door.FindBlocking(transform.position, dir.normalized, doorStopDistance);
            if (door != null)
            {
                Face(door.BlockPosition);
                if (cooldown <= 0f) { door.Health.TakeDamage(attackDamage); cooldown = attackInterval; }
                return;
            }

            // 3) เดินต่อ
            float step = moveSpeed * Time.deltaTime;
            if (dir.magnitude <= step) { transform.position = new Vector3(target.x, transform.position.y, target.z); index++; }
            else { transform.position += dir.normalized * step; Face(target); }
        }

        void ReachCastle()
        {
            if (Castle.Instance != null) Castle.Instance.Health.TakeDamage(castleDamage);
            Destroy(gameObject);
        }

        void Face(Vector3 p)
        {
            Vector3 d = p - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
        }

        public static Zombie FindNearest(Vector3 pos, float range)
        {
            Zombie best = null; float bestSq = range * range;
            foreach (var z in All)
            {
                if (z.Health.IsDead) continue;
                Vector3 d = z.transform.position - pos; d.y = 0f;
                if (d.sqrMagnitude <= bestSq) { bestSq = d.sqrMagnitude; best = z; }
            }
            return best;
        }
    }
}
