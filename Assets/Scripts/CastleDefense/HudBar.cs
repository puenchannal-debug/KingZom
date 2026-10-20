using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CastleDefense
{
    /// HUD ทั้งหมดของหน้าเล่น ตามแบบ Figma (kingzomUI 1920x1080)
    /// - ซ้ายบน: WAVE + ปุ่ม START / SKIP TO WAVE (+G)
    /// - ขวาบน: ปุ่ม SPEED + ปุ่ม Settings (เปิดเมนูเดียวกับ ESC)
    /// - ขอบซ้าย: รายชื่อทหาร (หลอดเลือด) / Soldier II มีปุ่มสกิลติดอยู่ข้างไอคอนของตัวเอง
    /// - ซ้ายล่าง: การ์ดตัวละครที่เลือกลงด่าน (สูงสุด 4) ป้ายบน = มี/สูงสุด, ล่าง = ราคา
    ///   คลิก = ซื้อ (Archer = วางบนกำแพง) / Bomber, Soldier II: กดค้างแล้วลาก = ส่งออกไป
    /// - กลางล่าง: เงิน (+ ข้อความแนะนำตอนกำลังวาง / ลาก)
    /// - ขวาล่าง: ช่องไอเทม (ร้านค้า + กระเป๋ารวมกัน)
    ///   มี 0 ชิ้น -> คลิก = ซื้อ 1 ชิ้น / มีแล้ว -> คลิก = ใช้
    ///   Repair Kit / Metal Door ใช้กับประตูที่เลือกอยู่ (คลิกประตูก่อน)
    /// ตอนไม่ได้กด Play: HudPreview (Editor) เรียก BuildPreview() ให้เห็นหน้าตาในหน้า Game
    /// รูปอยู่ที่ Resources/CastleDefense/UI/Hud, ฟอนต์ Resources/CastleDefense/Fonts/Fredoka-SemiBold
    public class HudBar : MonoBehaviour
    {
        public static HudBar Instance { get; private set; }

        const string SpriteDir = "CastleDefense/UI/Hud/";
        const string FontPath = "CastleDefense/Fonts/Fredoka-SemiBold";
        [Tooltip("ตัวเลขสูงสุดที่แสดงในช่องไอเทม (x/10)")]
        public int itemCap = 10;

        static readonly Color GoldTop = new Color32(0xFF, 0xE1, 0x00, 0xFF);
        static readonly Color GoldBottom = new Color32(0xFF, 0x96, 0x02, 0xFF);
        static readonly Color CountTop = Color.white;
        static readonly Color CountBottom = new Color32(0xBF, 0xB9, 0xB9, 0xFF);
        static readonly Color RedTop = new Color(1f, 0.5f, 0.45f);
        static readonly Color RedBottom = new Color(0.85f, 0.12f, 0.1f);
        static readonly Color Dim = new Color(0.5f, 0.5f, 0.5f, 1f);
        static readonly Color FrostTint = new Color(0.7f, 0.9f, 1f, 1f);
        static readonly Color CallColor = new Color(0.95f, 0.35f, 0.3f, 1f);
        static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.45f);
        static readonly Color IconBg = new Color(0.1f, 0.1f, 0.1f, 0.9f);
        static readonly Color HpHigh = new Color(0.2f, 0.85f, 0.25f);
        static readonly Color HpMid = new Color(0.95f, 0.8f, 0.15f);
        static readonly Color HpLow = new Color(0.9f, 0.2f, 0.15f);
        static readonly Color SelectColor = new Color(1f, 0.8f, 0.15f);
        static readonly Color EliteFrame = new Color(0.7f, 0.3f, 1f);
        static readonly Color SkillOff = new Color(0.3f, 0.3f, 0.3f, 1f);

        class Card
        {
            public UnitKind kind;
            public Image image;
            public Color baseTint = Color.white;
            public Text count, price, ready;
            public UiGradient countGrad, priceGrad;
            public UiHoverOutline hover;
        }

        enum Item { RepairKit, HealCommon, HealRare, MetalDoor }

        class Slot
        {
            public Item item;
            public Image image;
            public Text count, price, hint;
            public UiGradient priceGrad;
            public float hintUntil;
        }

        class Icon
        {
            public Image bg, fill;
            public Text label;
            public Outline select, frame;
            public Soldier soldier;
            // Soldier II เท่านั้น
            public Image skillBg;
            public Text skillLabel;
        }

        readonly List<Card> cards = new List<Card>();
        readonly List<Slot> slots = new List<Slot>();
        readonly List<Icon> eliteIcons = new List<Icon>();
        readonly List<Icon> soldierIcons = new List<Icon>();
        readonly List<Soldier> tmp = new List<Soldier>();
        Canvas canvas;
        RectTransform root;
        Font font;
        Text goldText, waveText, callLabel, speedLabel, rosterTitle, hintText;
        GameObject callButton, rosterPanel;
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
            LoadFont();
            canvas = CreateCanvas("HudBar");
            root = (RectTransform)canvas.transform;
            canvas.gameObject.SetActive(false); // โชว์หลังกด START ที่หน้าเลือกตัว
            var ls = LoadoutScreen.Instance;
            if (ls != null && !ls.IsConfirmed) ls.OnConfirmed += Build;
            else Build();
        }

        void LoadFont()
        {
            font = Resources.Load<Font>(FontPath);
            if (font == null) { Debug.LogWarning($"[HudBar] ไม่เจอฟอนต์ Resources/{FontPath} ใช้ฟอนต์พื้นฐานแทน"); font = UiKit.Font; }
        }

        /// Canvas ของ HUD (แยกจาก UI หลัก ให้สเกลตาม Figma 1920x1080)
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
            LoadFont();
            canvas = GetComponent<Canvas>();
            root = (RectTransform)transform;
            BuildAll(new[] { UnitKind.Soldier, UnitKind.Elite, UnitKind.Bomber, UnitKind.Archer }, true);
            FillPreview();
        }

        void BuildAll(IReadOnlyList<UnitKind> kinds, bool preview)
        {
            for (int i = 0; i < kinds.Count && i < 4; i++) BuildCard(kinds[i], i, preview);
            BuildMoney();
            BuildSlot(Item.RepairKit, 0, "item_repairkit", preview);
            BuildSlot(Item.HealCommon, 1, "item_heal_common", preview);
            BuildSlot(Item.HealRare, 2, "item_heal_rare", preview);
            BuildSlot(Item.MetalDoor, 3, "item_metal_door", preview);
            BuildTopLeft(preview);
            BuildTopRight(preview);
            BuildRoster(kinds, preview);
            if (!preview) BuildBuyCursor();
        }

        // ---------- ตัวช่วย ----------
        static Sprite LoadSprite(string name)
        {
            var s = Resources.Load<Sprite>(SpriteDir + name);
            return s != null ? s : UiKit.LoadSprite(SpriteDir + name);
        }

        Image NewSprite(Transform parent, string name, string sprite, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool raycast)
        {
            var img = UiKit.NewImage(parent, name, Color.white, raycast);
            img.sprite = LoadSprite(sprite);
            img.preserveAspect = true;
            UiKit.Place(img.rectTransform, anchor, pivot, pos, size);
            return img;
        }

        /// กล่องเทาขอบมน (ป้าย 0 / 10) ยืดได้ทุกขนาด (9-slice) ใช้เป็นพื้นปุ่ม
        Image NewBox(Transform parent, string name, Color tint, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var img = UiKit.NewImage(parent, name, tint, true);
            img.sprite = LoadSprite("count_box");
            if (img.sprite != null && img.sprite.border != Vector4.zero)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f; // รูปทำไว้ 2 เท่า
            }
            UiKit.Place(img.rectTransform, anchor, pivot, pos, size);
            return img;
        }

        Button MakeButton(Image img, UnityEngine.Events.UnityAction onClick, bool preview)
        {
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            if (!preview)
            {
                if (onClick != null) btn.onClick.AddListener(onClick);
                UiHoverOutline.AddTo(img.gameObject);
            }
            return btn;
        }

        /// ตัวอักษรแบบ Figma: Fredoka ไล่สี + ขอบเข้ม + เงาล่าง
        Text NewLabel(Transform parent, string name, int size, Color top, Color bottom, float outline, float shadow, out UiGradient grad)
        {
            var t = UiKit.NewText(parent, name, "", size, TextAnchor.MiddleCenter, Color.white);
            t.font = font;
            grad = t.gameObject.AddComponent<UiGradient>();
            grad.Set(top, bottom);
            var o = t.gameObject.AddComponent<UiTextOutline>();
            o.size = outline;
            o.shadow = new Vector2(0f, -shadow);
            return t;
        }

        Text NewLabel(Transform parent, string name, int size, float outline) =>
            NewLabel(parent, name, size, Color.white, Color.white, outline, 0f, out _);

        // ---------- การ์ดตัวละคร (ซ้ายล่าง) ----------
        static string CardSprite(UnitKind k)
        {
            switch (k)
            {
                case UnitKind.Soldier: return "card_soldier";
                case UnitKind.Elite: return "card_elite";
                case UnitKind.Bomber: return "card_bomber";
                case UnitKind.Archer: return "card_archer";
                case UnitKind.FrostArcher: return "card_archer_noname";
                default: return "card_blank";
            }
        }

        void BuildCard(UnitKind kind, int index, bool preview)
        {
            var bl = Vector2.zero;
            // Figma: การ์ด 204x204 (รวมเงา) เริ่ม x=28 ห่างกัน 171, ชิดล่าง 5
            var img = NewSprite(root, "Card_" + kind, CardSprite(kind), bl, bl, new Vector2(28f + index * 171f, 5f), new Vector2(204f, 204f), true);
            var card = new Card { kind = kind, image = img };
            if (kind == UnitKind.FrostArcher) { card.baseTint = FrostTint; img.color = FrostTint; }

            MakeButton(img, () => OnCardClicked(kind), preview);
            if (!preview)
            {
                card.hover = img.GetComponent<UiHoverOutline>();
                if (SoldierManager.IsDragDeployed(kind)) img.gameObject.AddComponent<BomberCardDrag>().kind = kind;
            }

            var top = new Vector2(0.5f, 1f);
            // ป้ายจำนวน (มี/สูงสุด) ลอยเหนือหลังคา
            var box = NewSprite(img.transform, "CountBox", "count_box", top, new Vector2(0.5f, 0f), new Vector2(3f, -8f), new Vector2(110f, 51f), false);
            card.count = NewLabel(box.transform, "Count", 26, CountTop, CountBottom, 2.5f, 0f, out card.countGrad);
            UiKit.Stretch(card.count.rectTransform);
            card.count.rectTransform.anchoredPosition = new Vector2(0f, 1f);

            // ราคา (ล่างการ์ด)
            card.price = NewLabel(img.transform, "Price", 32, GoldTop, GoldBottom, 3.2f, 3.5f, out card.priceGrad);
            UiKit.Place(card.price.rectTransform, top, new Vector2(0.5f, 0.5f), new Vector2(0f, -157f), new Vector2(180f, 44f));

            // ชื่อ (เฉพาะการ์ดที่ไม่มีชื่อในรูป)
            if (kind == UnitKind.FrostArcher)
            {
                var n = NewLabel(img.transform, "Name", 17, 2f);
                n.text = "FROST";
                UiKit.Place(n.rectTransform, top, new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(160f, 24f));
            }

            // จำนวนที่พร้อมส่ง (Bomber / Soldier II)
            card.ready = NewLabel(img.transform, "Ready", 24, 2.5f);
            UiKit.Place(card.ready.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -42f), new Vector2(60f, 30f));
            card.ready.alignment = TextAnchor.MiddleRight;

            cards.Add(card);
        }

        void OnCardClicked(UnitKind kind)
        {
            switch (kind)
            {
                case UnitKind.Soldier:
                    if (SoldierManager.Instance != null) SoldierManager.Instance.BuySoldier();
                    break;
                case UnitKind.Archer:
                case UnitKind.FrostArcher:
                    if (ArcherPlacer.Instance != null) ArcherPlacer.Instance.TogglePlacing(kind);
                    break;
                case UnitKind.Bomber:
                case UnitKind.Elite:
                    if (!BomberCardDrag.ClickWasDrag && SoldierManager.Instance != null) SoldierManager.Instance.Buy(kind);
                    break;
            }
        }

        // ---------- เงิน (กลางล่าง) ----------
        void BuildMoney()
        {
            var b = new Vector2(0.5f, 0f);
            var box = NewSprite(root, "Money", "money_box", b, b, new Vector2(14f, 42f), new Vector2(260f, 119f), false);
            goldText = NewLabel(box.transform, "Gold", 60, GoldTop, GoldBottom, 4f, 4.5f, out _);
            UiKit.Stretch(goldText.rectTransform);
            goldText.rectTransform.anchoredPosition = new Vector2(0f, 2f);

            // ข้อความแนะนำตอนกำลังวางนักธนู / ลาก Bomber / ใช้สกิล (เหนือกล่องเงิน)
            hintText = NewLabel(root, "Hint", 22, 3f);
            UiKit.Place(hintText.rectTransform, b, b, new Vector2(14f, 175f), new Vector2(900f, 30f));
        }

        // ---------- ช่องไอเทม (ขวาล่าง) ----------
        void BuildSlot(Item item, int index, string sprite, bool preview)
        {
            var br = new Vector2(1f, 0f);
            // Figma: กรอบหิน 174x160 เริ่ม x=1210 ห่างกัน 168, ชิดล่าง 32
            var img = NewSprite(root, "Item_" + item, sprite, br, Vector2.zero, new Vector2(1210f + index * 168f - 1920f, 32f), new Vector2(174f, 160f), true);
            var slot = new Slot { item = item, image = img };
            MakeButton(img, () => OnSlotClicked(slot), preview);

            var top = new Vector2(0.5f, 1f);
            var box = NewSprite(img.transform, "CountBox", "count_box", top, new Vector2(0.5f, 0f), new Vector2(0f, -3f), new Vector2(110f, 51f), false);
            slot.count = NewLabel(box.transform, "Count", 26, CountTop, CountBottom, 2.5f, 0f, out _);
            UiKit.Stretch(slot.count.rectTransform);
            slot.count.rectTransform.anchoredPosition = new Vector2(0f, 1f);

            slot.price = NewLabel(img.transform, "Price", 32, GoldTop, GoldBottom, 3.2f, 3.5f, out slot.priceGrad);
            UiKit.Place(slot.price.rectTransform, top, new Vector2(0.5f, 0.5f), new Vector2(0f, -140f), new Vector2(180f, 44f));

            // ข้อความแจ้งเตือนสั้นๆ เหนือช่อง (เช่น ต้องเลือกประตูก่อน)
            slot.hint = NewLabel(img.transform, "Hint", 18, 2.5f);
            UiKit.Place(slot.hint.rectTransform, top, new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(260f, 26f));
            slot.hint.gameObject.SetActive(false);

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

        /// มี 0 ชิ้น = ซื้อ / มีแล้ว = ใช้
        void OnSlotClicked(Slot s)
        {
            var e = Economy.Instance;
            if (e == null) return;

            if (Count(e, s.item) <= 0)
            {
                if (!e.CanAfford(Price(e, s.item))) { Hint(s, "Not enough gold"); return; }
                switch (s.item)
                {
                    case Item.RepairKit: e.BuyRepairKit(); break;
                    case Item.HealCommon: e.BuyHealPack(false); break;
                    case Item.HealRare: e.BuyHealPack(true); break;
                    case Item.MetalDoor: e.BuyMetalDoor(); break;
                }
                return;
            }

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

        // ---------- ซ้ายบน: WAVE + ปุ่มเรียก wave ----------
        void BuildTopLeft(bool preview)
        {
            var tl = new Vector2(0f, 1f);
            waveText = NewLabel(root, "Wave", 50, GoldTop, GoldBottom, 4f, 4f, out _);
            UiKit.Place(waveText.rectTransform, tl, tl, new Vector2(20f, -14f), new Vector2(400f, 56f));
            waveText.alignment = TextAnchor.MiddleLeft;

            var bg = NewBox(root, "CallWaveButton", CallColor, tl, tl, new Vector2(16f, -80f), new Vector2(340f, 58f));
            MakeButton(bg, () => { if (WaveManager.Instance != null) WaveManager.Instance.CallWaveNow(); }, preview);
            callLabel = NewLabel(bg.transform, "Label", 22, 2.5f);
            UiKit.Stretch(callLabel.rectTransform);
            callLabel.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            callButton = bg.gameObject;
            if (!preview) callButton.SetActive(false);
        }

        // ---------- ขวาบน: SPEED + Settings ----------
        void BuildTopRight(bool preview)
        {
            var tr = new Vector2(1f, 1f);
            var gearBg = NewBox(root, "SettingsButton", Color.white, tr, tr, new Vector2(-16f, -16f), new Vector2(70f, 62f));
            MakeButton(gearBg, () => { if (PauseMenu.Instance != null) PauseMenu.Instance.TogglePause(); }, preview);
            var gear = NewSprite(gearBg.transform, "Icon", "icon_settings", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), new Vector2(40f, 40f), false);
            gear.raycastTarget = false;

            var speedBg = NewBox(root, "SpeedButton", Color.white, tr, tr, new Vector2(-94f, -16f), new Vector2(170f, 62f));
            MakeButton(speedBg, GameSpeed.Toggle, preview);
            speedLabel = NewLabel(speedBg.transform, "Label", 24, CountTop, CountBottom, 2.5f, 0f, out _);
            UiKit.Stretch(speedLabel.rectTransform);
            speedLabel.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            speedLabel.text = "SPEED  x1";
        }

        // ---------- ขอบซ้าย: รายชื่อทหาร + ปุ่มสกิลของ Soldier II ----------
        const float RosterW = 290f, RowH = 42f, RowGap = 6f, Pad = 10f;
        const float IconW = (RosterW - Pad * 2f - RowGap) / 2f;

        void BuildRoster(IReadOnlyList<UnitKind> kinds, bool preview)
        {
            bool hasSoldier = false, hasElite = false;
            foreach (var k in kinds) { if (k == UnitKind.Soldier) hasSoldier = true; if (k == UnitKind.Elite) hasElite = true; }
            if (!hasSoldier && !hasElite) return;

            var sm = SoldierManager.Instance != null ? SoldierManager.Instance : FindSoldierManager(preview);
            int eliteRows = hasElite ? (sm != null ? sm.eliteLimit : 2) : 0;
            int soldierCount = hasSoldier ? (sm != null ? sm.maxSoldiers : 10) : 0;
            int soldierRows = Mathf.CeilToInt(soldierCount / 2f);

            float y = -Pad;
            var tl = new Vector2(0f, 1f);
            var panel = UiKit.NewImage(root, "Roster", PanelColor, true);
            rosterPanel = panel.gameObject;
            var t = panel.transform;

            rosterTitle = NewLabel(t, "Title", 18, 2f);
            UiKit.Place(rosterTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(RosterW, 26f));
            y -= 26f + RowGap;

            // Soldier II: [ไอคอนเลือด][ปุ่มสกิล] ต่อแถว
            for (int i = 0; i < eliteRows; i++)
            {
                var icon = BuildIcon(t, new Vector2(Pad, y), true, preview);
                var skillBg = UiKit.NewImage(t, "Skill" + i, DummySkill.SkillColor, true);
                UiKit.Place(skillBg.rectTransform, tl, tl, new Vector2(Pad + IconW + RowGap, y), new Vector2(IconW, RowH));
                icon.skillBg = skillBg;
                icon.skillLabel = NewLabel(skillBg.transform, "Label", 16, 2f);
                UiKit.Stretch(icon.skillLabel.rectTransform, 2f);
                if (!preview)
                {
                    UiHoverOutline.AddTo(skillBg.gameObject);
                    var ic = icon;
                    skillBg.gameObject.AddComponent<DummySkillDrag>().getCaster = () => ic.soldier;
                }
                eliteIcons.Add(icon);
                y -= RowH + RowGap;
            }

            // ทหาร: 2 คอลัมน์
            for (int i = 0; i < soldierCount; i++)
            {
                int col = i % 2, row = i / 2;
                soldierIcons.Add(BuildIcon(t, new Vector2(Pad + col * (IconW + RowGap), y - row * (RowH + RowGap)), false, preview));
            }
            y -= soldierRows * (RowH + RowGap);

            var hint = NewLabel(t, "Hint", 14, 2f);
            hint.text = "Click a soldier to select / sell";
            hint.color = new Color(0.85f, 0.85f, 0.85f);
            UiKit.Place(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(RosterW, 20f));
            y -= 20f + Pad;

            // ใต้ปุ่ม START WAVE
            UiKit.Place(panel.rectTransform, tl, tl, new Vector2(16f, -156f), new Vector2(RosterW, -y));
        }

        static SoldierManager FindSoldierManager(bool preview) => preview ? FindAnyObjectByType<SoldierManager>() : null;

        Icon BuildIcon(Transform parent, Vector2 pos, bool elite, bool preview)
        {
            var tl = new Vector2(0f, 1f);
            var bg = UiKit.NewImage(parent, elite ? "Elite" : "Soldier", IconBg, true);
            UiKit.Place(bg.rectTransform, tl, tl, pos, new Vector2(IconW, RowH));
            var icon = new Icon { bg = bg };

            icon.select = bg.gameObject.AddComponent<Outline>();
            icon.select.effectColor = SelectColor;
            icon.select.effectDistance = new Vector2(4f, -4f);
            icon.select.enabled = false;
            icon.frame = bg.gameObject.AddComponent<Outline>();
            icon.frame.effectColor = EliteFrame;
            icon.frame.effectDistance = new Vector2(3f, -3f);
            icon.frame.enabled = elite;

            // หลอดเลือดแนวนอน เติมจากซ้ายไปขวา
            icon.fill = UiKit.NewImage(bg.transform, "Fill", HpHigh);
            var fr = icon.fill.rectTransform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.pivot = new Vector2(0f, 0.5f);
            fr.offsetMin = new Vector2(3f, 3f); fr.offsetMax = new Vector2(-3f, -3f);

            icon.label = NewLabel(bg.transform, "Label", 18, 2f);
            UiKit.Stretch(icon.label.rectTransform);

            var btn = MakeButton(bg, null, preview);
            if (!preview) btn.onClick.AddListener(() => { if (icon.soldier != null) UnitSelection.Select(icon.soldier); });
            return icon;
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
                c.count.text = $"0 / {max}";
                c.price.text = $"{price} G";
            }
            if (eco != null)
            {
                goldText.text = $"{eco.startGold} G";
                foreach (var s in slots)
                {
                    int p = s.item == Item.RepairKit ? eco.repairKitPrice : s.item == Item.HealCommon ? eco.healCommonCost : s.item == Item.HealRare ? eco.healRareCost : eco.metalDoorCost;
                    int n = s.item == Item.RepairKit ? eco.startingRepairKits : 0;
                    s.count.text = $"{n} / {itemCap}";
                    s.price.text = $"{p} G";
                }
            }
            waveText.text = "WAVE 1";
            callLabel.text = "START WAVE 1   +24 G";
            hintText.text = "";
            if (rosterTitle != null) rosterTitle.text = "SOLDIERS   castle 4   out 0";
            for (int i = 0; i < eliteIcons.Count; i++)
            {
                var ic = eliteIcons[i];
                ic.label.text = "II  100%";
                ic.skillBg.color = SkillOff;
                ic.skillLabel.text = "SKILL";
            }
            for (int i = 0; i < soldierIcons.Count; i++)
            {
                bool show = i < 4;
                soldierIcons[i].bg.gameObject.SetActive(show);
                soldierIcons[i].label.text = "100%";
            }
        }

        // ---------- อัปเดตทุกเฟรม ----------
        void Update()
        {
            if (!Application.isPlaying || !built) return;
            var e = Economy.Instance;
            RefreshCards(e);
            RefreshSlots(e);
            if (goldText != null && e != null) goldText.text = $"{e.Gold} G";
            RefreshTop();
            RefreshRoster();
            RefreshHint();
            RefreshBuyCursor();
        }

        void RefreshTop()
        {
            var wm = WaveManager.Instance;
            if (wm != null) waveText.text = $"WAVE {Mathf.Max(1, wm.CurrentWave)}";
            bool counting = wm != null && wm.IsCountingDown && (Castle.Instance == null || !Castle.Instance.IsEnded);
            if (callButton.activeSelf != counting) callButton.SetActive(counting);
            if (counting) callLabel.text = wm.CurrentWave == 0 ? $"START WAVE 1   +{wm.CallBonus} G" : $"SKIP TO WAVE {wm.CurrentWave + 1}   +{wm.CallBonus} G";
            speedLabel.text = GameSpeed.Multiplier > 1f ? "SPEED  x2" : "SPEED  x1";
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
                if (c.kind == UnitKind.Soldier && sm != null) { have = sm.TotalCount; max = sm.maxSoldiers; }
                if ((c.kind == UnitKind.Archer || c.kind == UnitKind.FrostArcher) && ap != null) { have = ap.Count(c.kind); max = ap.Max(c.kind); }
                bool drag = SoldierManager.IsDragDeployed(c.kind);
                if (drag && sm != null) { have = sm.Total(c.kind); max = sm.Max(c.kind); }
                bool full = have >= max;

                c.count.text = $"{have} / {max}";
                c.countGrad.Set(full ? RedTop : CountTop, full ? RedBottom : CountBottom);
                c.price.text = $"{price} G";
                c.priceGrad.Set(money ? GoldTop : RedTop, money ? GoldBottom : RedBottom);
                c.ready.text = drag && sm != null && sm.Ready(c.kind) > 0 ? $"x{sm.Ready(c.kind)}" : "";

                // กำลังวาง / ลากตัวนี้อยู่ = ขยายเล็กน้อย, ซื้อไม่ได้ = มืดลง
                bool active = (ArcherPlacer.IsPlacing && ArcherPlacer.Instance.PlacingKind == c.kind)
                           || (BomberDeploy.IsDragging && BomberDeploy.Instance.Kind == c.kind);
                bool usable = active || (money && !full) || (drag && sm != null && sm.Ready(c.kind) > 0);
                c.image.color = usable ? c.baseTint : c.baseTint * Dim;
                c.image.rectTransform.localScale = active ? Vector3.one * 1.06f : Vector3.one;
            }
        }

        void RefreshSlots(Economy e)
        {
            if (e == null) return;
            foreach (var s in slots)
            {
                int n = Count(e, s.item), price = Price(e, s.item);
                bool money = e.CanAfford(price);
                s.count.text = $"{n} / {itemCap}";
                s.price.text = $"{price} G";
                bool redPrice = n <= 0 && !money;
                s.priceGrad.Set(redPrice ? RedTop : GoldTop, redPrice ? RedBottom : GoldBottom);
                s.image.color = n > 0 || money ? Color.white : Dim;
                if (s.hint.gameObject.activeSelf && Time.unscaledTime > s.hintUntil) s.hint.gameObject.SetActive(false);
            }
        }

        void RefreshRoster()
        {
            var sm = SoldierManager.Instance;
            if (rosterPanel == null || sm == null) return;

            // Soldier II: เรียงตามลำดับที่ซื้อ (ตรงกับลำดับสกิล)
            DummySkill.Elites(tmp);
            float cd = DummySkill.Instance != null ? DummySkill.Instance.cooldown : 45f;
            for (int i = 0; i < eliteIcons.Count; i++)
            {
                var ic = eliteIcons[i];
                Soldier s = i < tmp.Count ? tmp[i] : null;
                ic.soldier = s;
                if (s == null)
                {
                    ic.fill.enabled = false;
                    ic.label.text = "II  -";
                    ic.bg.color = new Color(0.1f, 0.1f, 0.1f, 0.5f);
                    ic.select.enabled = false;
                    ic.skillBg.color = SkillOff;
                    ic.skillLabel.text = "SKILL";
                    continue;
                }
                ic.fill.enabled = true;
                SetIcon(ic, s, sm.IsInCastle(s), "II  ");
                float left = DummySkill.CooldownLeft(s);
                if (left > 0f) ic.skillLabel.text = $"SKILL  {Mathf.CeilToInt(left)}s";
                else if (!DummySkill.OnField(s)) ic.skillLabel.text = "SEND OUT";
                else ic.skillLabel.text = "DRAG: SKILL";
                ic.skillBg.color = DummySkill.CanCast(s) ? DummySkill.SkillColor
                    : left > 0f ? Color.Lerp(DummySkill.SkillColor, SkillOff, Mathf.Clamp01(left / Mathf.Max(1f, cd)) * 0.6f + 0.4f)
                    : SkillOff;
            }

            // ทหาร: ในปราสาทก่อน แล้วข้างนอก เรียงเลือดมาก -> น้อย
            tmp.Clear();
            tmp.AddRange(sm.ReserveOf(UnitKind.Soldier));
            tmp.Sort(ByHpDesc);
            int inCastle = tmp.Count;
            int start = tmp.Count;
            tmp.AddRange(sm.DeployedOf(UnitKind.Soldier));
            tmp.Sort(start, tmp.Count - start, Comparer<Soldier>.Create(ByHpDesc));
            for (int i = 0; i < soldierIcons.Count; i++)
            {
                var ic = soldierIcons[i];
                bool show = i < tmp.Count;
                if (ic.bg.gameObject.activeSelf != show) ic.bg.gameObject.SetActive(show);
                if (!show) { ic.soldier = null; continue; }
                ic.soldier = tmp[i];
                SetIcon(ic, tmp[i], i < inCastle, "");
            }

            int eliteIn = 0, eliteOut = 0;
            foreach (var ic in eliteIcons) if (ic.soldier != null) { if (sm.IsInCastle(ic.soldier)) eliteIn++; else eliteOut++; }
            int total = tmp.Count + eliteIn + eliteOut;
            int castle = inCastle + eliteIn;
            rosterTitle.text = $"SOLDIERS   castle {castle}   out {total - castle}";
        }

        void SetIcon(Icon ic, Soldier s, bool inCastle, string tag)
        {
            float pct = Mathf.Clamp01(s.Health.Percent);
            Color col = pct > 0.6f ? HpHigh : pct > 0.3f ? HpMid : HpLow;
            ic.fill.rectTransform.anchorMax = new Vector2(pct, 1f);
            ic.fill.color = inCastle ? col : new Color(col.r, col.g, col.b, 0.4f);
            ic.bg.color = inCastle ? IconBg : new Color(0.1f, 0.1f, 0.1f, 0.5f);
            ic.select.enabled = UnitSelection.Soldier == s;
            int p = Mathf.RoundToInt(pct * 100f);
            ic.label.text = inCastle ? $"{tag}{p}%" : $"{tag}OUT  {p}%";
        }

        void RefreshBuyCursor()
        {
            if (buyCursor == null) return;
            Card hovered = null;
            foreach (var c in cards) if (c.hover != null && c.hover.IsHovered) hovered = c;
            bool show = hovered != null && !BomberDeploy.IsDragging && !ArcherPlacer.IsPlacing;
            if (buyCursor.gameObject.activeSelf != show) buyCursor.gameObject.SetActive(show);
            if (!show) return;
            buyCursor.SetAsLastSibling();
            var mouse = Mouse.current;
            float sf = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            if (mouse != null) buyCursor.anchoredPosition = mouse.position.ReadValue() / sf + new Vector2(18f, 14f);
            var sm = SoldierManager.Instance;
            buyCursorHint.text = SoldierManager.IsDragDeployed(hovered.kind) && sm != null && sm.Ready(hovered.kind) > 0 ? "hold & drag = send" : "";
        }
    }
}
