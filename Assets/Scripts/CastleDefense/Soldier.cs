using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// ทหาร: เดินตามเส้นทางวน เจอซอมบี้ในระยะจะเข้าไปตี แล้วเดินต่อจนกลับเข้าปราสาท
    /// HP ไม่รีเซ็ตเมื่อกลับเข้าปราสาท (ต้องบริหาร/ฮีลเอง)
    [RequireComponent(typeof(Health))]
    public class Soldier : MonoBehaviour
    {
        public static readonly List<Soldier> All = new List<Soldier>();

        // ค่า HP อยู่ในคอมโพเนนต์ Health (Max HP) บน object เดียวกัน

        [Header("Movement")]
        [Tooltip("ความเร็วเดิน (หน่วย/วินาที)")]
        [Min(0)] public float moveSpeed = 4f;
        [Tooltip("ความเร็วหันตัว (องศา/วินาที)")]
        [Min(0)] public float turnSpeed = 720f;

        [Header("Combat")]
        [Tooltip("ดาเมจต่อการตี 1 ครั้ง")]
        [Min(0)] public float attackDamage = 20f;
        [Tooltip("ความเร็วโจมตี (จำนวนครั้งที่ตีต่อวินาที) ยิ่งมากยิ่งตีเร็ว")]
        [Range(0.1f, 10f)] public float attackSpeed = 1.25f;
        [Tooltip("ระยะตีซอมบี้")]
        [Min(0)] public float attackRange = 3f;
        [Tooltip("เดินทะลุประตูได้เลยโดยไม่ต้องเปิด")]
        public bool passThroughDoors = true;
        [Tooltip("ระยะที่หยุดรอหน้าประตูที่ปิดอยู่ (ใช้เมื่อปิด passThroughDoors)")]
        [Min(0)] public float doorStopDistance = 3f;
        [Tooltip("ระยะมองเห็นซอมบี้ (จะเดินเข้าไปหา)")]
        [Min(0)] public float detectRange = 8f;

        /// เวลาระหว่างการตีแต่ละครั้ง (วินาที)
        public float AttackCooldown => 1f / Mathf.Max(0.01f, attackSpeed);

        public Health Health { get; private set; }
        public bool IsDeployed { get; private set; }
        public bool IsWaitingAtDoor { get; private set; }

        List<Vector3> route;
        int index;
        float cooldown;

        void Awake()
        {
            Health = GetComponent<Health>();
            Health.OnDied += _ =>
            {
                if (SoldierManager.Instance != null) SoldierManager.Instance.OnSoldierDied(this);
                Destroy(gameObject);
            };
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void Deploy(List<Vector3> worldRoute)
        {
            route = worldRoute;
            index = 0;
            cooldown = 0f;
            IsDeployed = true;
            transform.position = route[0];
        }

        void Update()
        {
            if (!IsDeployed || Health.IsDead) return;
            cooldown -= Time.deltaTime;

            // ซอมบี้ในระยะมองเห็น -> เข้าไปตี
            Zombie z = Zombie.FindNearest(transform.position, detectRange);
            if (z != null)
            {
                Vector3 d = z.transform.position - transform.position; d.y = 0f;
                Face(z.transform.position);
                if (d.magnitude <= attackRange)
                {
                    if (cooldown <= 0f) { z.Health.TakeDamage(attackDamage); cooldown = AttackCooldown; }
                }
                else if (!IsBlockedByDoor(d.normalized))
                    transform.position += d.normalized * moveSpeed * Time.deltaTime; // ไม่ไล่ทะลุประตูที่ปิด
                return;
            }

            // เดินตามเส้นทาง
            if (index >= route.Count)
            {
                IsDeployed = false;
                SoldierManager.Instance.OnSoldierReturned(this);
                return;
            }
            Vector3 target = route[index];
            Vector3 dir = target - transform.position; dir.y = 0f;

            // ประตูปิดอยู่ข้างหน้า -> ยืนรอจนกว่าจะเปิด
            if (IsBlockedByDoor(dir.normalized)) { IsWaitingAtDoor = true; return; }
            IsWaitingAtDoor = false;

            float step = moveSpeed * Time.deltaTime;
            if (dir.magnitude <= step) { transform.position = new Vector3(target.x, transform.position.y, target.z); index++; }
            else { transform.position += dir.normalized * step; Face(target); }
        }

        bool IsBlockedByDoor(Vector3 dir) =>
            !passThroughDoors && Door.FindBlocking(transform.position, dir, doorStopDistance) != null;

        void Face(Vector3 p)
        {
            Vector3 d = p - transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), turnSpeed * Time.deltaTime);
        }

        public static Soldier FindNearest(Vector3 pos, float range)
        {
            Soldier best = null; float bestSq = range * range;
            foreach (var s in All)
            {
                if (!s.IsDeployed || s.Health.IsDead) continue;
                Vector3 d = s.transform.position - pos; d.y = 0f;
                if (d.sqrMagnitude <= bestSq) { bestSq = d.sqrMagnitude; best = s; }
            }
            return best;
        }
    }
}
