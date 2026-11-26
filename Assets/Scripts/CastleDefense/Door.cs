using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// ประตู
    /// - ปิด: ซอมบี้ต้องตีให้พัง / ทหารต้องรอให้เปิด
    /// - เปิด หรือ พัง: ทุกคนเดินผ่านได้
    /// คลิกที่ประตูในฉากเพื่อเปิด/ปิด หรือใช้ไอเทมซ่อม (ชี้เมาส์แล้วมีขอบขาว)
    /// - พัง: ไม่หายไป แต่เหลือจางๆ (ghostAlpha) ให้ยังเห็นว่าประตูอยู่ตรงไหน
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

        [Tooltip("ความทึบของประตูตอนพัง (0.1 = 10%)")]
        [Range(0f, 1f)] public float ghostAlpha = 0.1f;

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
        /// อัปเกรดเป็นประตูเหล็กแล้ว (ถาวรทั้งด่าน พังแล้วซ่อมก็ยังอยู่)
        public bool IsMetal { get; private set; }
        /// ใช้ Metal Door ได้ไหม: ต้องไม่พัง / ไม่กำลังซ่อม / ยังไม่เคยใส่
        public bool CanApplyMetal => !IsMetal && !IsBroken && !IsRepairing;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public Vector3 BlockPosition => blockPoint ? blockPoint.position : meshCenter;

        // ความกว้างของบานประตู (ขวางทางเดิน): ใช้หาจุดบนบานที่ใกล้ตัวละครที่สุด
        // ทางแมพใหม่กว้าง ซอมบี้เดินเยื้องจากกลางทางได้ไกล ถ้าวัดระยะจากจุดกลางประตูอย่างเดียว ตัวที่เดินชิดขอบจะไม่ถูกขวาง = เดินทะลุ
        Vector3 spanAxis = Vector3.right;
        float halfSpan;

        /// จุดบนบานประตูที่ใกล้ pos ที่สุด (ระดับเดียวกับจุดกลางประตู)
        public Vector3 BlockPointFor(Vector3 pos)
        {
            Vector3 c = BlockPosition;
            Vector3 d = pos - c; d.y = 0f;
            return c + spanAxis * Mathf.Clamp(Vector3.Dot(d, spanAxis), -halfSpan, halfSpan);
        }

        Renderer[] renderers;
        Material[][] originalMaterials;
        Collider[] colliders;
        Vector3 meshCenter;
        Vector3 closedPos;
        float sinkDepth;
        float openAmount; // 0 = ปิด, 1 = เปิดสุด

        void Awake()
        {
            Health = GetComponent<Health>();
            // เฉพาะโมเดลที่แสดงอยู่ (โมเดลประตูเก่าถูกซ่อนไว้ ใช้ประตูวังใหม่ "PalaceDoor" แทน -> ดู PalaceDoorSwap)
            renderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(), r => r.enabled);
            colliders = GetComponentsInChildren<Collider>();
            Bounds b = MeshBounds(renderers);
            meshCenter = b.center;
            // แกนยาวของประตู = ด้านที่กว้างกว่าในแนวราบ / ขยายอีกนิดกันหลุดตรงขอบวงกบ
            if (b.size.x >= b.size.z) { spanAxis = Vector3.right; halfSpan = b.size.x * 0.5f + 0.5f; }
            else { spanAxis = Vector3.forward; halfSpan = b.size.z * 0.5f + 0.5f; }
            sinkDepth = b.size.y * openSinkPercent;
            closedPos = transform.position;
            CreateClickArea(b);

            originalMaterials = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++) originalMaterials[i] = renderers[i].sharedMaterials;
            var pick = GetComponent<Pickable>();
            if (pick == null) pick = gameObject.AddComponent<Pickable>();
            pick.outlineWidth = 0.15f; // ประตูใหญ่ ขอบหนากว่าตัวละคร

            Health.OnDied += _ => SetGhost(true);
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
            if (IsOpen != open) SfxManager.Play(Sfx.DoorOpen);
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

        /// ใส่ Metal Door: HP สูงสุด +bonus และ HP ปัจจุบัน +bonus (ใช้ได้ครั้งเดียวต่อบาน)
        public bool ApplyMetal(float bonus)
        {
            if (!CanApplyMetal) return false;
            IsMetal = true;
            Health.maxHP += bonus;
            Health.SetHP(Health.CurrentHP + bonus);
            CombatVfx.Ring(BlockPosition, 0.5f, 3f, 0.6f, 0.25f, new Color(0.75f, 0.8f, 0.9f));
            return true;
        }

        void FinishBrokenRepair()
        {
            IsRepairing = false;
            RepairTimeLeft = 0f;
            Health.SetHP(Health.maxHP * pendingRepairPercent);
            SetGhost(false);
            IsOpen = false;
            openAmount = 0f;
            ApplyOpenAmount();
            CooldownLeft = repairCooldown;
        }

        /// ประตูพัง = โปร่งใสเหลือ ghostAlpha และเดินทะลุได้ / ซ่อมเสร็จ = กลับเป็นวัสดุเดิม
        void SetGhost(bool ghost)
        {
            var ghostMat = Highlight.Ghost(new Color(0.9f, 0.9f, 0.9f, ghostAlpha));
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null || renderers[i] is LineRenderer) continue;
                if (ghost)
                {
                    var mats = new Material[originalMaterials[i].Length];
                    for (int k = 0; k < mats.Length; k++) mats[k] = ghostMat;
                    renderers[i].sharedMaterials = mats;
                }
                else renderers[i].sharedMaterials = originalMaterials[i];
            }
            foreach (var c in colliders) c.enabled = !ghost;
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
                Vector3 to = d.BlockPointFor(pos) - pos; // จุดบนบานที่ใกล้สุด ไม่ใช่จุดกลาง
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
