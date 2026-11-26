using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CastleDefense
{
    /// วางนักธนูบนกำแพงชั้นใน (กำแพงรอบบล็อกด้านในทั้ง 2 ฝั่ง วางได้ตลอดแนว)
    /// ซื้อด้วยปุ่ม + BUY (เข้าคลัง) -> กดการ์ด Archer -> เลื่อนเมาส์ไปที่กำแพง (เขียว = วางได้, แดง = วางไม่ได้) -> คลิกซ้ายวาง / คลิกขวาหรือ Esc ยกเลิก
    /// ตำแหน่งกำแพงคำนวณจาก PathNode อัตโนมัติ ถ้าไม่ตรงแมพให้ปรับ wallInset / wallHeight
    public class ArcherPlacer : MonoBehaviour
    {
        public static ArcherPlacer Instance { get; private set; }
        public static bool IsPlacing => Instance != null && Instance.placing;
        /// เฟรมที่คลิกถูกใช้ไปกับการวาง/ยกเลิกแล้ว (GameUI จะไม่เอาไปเลือกประตู)
        public static int ConsumedClickFrame = -1;

        [Header("Archer")]
        [Tooltip("Prefab นักธนู ว่างไว้ = ใช้ capsule สีส้ม")]
        public Archer archerPrefab;
        [Tooltip("ราคานักธนู 1 ตัว")]
        [Min(0)] public int archerPrice = 40;
        [Tooltip("นักธนูสูงสุดในด่าน")]
        [Min(1)] public int maxArchers = 5;

        [Header("Frost Archer")]
        [Tooltip("ราคานักธนูน้ำแข็ง 1 ตัว")]
        [Min(0)] public int frostPrice = 45;
        [Tooltip("นักธนูน้ำแข็งสูงสุดในด่าน (นับแยกจากนักธนูปกติ)")]
        [Min(1)] public int maxFrost = 3;
        [Tooltip("ดาเมจเทียบกับนักธนูปกติ (1/3)")]
        [Range(0.05f, 1f)] public float frostDamageRatio = 1f / 3f;
        [Tooltip("ความสูงนักธนูเทียบกับทหาร (1 = สูงเท่าทหาร)")]
        [Min(0.1f)] public float sizeVsSoldier = 1f;

        [Header("Inner Walls")]
        [Tooltip("ระยะจากกึ่งกลางทางเดินถึงแนวกำแพงใน (สัดส่วนของความกว้างแมพ Corner_NearLeft -> Corner_NearRight)")]
        [Range(0f, 0.2f)] public float wallInset = 0.05f;
        [Tooltip("ความสูงสันกำแพงจากพื้นทางเดิน")]
        public float wallHeight = 3f;
        [Tooltip("เมาส์ห่างจากแนวกำแพงไม่เกินเท่านี้ถึงจะวางได้")]
        [Min(0.1f)] public float snapDistance = 3f;
        [Tooltip("ระยะห่างขั้นต่ำระหว่างนักธนู")]
        [Min(0f)] public float minSpacing = 2f;
        [Header("ปรับระยะกำแพงแยกแต่ละด้าน (0 = ใช้ wallInset) หน่วยในฉาก")]
        [Tooltip("จากกึ่งกลางทางล่าง (ฝั่งปราสาท) ถึงแนวกำแพง")] [Min(0f)] public float insetNear = 0f;
        [Tooltip("จากกึ่งกลางทางบน (ฝั่งไกล) ถึงแนวกำแพง")] [Min(0f)] public float insetFar = 0f;
        [Tooltip("จากกึ่งกลางทางข้าง (ซ้าย/ขวาสุด) ถึงแนวกำแพง")] [Min(0f)] public float insetSide = 0f;
        [Tooltip("จากกึ่งกลางทางกลางถึงแนวกำแพง")] [Min(0f)] public float insetMid = 0f;
        [Tooltip("ครึ่งความกว้างทางเดินค่ากลาง (0 = คิดจาก wallInset)")] [Min(0f)] public float laneHalfOverride = 0f;

        static readonly Color ValidColor = new Color(0.2f, 0.9f, 0.3f);
        static readonly Color InvalidColor = new Color(0.95f, 0.2f, 0.2f);
        static readonly Color WallLineColor = new Color(1f, 0.85f, 0.2f);

        readonly List<Vector3[]> wallRects = new List<Vector3[]>(); // แต่ละอัน = มุม 4 มุมของกำแพงรอบบล็อก
        float wallTopY;
        bool placing;
        bool warnedNoNodes;
        GameObject ghost;
        Material ghostMat;
        readonly List<LineRenderer> wallLines = new List<LineRenderer>();

        /// นักธนูปกติ (ไม่รวมน้ำแข็ง)
        public int ArcherCount => Count(UnitKind.Archer);
        public int Count(UnitKind k)
        {
            int n = 0;
            foreach (var a in Archer.All) if (a.kind == k) n++;
            return n;
        }
        public int Max(UnitKind k) => k == UnitKind.FrostArcher ? maxFrost : maxArchers;

        // ---------- คลัง (ซื้อไว้แล้ว ยังไม่ได้วาง) ----------
        readonly Dictionary<UnitKind, int> stock = new Dictionary<UnitKind, int>();
        /// ซื้อแล้วแต่ยังไม่ได้วาง
        public int Stock(UnitKind k) => stock.TryGetValue(k, out int n) ? n : 0;
        /// วางแล้ว + อยู่ในคลัง (ใช้เทียบกับจำนวนสูงสุด)
        public int Total(UnitKind k) => Count(k) + Stock(k);

        /// ปุ่ม + BUY: ซื้อเข้าคลัง (ยังไม่วาง)
        public bool Buy(UnitKind k)
        {
            if (Castle.Instance != null && Castle.Instance.IsEnded) return false;
            if (Total(k) >= Max(k)) { Debug.Log($"{UnitCatalog.Name(k)} เต็มแล้ว"); return false; }
            if (Economy.Instance == null || !Economy.Instance.TrySpend(Price(k))) { Debug.Log($"เงินไม่พอซื้อ {UnitCatalog.Name(k)}"); return false; }
            stock[k] = Stock(k) + 1;
            return true;
        }
        public int Price(UnitKind k) => k == UnitKind.FrostArcher ? frostPrice : archerPrice;
        /// ประเภทที่กำลังวางอยู่
        public UnitKind PlacingKind { get; private set; } = UnitKind.Archer;
        float Range => archerPrefab != null ? archerPrefab.range : 6f;
        float laneHalf;

        /// ครึ่งความกว้างทางเดิน (จากกึ่งกลางทางถึงขอบกำแพงใน) ใช้กันตัวละครหลุดกำแพง
        public float LaneHalfWidth
        {
            get
            {
                if (wallRects.Count == 0) BuildWalls();
                return laneHalf;
            }
        }

        /// ขนาดที่ทำให้นักธนูสูงเท่าทหาร (วัดจากโมเดลจริง)
        float ArcherScale()
        {
            var sm = SoldierManager.Instance;
            float soldierScale = sm != null ? sm.unitScale : 0.5f;
            float soldierH = sm != null && sm.soldierPrefab != null ? UnitFactory.MeasureHeight(sm.soldierPrefab.gameObject) : 2f;
            if (soldierH <= 0.01f) soldierH = 2f;
            float archerH = archerPrefab != null ? UnitFactory.MeasureHeight(archerPrefab.gameObject) : 2f;
            if (archerH <= 0.01f) archerH = 2f;
            return soldierH * soldierScale * sizeVsSoldier / archerH;
        }

        /// มุม 4 มุมของลานในกำแพง (0 = ซ้าย, 1 = ขวา) ใช้วาง UI
        public bool TryGetBlockCorners(int block, out Vector3[] corners)
        {
            corners = null;
            if (wallRects.Count == 0 && !BuildWalls()) return false;
            if (block < 0 || block >= wallRects.Count) return false;
            corners = wallRects[block];
            return true;
        }

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }
        void Start() => BuildWalls();

        // ---------- กำแพง ----------
        static PathNode FindNode(string n)
        {
            foreach (var p in FindObjectsByType<PathNode>())
                if (p.name == n) return p;
            return null;
        }

        /// คำนวณแนวกำแพงในจาก PathNode: บล็อกซ้าย (NearLeft..Mid) และบล็อกขวา (Mid..NearRight)
        public bool BuildWalls()
        {
            wallRects.Clear();
            if (warnedNoNodes) return false; // แมพนี้ไม่มีกำแพงใน (เช่น ด่าน 4) ไม่ต้องหาซ้ำทุกเฟรม
            PathNode nl = FindNode("Corner_NearLeft"), nr = FindNode("Corner_NearRight"),
                     fl = FindNode("Corner_FarLeft"), jm = FindNode("Junction_Mid");
            if (nl == null || nr == null || fl == null || jm == null)
            {
                if (!warnedNoNodes) Debug.LogWarning("[ArcherPlacer] ไม่เจอ PathNode (Corner_NearLeft / Corner_NearRight / Corner_FarLeft / Junction_Mid) วางนักธนูไม่ได้");
                warnedNoNodes = true;
                return false;
            }

            Vector3 o = nl.Position;
            Vector3 r = nr.Position - o; r.y = 0f; float w = r.magnitude; r /= w;   // แกนซ้าย -> ขวา
            Vector3 f = o - fl.Position; f.y = 0f; float h = f.magnitude; f /= h;  // แกนไกล -> ปราสาท
            float xm = Vector3.Dot(jm.Position - o, r);
            float i = wallInset * w;
            laneHalf = laneHalfOverride > 0f ? laneHalfOverride : i * 0.85f; // เว้นความหนากำแพง
            float iN = insetNear > 0f ? insetNear : i, iF = insetFar > 0f ? insetFar : i;
            float iS = insetSide > 0f ? insetSide : i, iM = insetMid > 0f ? insetMid : i;
            wallTopY = o.y + wallHeight;
            Vector3 origin = new Vector3(o.x, wallTopY, o.z);

            Vector3 P(float x, float y) => origin + r * x + f * y;
            wallRects.Add(new[] { P(iS, -iN), P(xm - iM, -iN), P(xm - iM, -h + iF), P(iS, -h + iF) });         // บล็อกซ้าย
            wallRects.Add(new[] { P(xm + iM, -iN), P(w - iS, -iN), P(w - iS, -h + iF), P(xm + iM, -h + iF) }); // บล็อกขวา
            return true;
        }

        /// จุดบนแนวกำแพงที่ใกล้ p ที่สุด (เทียบแนวราบ)
        bool ClosestWallPoint(Vector3 p, out Vector3 best, out float bestDist)
        {
            best = p; bestDist = float.MaxValue;
            foreach (var rect in wallRects)
                for (int k = 0; k < 4; k++)
                {
                    Vector3 a = rect[k], b = rect[(k + 1) % 4];
                    Vector3 ab = b - a;
                    float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                    Vector3 q = a + ab * t;
                    float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(q.x, q.z));
                    if (d < bestDist) { bestDist = d; best = q; }
                }
            return wallRects.Count > 0;
        }

        // ---------- โหมดวาง ----------
        /// ปุ่มการ์ด Archer / Frost Archer: เริ่ม/ยกเลิกการวาง (กดการ์ดอีกใบระหว่างวาง = สลับประเภท)
        public void TogglePlacing() => TogglePlacing(UnitKind.Archer);

        public void TogglePlacing(UnitKind kind)
        {
            if (placing && kind == PlacingKind) { Cancel(); return; }
            if (placing) Cancel();
            if (Castle.Instance != null && Castle.Instance.IsEnded) return;
            if (Stock(kind) <= 0) { Debug.Log($"ยังไม่มี {UnitCatalog.Name(kind)} ในคลัง กด + BUY ก่อน"); return; }
            PlacingKind = kind;
            if (wallRects.Count == 0 && !BuildWalls()) return;
            placing = true;
            ShowGhost(true);
        }

        public void Cancel()
        {
            placing = false;
            ShowGhost(false);
        }

        void Update()
        {
            if (!placing) return;
            if (Castle.Instance != null && Castle.Instance.IsEnded) { Cancel(); return; }

            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame))
            {
                ConsumedClickFrame = Time.frameCount;
                Cancel();
                return;
            }
            if (mouse == null) return;

            bool valid = TryGetSpot(mouse.position.ReadValue(), out Vector3 spot);
            ghost.transform.position = spot;
            ghostMat.color = valid ? ValidColor : InvalidColor;

            if (!mouse.leftButton.wasPressedThisFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return; // คลิกโดน UI
            ConsumedClickFrame = Time.frameCount;
            if (valid) Place(spot);
        }

        bool TryGetSpot(Vector2 screenPos, out Vector3 spot)
        {
            spot = Vector3.zero;
            var cam = Camera.main;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(screenPos);
            var plane = new Plane(Vector3.up, new Vector3(0f, wallTopY, 0f));
            if (!plane.Raycast(ray, out float enter)) return false;
            Vector3 p = ray.GetPoint(enter);
            spot = p;

            if (!ClosestWallPoint(p, out Vector3 q, out float dist) || dist > snapDistance) return false;
            spot = q;
            foreach (var a in Archer.All)
            {
                Vector3 d = a.transform.position - q; d.y = 0f;
                if (d.magnitude < minSpacing) return false;
            }
            return Stock(PlacingKind) > 0;
        }

        void Place(Vector3 spot)
        {
            var kind = PlacingKind;
            int price = Price(kind); // จ่ายไปแล้วตอนซื้อเข้าคลัง
            if (Stock(kind) <= 0) { Cancel(); return; }
            stock[kind] = Stock(kind) - 1;
            SpawnAt(spot, kind, price);
            Cancel();
        }

        /// หยิบจากคลัง 1 ตัว (ซื้อไว้แล้วยังไม่ได้วาง) ใช้กับตึกนักธนูด่าน 4
        public bool TakeFromStock(UnitKind k)
        {
            if (Stock(k) <= 0) return false;
            stock[k] = Stock(k) - 1;
            return true;
        }

        /// สร้างนักธนูที่จุด spot (ไม่ยุ่งกับคลัง/เงิน) spent = เงินที่ลงไป ใช้คิดราคาขาย
        public Archer SpawnAt(Vector3 spot, UnitKind kind, int spent)
        {
            Archer a = archerPrefab != null ? Instantiate(archerPrefab, spot, Quaternion.identity)
                                            : UnitFactory.CreateArcher(spot, kind);
            a.name = $"{UnitCatalog.Name(kind)}_{Count(kind) + 1}";
            if (kind == UnitKind.FrostArcher)
            {
                a.MakeFrost(frostDamageRatio);
                if (archerPrefab != null) UnitLook.ApplyFrostArcher(a.gameObject); // เสื้อฟ้า ผมเหลือง
            }
            a.transform.localScale = Vector3.one * ArcherScale();
            a.SetBaseScale();
            a.TotalSpent = spent;
            a.gameObject.AddComponent<Pickable>();
            return a;
        }

        // ---------- ภาพตอนวาง ----------
        void ShowGhost(bool show)
        {
            if (show && ghost == null) CreateGhost();
            if (ghost != null) ghost.SetActive(show);
            foreach (var l in wallLines) if (l != null) l.enabled = show;
        }

        void CreateGhost()
        {
            ghostMat = UnitFactory.MakeMaterial(ValidColor);

            ghost = new GameObject("ArcherGhost");
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(ghost.transform, false);
            float sc = ArcherScale() * (archerPrefab != null ? UnitFactory.MeasureHeight(archerPrefab.gameObject) / 2f : 1f);
            body.transform.localPosition = Vector3.up * sc;
            body.transform.localScale = new Vector3(0.8f, 1f, 0.8f) * sc;
            body.GetComponent<Renderer>().sharedMaterial = ghostMat;

            // วงระยะยิง
            var ring = NewLine(ghost.transform, "Range", ghostMat, 0.12f, false);
            const int seg = 64;
            ring.positionCount = seg;
            for (int k = 0; k < seg; k++)
            {
                float ang = k * Mathf.PI * 2f / seg;
                ring.SetPosition(k, new Vector3(Mathf.Cos(ang) * Range, 0.05f, Mathf.Sin(ang) * Range));
            }

            // เส้นแนวกำแพงที่วางได้
            var wallMat = UnitFactory.MakeMaterial(WallLineColor);
            foreach (var rect in wallRects)
            {
                var l = NewLine(transform, "WallLine", wallMat, 0.25f, true);
                l.positionCount = 4;
                for (int k = 0; k < 4; k++) l.SetPosition(k, rect[k] + Vector3.up * 0.05f);
                wallLines.Add(l);
            }
        }

        static LineRenderer NewLine(Transform parent, string name, Material mat, float width, bool worldSpace)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = mat;
            l.loop = true;
            l.useWorldSpace = worldSpace;
            l.startWidth = l.endWidth = width;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.receiveShadows = false;
            return l;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = WallLineColor;
            foreach (var rect in wallRects)
                for (int k = 0; k < 4; k++) Gizmos.DrawLine(rect[k], rect[(k + 1) % 4]);
        }
    }
}
