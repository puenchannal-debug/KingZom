using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CastleDefense
{
    /// HUD ทั้งหมดของหน้าเล่น ธีม "FINAL" (UiTheme: ไม้ลงรัก + ขอบทอง + ลายทันชอง + กรอบหลังคาศาลา)
    /// ตำแหน่งอิงจอ 1920x1080 (= mockup 1280x718 x 1.5)
    /// - ซ้ายบน: ป้าย WAVE n / ทั้งหมด ในกรอบหลังคา
    /// - ขอบซ้ายจอ: แผงเลือดทหารแนวตั้ง (S-Soldier ก่อน แล้ว Soldier) รูปหน้า + หลอดเลือดแนวตั้ง + % (คลิก = เลือก)
    ///   ทหารเยอะเกิน 6 ตัว = แผงขยายเป็น 2 คอลัมน์
    /// - เหนือการ์ด S-Soldier: ปุ่มสกิล 1 ปุ่ม (กดค้างแล้วลากไปวางบนทาง) เติมสีเขียวตามคูลดาวน์
    /// - กลางล่าง: ปุ่ม START / SKIP TO WAVE (+G) ในกรอบหลังคา + กล่องเงิน
    /// - ซ้ายล่าง: การ์ดตัวละครที่เลือกลงด่าน (สูงสุด 4) ป้ายบน = มี/สูงสุด, ล่าง = ราคา
    ///   คลิก = ซื้อ (Archer = วางบนกำแพง) / Bomber, Soldier II: กดค้างแล้วลาก = ส่งออกไป
    /// - ขวาล่าง: ช่องไอเทม (ร้านค้า + กระเป๋ารวมกัน) ขนาดเท่าการ์ด
    ///   มี 0 ชิ้น -> คลิก = ซื้อ 1 ชิ้น / มีแล้ว -> คลิก = ใช้
    ///   Repair Kit / Metal Door ใช้กับประตูที่เลือกอยู่ (คลิกประตูก่อน)
    /// - ขวาบน: ปุ่ม SPEED + ปุ่ม Settings (เปิดเมนูเดียวกับ ESC)
    /// ตอนไม่ได้กด Play: HudPreview (Editor) เรียก BuildPreview() ให้เห็นหน้าตาในหน้า Game
    public class HudBar : MonoBehaviour
    {
        public static HudBar Instance { get; private set; }

        [Tooltip("ตัวเลขสูงสุดที่แสดงในช่องไอเทม (x/10)")]
        public int itemCap = 10;

        static readonly Color Dim = new Color(0.5f, 0.5f, 0.5f, 1f);

        // ขนาด/ตำแหน่ง (หน่วยจอ 1920x1080)
        const float CardSize = 156f, CardGap = 18f, EdgeX = 30f, CardBottom = 12f;
        const float ChipW = 84f, ChipH = 26f;
        const float BarHeight = 156f;
        const float SkillSize = 69f;
        const float BuyW = 105f, BuyH = 33f;
        const float SelectLift = 15f;

        class Card
        {
            public UnitKind kind;
            public Image image;
            public Text count, price, ready;
            public UiHoverOutline hover;
            public Image glow;
            public GameObject buy;
            public Sprite normal, gray;
            public Vector2 basePos;
        }

        enum Item { RepairKit, HealCommon, HealRare, MetalDoor }

        class Slot
        {
            public Item item;
            public Image image;
            public Text count, price, hint;
            public float hintUntil;
            public GameObject buy;
            public Sprite normal, gray;
        }

        class Entry
        {
            public Image bg, ring, face, fill;
            public Text pct;
            public GameObject badge, outTag;
            public Soldier soldier;
        }

        class Skill
        {
            public Image bg, charge;
            public Text label, readyText;
            public GameObject readyBadge;
            public Outline glow;
            public Soldier soldier;
        }

        readonly List<Card> cards = new List<Card>();
        readonly List<Slot> slots = new List<Slot>();
        readonly List<Entry> entries = new List<Entry>();
        readonly List<Soldier> tmp = new List<Soldier>();
        readonly List<Soldier> roster = new List<Soldier>();
        readonly List<bool> rosterHome = new List<bool>();
        Skill skill;
        GridLayoutGroup rosterGrid;
        GameObject rosterBox;
        Canvas canvas;
        RectTransform root;
        Text goldText, waveText, waveTotal, callLabel, callBonus, speedLabel, hintText;
        GameObject callButton;
        RectTransform buyCursor;
        Text buyCursorHint;
        bool built;

        static readonly System.Comparison<Soldier> ByHpDesc = (a, b) => b.Health.CurrentHP.CompareTo(a.Health.CurrentHP);

        void Awake()
        {
            if (Application.isPlaying) Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (LoadoutScreen.Instance != null) LoadoutScreen.Instance.OnConfirmed -= Build;
            if (Application.isPlaying && canvas != null && canvas.gameObject != gameObject) Destroy(canvas.gameObject);
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            canvas = CreateCanvas("HudBar");
            root = (RectTransform)canvas.transform;
            canvas.gameObject.SetActive(false); // โชว์หลังกด START ที่หน้าเลือกตัว
            var ls = LoadoutScreen.Instance;
            if (ls != null && !ls.IsConfirmed) ls.OnConfirmed += Build;
            else Build();
        }

        /// Canvas ของ HUD (แยกจาก UI หลัก ให้สเกลตามจอ 1920x1080)
        public static Canvas CreateCanvas(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 5; // เหนือ UI หลัก (0) แต่ต่ำกว่าแผงประตู / รางวัล / Pause / หน้าเลือกตัว
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return c;
        }

        static IReadOnlyList<UnitKind> LoadoutKinds()
        {
            if (LoadoutScreen.Instance != null) return LoadoutScreen.Instance.Selected;
            return new[] { UnitKind.Soldier, UnitKind.Archer };
        }

        void Build()
        {
            if (built) return;
            built = true;
            canvas.gameObject.SetActive(true);
            BuildAll(LoadoutKinds(), false);
        }

        /// หน้าตาตัวอย่างตอนไม่ได้กด Play (เรียกจาก Editor) ใช้ GameObject นี้เป็น Canvas
        public void BuildPreview()
        {
            canvas = GetComponent<Canvas>();
            root = (RectTransform)transform;
            BuildAll(new[] { UnitKind.Soldier, UnitKind.Elite, UnitKind.Bomber, UnitKind.Archer }, true);
            FillPreview();
        }

        void BuildAll(IReadOnlyList<UnitKind> kinds, bool preview)
        {
            BuildBottomBar();
            for (int i = 0; i < kinds.Count && i < 4; i++) BuildCard(kinds[i], i, preview);
            BuildSlot(Item.RepairKit, 0, "item_repair", preview);
            BuildSlot(Item.HealCommon, 1, "item_heal", preview);
            BuildSlot(Item.HealRare, 2, "item_heal2", preview);
            BuildSlot(Item.MetalDoor, 3, "item_door", preview);
            BuildMoney();
            BuildCallButton(preview);
            BuildTopLeft();
            BuildTopRight(preview);
            BuildRoster(preview);
            BuildSkill(preview);
            if (!preview) BuildBuyCursor();
        }

        // ---------- ตัวช่วย ----------
        Button MakeButton(Graphic g, UnityEngine.Events.UnityAction onClick, bool preview)
        {
            g.raycastTarget = true;
            var btn = g.gameObject.AddComponent<Button>();
            btn.targetGraphic = g;
            btn.transition = Selectable.Transition.None;
            if (!preview)
            {
                if (onClick != null) btn.onClick.AddListener(onClick);
                UiHoverOutline.AddTo(g.gameObject);
            }
            return btn;
        }

        /// ข้อความแบบเดิม (Fredoka ขาว ขอบเข้ม) ใช้กับข้อความแนะนำที่ลอยบนแมพ
        Text NewLabel(Transform parent, string name, int size, float outline) => UiStyle.Label(parent, name, size, outline);

        /// ป้ายจำนวน (มี/สูงสุด) กล่องไม้เข้มขอบทองแดง ลอยเหนือขอบบน
        Text CountChip(Transform parent)
        {
            var chip = UiTheme.Box(parent, "CountChip", UiTheme.WoodDark, UiTheme.Bronze, 5f);
            UiKit.Place(chip.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(ChipW, ChipH));
            var t = UiTheme.Body(chip.transform, "Count", 19, UiTheme.Cream);
            UiKit.Stretch(t.rectTransform);
            return t;
        }

        // ---------- บาร์ล่าง ----------
        void BuildBottomBar()
        {
            var bar = UiKit.NewImage(root, "BottomBar", UiTheme.Wood);
            var r = bar.rectTransform;
            r.anchorMin = new Vector2(0f, 0f); r.anchorMax = new Vector2(1f, 0f); r.pivot = new Vector2(0.5f, 0f);
            r.offsetMin = Vector2.zero; r.offsetMax = new Vector2(0f, BarHeight);
            var gold = UiKit.NewImage(bar.transform, "GoldEdge", UiTheme.Gold);
            UiKit.Place(gold.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            gold.rectTransform.anchorMin = new Vector2(0f, 1f); gold.rectTransform.anchorMax = new Vector2(1f, 1f);
            gold.rectTransform.sizeDelta = new Vector2(0f, 4f);
            var stripe = UiTheme.Stripe(bar.transform, "Stripe", 9f);
            stripe.rectTransform.anchorMin = new Vector2(0f, 1f); stripe.rectTransform.anchorMax = new Vector2(1f, 1f);
            stripe.rectTransform.pivot = new Vector2(0.5f, 1f);
            stripe.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            stripe.rectTransform.sizeDelta = new Vector2(0f, 9f);
        }

        // ---------- การ์ดตัวละคร (ซ้ายล่าง) ----------
        static string CardSprite(UnitKind k)
        {
            switch (k)
            {
                case UnitKind.Soldier: return "card_soldier";
                case UnitKind.Elite: return "card_elite";
                case UnitKind.Bomber: return "card_bomber";
                case UnitKind.FrostArcher: return "card_frost";
                default: return "card_archer";
            }
        }

        static string CardName(UnitKind k)
        {
            switch (k)
            {
                case UnitKind.Soldier: return "SOLDIER";
                case UnitKind.Elite: return "S-SOLDIER";
                case UnitKind.Bomber: return "BOMBER";
                case UnitKind.FrostArcher: return "FROST";
                default: return "ARCHER";
            }
        }

        void BuildCard(UnitKind kind, int index, bool preview)
        {
            var bl = Vector2.zero;
            var pos = new Vector2(EdgeX + index * (CardSize + CardGap), CardBottom);
            // แสงเรืองสีน้ำเงินตอนเลือกตัวนี้เพื่อส่ง (อยู่หลังการ์ด)
            var glow = UiKit.NewImage(root, "CardGlow_" + kind, SendRoutes.PickGlow);
            glow.sprite = UiTheme.SlicedSprite("glow", new Vector4(48f, 48f, 48f, 48f));
            glow.type = Image.Type.Sliced;
            glow.pixelsPerUnitMultiplier = 40f / 22f;
            UiKit.Place(glow.rectTransform, bl, bl, pos - new Vector2(22f, 22f), new Vector2(CardSize + 44f, CardSize + 44f));
            glow.gameObject.SetActive(false);

            var img = UiTheme.Icon(root, "Card_" + kind, CardSprite(kind), Color.white);
            UiKit.Place(img.rectTransform, bl, bl, pos, new Vector2(CardSize, CardSize));
            var card = new Card { kind = kind, image = img, glow = glow, basePos = pos, normal = img.sprite };
            card.gray = UiTheme.Sprite(CardSprite(kind) + "_gray");

            MakeButton(img, () => OnCardClicked(kind), preview);
            if (!preview) card.hover = img.GetComponent<UiHoverOutline>();

            var top = new Vector2(0.5f, 1f);
            // ชื่อบนหลังคา
            var n = UiTheme.Title(img.transform, "Name", 18, Color.white, Color.black, 2f, Vector2.zero);
            n.text = CardName(kind);
            UiKit.Place(n.rectTransform, top, top, new Vector2(0f, -4f), new Vector2(CardSize, 26f));

            card.count = CountChip(img.transform);

            // ราคา (ล่างการ์ด)
            card.price = UiTheme.PriceLabel(img.transform, "Price", 33);
            UiKit.Place(card.price.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(CardSize, 40f));

            // จำนวนที่พร้อมส่ง (Bomber / Soldier II)
            card.ready = UiTheme.Title(img.transform, "Ready", 22, UiTheme.Cream, Color.black, 2f, Vector2.zero);
            UiKit.Place(card.ready.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -34f), new Vector2(60f, 28f));
            card.ready.alignment = TextAnchor.MiddleRight;

            // ปุ่ม + BUY เหนือป้ายจำนวน
            card.buy = BuildBuyPill(img.transform, () => BuyUnit(kind), preview);

            cards.Add(card);
        }

        static bool IsArcher(UnitKind k) => k == UnitKind.Archer || k == UnitKind.FrostArcher;

        /// ซื้อเข้าคลัง (ทหารเข้าปราสาท / นักธนูเข้าคลังรอวาง)
        static void BuyUnit(UnitKind k)
        {
            if (IsArcher(k)) { if (ArcherPlacer.Instance != null) ArcherPlacer.Instance.Buy(k); }
            else if (SoldierManager.Instance != null) SoldierManager.Instance.Buy(k);
        }

        /// จำนวนในคลังที่พร้อมใช้ (ทหารในปราสาท / นักธนูที่ยังไม่ได้วาง)
        static int ReadyOf(UnitKind k)
        {
            if (IsArcher(k)) return ArcherPlacer.Instance != null ? ArcherPlacer.Instance.Stock(k) : 0;
            return SoldierManager.Instance != null ? SoldierManager.Instance.Ready(k) : 0;
        }

        /// กำลังเลือกทางส่ง / กำลังวางนักธนูอยู่
        static bool IsChoosing => SendRoutes.IsPicking || ArcherPlacer.IsPlacing;
        static bool IsChoosingKind(UnitKind k) =>
            (SendRoutes.IsPicking && SendRoutes.PickingKind == k) || (ArcherPlacer.IsPlacing && ArcherPlacer.Instance.PlacingKind == k);

        /// ปุ่มเม็ดยา "+ BUY" (แดงลงรัก ขอบทอง) ลอยเหนือป้ายจำนวน
        GameObject BuildBuyPill(Transform card, UnityEngine.Events.UnityAction onBuy, bool preview)
        {
            var pill = UiTheme.Box(card, "Buy", UiTheme.Lacquer, UiTheme.GoldText, 16f, true);
            UiKit.Place(pill.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, ChipH + 2f), new Vector2(BuyW, BuyH));
            UiTheme.HardShadow(pill, 3f, UiTheme.Hex("3A0A12"));
            var lay = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
            lay.padding = new RectOffset(6, 12, 0, 0);
            lay.spacing = 6f;
            lay.childAlignment = TextAnchor.MiddleCenter;
            lay.childControlWidth = true; lay.childControlHeight = true;
            lay.childForceExpandWidth = false; lay.childForceExpandHeight = false;

            var plus = UiTheme.Box(pill.transform, "Plus", UiTheme.GoldText, new Color(0f, 0f, 0f, 0f), 10f);
            var ple = plus.gameObject.AddComponent<LayoutElement>();
            ple.preferredWidth = 21f; ple.preferredHeight = 21f;
            var pt = UiTheme.Title(plus.transform, "Text", 20, UiTheme.LacquerDark, Color.black, 0f, Vector2.zero);
            pt.text = "+";
            UiKit.Stretch(pt.rectTransform);
            pt.rectTransform.offsetMax = new Vector2(0f, 2f);

            var t = UiTheme.Title(pill.transform, "Text", 18, UiTheme.Cream, UiTheme.LacquerDark, 0f, Vector2.zero);
            t.text = "BUY";
            t.horizontalOverflow = HorizontalWrapMode.Overflow;

            MakeButton(pill, onBuy, preview);
            return pill.gameObject;
        }

        void OnCardClicked(UnitKind kind)
        {
            // ไม่มีในคลัง = ไม่ทำอะไร (ซื้อที่ปุ่ม + BUY)
            if (ReadyOf(kind) <= 0 && !IsChoosingKind(kind)) return;
            if (IsArcher(kind))
            {
                // นักธนู: คลิกการ์ด -> ไปวางบนกำแพง
                if (SendRoutes.IsPicking) SendRoutes.Instance.Cancel();
                if (ArcherPlacer.Instance != null) ArcherPlacer.Instance.TogglePlacing(kind);
            }
            else if (SendRoutes.Instance != null)
            {
                // ทหาร / S-Soldier / Bomber: คลิกการ์ด -> เลือกทางส่งออก
                if (ArcherPlacer.IsPlacing) ArcherPlacer.Instance.Cancel();
                SendRoutes.Instance.Toggle(kind);
            }
        }

        // ---------- เงิน (กลางล่าง) ----------
        void BuildMoney()
        {
            var b = new Vector2(0.5f, 0f);
            var box = UiTheme.Box(root, "Money", UiTheme.WoodDark, UiTheme.Gold, 15f);
            UiKit.Place(box.rectTransform, b, b, new Vector2(0f, 18f), new Vector2(240f, 81f));
            var lay = box.gameObject.AddComponent<HorizontalLayoutGroup>();
            lay.padding = new RectOffset(18, 30, 6, 6);
            lay.spacing = 14f;
            lay.childAlignment = TextAnchor.MiddleCenter;
            lay.childControlWidth = true; lay.childControlHeight = true;
            lay.childForceExpandWidth = false; lay.childForceExpandHeight = false;
            var fit = box.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            var coin = UiTheme.Icon(box.transform, "Coin", "coin", Color.white);
            var le = coin.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 51f; le.preferredHeight = 51f;
            goldText = UiTheme.Title(box.transform, "Gold", 54, UiTheme.GoldText, UiTheme.PriceShadow, 0f, Vector2.zero);
            goldText.horizontalOverflow = HorizontalWrapMode.Wrap;
            var g = UiTheme.Body(box.transform, "G", 27, UiTheme.CreamDim);
            g.text = "G";
            g.horizontalOverflow = HorizontalWrapMode.Wrap;

            // ข้อความแนะนำตอนกำลังวางนักธนู / ลาก Bomber / ใช้สกิล (เหนือปุ่ม START)
            hintText = NewLabel(root, "Hint", 22, 3f);
            UiKit.Place(hintText.rectTransform, b, b, new Vector2(0f, 222f), new Vector2(1000f, 30f));
        }

        // ---------- ช่องไอเทม (ขวาล่าง) ----------
        void BuildSlot(Item item, int index, string sprite, bool preview)
        {
            var br = new Vector2(1f, 0f);
            var img = UiTheme.Icon(root, "Item_" + item, sprite, Color.white);
            float x = -EdgeX - (3 - index) * (CardSize + CardGap);
            UiKit.Place(img.rectTransform, br, br, new Vector2(x, CardBottom), new Vector2(CardSize, CardSize));
            var slot = new Slot { item = item, image = img, normal = img.sprite, gray = UiTheme.Sprite(sprite + "_gray") };
            MakeButton(img, () => OnSlotClicked(slot), preview);

            slot.count = CountChip(img.transform);
            slot.price = UiTheme.PriceLabel(img.transform, "Price", 33);
            UiKit.Place(slot.price.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(CardSize, 40f));

            // ข้อความแจ้งเตือนสั้นๆ เหนือช่อง (เช่น ต้องเลือกประตูก่อน)
            slot.hint = NewLabel(img.transform, "Hint", 18, 2.5f);
            UiKit.Place(slot.hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, ChipH + BuyH + 10f), new Vector2(260f, 26f));
            slot.hint.gameObject.SetActive(false);

            // ปุ่ม + BUY เหนือป้ายจำนวน (เหมือนการ์ดตัวละคร)
            slot.buy = BuildBuyPill(img.transform, () => BuyItem(slot), preview);

            slots.Add(slot);
        }

        static int Count(Economy e, Item i)
        {
            switch (i)
            {
                case Item.RepairKit: return e.RepairKits;
                case Item.HealCommon: return e.HealCommon;
                case Item.HealRare: return e.HealRare;
                default: return e.MetalDoors;
            }
        }

        static int Price(Economy e, Item i)
        {
            switch (i)
            {
                case Item.RepairKit: return e.repairKitPrice;
                case Item.HealCommon: return e.healCommonCost;
                case Item.HealRare: return e.healRareCost;
                default: return e.metalDoorCost;
            }
        }

        /// ปุ่ม + BUY: ซื้อเข้าคลัง 1 ชิ้น
        void BuyItem(Slot s)
        {
            var e = Economy.Instance;
            if (e == null) return;
            if (Count(e, s.item) >= itemCap) return;
            if (!e.CanAfford(Price(e, s.item))) { Hint(s, "Not enough gold"); return; }
            switch (s.item)
            {
                case Item.RepairKit: e.BuyRepairKit(); break;
                case Item.HealCommon: e.BuyHealPack(false); break;
                case Item.HealRare: e.BuyHealPack(true); break;
                case Item.MetalDoor: e.BuyMetalDoor(); break;
            }
        }

        /// กดช่องไอเทม: มีในคลัง = ใช้ / ไม่มี = ไม่ทำอะไร (ซื้อที่ปุ่ม + BUY)
        void OnSlotClicked(Slot s)
        {
            var e = Economy.Instance;
            if (e == null || Count(e, s.item) <= 0) return;

            switch (s.item)
            {
                case Item.HealCommon:
                case Item.HealRare:
                    if (!e.UseHealPack(s.item == Item.HealRare)) Hint(s, "Everyone is at full HP");
                    break;
                case Item.RepairKit:
                case Item.MetalDoor:
                    var door = DoorPanelUI.Instance != null ? DoorPanelUI.Instance.Selected : null;
                    if (door == null) { Hint(s, "Click a door first"); return; }
                    bool ok = s.item == Item.RepairKit ? e.UseRepairKit(door) : e.UseMetalDoor(door);
                    if (!ok) Hint(s, s.item == Item.RepairKit ? "Can't repair this door now" : "Can't use on this door");
                    break;
            }
        }

        void Hint(Slot s, string msg)
        {
            s.hint.text = msg;
            s.hintUntil = Time.unscaledTime + 1.6f;
            s.hint.gameObject.SetActive(true);
        }

        // ---------- ซ้ายบน: ป้าย WAVE ในกรอบหลังคา ----------
        void BuildTopLeft()
        {
            var tl = new Vector2(0f, 1f);
            var content = UiTheme.RoofPanel(root, "WavePlaque", 45f, UiTheme.Wood, out var box);
            UiKit.Place(box, tl, tl, new Vector2(21f, -12f), new Vector2(316f, 120f));
            var lay = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            lay.padding = new RectOffset(18, 12, 6, 2);
            lay.spacing = 14f;
            lay.childAlignment = TextAnchor.MiddleLeft;
            lay.childControlWidth = true; lay.childControlHeight = true;
            lay.childForceExpandWidth = false; lay.childForceExpandHeight = false;
            waveText = UiTheme.Title(content, "Wave", 49, UiTheme.GoldText, UiTheme.PriceShadow, 0f, Vector2.zero);
            waveText.horizontalOverflow = HorizontalWrapMode.Wrap;
            waveTotal = UiTheme.Body(content, "Total", 19, UiTheme.CreamDim);
            waveTotal.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        // ---------- ปุ่ม START / SKIP TO WAVE (เหนือกล่องเงิน) ----------
        void BuildCallButton(bool preview)
        {
            var b = new Vector2(0.5f, 0f);
            var content = UiTheme.RoofPanel(root, "CallWaveButton", 33f, UiTheme.Wood, out var box);
            UiKit.Place(box, b, b, new Vector2(0f, 112f), new Vector2(348f, 90f));
            var hit = UiKit.NewImage(box, "Hit", new Color(0f, 0f, 0f, 0f), true);
            UiKit.Stretch(hit.rectTransform);
            hit.transform.SetAsFirstSibling();
            MakeButton(hit, () => { if (WaveManager.Instance != null) WaveManager.Instance.CallWaveNow(); }, preview);

            var lay = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            lay.padding = new RectOffset(12, 12, 4, 4);
            lay.spacing = 9f;
            lay.childAlignment = TextAnchor.MiddleLeft;
            lay.childControlWidth = true; lay.childControlHeight = true;
            lay.childForceExpandWidth = false; lay.childForceExpandHeight = false;
            var bell = UiKit.NewImage(content, "Bell", Color.white);
            bell.sprite = UiKit.LoadSprite("CastleDefense/UI/bell");
            bell.preserveAspect = true;
            var le = bell.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 30f; le.preferredHeight = 30f;
            callLabel = UiTheme.Body(content, "Label", 21, UiTheme.Cream);
            callLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            callLabel.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            callLabel.alignment = TextAnchor.MiddleLeft;
            var chip = UiTheme.Box(content, "Bonus", UiTheme.LacquerDark, new Color(0f, 0f, 0f, 0f), 5f);
            var cl = chip.gameObject.AddComponent<LayoutElement>();
            cl.preferredWidth = 78f; cl.preferredHeight = 30f;
            callBonus = UiTheme.Body(chip.transform, "Text", 18, UiTheme.GoldText);
            UiKit.Stretch(callBonus.rectTransform);

            callButton = box.gameObject;
            if (!preview) callButton.SetActive(false);
        }

        // ---------- ขวาบน: SPEED + Settings ----------
        void BuildTopRight(bool preview)
        {
            var tr = new Vector2(1f, 1f);
            var gearBg = UiTheme.Box(root, "SettingsButton", UiTheme.Wood, UiTheme.Gold, 9f, true);
            UiKit.Place(gearBg.rectTransform, tr, tr, new Vector2(-24f, -24f), new Vector2(66f, 66f));
            UiTheme.HardShadow(gearBg, 6f, UiTheme.WoodDark);
            MakeButton(gearBg, () => { if (PauseMenu.Instance != null) PauseMenu.Instance.TogglePause(); }, preview);
            var gear = UiTheme.Icon(gearBg.transform, "Icon", "gear", UiTheme.Cream);
            UiKit.Place(gear.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));

            var speedBg = UiTheme.Box(root, "SpeedButton", UiTheme.Wood, UiTheme.Gold, 9f, true);
            UiKit.Place(speedBg.rectTransform, tr, tr, new Vector2(-102f, -24f), new Vector2(170f, 66f));
            UiTheme.HardShadow(speedBg, 6f, UiTheme.WoodDark);
            MakeButton(speedBg, GameSpeed.Toggle, preview);
            speedLabel = UiTheme.Body(speedBg.transform, "Label", 24, UiTheme.Cream);
            speedLabel.supportRichText = true;
            UiKit.Stretch(speedLabel.rectTransform);
            speedLabel.text = SpeedText(1);
        }

        static string SpeedText(int x) => $"SPEED  <color=#F2C14E>×{x}</color>";

        // ---------- ขอบซ้าย: แผงเลือดทหารแนวตั้ง ----------
        const float EntryW = 75f, EntryH = 80f, FaceSize = 51f;

        void BuildRoster(bool preview)
        {
            var sm = SoldierManager.Instance != null ? SoldierManager.Instance : FindSoldierManager(preview);
            int n = sm != null ? sm.maxSoldiers + sm.eliteLimit : 12;

            const float roof = 39f;
            UiTheme.RoofPanel(root, "SoldierRoster", roof, UiTheme.Wood, out var box);
            var tl = new Vector2(0f, 1f);
            UiKit.Place(box, tl, tl, new Vector2(15f, -156f), new Vector2(120f, 200f));
            foreach (Transform ch in box) ch.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rosterBox = box.gameObject;

            float side = UiTheme.RoofSide(roof), bottom = UiTheme.RoofBottom(roof);
            rosterGrid = box.gameObject.AddComponent<GridLayoutGroup>();
            rosterGrid.padding = new RectOffset(Mathf.RoundToInt(side + 5f), Mathf.RoundToInt(side + 5f), Mathf.RoundToInt(roof + 6f), Mathf.RoundToInt(bottom + 8f));
            rosterGrid.cellSize = new Vector2(EntryW, EntryH);
            rosterGrid.spacing = new Vector2(6f, 7f);
            rosterGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            rosterGrid.constraintCount = 1;
            rosterGrid.childAlignment = TextAnchor.UpperCenter;
            var fit = box.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            for (int i = 0; i < n; i++) entries.Add(BuildEntry(box, preview));
        }

        static SoldierManager FindSoldierManager(bool preview) => preview ? FindAnyObjectByType<SoldierManager>() : null;

        /// ช่องทหาร 1 ตัว: รูปหน้า + หลอดเลือดแนวตั้ง (เติมจากล่างขึ้นบน) + % ใต้รูป
        Entry BuildEntry(Transform parent, bool preview)
        {
            var e = new Entry();
            e.bg = UiTheme.Box(parent, "Soldier", UiTheme.WoodLight, new Color(0f, 0f, 0f, 0f), 6f, true);
            var tl = new Vector2(0f, 1f);

            e.ring = UiTheme.Box(e.bg.transform, "Face", UiTheme.WoodDark, UiTheme.Gold, 6f);
            UiKit.Place(e.ring.rectTransform, tl, tl, new Vector2(5f, -5f), new Vector2(FaceSize, FaceSize));
            e.face = UiTheme.Icon(e.ring.transform, "Art", "face_soldier", Color.white);
            UiKit.Stretch(e.face.rectTransform, 2.5f);
            e.face.preserveAspect = false;

            var outTag = UiKit.NewImage(e.ring.transform, "Out", UiTheme.Orange);
            UiKit.Place(outTag.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(FaceSize - 4f, 14f));
            var outText = UiTheme.Body(outTag.transform, "Text", 11, UiTheme.WoodDark);
            outText.text = "OUT";
            UiKit.Stretch(outText.rectTransform);
            e.outTag = outTag.gameObject;

            var badge = UiTheme.Box(e.ring.transform, "Badge", UiTheme.Blue, UiTheme.GoldText, 3f);
            UiKit.Place(badge.rectTransform, tl, tl, new Vector2(-4f, 5f), new Vector2(20f, 15f));
            var bt = UiTheme.Body(badge.transform, "Text", 11, UiTheme.Cream);
            bt.text = "II";
            UiKit.Stretch(bt.rectTransform);
            e.badge = badge.gameObject;

            var barBg = UiTheme.Box(e.bg.transform, "HpBar", UiTheme.WoodDark, UiTheme.Line, 3f);
            UiKit.Place(barBg.rectTransform, tl, tl, new Vector2(5f + FaceSize + 4f, -5f), new Vector2(9f, FaceSize));
            e.fill = UiKit.NewImage(barBg.transform, "Fill", UiTheme.HpGreen);
            e.fill.sprite = UiTheme.Sprite("round");
            e.fill.type = Image.Type.Filled;
            e.fill.fillMethod = Image.FillMethod.Vertical;
            e.fill.fillOrigin = (int)Image.OriginVertical.Bottom;
            UiKit.Stretch(e.fill.rectTransform, 1.5f);

            e.pct = UiTheme.Body(e.bg.transform, "Pct", 14, UiTheme.Cream);
            UiKit.Place(e.pct.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(EntryW, 18f));

            var btn = MakeButton(e.bg, null, preview);
            if (!preview) btn.onClick.AddListener(() => { if (e.soldier != null) UnitSelection.Select(e.soldier); });
            return e;
        }

        // ---------- ปุ่มสกิล S-Soldier (เหนือการ์ด S-Soldier) ----------
        void BuildSkill(bool preview)
        {
            Card elite = null;
            foreach (var c in cards) if (c.kind == UnitKind.Elite) elite = c;
            if (elite == null) return;

            var rt = elite.image.rectTransform;
            var pos = rt.anchoredPosition + new Vector2(CardSize * 0.5f - SkillSize * 0.5f, CardSize + ChipH + BuyH + 14f);
            var s = new Skill();
            s.bg = UiTheme.Box(root, "Skill", UiTheme.WoodDark, UiTheme.GoldText, 7f, true);
            UiKit.Place(s.bg.rectTransform, Vector2.zero, Vector2.zero, pos, new Vector2(SkillSize, SkillSize));
            s.glow = s.bg.gameObject.AddComponent<Outline>();
            s.glow.effectColor = new Color(UiTheme.Jade.r, UiTheme.Jade.g, UiTheme.Jade.b, 0.8f);
            s.glow.effectDistance = new Vector2(3f, -3f);

            s.charge = UiKit.NewImage(s.bg.transform, "Charge", UiTheme.Jade);
            s.charge.sprite = UiTheme.Sprite("round");
            s.charge.type = Image.Type.Filled;
            s.charge.fillMethod = Image.FillMethod.Vertical;
            s.charge.fillOrigin = (int)Image.OriginVertical.Bottom;
            UiKit.Stretch(s.charge.rectTransform, 3f);
            s.charge.transform.SetSiblingIndex(0);

            var icon = UiTheme.Icon(s.bg.transform, "Icon", "skill", Color.white);
            UiKit.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 7f), new Vector2(42f, 42f));
            var ish = icon.gameObject.AddComponent<Shadow>();
            ish.effectColor = new Color(0f, 0f, 0f, 0.75f);
            ish.effectDistance = new Vector2(1.5f, -1.5f);

            s.label = UiTheme.Body(s.bg.transform, "Label", 12, UiTheme.Cream);
            UiKit.Place(s.label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(SkillSize, 15f));

            var badge = UiTheme.Box(s.bg.transform, "Ready", UiTheme.Lacquer, UiTheme.GoldText, 9f);
            UiKit.Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-2f, -2f), new Vector2(18f, 18f));
            s.readyText = UiTheme.Body(badge.transform, "Text", 12, UiTheme.Cream);
            UiKit.Stretch(s.readyText.rectTransform);
            s.readyBadge = badge.gameObject;

            var btn = MakeButton(s.bg, null, preview);
            if (!preview)
            {
                btn.onClick.AddListener(() => { if (s.soldier != null && !DummySkill.IsDragging) UnitSelection.Select(s.soldier); });
                s.bg.gameObject.AddComponent<DummySkillDrag>().getCaster = () => s.soldier;
            }
            skill = s;
        }

        // ---------- ป้าย BUY! ลอยตามเมาส์ตอนชี้การ์ด ----------
        void BuildBuyCursor()
        {
            var img = UiKit.NewImage(root, "BuyCursor", Color.white);
            img.sprite = UiKit.LoadSprite("CastleDefense/UI/buy");
            img.preserveAspect = true;
            buyCursor = img.rectTransform;
            buyCursor.anchorMin = buyCursor.anchorMax = Vector2.zero;
            buyCursor.pivot = Vector2.zero;
            buyCursor.sizeDelta = new Vector2(140f, 70f);
            buyCursorHint = NewLabel(buyCursor, "Hint", 18, 2f);
            buyCursorHint.alignment = TextAnchor.UpperLeft;
            UiKit.Place(buyCursorHint.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(4f, -2f), new Vector2(260f, 24f));
            buyCursor.gameObject.SetActive(false);
        }

        // ---------- ค่าตัวอย่างตอนไม่ได้กด Play ----------
        void FillPreview()
        {
            var sm = FindAnyObjectByType<SoldierManager>();
            var ap = FindAnyObjectByType<ArcherPlacer>();
            var eco = FindAnyObjectByType<Economy>();
            foreach (var c in cards)
            {
                int max = 0, price = 0;
                switch (c.kind)
                {
                    case UnitKind.Soldier: if (sm != null) { max = sm.maxSoldiers; price = sm.soldierPrice; } break;
                    case UnitKind.Elite: if (sm != null) { max = sm.eliteLimit; price = sm.eliteCost; } break;
                    case UnitKind.Bomber: if (sm != null) { max = sm.bomberLimit; price = sm.bomberPriceGold; } break;
                    case UnitKind.Archer: if (ap != null) { max = ap.maxArchers; price = ap.archerPrice; } break;
                    case UnitKind.FrostArcher: if (ap != null) { max = ap.maxFrost; price = ap.frostPrice; } break;
                }
                c.count.text = $"0/{max}";
                c.price.text = $"{price} G";
            }
            if (eco != null)
            {
                goldText.text = $"{eco.startGold}";
                foreach (var s in slots)
                {
                    int p = s.item == Item.RepairKit ? eco.repairKitPrice : s.item == Item.HealCommon ? eco.healCommonCost : s.item == Item.HealRare ? eco.healRareCost : eco.metalDoorCost;
                    int n = s.item == Item.RepairKit ? eco.startingRepairKits : 0;
                    s.count.text = $"{n}/{itemCap}";
                    s.price.text = $"{p} G";
                }
            }
            waveText.text = "WAVE 1";
            waveTotal.text = "/ 5";
            callLabel.text = "START WAVE 1";
            callBonus.text = "+24 G";
            hintText.text = "";
            if (skill != null) { skill.label.text = "SKILL"; skill.charge.fillAmount = 1f; skill.readyText.text = "1"; }
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                bool show = i < 6;
                e.bg.gameObject.SetActive(show);
                if (!show) continue;
                bool elite = i < 2;
                float pct = i == 1 ? 0.64f : i == 4 ? 0.28f : 1f;
                e.face.sprite = UiTheme.Sprite(elite ? "face_elite" : "face_soldier");
                e.badge.SetActive(elite);
                e.outTag.SetActive(i == 4);
                e.fill.fillAmount = pct;
                e.fill.color = UiTheme.HpColor(pct);
                e.pct.text = $"{Mathf.RoundToInt(pct * 100f)}%";
            }
        }

        // ---------- อัปเดตทุกเฟรม ----------
        void Update()
        {
            if (!Application.isPlaying || !built) return;
            var e = Economy.Instance;
            RefreshCards(e);
            RefreshSlots(e);
            if (goldText != null && e != null) goldText.text = $"{e.Gold}";
            RefreshTop();
            RefreshRoster();
            RefreshSkill();
            RefreshHint();
            RefreshBuyCursor();
        }

        void RefreshTop()
        {
            var wm = WaveManager.Instance;
            if (wm != null)
            {
                waveText.text = $"WAVE {Mathf.Max(1, wm.CurrentWave)}";
                waveTotal.text = wm.TotalWaves > 0 ? $"/ {wm.TotalWaves}" : "";
            }
            bool counting = wm != null && wm.IsCountingDown && (Castle.Instance == null || !Castle.Instance.IsEnded);
            if (callButton.activeSelf != counting) callButton.SetActive(counting);
            if (counting)
            {
                callLabel.text = wm.CurrentWave == 0 ? "START WAVE 1" : $"SKIP TO WAVE {wm.CurrentWave + 1}";
                callBonus.text = $"+{wm.CallBonus} G";
            }
            speedLabel.text = SpeedText(GameSpeed.Multiplier > 1f ? 2 : 1);
        }

        void RefreshHint()
        {
            string h = "";
            if (ArcherPlacer.IsPlacing) h = $"Placing {UnitCatalog.Name(ArcherPlacer.Instance.PlacingKind)}: click a yellow inner wall  (Right click / Esc = cancel)";
            else if (DummySkill.IsDragging) h = "Drop the dummies on the path  (Right click / Esc = cancel)";
            else if (BomberDeploy.IsDragging) h = "Drop on a path arrow  (Right click / Esc = cancel)";
            if (hintText.text != h) hintText.text = h;
        }

        void RefreshCards(Economy eco)
        {
            var sm = SoldierManager.Instance;
            var ap = ArcherPlacer.Instance;
            foreach (var c in cards)
            {
                int price = UnitCatalog.Price(c.kind);
                bool money = eco != null && eco.CanAfford(price);
                int have = 0, max = 0;
                if (IsArcher(c.kind)) { if (ap != null) { have = ap.Total(c.kind); max = ap.Max(c.kind); } }
                else if (sm != null) { have = sm.Total(c.kind); max = sm.Max(c.kind); }
                bool full = have >= max;
                int ready = ReadyOf(c.kind);

                c.count.text = $"{have}/{max}";
                c.count.color = full ? UiTheme.Red : UiTheme.Cream;
                c.price.text = $"{price} G";
                c.price.color = money ? UiTheme.Price : UiTheme.Red;
                c.ready.text = ready > 0 ? $"x{ready}" : "";

                // ไม่มีในคลัง = การ์ดสีเทาเข้ม (ต้องซื้อก่อน) / มีของ = สีปกติ กดแล้วส่ง/วาง
                bool sel = IsChoosingKind(c.kind);
                var sp = ready > 0 || sel || c.gray == null ? c.normal : c.gray;
                if (c.image.sprite != sp) c.image.sprite = sp;
                c.image.color = Color.white;
                if (c.glow.gameObject.activeSelf != sel) c.glow.gameObject.SetActive(sel);
                if (sel)
                {
                    var g = SendRoutes.PickGlow;
                    g.a = 0.6f + 0.3f * Mathf.Sin(Time.unscaledTime * 5.5f);
                    c.glow.color = g;
                }
                var p = c.basePos + (sel ? new Vector2(0f, SelectLift) : Vector2.zero);
                c.image.rectTransform.anchoredPosition = p;
                c.glow.rectTransform.anchoredPosition = p - new Vector2(22f, 22f);
                // + BUY: ซ่อนตอนกำลังเลือกทาง/วาง หรือมีครบจำนวนสูงสุดแล้ว
                bool showBuy = !IsChoosing && !full;
                if (c.buy != null && c.buy.activeSelf != showBuy) c.buy.SetActive(showBuy);
            }
        }

        void RefreshSlots(Economy e)
        {
            if (e == null) return;
            foreach (var s in slots)
            {
                int n = Count(e, s.item), price = Price(e, s.item);
                bool money = e.CanAfford(price);
                s.count.text = $"{n}/{itemCap}";
                s.count.color = n > 0 ? UiTheme.JadeText : UiTheme.Cream;
                s.price.text = $"{price} G";
                s.price.color = money ? UiTheme.Price : UiTheme.Red;
                // ไม่มีในคลัง = สีเทาเข้ม (ต้องซื้อก่อน) / มีของ = สีปกติ กดแล้วใช้
                var sp = n > 0 || s.gray == null ? s.normal : s.gray;
                if (s.image.sprite != sp) s.image.sprite = sp;
                s.image.color = Color.white;
                // + BUY: ซ่อนตอนกำลังเลือกทาง/วาง หรือมีครบจำนวนสูงสุดแล้ว
                bool showBuy = !IsChoosing && n < itemCap;
                if (s.buy != null && s.buy.activeSelf != showBuy) s.buy.SetActive(showBuy);
                if (s.hint.gameObject.activeSelf && Time.unscaledTime > s.hintUntil) s.hint.gameObject.SetActive(false);
            }
        }

        /// รายชื่อในแผงซ้าย: S-Soldier (ตามลำดับที่ซื้อ) แล้ว Soldier ในปราสาท -> ข้างนอก เรียงเลือดมาก -> น้อย
        void RefreshRoster()
        {
            var sm = SoldierManager.Instance;
            if (sm == null) return;

            roster.Clear(); rosterHome.Clear();
            DummySkill.Elites(tmp);
            foreach (var s in tmp) { roster.Add(s); rosterHome.Add(sm.IsInCastle(s)); }

            tmp.Clear();
            tmp.AddRange(sm.ReserveOf(UnitKind.Soldier));
            tmp.Sort(ByHpDesc);
            foreach (var s in tmp) { roster.Add(s); rosterHome.Add(true); }
            tmp.Clear();
            tmp.AddRange(sm.DeployedOf(UnitKind.Soldier));
            tmp.Sort(ByHpDesc);
            foreach (var s in tmp) { roster.Add(s); rosterHome.Add(false); }

            int cols = roster.Count > 6 ? 2 : 1;
            if (rosterGrid.constraintCount != cols) rosterGrid.constraintCount = cols;
            bool any = roster.Count > 0;
            if (rosterBox.activeSelf != any) rosterBox.SetActive(any);

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                bool show = i < roster.Count;
                if (e.bg.gameObject.activeSelf != show) e.bg.gameObject.SetActive(show);
                if (!show) { e.soldier = null; continue; }
                var s = roster[i];
                bool elite = s.kind == UnitKind.Elite;
                bool home = rosterHome[i];
                bool sel = UnitSelection.Soldier == s;
                if (e.soldier != s) e.face.sprite = UiTheme.Sprite(elite ? "face_elite" : "face_soldier");
                e.soldier = s;

                float pct = Mathf.Clamp01(s.Health.Percent);
                e.fill.fillAmount = pct;
                e.fill.color = UiTheme.HpColor(pct);
                e.pct.text = home ? $"{Mathf.RoundToInt(pct * 100f)}%" : $"OUT {Mathf.RoundToInt(pct * 100f)}%";
                e.pct.color = home ? UiTheme.Cream : UiTheme.Orange;
                e.badge.SetActive(elite);
                e.outTag.SetActive(!home);
                e.face.color = home ? Color.white : new Color(0.6f, 0.6f, 0.6f, 1f);
                UiTheme.SetBox(e.ring, UiTheme.WoodDark, !home ? UiTheme.Orange : elite ? UiTheme.BlueLight : UiTheme.Gold);
                UiTheme.SetBox(e.bg, sel ? UiTheme.Hex("4A2E1E") : UiTheme.WoodLight, sel ? UiTheme.GoldText : new Color(0f, 0f, 0f, 0f));
            }
        }

        /// ปุ่มสกิล: ใช้กับ S-Soldier ตัวแรกที่ยังใช้ได้ (หรือตัวแรกถ้ายังคูลดาวน์อยู่ทุกตัว)
        void RefreshSkill()
        {
            if (skill == null) return;
            // กำลังเลือกทางส่งตัว = ซ่อนปุ่มสกิล
            // ไม่มี S-Soldier (ตัวที่มีสกิล) = ไม่โชว์ปุ่มสกิล
            DummySkill.Elites(tmp);
            bool showSkill = !IsChoosing && tmp.Count > 0;
            if (skill.bg.gameObject.activeSelf != showSkill) skill.bg.gameObject.SetActive(showSkill);
            if (!showSkill) return;
            float cd = DummySkill.Instance != null ? DummySkill.Instance.cooldown : 45f;
            Soldier pick = null;
            int ready = 0;
            foreach (var s in tmp) if (DummySkill.CanCast(s)) { ready++; if (pick == null) pick = s; }
            if (pick == null && tmp.Count > 0)
            {
                // ไม่มีตัวไหนพร้อม: เลือกตัวที่คูลดาวน์เหลือน้อยสุด
                float best = float.MaxValue;
                foreach (var s in tmp) { float l = DummySkill.CooldownLeft(s); if (l < best) { best = l; pick = s; } }
            }
            skill.soldier = pick;
            skill.readyBadge.SetActive(ready > 0);
            skill.readyText.text = ready.ToString();

            if (pick == null)
            {
                skill.label.text = "SKILL";
                skill.charge.fillAmount = 0f;
                UiTheme.SetBox(skill.bg, UiTheme.WoodDark, UiTheme.Bronze);
                skill.glow.enabled = false;
                return;
            }
            float left = DummySkill.CooldownLeft(pick);
            bool can = DummySkill.CanCast(pick);
            skill.charge.fillAmount = 1f - Mathf.Clamp01(left / Mathf.Max(1f, cd));
            if (left > 0f) skill.label.text = $"{Mathf.CeilToInt(left)}s";
            else if (!DummySkill.OnField(pick)) skill.label.text = "SEND OUT";
            else skill.label.text = "SKILL";
            UiTheme.SetBox(skill.bg, UiTheme.WoodDark, can ? UiTheme.GoldText : UiTheme.Bronze);
            skill.glow.enabled = can;
        }

        void RefreshBuyCursor()
        {
            if (buyCursor == null) return;
            Card hovered = null;
            // การ์ดไม่ใช่ปุ่มซื้อแล้ว (ซื้อที่ + BUY) -> ไม่โชว์ป้าย BUY! ตามเมาส์
            bool show = hovered != null && !SendRoutes.IsPicking && !ArcherPlacer.IsPlacing;
            if (buyCursor.gameObject.activeSelf != show) buyCursor.gameObject.SetActive(show);
            if (!show) return;
            buyCursor.SetAsLastSibling();
            var mouse = Mouse.current;
            float sf = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            if (mouse != null) buyCursor.anchoredPosition = mouse.position.ReadValue() / sf + new Vector2(18f, 14f);
            var sm = SoldierManager.Instance;
            buyCursorHint.text = "";
        }
    }
}
