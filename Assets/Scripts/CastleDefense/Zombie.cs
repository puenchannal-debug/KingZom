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

        // ค่า HP อยู่ในคอมโพเนนต์ Health (Max HP) บน object เดียวกัน

        [Header("Movement")]
        [Tooltip("ความเร็วเดิน (หน่วย/วินาที)")]
        [Min(0)] public float moveSpeed = 2.5f;
        [Tooltip("ความเร็วหันตัว (องศา/วินาที)")]
        [Min(0)] public float turnSpeed = 540f;

        [Header("Reward")]
        [Tooltip("เงินที่ได้เมื่อฆ่าซอมบี้ตัวนี้")]
        [Min(0)] public int goldReward = 10;

        [Header("Combat")]
        [Tooltip("ดาเมจต่อการตี 1 ครั้ง (ใช้กับทั้งทหารและประตู)")]
        [Min(0)] public float attackDamage = 10f;
        [Tooltip("ความเร็วโจมตี (จำนวนครั้งที่ตีต่อวินาที) ยิ่งมากยิ่งตีเร็ว")]
        [Range(0.1f, 10f)] public float attackSpeed = 1f;
        [Tooltip("ระยะตีทหาร")]
        [Min(0)] public float attackRange = 3f;
        [Tooltip("ระยะที่ซอมบี้จะหยุดตีประตู")]
        [Min(0)] public float doorStopDistance = 3f;

        /// เวลาระหว่างการตีแต่ละครั้ง (วินาที)
        public float AttackCooldown => 1f / Mathf.Max(0.01f, attackSpeed);

        public Health Health { get; private set; }

        List<Vector3> path;
        int index;
        float cooldown;

        void Awake()
        {
            Health = GetComponent<Health>();
            Health.OnDied += _ =>
            {
                if (Economy.Instance != null) Economy.Instance.AddGold(goldReward);
                Destroy(gameObject);
            };
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void Init(List<Vector3> worldPath)
        {
            path = worldPath;
            index = 0;
        }

        /// เปลี่ยนเส้นทางเดินใหม่ (ใช้กับกระดิ่งล่อ)
        public void Reroute(List<Vector3> worldPath)
        {
            if (worldPath == null || worldPath.Count == 0) return;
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
                if (cooldown <= 0f) { s.Health.TakeDamage(attackDamage); cooldown = AttackCooldown; }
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
                if (cooldown <= 0f) { door.Health.TakeDamage(attackDamage); cooldown = AttackCooldown; }
                return;
            }

            // 3) เดินต่อ
            float step = moveSpeed * Time.deltaTime;
            if (dir.magnitude <= step) { transform.position = new Vector3(target.x, transform.position.y, target.z); index++; }
            else { transform.position += dir.normalized * step; Face(target); }
        }

        void ReachCastle()
        {
            // ซอมบี้เข้าปราสาท = จบเกม
            if (Castle.Instance != null) Castle.Instance.GameOver();
            Destroy(gameObject);
        }

        void Face(Vector3 p)
        {
            Vector3 d = p - transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), turnSpeed * Time.deltaTime);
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
