using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    [RequireComponent(typeof(Health))]
    public class Soldier : MonoBehaviour
    {
        // List: ทหารทุกตัวในฉาก
        public static readonly List<Soldier> All = new List<Soldier>();

        [Tooltip("Soldier = ทหาร, Bomber = ระเบิดตัวเองตอนตาย")]
        public UnitKind kind = UnitKind.Soldier;
        [Header("Bomber Explosion")]
        [Min(0f)] public float explodeDamage = 120f;
        [Min(0f)] public float explodeRadius = 4f;

        [Header("Movement")]
        [Tooltip("ความเร็วเดิน (หน่วย/วินาที)")]
        [Min(0)] public float moveSpeed = 4f;
        [Tooltip("ความเร็วหันตัว (องศา/วินาที)")]
        [Min(0)] public float turnSpeed = 720f;
        [Tooltip("ระยะที่นับว่าถึงจุดบนเส้นทางแล้ว")]
        [Min(0.05f)] public float arriveRadius = 0.6f;

        [Header("No Overlap")]
        [Tooltip("ระยะกันชน: ตัวละครที่ใกล้กว่านี้จะถูกดันออก")]
        [Min(0f)] public float separationRadius = 1.2f;
        [Tooltip("แรงดันออก (หน่วย/วินาที)")]
        [Min(0f)] public float separationSpeed = 3f;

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
        [Tooltip("ขนาดวงแดงตอนตี")]
        [Min(0.1f)] public float attackRingRadius = 1.4f;

        public float AttackCooldown => 1f / Mathf.Max(0.01f, attackSpeed);

        public Health Health { get; private set; }
        public bool IsDeployed { get; private set; }
        public Zombie Target { get; private set; }

        public bool IsDummy { get; private set; }
        public float guardRange = 5f;
        Vector3 home;

        public float SkillReadyAt { get; set; }
        public readonly List<Soldier> Dummies = new List<Soldier>();
        public bool IsWaitingAtDoor { get; private set; }
        public System.Action<Soldier> RouteEndOverride;

        // List: จุดที่ทหารเดินผ่าน
        List<Vector3> route;
        int index;
        float cooldown;
        Zombie target;

        void Awake()
        {
            Health = GetComponent<Health>();
            Health.OnDied += _ =>
            {
                if (kind == UnitKind.Bomber) Explode();
                if (!IsDummy) SfxManager.Play(Sfx.SoldierDie);
                if (!IsDummy && SoldierManager.Instance != null) SoldierManager.Instance.OnSoldierDied(this);
                Destroy(gameObject);
            };
        }

        void OnEnable() => All.Add(this);

        void OnDisable()
        {
            All.Remove(this);
            Target = null;
            target = null;
        }

        public void Deploy(List<Vector3> worldRoute)
        {
            route = worldRoute;
            index = 0;
            cooldown = 0f;
            IsDeployed = true;
            transform.position = route[0];
        }

        public void GuardAt(Vector3 pos, float range)
        {
            IsDummy = true;
            IsDeployed = true;
            guardRange = range;
            home = pos;
            route = null;
            cooldown = 0f;
            transform.position = pos;
        }

        void UpdateGuard()
        {
            if (target != null && (target.Health.IsDead || FlatDist(target.transform.position, home) > guardRange * 1.25f)) target = null;
            if (target == null) target = Zombie.FindNearest(home, guardRange);
            Target = target;
            if (target != null) { Fight(target); Separate(); return; }

            Vector3 dir = home - transform.position; dir.y = 0f;
            float step = moveSpeed * Time.deltaTime;
            if (dir.magnitude > Mathf.Max(step, 0.3f)) { transform.position += dir.normalized * step; Face(home); }
            Separate();
        }

        static float FlatDist(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

        void Update()
        {
            if (!IsDeployed || Health.IsDead) return;
            cooldown -= Time.deltaTime;
            if (IsDummy) { UpdateGuard(); return; }

            Zombie z = PickTarget();
            Target = z;
            if (z != null)
            {
                Fight(z);
                Separate();
                return;
            }

            if (index >= route.Count)
            {
                IsDeployed = false;
                if (RouteEndOverride != null) { var cb = RouteEndOverride; RouteEndOverride = null; cb(this); return; }
                SoldierManager.Instance.OnSoldierReturned(this);
                return;
            }
            Vector3 next = route[index];
            Vector3 dir = next - transform.position; dir.y = 0f;

            if (IsBlockedByDoor(dir.normalized)) { IsWaitingAtDoor = true; Separate(); return; }
            IsWaitingAtDoor = false;

            float step = moveSpeed * Time.deltaTime;
            if (dir.magnitude <= Mathf.Max(step, arriveRadius)) index++;
            else { transform.position += dir.normalized * step; Face(next); }
            Separate();
        }

        Zombie PickTarget()
        {
            if (target != null && !target.Health.IsDead)
            {
                Vector3 d = target.transform.position - transform.position; d.y = 0f;
                if (d.magnitude <= detectRange * 1.25f) return target;
            }
            target = Zombie.FindNearest(transform.position, detectRange);
            return target;
        }

        void Fight(Zombie z)
        {
            Vector3 zp = z.transform.position;
            Vector3 toTarget = zp - transform.position; toTarget.y = 0f;

            Vector3 slot = Engagement.SlotAround(this, z, attackRange * 0.8f);
            Vector3 toSlot = slot - transform.position; toSlot.y = 0f;
            if (toSlot.magnitude > 0.3f && !IsBlockedByDoor(toSlot.normalized))
                transform.position += toSlot.normalized * Mathf.Min(moveSpeed * Time.deltaTime, toSlot.magnitude);
            Face(zp);

            if (toTarget.magnitude <= attackRange && cooldown <= 0f)
            {
                z.Health.TakeDamage(attackDamage);
                SfxManager.Play(Sfx.Slash);
                UnitAnimator.Attack(this);
                cooldown = AttackCooldown;
                CombatVfx.AttackRing(transform.position, attackRingRadius);
            }
        }

        void Separate()
        {
            if (separationRadius > 0f && separationSpeed > 0f)
            {
                Vector3 push = UnitSeparation.Push(transform.position, this, separationRadius);
                transform.position += Vector3.ClampMagnitude(push, 1f) * separationSpeed * Time.deltaTime;
            }
            transform.position = LaneMap.Clamp(transform.position);
        }

        void Explode()
        {
            Vector3 p = transform.position;
            var hit = new List<Zombie>();
            foreach (var z in Zombie.All)
            {
                if (z == null || z.Health.IsDead) continue;
                Vector3 d = z.transform.position - p; d.y = 0f;
                if (d.magnitude <= explodeRadius) hit.Add(z);
            }
            foreach (var z in hit) z.Health.TakeDamage(explodeDamage);
            CombatVfx.Explosion(p);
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
