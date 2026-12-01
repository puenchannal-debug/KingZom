using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CastleDefense
{
    /// ส่ง Bomber / Soldier II ด้วยการลาก: กดค้างที่การ์ดแล้วลากออกมา
    /// -> มีวงกลมจุดวาง 4 จุด อยู่หลังประตูชั้นใน (ฝั่งในปราสาท) 1 จุด = 1 เส้นทาง
    ///    ประตูกลาง 2 จุด (ซ้าย = ไปวนซ้าย, ขวา = ไปวนขวา) / ประตูซ้าย 1 จุด / ประตูขวา 1 จุด
    /// -> แต่ละจุดมีลูกศรวิ่ง "ขาออก" ทิศเดียว เฉพาะช่วงต้นทาง ให้รู้ว่าออกไปเลี้ยวทางไหน
    /// -> ปล่อยเมาส์ในวงกลม = Bomber 1 ตัวเดินเส้นนั้น / ปล่อยนอกวง = ยกเลิก
    public class BomberDeploy : MonoBehaviour
    {
        public static BomberDeploy Instance { get; private set; }
        public static bool IsDragging => Instance != null && Instance.dragging;

        [Tooltip("จุดวางอยู่หลังประตูเข้ามาทางปราสาทกี่หน่วย")]
        public float zoneInset = 4f;
        [Tooltip("รัศมีวงกลมจุดวาง")]
        public float zoneRadius = 2f;
        [Tooltip("ความยาวลูกศรนำทางจากประตูออกไป")]
        public float previewLength = 24f;
        [Tooltip("ระยะห่างระหว่างลูกศร")]
        public float arrowSpacing = 2.5f;
        [Tooltip("ความเร็วลูกศรวิ่ง (หน่วย/วินาทีจริง)")]
        public float arrowSpeed = 6f;

        static readonly Color[] RouteColors =
        {
            new Color(0.2f, 0.9f, 1f), new Color(1f, 0.35f, 0.9f), new Color(0.5f, 1f, 0.3f), new Color(1f, 0.85f, 0.2f),
        };

        class Zone
        {
            public int route;
            public Vector3 center;
            public LineRenderer ring;
            public readonly List<Vector3> pts = new List<Vector3>();   // ทางนำ (เริ่มที่จุดวาง ออกนอกประตู)
            public readonly List<float> cum = new List<float>();
            public float length;
            public readonly List<LineRenderer> arrows = new List<LineRenderer>();
        }

        readonly List<Zone> zones = new List<Zone>();
        bool dragging;
        /// ประเภทที่กำลังลากอยู่ (Bomber / Elite)
        public UnitKind Kind { get; private set; } = UnitKind.Bomber;
        int hoverRoute = -1;
        float phase;
        float groundY;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        // ---------- เรียกจากการ์ด Bomber ----------
        public bool Begin(UnitKind kind)
        {
            var sm = SoldierManager.Instance;
            if (sm == null || sm.Ready(kind) == 0 || (Castle.Instance != null && Castle.Instance.IsEnded)) return false;
            Kind = kind;
            if (zones.Count == 0) BuildZones();
            if (zones.Count == 0) return false;
            dragging = true;
            hoverRoute = -1;
            SetVisible(true);
            return true;
        }

        public void End(bool overUI)
        {
            if (!dragging) return;
            dragging = false;
            SetVisible(false);
            if (!overUI && hoverRoute >= 0 && SoldierManager.Instance != null)
                SoldierManager.Instance.SendSoldier(Kind, hoverRoute);
            hoverRoute = -1;
        }

        // ---------- สร้างจุดวาง ----------
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0f ? v.normalized : v; }

        void BuildZones()
        {
            var sm = SoldierManager.Instance;
            if (sm == null || sm.routes == null) return;
            groundY = sm.castleNode != null ? sm.castleNode.Position.y : 0f;

            // นับว่าประตูไหนมีกี่เส้นทาง
            var perGate = new Dictionary<PathNode, int>();
            foreach (var r in sm.routes)
                if (r.nodes != null && r.nodes.Length > 1 && r.nodes[1] != null)
                    perGate[r.nodes[1]] = perGate.TryGetValue(r.nodes[1], out int n) ? n + 1 : 1;

            for (int ri = 0; ri < sm.routes.Length; ri++)
            {
                var path = sm.RoutePath(ri);
                var nodes = sm.routes[ri].nodes;
                if (path.Count < 3 || nodes == null || nodes.Length < 3 || nodes[1] == null) continue;

                Vector3 castle = path[0], gate = path[1];
                Vector3 inward = Flat(castle - gate);
                Vector3 lateral = new Vector3(inward.z, 0f, -inward.x);

                // ประตูที่มีหลายเส้น: แยกจุดวางไปฝั่งที่เส้นนั้นจะเลี้ยวไป
                float side = 0f;
                if (perGate[nodes[1]] > 1)
                {
                    Vector3 turn = Vector3.zero;
                    for (int k = 3; k < path.Count && turn.sqrMagnitude < 0.01f; k++) turn = Flat(path[k] - path[2]);
                    side = Vector3.Dot(turn, lateral) >= 0f ? 1f : -1f;
                }
                float lateralOff = side * zoneRadius * 1.2f;

                var z = new Zone { route = ri };
                z.center = gate + inward * zoneInset + lateral * lateralOff;
                z.center.y = groundY + 0.2f;

                // ทางนำ: จุดวาง -> ประตู -> ออกไปตามเส้นทางจนครบ previewLength (เยื้องข้างเดียวกับจุดวาง)
                z.pts.Add(z.center);
                float len = 0f;
                for (int k = 1; k < path.Count && len < previewLength; k++)
                {
                    Vector3 p = path[k] + lateral * lateralOff * 0.6f;
                    p.y = groundY + 0.2f;
                    float seg = Vector3.Distance(z.pts[z.pts.Count - 1], p);
                    if (len + seg > previewLength)
                    {
                        p = Vector3.Lerp(z.pts[z.pts.Count - 1], p, (previewLength - len) / seg);
                        seg = previewLength - len;
                    }
                    z.pts.Add(p);
                    len += seg;
                }
                z.cum.Add(0f);
                for (int k = 1; k < z.pts.Count; k++) z.cum.Add(z.cum[k - 1] + Vector3.Distance(z.pts[k - 1], z.pts[k]));
                z.length = z.cum[z.cum.Count - 1];

                z.ring = NewLine("BomberZone_" + ri, 48, true);
                for (int k = 0; k < 48; k++)
                {
                    float a = k * Mathf.PI * 2f / 48;
                    z.ring.SetPosition(k, z.center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * zoneRadius);
                }
                int count = Mathf.Max(1, Mathf.FloorToInt(z.length / arrowSpacing));
                for (int k = 0; k < count; k++) z.arrows.Add(NewLine($"BomberArrow_{ri}_{k}", 3, false));
                zones.Add(z);
            }
        }

        LineRenderer NewLine(string name, int points, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.positionCount = points;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        void SetVisible(bool on)
        {
            foreach (var z in zones)
            {
                z.ring.enabled = on;
                foreach (var a in z.arrows) a.enabled = on;
            }
        }

        bool PointAt(Zone z, float dist, out Vector3 pos, out Vector3 dir)
        {
            pos = Vector3.zero; dir = Vector3.forward;
            for (int i = 1; i < z.pts.Count; i++)
            {
                if (dist > z.cum[i]) continue;
                float seg = z.cum[i] - z.cum[i - 1];
                float t = seg > 0f ? (dist - z.cum[i - 1]) / seg : 0f;
                pos = Vector3.Lerp(z.pts[i - 1], z.pts[i], t);
                dir = Flat(z.pts[i] - z.pts[i - 1]);
                return true;
            }
            return false;
        }

        void Update()
        {
            if (!dragging) return;
            if (Castle.Instance != null && Castle.Instance.IsEnded) { End(true); return; }

            // จุดวางที่เมาส์อยู่ข้างใน
            hoverRoute = -1;
            var mouse = Mouse.current;
            var cam = Camera.main;
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (mouse != null && cam != null && !overUI)
            {
                Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                var plane = new Plane(Vector3.up, new Vector3(0f, groundY, 0f));
                if (plane.Raycast(ray, out float enter))
                {
                    Vector3 p = ray.GetPoint(enter);
                    float best = zoneRadius * 1.3f;
                    foreach (var z in zones)
                    {
                        float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(z.center.x, z.center.z));
                        if (d < best) { best = d; hoverRoute = z.route; }
                    }
                }
            }

            phase += Time.unscaledDeltaTime * arrowSpeed;
            foreach (var z in zones)
            {
                bool hot = z.route == hoverRoute;
                Color c = RouteColors[z.route % RouteColors.Length];
                c.a = hot ? 1f : hoverRoute < 0 ? 0.75f : 0.3f;
                var mat = Highlight.Ghost(c);
                z.ring.sharedMaterial = mat;
                z.ring.startWidth = z.ring.endWidth = hot ? 0.35f : 0.2f;

                float size = hot ? 1.1f : 0.8f;
                for (int k = 0; k < z.arrows.Count; k++)
                {
                    var a = z.arrows[k];
                    float dist = Mathf.Repeat(k * arrowSpacing + phase, z.length);
                    if (!PointAt(z, dist, out Vector3 pos, out Vector3 dir)) continue;
                    Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                    // ลูกศรรูปตัว V ชี้ออกไปทางที่จะเดิน
                    a.SetPosition(0, pos - dir * size + right * size * 0.7f);
                    a.SetPosition(1, pos);
                    a.SetPosition(2, pos - dir * size - right * size * 0.7f);
                    a.startWidth = a.endWidth = hot ? 0.3f : 0.2f;
                    a.sharedMaterial = mat;
                }
            }

            // คลิกขวา / ESC = ยกเลิก
            var kb = Keyboard.current;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame))
            {
                ArcherPlacer.ConsumedClickFrame = Time.frameCount;
                End(true);
            }
        }
    }
}
