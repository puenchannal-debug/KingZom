using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CastleDefense
{
    /// หน้าเลือกด่าน + เลือกตัวละครก่อนเริ่ม (แบบ Plants vs. Zombies) ธีม "FINAL" (UiTheme)
    /// - เลือกโหมด: LEVEL 1 / LEVEL 2 (ต้องชนะด่าน 1 ก่อน) / ENDLESS
    /// - พาไปได้สูงสุด maxSlots ประเภท (4) เลือกได้เฉพาะ availableKinds ที่ปลดล็อกในโหมดนั้น
    /// - เกมหยุดจนกว่าจะกด START
    /// ตำแหน่งอิงจอ 1920x1080 (= mockup 1280x718 x 1.5)
    public class LoadoutScreen : MonoBehaviour
    {
        public static LoadoutScreen Instance { get; private set; }

        [Min(1)] public int maxSlots = 4;
        [Tooltip("ทุกประเภทที่แสดงในหน้านี้")]
        public UnitKind[] availableKinds = { UnitKind.Soldier, UnitKind.Archer, UnitKind.FrostArcher, UnitKind.Bomber, UnitKind.Elite };
        [Tooltip("ประเภทที่ใช้ได้ใน LEVEL 1 (Introduction)")]
        public UnitKind[] allowedInIntro = { UnitKind.Soldier };
        [Tooltip("ประเภทที่ยังล็อกใน LEVEL 2 (ด่าน 3 และ Endless ใช้ได้ทุกตัว)")]
        public UnitKind[] lockedInLevel1 = { UnitKind.Bomber, UnitKind.Elite, UnitKind.FrostArcher };
        [Tooltip("ประเภทที่ใช้ได้ใน LEVEL 2 (สอนบาร์แลก + นักธนู) ด่าน 3 ขึ้นไปใช้ได้ทุกตัว")]
        public UnitKind[] allowedInLevel2 = { UnitKind.Soldier, UnitKind.Archer };
        // TODO ด่าน 3: ย้าย Soldier II (Elite) ไปปลดล็อกที่ด่าน 3 (ตอนนี้เปิดให้ลองในด่าน 2 ไปก่อน)

        /// ใช้ประเภทนี้ในโหมดที่เลือกอยู่ได้ไหม
        public bool IsUnlocked(UnitKind k) =>
            GameSession.Mode == GameMode.Level1 ? Array.IndexOf(allowedInIntro, k) >= 0 :
            GameSession.Mode == GameMode.Level2 ? Array.IndexOf(allowedInLevel2, k) >= 0 : true;

        // ด่าน 1-4 ทุกด่านอยู่บนแมพใหม่ (Level5 = ด่าน 4) / ไม่มี Endless และด่านบ้านติดเชื้อแล้ว
        static readonly GameMode[] Modes = { GameMode.Level1, GameMode.Level2, GameMode.Level3, GameMode.Level5 };
        static string ModeLabel(GameMode m) => m == GameMode.Endless ? "ENDLESS" : "LEVEL " + GameSession.LevelNumber(m);

        public bool IsConfirmed { get; private set; }
        public IReadOnlyList<UnitKind> Selected => selected;
        public event Action OnConfirmed;

        readonly List<UnitKind> selected = new List<UnitKind>();

        // ขนาด (หน่วยจอ 1920x1080)
        const float CardW = 240f, CardH = 306f, CardGap = 21f;
        const float SlotW = 144f, SlotH = 168f, SlotGap = 21f;
        const float TabW = 264f, TabH = 60f, TabGap = 21f;
        // ปุ่มเลือกด่านมีมากกว่า 5 ปุ่ม -> แคบลงให้พอดีจอ
        static float TabWidth => Modes.Length > 5 ? 230f : TabW;
        static readonly Color EmptyLine = UiTheme.Hex("5A4030");
        static readonly Color GlowColor = UiTheme.Hex("5CF0A8");
        const float GlowPad = 20f; // แสงฟุ้งออกนอกการ์ด 20px (glow.png 40px ย่อครึ่ง)
        static readonly Color TabLine = UiTheme.Hex("6B5040");

        class CardView
        {
            public UnitKind kind;
            public Image bg, art, status;
            public Text name, desc, price, statusText;
            public GameObject lockIcon;
            public Image glow;
        }

        class SlotView
        {
            public Image box, art, plus;
            public Text label;
        }

        readonly List<CardView> cards = new List<CardView>();
        SlotView[] slots;
        Text teamCount;
        GameObject overlay;
        Button startButton;
        Image startInner;
        Text startText;
        readonly Image[] modeBgs = new Image[Modes.Length];
        readonly Text[] modeTexts = new Text[Modes.Length];

        bool skip;

        void Awake()
        {
            Instance = this;
            // Restart: ใช้ทีมเดิม ไม่ต้องเลือกใหม่
            skip = GameSession.SkipLoadoutOnce && GameSession.LastLoadout != null && GameSession.LastLoadout.Count > 0;
            GameSession.SkipLoadoutOnce = false;
            if (skip) selected.AddRange(GameSession.LastLoadout);
            else
                foreach (var k in availableKinds)
                    if (selected.Count < maxSlots && !selected.Contains(k) && IsUnlocked(k)) selected.Add(k);
            GameSpeed.SetLoadoutPause(true);
            Build();
            Refresh();
        }

        void Start()
        {
            if (skip) Confirm();
            else GameSpeed.SetLoadoutPause(true); // ย้ำอีกครั้งหลังซีนเก่าถูกทำลาย (Restart / Menu)
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!IsConfirmed) Refresh(); // ราคาอ่านจาก Manager ที่อาจ Awake ทีหลัง
        }

        public bool Has(UnitKind k) => selected.Contains(k);

        void Toggle(UnitKind k)
        {
            if (selected.Contains(k)) selected.Remove(k);
            else if (selected.Count < maxSlots && IsUnlocked(k)) selected.Add(k);
            Refresh();
        }

        void Confirm()
        {
            if (IsConfirmed || selected.Count == 0) return;
            if (SwitchSceneIfNeeded()) return;
            IsConfirmed = true;
            GameSession.LastLoadout = new List<UnitKind>(selected);
            overlay.SetActive(false);
            GameSpeed.SetLoadoutPause(false);
            OnConfirmed?.Invoke();
        }

        /// ด่านที่เลือกอยู่คนละซีนกับซีนนี้ (ด่าน 4 = ซีน Level4 / ด่านอื่น = ซีนหลัก) -> โหลดซีนนั้นแล้วเริ่มเลยด้วยทีมที่เลือกไว้
        bool SwitchSceneIfNeeded()
        {
            string want = GameSession.SceneFor(GameSession.Mode);
            string current = SceneManager.GetActiveScene().name;
            bool needSwitch = want != null ? current != want : GameSession.IsLevelScene(current);
            if (!needSwitch) return false;
            if (want != null && !Application.CanStreamedLevelBeLoaded(want))
            {
                Debug.LogError($"[LoadoutScreen] ไม่เจอซีน {want} ใน Build Settings (สร้างจาก Tools > Castle Defense > Level 4) -> เล่นในซีนนี้ไปก่อน");
                return false;
            }
            GameSession.LastLoadout = new List<UnitKind>(selected);
            GameSession.SkipLoadoutOnce = true;
            LaneMap.Invalidate();
            UnitSelection.Clear();
            if (want != null) SceneManager.LoadScene(want);
            else SceneManager.LoadScene(0);
            return true;
        }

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

        // ---------- สร้าง UI ----------
        void Build()
        {
            var bgCol = UiTheme.Night; bgCol.a = 0.82f;
            var root = UiKit.NewImage(transform, "LoadoutScreen", bgCol, true);
            UiKit.Stretch(root.rectTransform);
            overlay = root.gameObject;
            UiKit.SetLayer(overlay, UiKit.LayerLoadout); // อยู่บนสุดเสมอ
            var t = root.transform;
            var top = new Vector2(0.5f, 1f);

            // หัวข้อ
            var title = UiTheme.Title(t, "Title", 69, UiTheme.Price, UiTheme.PriceShadow, 3f, new Vector2(4.5f, -4.5f));
            title.text = "CHOOSE LEVEL & UNITS";
            UiKit.Place(title.rectTransform, top, top, new Vector2(0f, -54f), new Vector2(1600f, 80f));
            var sub = UiTheme.Body(t, "Subtitle", 22, UiTheme.Hex("E8DCC2"));
            sub.text = $"Bring up to {maxSlots} unit types";
            UiKit.Place(sub.rectTransform, top, top, new Vector2(0f, -136f), new Vector2(1600f, 30f));
            var stripe = UiTheme.Stripe(t, "Stripe", 8f);
            UiKit.Place(stripe.rectTransform, top, top, new Vector2(0f, -174f), new Vector2(540f, 8f));

            // เลือกโหมด
            for (int i = 0; i < Modes.Length; i++)
            {
                var mode = Modes[i];
                var bg = UiTheme.Box(t, "Mode_" + mode, UiTheme.Wood, TabLine, 9f, true);
                UiKit.Place(bg.rectTransform, top, top, new Vector2((i - (Modes.Length - 1) * 0.5f) * (TabWidth + TabGap), -202f), new Vector2(TabWidth, TabH));
                UiTheme.HardShadow(bg, 6f, UiTheme.Night);
                var btn = bg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.transition = Selectable.Transition.None;
                UiHoverOutline.AddTo(bg.gameObject);
                modeBgs[i] = bg;
                modeTexts[i] = UiTheme.Title(bg.transform, "Label", 27, UiTheme.Cream, UiTheme.Night, 0f, Vector2.zero);
                modeTexts[i].text = ModeLabel(mode);
                UiKit.Stretch(modeTexts[i].rectTransform);
                btn.onClick.AddListener(() =>
                {
                    if (!GameSession.IsModeUnlocked(mode)) return;
                    GameSession.Mode = mode;
                    selected.RemoveAll(k => !IsUnlocked(k));
                    Refresh();
                });
            }

            // ทีม
            var teamRow = Row(t, "TeamLabel", -282f, "YOUR TEAM", out teamCount);
            slots = new SlotView[maxSlots];
            for (int i = 0; i < maxSlots; i++)
            {
                float x = (i - (maxSlots - 1) * 0.5f) * (SlotW + SlotGap);
                var sv = new SlotView();
                sv.box = UiTheme.Box(t, "Slot" + i, UiTheme.Wood, UiTheme.Gold, 12f);
                UiKit.Place(sv.box.rectTransform, top, top, new Vector2(x, -334f), new Vector2(SlotW, SlotH));
                UiTheme.HardShadow(sv.box, 6f, UiTheme.Night);
                sv.art = UiKit.NewImage(sv.box.transform, "Card", Color.white);
                sv.art.preserveAspect = true;
                UiKit.Place(sv.art.rectTransform, top, top, new Vector2(0f, -12f), new Vector2(114f, 114f));
                sv.plus = UiTheme.Icon(sv.box.transform, "Plus", "plus", TabLine);
                UiKit.Place(sv.plus.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(42f, 42f));
                sv.label = UiTheme.Body(sv.box.transform, "Label", 20, UiTheme.Cream);
                UiKit.Place(sv.label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(SlotW, 26f));
                slots[i] = sv;
            }

            // การ์ดตัวละคร
            Row(t, "AvailableLabel", -522f, "AVAILABLE UNITS", out var hint);
            hint.text = "click to add / remove";
            int total = availableKinds.Length;
            for (int i = 0; i < total; i++)
            {
                float x = (i - (total - 1) * 0.5f) * (CardW + CardGap);
                BuildCard(t, availableKinds[i], new Vector2(x, -574f));
            }

            // ปุ่มเริ่ม (กรอบหลังคา + พื้นแดงลงรัก)
            var content = UiTheme.RoofPanel(t, "StartButton", 42f, UiTheme.Lacquer, out var box);
            UiKit.Place(box, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 21f), new Vector2(450f, 126f));
            startInner = box.Find("Inner").GetComponent<Image>();
            var hit = UiKit.NewImage(box, "Hit", new Color(0f, 0f, 0f, 0f), true);
            UiKit.Stretch(hit.rectTransform);
            startButton = hit.gameObject.AddComponent<Button>();
            startButton.targetGraphic = hit;
            startButton.transition = Selectable.Transition.None;
            startButton.onClick.AddListener(Confirm);
            var lay = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            lay.spacing = 18f;
            lay.childAlignment = TextAnchor.MiddleCenter;
            lay.childControlWidth = true; lay.childControlHeight = true;
            lay.childForceExpandWidth = false; lay.childForceExpandHeight = false;
            var bell = UiKit.NewImage(content, "Bell", Color.white);
            bell.sprite = UiKit.LoadSprite("CastleDefense/UI/bell");
            bell.preserveAspect = true;
            var le = bell.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 51f; le.preferredHeight = 51f;
            startText = UiTheme.Title(content, "Label", 48, UiTheme.Cream, UiTheme.LacquerDark, 0f, new Vector2(3f, -3f));
            startText.text = "START";
            startText.horizontalOverflow = HorizontalWrapMode.Wrap;

            root.transform.SetAsLastSibling();
        }

        /// หัวข้อทอง + ข้อความเล็กข้างๆ (เช่น "YOUR TEAM  2 / 4") กึ่งกลางจอ
        Transform Row(Transform parent, string name, float y, string label, out Text small)
        {
            var row = UiKit.NewRect(parent, name);
            UiKit.Place(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(900f, 36f));
            var lay = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            lay.spacing = 12f;
            lay.childAlignment = TextAnchor.MiddleCenter;
            lay.childControlWidth = true; lay.childControlHeight = true;
            lay.childForceExpandWidth = false; lay.childForceExpandHeight = false;
            var big = UiTheme.Title(row, "Label", 30, UiTheme.GoldText, UiTheme.Night, 0f, Vector2.zero);
            big.text = label;
            big.horizontalOverflow = HorizontalWrapMode.Wrap;
            small = UiTheme.Body(row, "Small", 21, UiTheme.CreamDim);
            small.horizontalOverflow = HorizontalWrapMode.Wrap;
            return row;
        }

        void BuildCard(Transform parent, UnitKind kind, Vector2 pos)
        {
            var top = new Vector2(0.5f, 1f);
            var cv = new CardView { kind = kind };
            // แสงเรืองสีเขียวรอบการ์ด (อยู่หลังการ์ด) โชว์ตอนเลือก
            cv.glow = UiKit.NewImage(parent, "Glow_" + kind, GlowColor);
            cv.glow.sprite = UiTheme.SlicedSprite("glow", new Vector4(48f, 48f, 48f, 48f));
            cv.glow.type = Image.Type.Sliced;
            cv.glow.pixelsPerUnitMultiplier = 40f / GlowPad;
            UiKit.Place(cv.glow.rectTransform, top, top, pos + new Vector2(0f, GlowPad), new Vector2(CardW + GlowPad * 2f, CardH + GlowPad * 2f));
            cv.bg = UiTheme.Box(parent, "Card_" + kind, UiTheme.Wood, UiTheme.Bronze, 12f, true);
            UiKit.Place(cv.bg.rectTransform, top, top, pos, new Vector2(CardW, CardH));
            UiTheme.HardShadow(cv.bg, 9f, UiTheme.Night);
            var btn = cv.bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = cv.bg;
            btn.transition = Selectable.Transition.None;
            UiHoverOutline.AddTo(cv.bg.gameObject);
            btn.onClick.AddListener(() => Toggle(kind));

            cv.art = UiTheme.Icon(cv.bg.transform, "Card", CardSprite(kind), Color.white);
            UiKit.Place(cv.art.rectTransform, top, top, new Vector2(0f, -12f), new Vector2(120f, 120f));

            cv.name = UiTheme.Title(cv.bg.transform, "Name", 26, UiTheme.Cream, UiTheme.Night, 0f, Vector2.zero);
            cv.name.text = UnitCatalog.Name(kind);
            UiKit.Place(cv.name.rectTransform, top, top, new Vector2(0f, -144f), new Vector2(CardW - 10f, 30f));

            cv.desc = UiTheme.Body(cv.bg.transform, "Desc", 16, UiTheme.Hex("E8DCC2"));
            cv.desc.text = UnitCatalog.Description(kind);
            cv.desc.alignment = TextAnchor.UpperCenter;
            cv.desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            cv.desc.lineSpacing = 0.9f;
            UiKit.Place(cv.desc.rectTransform, top, top, new Vector2(0f, -176f), new Vector2(CardW - 30f, 44f));

            var bottom = new Vector2(0.5f, 0f);
            cv.price = UiTheme.Title(cv.bg.transform, "Price", 26, UiTheme.Price, UiTheme.PriceShadow, 0f, new Vector2(3f, -3f));
            UiKit.Place(cv.price.rectTransform, bottom, bottom, new Vector2(0f, 40f), new Vector2(CardW, 30f));

            cv.status = UiKit.NewImage(cv.bg.transform, "Status", UiTheme.WoodLight);
            UiKit.Place(cv.status.rectTransform, bottom, bottom, new Vector2(0f, 4.5f), new Vector2(CardW - 9f, 33f));
            var sl = cv.status.gameObject.AddComponent<HorizontalLayoutGroup>();
            sl.spacing = 7f;
            sl.childAlignment = TextAnchor.MiddleCenter;
            sl.childControlWidth = true; sl.childControlHeight = true;
            sl.childForceExpandWidth = false; sl.childForceExpandHeight = false;
            var lk = UiTheme.Icon(cv.status.transform, "Lock", "lock", UiTheme.Muted);
            var lle = lk.gameObject.AddComponent<LayoutElement>();
            lle.preferredWidth = 18f; lle.preferredHeight = 18f;
            cv.lockIcon = lk.gameObject;
            cv.statusText = UiTheme.Body(cv.status.transform, "Text", 16, UiTheme.Cream);
            cv.statusText.horizontalOverflow = HorizontalWrapMode.Wrap;

            cards.Add(cv);
        }

        void Refresh()
        {
            if (!GameSession.IsModeUnlocked(GameSession.Mode)) GameSession.Mode = GameMode.Level1;
            for (int i = 0; i < Modes.Length; i++)
            {
                bool open = GameSession.IsModeUnlocked(Modes[i]);
                bool on = GameSession.Mode == Modes[i];
                UiTheme.SetBox(modeBgs[i], on ? UiTheme.Jade : open ? UiTheme.Wood : UiTheme.Night, on ? UiTheme.GoldText : open ? TabLine : UiTheme.Line);
                modeTexts[i].text = open ? ModeLabel(Modes[i]) : ModeLabel(Modes[i]) + $"  (clear Level {GameSession.LevelNumber(Modes[i]) - 1})";
                modeTexts[i].fontSize = open ? 27 : 20;
                modeTexts[i].color = on ? UiTheme.Cream : open ? UiTheme.Hex("CDBB98") : UiTheme.Muted;
            }

            teamCount.text = $"{selected.Count} / {maxSlots}";
            for (int i = 0; i < slots.Length; i++)
            {
                var sv = slots[i];
                bool has = i < selected.Count;
                sv.art.gameObject.SetActive(has);
                sv.plus.gameObject.SetActive(!has);
                if (has) sv.art.sprite = UiTheme.Sprite(CardSprite(selected[i]));
                sv.label.text = has ? UnitCatalog.Name(selected[i]) : "EMPTY";
                sv.label.color = has ? UiTheme.Cream : UiTheme.Hex("8A7D70");
                var fill = has ? UiTheme.Wood : UiTheme.Night;
                fill.a = has ? 0.92f : 0.75f;
                UiTheme.SetBox(sv.box, fill, has ? UiTheme.Gold : EmptyLine);
            }

            bool full = selected.Count >= maxSlots;
            foreach (var cv in cards)
            {
                bool on = selected.Contains(cv.kind);
                bool unlocked = IsUnlocked(cv.kind);
                UiTheme.SetBox(cv.bg, on ? UiTheme.JadeDark : unlocked ? UiTheme.Wood : UiTheme.Hex("1A1412"),
                                      on ? UiTheme.GoldText : unlocked ? UiTheme.Bronze : UiTheme.Hex("3A2E28"));
                cv.glow.gameObject.SetActive(on);
                if (on)
                {
                    var g = GlowColor;
                    g.a = 0.65f + 0.3f * Mathf.Sin(Time.unscaledTime * 3f); // เต้นเบาๆ
                    cv.glow.color = g;
                }
                cv.art.color = unlocked ? Color.white : new Color(0.4f, 0.4f, 0.4f, 0.8f);
                cv.name.color = unlocked ? UiTheme.Cream : UiTheme.Muted;
                cv.desc.color = unlocked ? UiTheme.Hex("E8DCC2") : UiTheme.Hex("8A7D70");
                cv.price.text = $"{UnitCatalog.Price(cv.kind)} G";
                cv.price.color = unlocked ? UiTheme.Price : new Color(UiTheme.Price.r, UiTheme.Price.g, UiTheme.Price.b, 0.45f);
                cv.lockIcon.SetActive(!unlocked);
                cv.statusText.text = !unlocked ? "LOCKED IN THIS LEVEL" : on ? "SELECTED" : full ? "TEAM FULL" : "TAP TO ADD";
                cv.status.color = on ? UiTheme.Jade : !unlocked ? UiTheme.Night : UiTheme.WoodLight;
                cv.statusText.color = on ? UiTheme.Cream : !unlocked ? UiTheme.Muted : UiTheme.CreamDim;
            }

            bool canStart = selected.Count > 0;
            startButton.interactable = canStart;
            startInner.color = canStart ? UiTheme.Lacquer : UiTheme.Hex("4A3A36");
            startText.color = canStart ? UiTheme.Cream : UiTheme.Muted;
        }
    }
}
