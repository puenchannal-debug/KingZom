using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CastleDefense
{
    /// ส่งตัวละครออกตามเส้นทาง (Soldier / S-Soldier / Bomber) แบบ "กดการ์ด แล้วกดทาง"
    /// - กดการ์ดที่มีตัวในปราสาท -> เข้าโหมดเลือกทาง: แมพมืดลง + ปุ่มทางสีน้ำเงินโผล่หน้าประตูชั้นใน + ป้ายบนจอ
    /// - กดปุ่มทาง = ส่งตัวที่เลือดมากสุด 1 ตัวออกไปทางนั้น กดซ้ำได้เรื่อยๆ (ค้างในโหมดจนตัวในปราสาทหมดหรือกดยกเลิก)
    /// - ยกเลิก: ปุ่ม X / Esc / คลิกขวา / คลิกที่ว่าง / กดการ์ดเดิมซ้ำ
    /// ไอคอนลูกศร (route.png) หมุน/กลับด้านให้อัตโนมัติตามทิศที่เส้นทางออกจากประตูและเลี้ยวไป
    public class SendRoutes : MonoBehaviour
    {
        public static SendRoutes Instance { get; private set; }
        public static bool IsPicking => Instance != null && Instance.picking;
        public static UnitKind PickingKind => Instance != null ? Instance.kind : UnitKind.Soldier;
        /// เฟรมล่าสุดที่ยกเลิกด้วย Esc (ไม่ให้ Esc เดียวกันไปเปิดเมนูหยุด)
        public static int CancelFrame = -1;

        [Tooltip("ปุ่มอยู่หลังประตูเข้ามาทางปราสาทกี่หน่วย")]
        public float buttonInset = 4f;
        [Tooltip("ประตูที่มีหลายเส้นทาง: แยกปุ่มออกข้างกี่หน่วย")]
        public float lateralSpread = 2.6f;

        // สีโหมดเลือก (น้ำเงิน เหมือนกันทุกตัว)
        public static readonly Color PickFill = UiTheme.Hex("1F3F63");
        public static readonly Color PickLine = UiTheme.Hex("8FB8E8");
        public static readonly Color PickGlow = UiTheme.Hex("4F86C6");

        const float BtnSize = 81f, IconSize = 54f;

        class RouteButton
        {
            public int route;
            public RectTransform root;
            public Image glow;
            public RectTransform icon;
            public Text count;
            public Vector3 castle, gate, exitPoint, turnPoint;
        }

        readonly List<RouteButton> buttons = new List<RouteButton>();
        Canvas canvas;
        Image overlay;
        GameObject banner;
        Text bannerUnit;
        bool picking, built;
        UnitKind kind;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (canvas != null) Destroy(canvas.gameObject);
        }

        void Start()
        {
            HideLegacySendButtons();
        }

        /// ปุ่ม SEND สีขาวแบบเก่า (สร้างจากเมนู Setup) -> ซ่อน
        void HideLegacySendButtons()
        {
            var sm = SoldierManager.Instance;
            if (sm == null || sm.routes == null) return;
            foreach (var r in sm.routes)
            {
                if (r == null) continue;
                var t = transform.Find("Btn_" + r.name);
                if (t != null) t.gameObject.SetActive(false);
            }
        }

        // ---------- เรียกจากการ์ด ----------
        /// กดการ์ด: เข้าโหมดเลือกทาง (กดตัวเดิมซ้ำ = ยกเลิก)
        public void Toggle(UnitKind k)
        {
            if (picking && kind == k) { Cancel(); return; }
            Begin(k);
        }

        public bool Begin(UnitKind k)
        {
            var sm = SoldierManager.Instance;
            if (sm == null || sm.Ready(k) == 0 || (Castle.Instance != null && Castle.Instance.IsEnded)) return false;
            if (ArcherPlacer.IsPlacing) ArcherPlacer.Instance.TogglePlacing(ArcherPlacer.Instance.PlacingKind);
            if (!built) Build();
            if (buttons.Count == 0) return false;
            kind = k;
            picking = true;
            UnitSelection.Clear();
            bannerUnit.text = CardName(k);
            UpdateIcons();
            canvas.gameObject.SetActive(true);
            return true;
        }

        public void Cancel()
        {
            picking = false;
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        void Send(int route)
        {
            if (!picking) return;
            var sm = SoldierManager.Instance;
            if (sm != null) sm.SendSoldier(kind, route);
            // ยังอยู่ในโหมดเลือกทาง: กดทางซ้ำ = ส่งเพิ่มทีละตัว (ตัวในปราสาทหมด = ปิดเอง)
            if (sm == null || sm.Ready(kind) == 0) Cancel();
        }

        static string CardName(UnitKind k) =>
            k == UnitKind.Elite ? "S-SOLDIER" : k == UnitKind.Bomber ? "BOMBER" : "SOLDIER";

        // ---------- สร้าง UI ----------
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0f ? v.normalized : v; }

        void Build()
        {
            built = true;
            canvas = HudBar.CreateCanvas("SendRoutes");
            canvas.sortingOrder = 4; // ใต้ HUD (5) ให้การ์ดยังกดได้ แต่อยู่เหนือแมพ / UI หลัก
            var root = (RectTransform)canvas.transform;

            // แมพมืดลง + คลิกที่ว่าง = ยกเลิก
            overlay = UiKit.NewImage(root, "Dim", new Color(0.08f, 0.05f, 0.04f, 0.35f), true);
            UiKit.Stretch(overlay.rectTransform);
            var ob = overlay.gameObject.AddComponent<Button>();
            ob.transition = Selectable.Transition.None;
            ob.onClick.AddListener(Cancel);

            var sm = SoldierManager.Instance;
            if (sm != null && sm.routes != null)
            {
                var perGate = new Dictionary<PathNode, int>();
                foreach (var r in sm.routes)
                    if (r != null && r.nodes != null && r.nodes.Length > 1 && r.nodes[1] != null)
                        perGate[r.nodes[1]] = perGate.TryGetValue(r.nodes[1], out int n) ? n + 1 : 1;

                for (int ri = 0; ri < sm.routes.Length; ri++)
                {
                    var r = sm.routes[ri];
                    var path = sm.RoutePath(ri);
                    if (r == null || r.nodes == null || r.nodes.Length < 2 || r.nodes[1] == null || path.Count < 2) continue;
                    var b = BuildButton(root, ri, path, perGate[r.nodes[1]] > 1);
                    buttons.Add(b);
                }
            }

            BuildBanner(root);
            canvas.gameObject.SetActive(false);
        }

        RouteButton BuildButton(RectTransform parent, int ri, List<Vector3> path, bool shared)
        {
            var b = new RouteButton { route = ri };
            b.castle = path[0];
            b.gate = path[1];
            Vector3 inward = Flat(b.castle - b.gate);
            Vector3 lateral = new Vector3(inward.z, 0f, -inward.x);

            // จุดที่ใช้หาทิศ: ออกจากประตู แล้วเลี้ยวไปทางไหน
            b.exitPoint = b.gate - inward * 4f;
            b.turnPoint = b.exitPoint;
            Vector3 exitDir = path.Count > 2 ? Flat(path[2] - path[1]) : -inward;
            if (exitDir.sqrMagnitude < 0.01f) exitDir = -inward;
            b.exitPoint = b.gate + exitDir * 4f;
            for (int k = 2; k + 1 < path.Count; k++)
            {
                Vector3 seg = Flat(path[k + 1] - path[k]);
                if (seg.sqrMagnitude < 0.01f || Mathf.Abs(Vector3.Dot(seg, exitDir)) > 0.9f) continue;
                b.turnPoint = b.exitPoint + seg * 4f;
                break;
            }

            // ประตูที่มีหลายเส้น: แยกปุ่มไปฝั่งที่เส้นนั้นจะเลี้ยวไป
            float side = 0f;
            if (shared)
            {
                Vector3 turn = Vector3.zero;
                for (int k = 3; k < path.Count && turn.sqrMagnitude < 0.01f; k++) turn = Flat(path[k] - path[2]);
                side = Vector3.Dot(turn, lateral) >= 0f ? 1f : -1f;
            }

            b.root = UiKit.NewRect(parent, "Route_" + ri);
            b.root.sizeDelta = new Vector2(BtnSize, BtnSize);
            var f = b.root.gameObject.AddComponent<WorldFollower>();
            f.worldPoint = b.gate + inward * buttonInset + lateral * side * lateralSpread;
            f.worldOffset = Vector3.up;

            var c = new Vector2(0.5f, 0.5f);
            // แสงเรืองด้านหลัง (เต้นเป็นจังหวะ)
            b.glow = UiKit.NewImage(b.root, "Glow", PickGlow);
            b.glow.sprite = UiTheme.SlicedSprite("glow", new Vector4(48f, 48f, 48f, 48f));
            b.glow.type = Image.Type.Sliced;
            b.glow.pixelsPerUnitMultiplier = 40f / 24f;
            UiKit.Place(b.glow.rectTransform, c, c, Vector2.zero, new Vector2(BtnSize + 48f, BtnSize + 48f));

            var bg = UiTheme.Box(b.root, "Button", PickFill, PickLine, 13f, true);
            UiKit.Stretch(bg.rectTransform);
            UiTheme.HardShadow(bg, 4f, UiTheme.Night);
            var inner = UiTheme.Box(bg.transform, "Inner", new Color(0f, 0f, 0f, 0f), new Color(UiTheme.GoldText.r, UiTheme.GoldText.g, UiTheme.GoldText.b, 0.35f), 9f);
            UiKit.Stretch(inner.rectTransform, 5f);
            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            UiHoverOutline.AddTo(bg.gameObject);
            int route = ri;
            btn.onClick.AddListener(() => Send(route));

            var icon = UiTheme.Icon(bg.transform, "Icon", "route", Color.white);
            UiKit.Place(icon.rectTransform, c, c, Vector2.zero, new Vector2(IconSize, IconSize));
            var sh = icon.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.7f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            b.icon = icon.rectTransform;

            // จำนวนที่พร้อมส่ง (มุมขวาบน)
            var chip = UiTheme.Box(b.root, "Count", UiTheme.WoodDark, PickLine, 13f);
            UiKit.Place(chip.rectTransform, new Vector2(1f, 1f), c, new Vector2(-2f, -2f), new Vector2(30f, 27f));
            b.count = UiTheme.Body(chip.transform, "Text", 17, UiTheme.Cream);
            UiKit.Stretch(b.count.rectTransform);
            return b;
        }

        void BuildBanner(RectTransform root)
        {
            var top = new Vector2(0.5f, 1f);
            var box = UiTheme.Box(root, "Banner", UiTheme.WoodDark, PickLine, 12f, true);
            UiKit.Place(box.rectTransform, top, top, new Vector2(0f, -21f), new Vector2(480f, 66f));
            var glow = box.gameObject.AddComponent<Outline>();
            glow.effectColor = new Color(PickGlow.r, PickGlow.g, PickGlow.b, 0.6f);
            glow.effectDistance = new Vector2(4f, -4f);
            var lay = box.gameObject.AddComponent<HorizontalLayoutGroup>();
            lay.padding = new RectOffset(24, 15, 10, 10);
            lay.spacing = 18f;
            lay.childAlignment = TextAnchor.MiddleCenter;
            lay.childControlWidth = true; lay.childControlHeight = true;
            lay.childForceExpandWidth = false; lay.childForceExpandHeight = false;
            var fit = box.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            var t = UiTheme.Body(box.transform, "Text", 20, UiTheme.CreamDim);
            t.text = "TAP A ROUTE TO SEND";
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            bannerUnit = UiTheme.Title(box.transform, "Unit", 33, PickLine, UiTheme.Night, 0f, Vector2.zero);
            bannerUnit.horizontalOverflow = HorizontalWrapMode.Overflow;

            var x = UiTheme.Box(box.transform, "Cancel", UiTheme.WoodLight, UiTheme.Bronze, 9f, true);
            var xle = x.gameObject.AddComponent<LayoutElement>();
            xle.preferredWidth = 42f; xle.preferredHeight = 42f;
            var xt = UiTheme.Title(x.transform, "X", 26, UiTheme.Cream, UiTheme.Night, 0f, Vector2.zero);
            xt.text = "×";
            UiKit.Stretch(xt.rectTransform);
            var xb = x.gameObject.AddComponent<Button>();
            xb.targetGraphic = x;
            xb.transition = Selectable.Transition.None;
            UiHoverOutline.AddTo(x.gameObject);
            xb.onClick.AddListener(Cancel);
            banner = box.gameObject;
        }

        /// หมุน/กลับด้านไอคอนตามทิศบนจอ
        /// รูปต้นฉบับ: ออกไปทางซ้าย แล้วเลี้ยวขวา (ขึ้นบน)
        void UpdateIcons()
        {
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var b in buttons)
            {
                Vector2 g = cam.WorldToScreenPoint(b.gate);
                Vector2 e = (Vector2)cam.WorldToScreenPoint(b.exitPoint) - g;
                Vector2 t = (Vector2)cam.WorldToScreenPoint(b.turnPoint) - (Vector2)cam.WorldToScreenPoint(b.exitPoint);
                if (e.sqrMagnitude < 0.01f) continue;
                float angle = Mathf.Atan2(e.y, e.x) * Mathf.Rad2Deg - 180f;
                float cross = e.x * t.y - e.y * t.x;        // < 0 = เลี้ยวขวา (เหมือนรูปต้นฉบับ)
                bool mirror = t.sqrMagnitude > 0.01f && cross > 0f;
                b.icon.localScale = new Vector3(1f, mirror ? -1f : 1f, 1f);
                b.icon.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        void Update()
        {
            if (!picking) return;
            var sm = SoldierManager.Instance;
            bool ended = Castle.Instance != null && Castle.Instance.IsEnded;
            if (sm == null || ended || PauseMenu.IsOpen || sm.Ready(kind) == 0) { Cancel(); return; }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame))
            {
                CancelFrame = Time.frameCount;
                ArcherPlacer.ConsumedClickFrame = Time.frameCount;
                Cancel();
                return;
            }

            int ready = sm.Ready(kind);
            float pulse = 0.55f + 0.35f * Mathf.Sin(Time.unscaledTime * 5.5f);
            foreach (var b in buttons)
            {
                b.count.text = ready.ToString();
                var c = PickGlow; c.a = pulse;
                b.glow.color = c;
            }
        }
    }
}
