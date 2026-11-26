using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CastleDefense
{
    /// ระบบบาร์แลกของด่าน 5 (LevelSceneTag สร้างให้อัตโนมัติ)
    /// - ป้ายลอยเหนือช่องเหลืองทุกช่อง: ช่องว่าง = เหรียญ + ราคา / สร้างแล้ว = ชื่อ + สถานะสกิล
    /// - คลิกช่องว่าง -> วงล้อเลือก ARROW / FROST / BOMB (จ่ายตอนเลือก)
    /// - คลิกบาร์แลกที่สร้างแล้ว -> เล็งสกิล (วงเหลือง = ระยะที่เล็งได้) คลิกซ้ายใช้ / คลิกขวาหรือ ESC ยกเลิก
    [DefaultExecutionOrder(-60)] // อ่านคลิกก่อน GameUI จะได้ไม่ไปเลือกตัวละครที่อยู่ใต้เมาส์
    public class BarracksController : MonoBehaviour
    {
        public static BarracksController Instance { get; private set; }
        public static bool IsTargeting => Instance != null && Instance.aiming != null;
        public static bool IsBusy => Instance != null && (Instance.aiming != null || Instance.wheelSpot != null);

        [Tooltip("สร้างบาร์แลกได้สูงสุดกี่หลังต่อด่าน")]
        [Min(1)] public int maxBarracks = 2;

        const float SkillSize = 84f;
        static readonly Color ValidColor = new Color(1f, 0.85f, 0.25f);
        static readonly Color InvalidColor = new Color(1f, 0.25f, 0.2f);
        static readonly BarrackType[] Types = { BarrackType.Arrow, BarrackType.Frost, BarrackType.Bomb };

        Canvas canvas;
        public Transform UiRoot => canvas != null ? canvas.transform : null;

        // ป้ายเหนือช่อง
        class SpotLabel
        {
            public BarrackSpot spot; public GameObject root; public Image bg; public Image coin; public Text main, sub, count;
            // ปุ่มสกิล (หลังสร้างแล้ว) หน้าตาแบบปุ่มสกิล S Soldier
            public GameObject skillRoot; public Image skillBg, charge, icon; public Text skillLabel, readyText; public GameObject readyBadge; public Outline glow;
            public Barrack iconFor;
            // ปุ่มอัปเกรดใต้ปุ่มสกิล + ป้ายขั้น (Lv)
            public Text lvText;
        }
        readonly List<SpotLabel> labels = new List<SpotLabel>();

        // วงล้อ
        BarrackSpot wheelSpot;
        GameObject wheelRoot;
        RectTransform wheelRect;
        WorldFollower wheelFollower;
        readonly Image[] wheelBgs = new Image[3];
        readonly Image[] wheelIcons = new Image[3];
        readonly Text[] wheelNames = new Text[3], wheelPrices = new Text[3];
        int wheelHover = -1;
        const float WheelSize = 330f;
        // วงล้อแบบเรียบ: วงกลมใหญ่แบ่ง 3 ส่วน ARROW บน / FROST ซ้ายล่าง / BOMB ขวาล่าง
        static readonly float[] WheelAngles = { 90f, 210f, 330f };
        static readonly string[] WheelNamesTxt = { "ARROW", "FROST", "BOMB" };
        static readonly string[] WheelIconNames = { "skill_arrowrain", "skill_frost", "skill_bomb" };
        static readonly Color[] WheelColors = { new Color(0.62f, 0.45f, 0.12f), new Color(0.16f, 0.42f, 0.62f), new Color(0.6f, 0.17f, 0.13f) };
        static readonly Color WheelOff = new Color(0.22f, 0.21f, 0.21f);
        static Sprite sectorSprite;

        // เล็งสกิล
        Barrack aiming;
        LineRenderer rangeRing, shape;
        float groundY;

        void Awake() { Instance = this; BarrackSpot.Limit = maxBarracks; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (canvas != null) Destroy(canvas.gameObject);
            if (rangeRing != null) Destroy(rangeRing.gameObject);
            if (shape != null) Destroy(shape.gameObject);
        }

        void Start()
        {
            canvas = HudBar.CreateCanvas("BarracksUI");
            canvas.sortingOrder = 6;
            foreach (var s in BarrackSpot.All) labels.Add(BuildLabel(s));
            BuildWheel();
            rangeRing = NewLine("BarrackSkillRange", 64, true);
            shape = NewLine("BarrackSkillShape", 64, true);
        }

        // ---------- UI ----------
        SpotLabel BuildLabel(BarrackSpot s)
        {
            var l = new SpotLabel { spot = s };
            var bg = UiTheme.Box(canvas.transform, "BarrackLabel_" + s.name, new Color(0.08f, 0.05f, 0.04f, 0.85f), UiTheme.Gold, 10f);
            bg.rectTransform.sizeDelta = new Vector2(170f, 58f);
            var f = bg.gameObject.AddComponent<WorldFollower>();
            f.target = s.transform;
            f.worldOffset = Vector3.up * 1.5f;
            f.pivot = new Vector2(0.5f, 0f);
            l.root = bg.gameObject;
            var t = bg.transform;
            var coin = UiTheme.Icon(t, "Coin", "coin", Color.white);
            UiKit.Place(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(38f, 38f));
            l.main = UiTheme.Title(t, "Main", 22, UiTheme.Price, UiTheme.PriceShadow, 1.5f, new Vector2(2f, -2f));
            UiKit.Place(l.main.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(14f, -4f), new Vector2(130f, 28f));
            l.sub = UiTheme.Body(t, "Sub", 15, UiTheme.Cream);
            UiKit.Place(l.sub.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(14f, 4f), new Vector2(140f, 22f));
            l.bg = bg;
            l.coin = coin;

            // ป้ายจำนวน 0/2 ใต้ป้าย (หน้าตาเดียวกับป้ายจำนวนใต้การ์ดยูนิต)
            var chip = UiTheme.Box(t, "CountChip", UiTheme.WoodDark, UiTheme.Bronze, 5f);
            UiKit.Place(chip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(84f, 26f));
            l.count = UiTheme.Body(chip.transform, "Count", 19, UiTheme.Cream);
            UiKit.Stretch(l.count.rectTransform);
            l.count.transform.parent.SetAsFirstSibling();

            // กดที่ป้ายก็เปิดวงล้อได้ (ตัวหนังสือไม่บังคลิก)
            foreach (var g in bg.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            bg.raycastTarget = true;
            var lb = bg.gameObject.AddComponent<Button>();
            lb.targetGraphic = bg;
            lb.transition = Selectable.Transition.None;
            lb.onClick.AddListener(() =>
            {
                ArcherPlacer.ConsumedClickFrame = Time.frameCount;
                if (aiming != null || l.spot == null || !l.spot.CanBuildAny) return;
                if (wheelSpot == l.spot) CloseWheel(); else OpenWheel(l.spot);
            });

            BuildSkillButton(l);
            return l;
        }

        void BuildSkillButton(SpotLabel l)
        {
            var bg = UiTheme.Box(canvas.transform, "BarrackSkill_" + l.spot.name, UiTheme.WoodDark, UiTheme.GoldText, 7f, true);
            bg.rectTransform.sizeDelta = new Vector2(SkillSize, SkillSize);
            var f = bg.gameObject.AddComponent<WorldFollower>();
            f.target = l.spot.transform;
            f.worldOffset = Vector3.up * 1.5f;
            f.pivot = new Vector2(0.5f, 0f);
            l.skillRoot = bg.gameObject;
            l.skillBg = bg;
            l.glow = bg.gameObject.AddComponent<Outline>();
            l.glow.effectDistance = new Vector2(3f, -3f);

            // แถบชาร์จไล่จากล่างขึ้นบน (สีตามสายบาร์แลก)
            l.charge = UiTheme.ChargeFill(bg, UiTheme.Jade);

            l.icon = UiTheme.Icon(bg.transform, "Icon", "skill", Color.white);
            UiKit.Place(l.icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(54f, 54f));
            var ish = l.icon.gameObject.AddComponent<Shadow>();
            ish.effectColor = new Color(0f, 0f, 0f, 0.75f);
            ish.effectDistance = new Vector2(1.5f, -1.5f);

            l.skillLabel = UiTheme.Body(bg.transform, "Label", 13, UiTheme.Cream);
            UiKit.Place(l.skillLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(SkillSize, 16f));

            // วงตัวเลข = ใช้ได้อีกกี่ครั้ง
            var badge = UiTheme.Box(bg.transform, "Ready", UiTheme.Lacquer, UiTheme.GoldText, 11f);
            UiKit.Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(4f, 4f), new Vector2(22f, 22f));
            l.readyText = UiTheme.Body(badge.transform, "Text", 14, UiTheme.Cream);
            UiKit.Stretch(l.readyText.rectTransform);
            l.readyBadge = badge.gameObject;

            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            UiHoverOutline.AddTo(bg.gameObject);
            btn.onClick.AddListener(() =>
            {
                var b = l.spot != null ? l.spot.Built : null;
                ArcherPlacer.ConsumedClickFrame = Time.frameCount;
                if (b == null || Castle.Instance != null && Castle.Instance.IsEnded) return;
                CloseWheel();
                UnitSelection.Select(b); // โชว์แผงค่าพลัง/อัปเกรดด้วย
                if (aiming == b) { StopAim(); return; } // กดซ้ำ = ยกเลิก
                if (b.SkillReady) StartAim(b);
            });
            // ป้ายขั้น มุมซ้ายบน
            var lv = UiTheme.Box(bg.transform, "Level", UiTheme.WoodDark, UiTheme.GoldText, 6f);
            UiKit.Place(lv.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-6f, 6f), new Vector2(34f, 20f));
            l.lvText = UiTheme.Body(lv.transform, "Text", 13, UiTheme.GoldText);
            l.lvText.raycastTarget = false;
            UiKit.Stretch(l.lvText.rectTransform);

            l.skillRoot.SetActive(false);
        }

        /// รูปชิ้นวงกลม 1 ใน 3 (ชี้ขึ้นบน) ขอบเรียบ มีร่องเล็กๆ คั่นระหว่างชิ้น
        static Sprite SectorSprite()
        {
            if (sectorSprite != null) return sectorSprite;
            const int N = 512;
            float c = (N - 1) * 0.5f, R = N * 0.5f - 2f, gap = 7f, inner = N * 0.13f;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            // เส้นแบ่งชิ้นอยู่ที่มุม +-60 องศาจากแนวตั้ง
            Vector2 nL = new Vector2(Mathf.Cos(Mathf.Deg2Rad * 150f), Mathf.Sin(Mathf.Deg2Rad * 150f)); // ทิศของเส้นซ้าย
            Vector2 nR = new Vector2(Mathf.Cos(Mathf.Deg2Rad * 30f), Mathf.Sin(Mathf.Deg2Rad * 30f));   // ทิศของเส้นขวา
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    Vector2 v = new Vector2(x - c, y - c);
                    float r = v.magnitude;
                    float a = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg; // 90 = บน
                    float edge = R - r;                       // ขอบนอก
                    edge = Mathf.Min(edge, r - inner);        // รูกลางเล็กๆ
                    bool inside = a >= 30f && a <= 150f;
                    float dL = v.x * nL.y - v.y * nL.x;       // ระยะตั้งฉากจากเส้นซ้าย
                    float dR = -(v.x * nR.y - v.y * nR.x);    // ระยะตั้งฉากจากเส้นขวา
                    float side = Mathf.Min(dL, dR) - gap * 0.5f; // ในชิ้น = ระยะเป็นบวกทั้งสองเส้น
                    if (!inside) side = -99f;
                    edge = Mathf.Min(edge, side);
                    byte al = (byte)(Mathf.Clamp01(edge + 0.5f) * 255f);
                    px[y * N + x] = new Color32(255, 255, 255, al);
                }
            tex.SetPixels32(px);
            tex.Apply();
            sectorSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            return sectorSprite;
        }

        void BuildWheel()
        {
            wheelRect = UiKit.NewRect(canvas.transform, "BarrackWheel");
            wheelRect.sizeDelta = new Vector2(WheelSize, WheelSize);
            wheelFollower = wheelRect.gameObject.AddComponent<WorldFollower>();
            wheelFollower.worldOffset = Vector3.up * 2f;
            wheelRoot = wheelRect.gameObject;

            // กันคลิกทะลุลงไปในฉาก (โปร่งใส)
            var block = UiKit.NewImage(wheelRect, "Block", new Color(0f, 0f, 0f, 0f), true);
            UiKit.Stretch(block.rectTransform);

            var sp = SectorSprite();
            for (int i = 0; i < 3; i++)
            {
                var bg = UiKit.NewImage(wheelRect, "Sector_" + WheelNamesTxt[i], WheelColors[i]);
                bg.sprite = sp;
                bg.raycastTarget = false;
                UiKit.Stretch(bg.rectTransform);
                bg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, WheelAngles[i] - 90f);
                wheelBgs[i] = bg;

                float a = WheelAngles[i] * Mathf.Deg2Rad;
                Vector2 at = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * WheelSize * 0.3f;
                var icon = UiTheme.Icon(wheelRect, "Icon_" + WheelNamesTxt[i], WheelIconNames[i], Color.white);
                icon.raycastTarget = false;
                UiKit.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), at + new Vector2(0f, 18f), new Vector2(58f, 58f));
                wheelIcons[i] = icon;
                var name = UiTheme.Body(wheelRect, "Name_" + WheelNamesTxt[i], 19, Color.white);
                name.text = WheelNamesTxt[i];
                name.fontStyle = FontStyle.Bold;
                name.raycastTarget = false;
                UiKit.Place(name.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), at + new Vector2(0f, -22f), new Vector2(120f, 24f));
                wheelNames[i] = name;
                var price = UiTheme.Body(wheelRect, "Price_" + WheelNamesTxt[i], 17, new Color(1f, 1f, 1f, 0.85f));
                price.raycastTarget = false;
                UiKit.Place(price.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), at + new Vector2(0f, -43f), new Vector2(120f, 22f));
                wheelPrices[i] = price;
            }
            wheelRoot.SetActive(false);
        }

        /// เมาส์ชี้ชิ้นไหนของวงล้อ (-1 = ไม่ได้ชี้ / อยู่นอกวง / รูตรงกลาง)
        int WheelSectorUnderMouse(Vector2 mouse, out bool insideWheel)
        {
            insideWheel = false;
            if (wheelRect == null) return -1;
            var corners = new Vector3[4];
            wheelRect.GetWorldCorners(corners); // canvas แบบ Overlay -> เป็นพิกเซลบนจอ
            Vector2 center = (corners[0] + corners[2]) * 0.5f;
            float radius = (corners[2].x - corners[0].x) * 0.5f;
            Vector2 d = mouse - center;
            float r = d.magnitude;
            insideWheel = r <= radius;
            if (!insideWheel || r < radius * 0.13f) return -1;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            int best = -1; float bestDiff = 999f;
            for (int i = 0; i < 3; i++)
            {
                float diff = Mathf.Abs(Mathf.DeltaAngle(ang, WheelAngles[i]));
                if (diff < bestDiff) { bestDiff = diff; best = i; }
            }
            return best;
        }

        LineRenderer NewLine(string name, int points, bool loop)
        {
            var go = new GameObject(name);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.positionCount = points;
            lr.widthMultiplier = 0.25f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        // ---------- วงล้อ ----------
        void OpenWheel(BarrackSpot s)
        {
            wheelSpot = s;
            wheelFollower.target = s.transform;
            wheelRoot.SetActive(true);
            RefreshWheel();
        }

        void CloseWheel()
        {
            wheelSpot = null;
            if (wheelRoot != null) wheelRoot.SetActive(false);
        }

        void RefreshWheel()
        {
            if (wheelSpot == null) return;
            for (int i = 0; i < 3; i++)
            {
                var t = Types[i];
                bool can = wheelSpot.CanBuild(t);
                Color c = can ? WheelColors[i] : WheelOff;
                if (can && i == wheelHover) c = Color.Lerp(c, Color.white, 0.25f); // ชี้ = สว่างขึ้น
                wheelBgs[i].color = c;
                wheelIcons[i].color = can ? Color.white : new Color(1f, 1f, 1f, 0.4f);
                wheelNames[i].color = can ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                wheelPrices[i].text = BarrackSpot.IsTypeAllowed(t) ? wheelSpot.PriceOf(t) + " G" : (t == BarrackType.Arrow ? "NEED ARCHER" : t == BarrackType.Frost ? "NEED FROST" : "NEED BOMBER"); // ไม่ได้พายูนิตสายนี้มา
                wheelPrices[i].color = can ? new Color(1f, 1f, 1f, 0.9f) : new Color(1f, 0.55f, 0.5f, 0.8f); // เงินไม่พอ = แดงจาง
                float sc = can && i == wheelHover ? 1.04f : 1f;
                wheelBgs[i].rectTransform.localScale = Vector3.one * sc;
            }
        }

        void Choose(BarrackType t)
        {
            if (wheelSpot == null) return;
            if (wheelSpot.Build(t)) CloseWheel();
            ArcherPlacer.ConsumedClickFrame = Time.frameCount;
        }

        // ---------- เล็งสกิล ----------
        void StartAim(Barrack b)
        {
            aiming = b;
            var wm = WaveManager.Instance;
            groundY = wm != null && wm.castleNode != null ? wm.castleNode.Position.y : b.transform.position.y;
            Circle(rangeRing, b.transform.position, b.skillRange, b.SkillColor, 0.95f);
            rangeRing.widthMultiplier = 0.45f;
        }

        void StopAim()
        {
            aiming = null;
            if (rangeRing != null) rangeRing.enabled = false;
            if (shape != null) shape.enabled = false;
        }

        void Circle(LineRenderer lr, Vector3 c, float r, Color col, float alpha)
        {
            lr.enabled = true;
            lr.loop = true;
            lr.positionCount = 64;
            col.a = alpha;
            lr.sharedMaterial = Highlight.Ghost(col);
            for (int i = 0; i < 64; i++)
            {
                float a = i * Mathf.PI * 2f / 64f;
                lr.SetPosition(i, new Vector3(c.x + Mathf.Cos(a) * r, groundY + 0.2f, c.z + Mathf.Sin(a) * r));
            }
        }

        void Rect(LineRenderer lr, Vector3 c, Vector3 dir, Vector2 size, Color col)
        {
            lr.enabled = true;
            lr.loop = true;
            lr.positionCount = 4;
            col.a = 0.9f;
            lr.sharedMaterial = Highlight.Ghost(col);
            dir.y = 0f; dir.Normalize();
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            Vector3 h = dir * size.y * 0.5f, w = side * size.x * 0.5f;
            Vector3 up = Vector3.up * (groundY + 0.2f - c.y);
            lr.SetPosition(0, c + h + w + up);
            lr.SetPosition(1, c + h - w + up);
            lr.SetPosition(2, c - h - w + up);
            lr.SetPosition(3, c - h + w + up);
        }

        bool MousePoint(out Vector3 p)
        {
            p = default;
            var cam = Camera.main;
            var mouse = Mouse.current;
            if (cam == null || mouse == null) return false;
            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var plane = new Plane(Vector3.up, new Vector3(0f, groundY, 0f));
            if (!plane.Raycast(ray, out float enter)) return false;
            p = ray.GetPoint(enter);
            return true;
        }

        void UpdateAim(Mouse mouse, Keyboard kb, bool overUI)
        {
            if (aiming == null) return;
            if (!aiming.SkillReady) { StopAim(); return; }
            bool cancel = (kb != null && kb.escapeKey.wasPressedThisFrame) || mouse.rightButton.wasPressedThisFrame;
            if (cancel) { ArcherPlacer.ConsumedClickFrame = Time.frameCount; StopAim(); return; }

            if (!MousePoint(out Vector3 p)) { shape.enabled = false; return; }
            float laneDist = LaneMap.DistanceToLane(p, out Vector3 _, out Vector3 laneDir);
            bool onRoad = laneDist <= LaneMap.HalfWidthAt(p) + 0.5f;
            bool valid = aiming.InSkillRange(p) && (aiming.type == BarrackType.Arrow || onRoad);
            Color c = valid ? aiming.SkillColor : InvalidColor;
            shape.widthMultiplier = 0.4f;
            switch (aiming.type)
            {
                case BarrackType.Arrow: Circle(shape, p, aiming.RainRadius, c, 0.9f); break;
                case BarrackType.Frost: Rect(shape, p, laneDir, aiming.frostSize, c); break;
                default: Circle(shape, p, aiming.bombRadius, c, 0.9f); break;
            }

            if (!mouse.leftButton.wasPressedThisFrame || overUI) return;
            ArcherPlacer.ConsumedClickFrame = Time.frameCount;
            if (!valid) return;
            Vector3 at = new Vector3(p.x, groundY, p.z);
            if (aiming.type != BarrackType.Arrow) { at = LaneMap.Clamp(at); at.y = groundY; } // กับดัก / น้ำแข็ง อยู่บนทางเดินเท่านั้น
            aiming.Cast(at, laneDir);
            StopAim();
        }

        // ---------- ทุกเฟรม ----------
        void Update()
        {
            if (canvas == null) return;
            bool started = LoadoutScreen.Instance == null || LoadoutScreen.Instance.IsConfirmed;
            bool ended = Castle.Instance != null && Castle.Instance.IsEnded;
            canvas.enabled = started;
            RefreshLabels();
            if (!started || ended || PauseMenu.IsOpen) { CloseWheel(); StopAim(); return; }

            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (mouse == null) return;
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (aiming != null) { UpdateAim(mouse, kb, overUI); return; }

            if (wheelSpot != null)
            {
                wheelHover = WheelSectorUnderMouse(mouse.position.ReadValue(), out bool inWheel);
                RefreshWheel();
                if (kb != null && kb.escapeKey.wasPressedThisFrame) { ArcherPlacer.ConsumedClickFrame = Time.frameCount; CloseWheel(); return; }
                if (mouse.rightButton.wasPressedThisFrame) { CloseWheel(); return; }
                if (inWheel)
                {
                    if (mouse.leftButton.wasPressedThisFrame)
                    {
                        ArcherPlacer.ConsumedClickFrame = Time.frameCount;
                        if (wheelHover >= 0) Choose(Types[wheelHover]);
                    }
                    return;
                }
            }

            if (!mouse.leftButton.wasPressedThisFrame || overUI) return;
            if (ArcherPlacer.IsPlacing || BomberDeploy.IsDragging || DummySkill.IsDragging || SendRoutes.IsPicking) return;
            if (ArcherPlacer.ConsumedClickFrame == Time.frameCount) return;
            var cam = Camera.main;
            if (cam == null) return;

            Pickable hit = Pickable.Raycast(cam.ScreenPointToRay(mouse.position.ReadValue()));
            BarrackSpot spot = hit != null ? hit.GetComponentInParent<BarrackSpot>() : null;
            if (spot == null) { CloseWheel(); return; }

            ArcherPlacer.ConsumedClickFrame = Time.frameCount; // คลิกนี้เป็นของบาร์แลก
            if (!spot.IsBuilt) { if (spot.CanBuildAny) OpenWheel(spot); return; }
            CloseWheel();
            UnitSelection.Select(spot.Built); // คลิกบาร์แลก = เลือก -> แผงขวาบน (ค่าพลัง + UPGRADE) แบบเดียวกับนักธนู / ใช้สกิลที่ปุ่มสกิล
        }

        void RefreshLabels()
        {
            BarrackSpot.Limit = maxBarracks;
            int built = BarrackSpot.BuiltCount;
            bool full = built >= maxBarracks;
            bool noUnit = !BarrackSpot.AnyTypeAllowed; // ไม่ได้พา Archer / Frost Archer / Bomber มาเลย
            foreach (var l in labels)
            {
                if (l.spot == null) { if (l.root != null) l.root.SetActive(false); if (l.skillRoot != null) l.skillRoot.SetActive(false); continue; }
                var b = l.spot.Built;
                bool showLabel = b == null && wheelSpot != l.spot;
                if (l.root.activeSelf != showLabel) l.root.SetActive(showLabel);
                if (l.skillRoot.activeSelf != (b != null)) l.skillRoot.SetActive(b != null);

                if (b == null)
                {
                    l.count.text = $"{built}/{maxBarracks}";
                    l.main.text = l.spot.MinPrice + "+";
                    if (full || noUnit)
                    {
                        UiTheme.SetBox(l.bg, new Color(0.12f, 0.1f, 0.09f, 0.85f), UiTheme.Line);
                        l.coin.color = new Color(0.5f, 0.5f, 0.5f);
                        l.main.color = UiTheme.Muted;
                        l.sub.text = full ? "LIMIT REACHED" : "BRING A UNIT";
                        l.sub.color = UiTheme.Muted;
                    }
                    else
                    {
                        UiTheme.SetBox(l.bg, new Color(0.08f, 0.05f, 0.04f, 0.85f), UiTheme.Gold);
                        l.coin.color = Color.white;
                        l.main.color = UiTheme.Price;
                        l.sub.text = "BUILD BARRACK";
                        l.sub.color = UiTheme.Cream;
                    }
                    continue;
                }
                RefreshSkillButton(l, b);
            }
        }

        void RefreshSkillButton(SpotLabel l, Barrack b)
        {
            if (l.iconFor != b)
            {
                l.iconFor = b;
                l.icon.sprite = UiTheme.Sprite(b.SkillIcon);
                l.icon.preserveAspect = true;
                Color c = b.SkillColor;
                l.charge.color = new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, 0.95f);
                l.glow.effectColor = new Color(c.r, c.g, c.b, 0.85f);
            }
            int ready = b.ReadyCharges;
            float left = b.CooldownLeft;
            l.readyBadge.SetActive(b.MaxCharges > 1 || ready > 0);
            l.readyText.text = ready.ToString();
            l.charge.fillAmount = left > 0f ? 1f - Mathf.Clamp01(left / Mathf.Max(1f, b.Cooldown)) : 1f;
            bool can = ready > 0;
            if (aiming == b) l.skillLabel.text = "AIM...";
            else if (can) l.skillLabel.text = b.SkillName;
            else l.skillLabel.text = $"{Mathf.CeilToInt(left)}s";
            UiTheme.SetBox(l.skillBg, UiTheme.WoodDark, can ? UiTheme.GoldText : UiTheme.Bronze);
            l.glow.enabled = can;
            l.icon.color = can ? Color.white : new Color(1f, 1f, 1f, 0.55f);

            l.lvText.text = "Lv" + b.Level;
        }
    }
}
