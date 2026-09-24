using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// ประตู
    /// - ปิด: ซอมบี้ต้องตีให้พัง / ทหารต้องรอให้เปิด
    /// - เปิด หรือ พัง: ทุกคนเดินผ่านได้
    /// คลิกที่ประตูในฉากเพื่อเปิด/ปิด หรือใช้ไอเทมซ่อม
    [RequireComponent(typeof(Health))]
    public class Door : MonoBehaviour
    {
        public static readonly List<Door> All = new List<Door>();

        [Tooltip("ชื่อที่แสดงใน UI (ว่าง = ใช้ชื่อ object)")]
        public string displayName;
        [Tooltip("เริ่มเกมแบบเปิดประตูไว้")]
        public bool startOpen = false;
        [Tooltip("ประตูเลื่อนลงดินลึกกี่ % ของความสูงเมื่อเปิด")]
        [Range(0f, 1f)] public float openSinkPercent = 0.95f;
        [Tooltip("ความเร็วการเปิด/ปิด (วินาที)")]
        [Min(0.01f)] public float openDuration = 0.5f;
        [Header("Repair")]
        [Tooltip("เวลาซ่อมเมื่อประตูพัง (วินาที) ระหว่างซ่อมซอมบี้ยังเดินผ่านได้")]
        [Min(0)] public float brokenRepairDuration = 5f;
        [Tooltip("คูลดาวน์หลังซ่อมเสร็จ ก่อนใช้ไอเทมซ่อมกับประตูบานนี้ได้อีก (วินาที)")]
        [Min(0)] public float repairCooldown = 10f;

        [Tooltip("จุดที่ใช้เช็คการขวางทาง (ว่าง = ใช้จุดกึ่งกลางของโมเดลประตู)")]
        public Transform blockPoint;

        public Health Health { get; private set; }
        public bool IsBroken => Health.IsDead;
        public bool IsOpen { get; private set; }
        /// เดินผ่านได้ไหม
        public bool IsPassable => IsBroken || IsOpen;
        /// กำลังซ่อมอยู่ (กรณีประตูพัง)
        public bool IsRepairing { get; private set; }
        public float RepairTimeLeft { get; private set; }
        public float CooldownLeft { get; private set; }
        /// ใช้ไอเทมซ่อมได้ไหม
        public bool CanRepair => !IsRepairing && CooldownLeft <= 0f && (IsBroken || Health.Percent < 1f);
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public Vector3 BlockPosition => blockPoint ? blockPoint.position : meshCenter;

        Renderer[] renderers;
        Collider[] colliders;
        Vector3 meshCenter;
        Vector3 closedPos;
        float sinkDepth;
        float openAmount; // 0 = ปิด, 1 = เปิดสุด

        void Awake()
        {
            Health = GetComponent<Health>();
            renderers = GetComponentsInChildren<Renderer>();
            colliders = GetComponentsInChildren<Collider>();
            Bounds b = MeshBounds(renderers);
            meshCenter = b.center;
            sinkDepth = b.size.y * openSinkPercent;
            closedPos = transform.position;
            CreateClickArea(b);

            Health.OnDied += _ => SetVisible(false);
            IsOpen = startOpen;
            openAmount = IsOpen ? 1f : 0f;
            ApplyOpenAmount();
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        float pendingRepairPercent;

        void Update()
        {
            if (CooldownLeft > 0f) CooldownLeft = Mathf.Max(0f, CooldownLeft - Time.deltaTime);
            if (IsRepairing)
            {
                RepairTimeLeft -= Time.deltaTime;
                if (RepairTimeLeft <= 0f) FinishBrokenRepair();
            }

            float goal = IsOpen ? 1f : 0f;
            if (Mathf.Approximately(openAmount, goal)) return;
            openAmount = Mathf.MoveTowards(openAmount, goal, Time.deltaTime / openDuration);
            ApplyOpenAmount();
        }

        void ApplyOpenAmount()
        {
            transform.position = closedPos + Vector3.down * sinkDepth * openAmount;
        }

        // ---------- คำสั่งจาก UI ----------
        public void SetOpen(bool open)
        {
            if (IsBroken) return;
            IsOpen = open;
        }

        public void ToggleOpen() => SetOpen(!IsOpen);

        /// ซ่อม (ใช้ผ่าน Economy.UseRepairKit)
        /// - ประตูเสียหาย: เลือดเพิ่มทันที แล้วเริ่มคูลดาวน์
        /// - ประตูพัง: ใช้เวลาซ่อม brokenRepairDuration วินาที เสร็จแล้วเริ่มคูลดาวน์
        public bool Repair(float percent = 1f)
        {
            if (!CanRepair) return false;
            if (IsBroken)
            {
                IsRepairing = true;
                RepairTimeLeft = brokenRepairDuration;
                pendingRepairPercent = percent;
                if (brokenRepairDuration <= 0f) FinishBrokenRepair();
            }
            else
            {
                Health.SetHP(Mathf.Max(Health.CurrentHP, Health.maxHP * percent));
                CooldownLeft = repairCooldown;
            }
            return true;
        }

        void FinishBrokenRepair()
        {
            IsRepairing = false;
            RepairTimeLeft = 0f;
            Health.SetHP(Health.maxHP * pendingRepairPercent);
            SetVisible(true);
            IsOpen = false;
            openAmount = 0f;
            ApplyOpenAmount();
            CooldownLeft = repairCooldown;
        }

        void SetVisible(bool v)
        {
            foreach (var r in renderers) r.enabled = v;
            foreach (var c in colliders) c.enabled = v;
        }

        // กล่องสำหรับคลิก แยกออกจากตัวประตูเพื่อให้คลิกได้แม้ประตูเปิด/พัง
        void CreateClickArea(Bounds b)
        {
            var go = new GameObject($"{name}_ClickArea");
            go.transform.SetParent(transform.parent, false);
            go.transform.position = b.center;
            var box = go.AddComponent<BoxCollider>();
            box.size = b.size;
            go.AddComponent<DoorClickTarget>().door = this;
        }

        // ใช้กึ่งกลางของ mesh แทน pivot เพราะ pivot ของ Door.fbx ไม่ได้อยู่ที่ตัวประตู
        Bounds MeshBounds(Renderer[] rs)
        {
            if (rs == null || rs.Length == 0) return new Bounds(transform.position, Vector3.one * 2f);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        /// หาประตูที่ปิดอยู่ (ยังไม่พัง) ซึ่งขวางอยู่ด้านหน้า
        public static Door FindBlocking(Vector3 pos, Vector3 moveDir, float range)
        {
            Door best = null;
            float bestDist = range;
            foreach (var d in All)
            {
                if (d.IsPassable) continue;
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
            Vector3 c = blockPoint ? blockPoint.position : MeshBounds(GetComponentsInChildren<Renderer>()).center;
            Gizmos.DrawWireCube(c, new Vector3(2f, 3f, 2f));
        }
    }
}
