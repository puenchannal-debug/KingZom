using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CastleDefense
{
    /// สกิลของ Soldier II: เรียกดัมมี่ 2 ตัว (กดค้างปุ่มสกิลในแถบ SKILL แล้วลากไปปล่อยบนทางเดิน)
    /// - Soldier II แต่ละตัวมีสกิลของตัวเอง คูลดาวน์แยกกัน
    /// - ต้องอยู่นอกปราสาท (ในสนาม) ถึงจะใช้ได้
    /// - ใช้ใหม่ = ดัมมี่ชุดเก่าของตัวนั้นหายหมด แล้วเกิดใหม่ 2 ตัวตรงจุดใหม่
    /// - ดัมมี่: เลือดเท่าทหาร ตีเบาครึ่งหนึ่ง ยืนเฝ้าจุด ไปตีซอมบี้ที่เข้ามาในระยะแล้วเดินกลับ
    /// - คลิกขวา / Esc ระหว่างลาก = ยกเลิก (ไม่เสียคูลดาวน์)
    public class DummySkill : MonoBehaviour
    {
        public static DummySkill Instance { get; private set; }
        public static bool IsDragging => Instance != null && Instance.caster != null;

        [Tooltip("คูลดาวน์ (วินาทีในเกม)")]
        [Min(0f)] public float cooldown = 45f;
        [Min(1)] public int dummyCount = 2;
        [Tooltip("ดาเมจเทียบกับทหารธรรมดา")]
        [Range(0.05f, 1f)] public float damageRatio = 0.5f;
        [Tooltip("ระยะเฝ้า: ซอมบี้เข้ามาใกล้จุดวางเท่านี้ ดัมมี่จะออกไปตี")]
        [Min(1f)] public float guardRange = 5f;
        [Tooltip("ระยะห่างระหว่างดัมมี่ 2 ตัว (ไม่ยืนทับกัน)")]
        [Min(0.5f)] public float spacing = 1.6f;
        public Color dummyColor = new Color(0.62f, 0.55f, 0.75f);

        public static readonly Color SkillColor = new Color(0.6f, 0.3f, 0.9f);

        Soldier caster;
        float groundY;
        bool valid;
        Vector3 dropPoint;
        LineRenderer guardRing;
        readonly LineRenderer[] spots = new LineRenderer[4];

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        // ---------- สถานะของ Soldier II แต่ละตัว ----------
        /// Soldier II ทั้งหมด เรียงตามลำดับที่ซื้อ (ปุ่มสกิล 1 = ตัวแรก)
        public static void Elites(List<Soldier> into)
        {
            into.Clear();
            var sm = SoldierManager.Instance;
            if (sm == null) return;
            into.AddRange(sm.ReserveOf(UnitKind.Elite));
            into.AddRange(sm.DeployedOf(UnitKind.Elite));
            into.RemoveAll(s => s == null);
            into.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }

        public static bool OnField(Soldier e) =>
            e != null && e.IsDeployed && e.gameObject.activeInHierarchy && !e.Health.IsDead;

        public static float CooldownLeft(Soldier e) => e == null ? 0f : Mathf.Max(0f, e.SkillReadyAt - Time.time);

        public static bool CanCast(Soldier e) =>
            OnField(e) && CooldownLeft(e) <= 0f && !(Castle.Instance != null && Castle.Instance.IsEnded);

        // ---------- ลากจากปุ่ม ----------
        public bool Begin(Soldier e)
        {
            if (!CanCast(e)) return false;
            caster = e;
            var sm = SoldierManager.Instance;
            groundY = sm != null && sm.castleNode != null ? sm.castleNode.Position.y : 0f;
            EnsureVisuals();
            SetVisible(true);
            return true;
        }

        public void End(bool overUI)
        {
            if (caster == null) return;
            var e = caster;
            caster = null;
            SetVisible(false);
            if (!overUI && valid && CanCast(e)) Cast(e, dropPoint);
        }

        void Cast(Soldier e, Vector3 p)
        {
            var sm = SoldierManager.Instance;
            if (sm == null) return;
            // ชุดเก่าหายหมด
            foreach (var d in e.Dummies) if (d != null) Destroy(d.gameObject);
            e.Dummies.Clear();

            foreach (var pos in SpotPositions(p))
                e.Dummies.Add(sm.SpawnDummy(pos, damageRatio, guardRange, dummyColor));
            e.SkillReadyAt = Time.time + cooldown;
            SfxManager.Play(Sfx.Skill);
            CombatVfx.Ring(p, 0.3f, guardRange, 0.6f, 0.25f, SkillColor);
        }

        /// จุดยืนของดัมมี่: เรียงขวางทางเดิน ห่างกัน spacing (ไม่ทับกัน)
        IEnumerable<Vector3> SpotPositions(Vector3 p)
        {
            LaneMap.DistanceToLane(p, out _, out Vector3 dir);
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            for (int i = 0; i < dummyCount; i++)
            {
                float off = (i - (dummyCount - 1) * 0.5f) * spacing;
                Vector3 q = LaneMap.Clamp(p + side * off);
                q.y = groundY;
                yield return q;
            }
        }

        // ---------- ภาพตอนลาก ----------
        void EnsureVisuals()
        {
            if (guardRing != null) return;
            guardRing = NewRing("DummyGuardRing");
            for (int i = 0; i < spots.Length; i++) spots[i] = NewRing("DummySpot" + i);
        }

        LineRenderer NewRing(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = 40;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        static void DrawRing(LineRenderer lr, Vector3 c, float r, float width, Color col)
        {
            lr.enabled = true;
            lr.sharedMaterial = Highlight.Ghost(col);
            lr.startWidth = lr.endWidth = width;
            for (int k = 0; k < lr.positionCount; k++)
            {
                float a = k * Mathf.PI * 2f / lr.positionCount;
                lr.SetPosition(k, c + new Vector3(Mathf.Cos(a) * r, 0.2f, Mathf.Sin(a) * r));
            }
        }

        void SetVisible(bool on)
        {
            if (guardRing == null) return;
            if (!on) { guardRing.enabled = false; foreach (var s in spots) s.enabled = false; }
        }

        void Update()
        {
            if (caster == null) return;
            if (!OnField(caster) || (Castle.Instance != null && Castle.Instance.IsEnded)) { End(true); return; }

            valid = false;
            var mouse = Mouse.current;
            var cam = Camera.main;
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool hasPoint = false;
            if (mouse != null && cam != null && !overUI)
            {
                Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                var plane = new Plane(Vector3.up, new Vector3(0f, groundY, 0f));
                if (plane.Raycast(ray, out float enter))
                {
                    dropPoint = ray.GetPoint(enter);
                    hasPoint = true;
                    valid = LaneMap.DistanceToLane(dropPoint, out _, out _, out float hw) <= hw;
                }
            }

            if (hasPoint)
            {
                Color c = valid ? SkillColor : new Color(0.9f, 0.2f, 0.15f);
                c.a = 0.85f;
                DrawRing(guardRing, dropPoint, guardRange, 0.12f, new Color(c.r, c.g, c.b, 0.45f));
                int i = 0;
                foreach (var p in SpotPositions(dropPoint))
                {
                    if (i >= spots.Length) break;
                    DrawRing(spots[i++], p, 0.6f, 0.2f, c);
                }
                for (; i < spots.Length; i++) spots[i].enabled = false;
            }
            else SetVisible(false);

            // คลิกขวา / ESC = ยกเลิก
            var kb = Keyboard.current;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame))
            {
                ArcherPlacer.ConsumedClickFrame = Time.frameCount;
                End(true);
            }
        }
    }

    /// ติดกับปุ่มสกิล: กดค้างแล้วลาก = เริ่มวางดัมมี่
    public class DummySkillDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public System.Func<Soldier> getCaster;

        public void OnBeginDrag(PointerEventData e)
        {
            if (DummySkill.Instance != null && getCaster != null) DummySkill.Instance.Begin(getCaster());
        }

        public void OnDrag(PointerEventData e) { }

        public void OnEndDrag(PointerEventData e)
        {
            bool overUI = e.pointerCurrentRaycast.gameObject != null;
            if (DummySkill.Instance != null) DummySkill.Instance.End(overUI);
        }
    }
}
