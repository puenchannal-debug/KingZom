using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// หน้าเลือกด่าน + เลือกตัวละครก่อนเริ่ม (แบบ Plants vs. Zombies)
    /// - เลือกโหมด: LEVEL 1 (5 wave) หรือ ENDLESS
    /// - พาไปได้สูงสุด maxSlots ประเภท (4) เลือกได้เฉพาะ availableKinds ช่องที่เหลือแสดงเป็น LOCKED
    /// - เกมหยุดจนกว่าจะกด START
    public class LoadoutScreen : MonoBehaviour
    {
        public static LoadoutScreen Instance { get; private set; }

        [Min(1)] public int maxSlots = 4;
        [Tooltip("ทุกประเภทที่แสดงในหน้านี้")]
        public UnitKind[] availableKinds = { UnitKind.Soldier, UnitKind.Archer, UnitKind.FrostArcher, UnitKind.Bomber, UnitKind.Elite };
        [Tooltip("ประเภทที่ยังล็อกใน LEVEL 1 (ด่าน 2 และ Endless ใช้ได้ทุกตัว)")]
        public UnitKind[] lockedInLevel1 = { UnitKind.Bomber, UnitKind.Elite, UnitKind.FrostArcher };
        // TODO ด่าน 3: ย้าย Soldier II (Elite) ไปปลดล็อกที่ด่าน 3 (ตอนนี้เปิดให้ลองในด่าน 2 ไปก่อน)

        /// ใช้ประเภทนี้ในโหมดที่เลือกอยู่ได้ไหม
        public bool IsUnlocked(UnitKind k) => GameSession.Mode != GameMode.Level1 || Array.IndexOf(lockedInLevel1, k) < 0;

        static readonly GameMode[] Modes = { GameMode.Level1, GameMode.Level2, GameMode.Endless };
        static string ModeLabel(GameMode m) => m == GameMode.Level1 ? "LEVEL 1" : m == GameMode.Level2 ? "LEVEL 2" : "ENDLESS";

        public bool IsConfirmed { get; private set; }
        public IReadOnlyList<UnitKind> Selected => selected;
        public event Action OnConfirmed;

        readonly List<UnitKind> selected = new List<UnitKind>();

        static readonly Color CardOff = new Color(0.16f, 0.16f, 0.2f, 1f);
        static readonly Color CardOn = new Color(0.15f, 0.45f, 0.22f, 1f);
        static readonly Color GoldColor = new Color(1f, 0.8f, 0.15f);
        static readonly Color ModeOff = new Color(0.2f, 0.2f, 0.25f, 1f);

        class CardView { public UnitKind kind; public Image bg; public Text tag; public Text price; }
        readonly List<CardView> cards = new List<CardView>();
        Image[] slotSwatch;
        Text[] slotLabel;
        GameObject overlay;
        Button startButton;
        Image startBg;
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
            IsConfirmed = true;
            GameSession.LastLoadout = new List<UnitKind>(selected);
            overlay.SetActive(false);
            GameSpeed.SetLoadoutPause(false);
            OnConfirmed?.Invoke();
        }

        // ---------- สร้าง UI ----------
        void Build()
        {
            var root = UiKit.NewImage(transform, "LoadoutScreen", new Color(0.03f, 0.03f, 0.05f, 0.92f), true);
            UiKit.Stretch(root.rectTransform);
            overlay = root.gameObject;
            UiKit.SetLayer(overlay, UiKit.LayerLoadout); // อยู่บนสุดเสมอ
            var t = root.transform;
            Vector2 c = new Vector2(0.5f, 0.5f);
            Vector2 top = new Vector2(0.5f, 1f);

            var title = UiKit.NewText(t, "Title", "CHOOSE LEVEL & UNITS", 58, TextAnchor.MiddleCenter, Color.white);
            UiKit.Place(title.rectTransform, top, c, new Vector2(0, -70), new Vector2(1600, 80));
            var sub = UiKit.NewText(t, "Subtitle", $"Bring up to {maxSlots} unit types", 26, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.8f));
            UiKit.Place(sub.rectTransform, top, c, new Vector2(0, -122), new Vector2(1600, 36));

            // เลือกโหมด: LEVEL 1 / LEVEL 2 (ต้องชนะด่าน 1 ก่อน) / ENDLESS
            for (int i = 0; i < Modes.Length; i++)
            {
                var mode = Modes[i];
                var btn = UiKit.NewButton(t, "Mode_" + mode, ModeOff, out modeBgs[i]);
                UiKit.Place(modeBgs[i].rectTransform, top, c, new Vector2((i - 1) * 300f, -190), new Vector2(280, 60));
                modeTexts[i] = UiKit.NewText(modeBgs[i].transform, "Label", ModeLabel(mode), 24, TextAnchor.MiddleCenter, Color.white);
                UiKit.Stretch(modeTexts[i].rectTransform);
                UiHoverOutline.AddTo(modeBgs[i].gameObject);
                btn.onClick.AddListener(() =>
                {
                    if (!GameSession.IsModeUnlocked(mode)) return;
                    GameSession.Mode = mode;
                    selected.RemoveAll(k => !IsUnlocked(k));
                    Refresh();
                });
            }

            // ช่องทีม
            var teamLabel = UiKit.NewText(t, "TeamLabel", "YOUR TEAM", 30, TextAnchor.MiddleCenter, GoldColor);
            UiKit.Place(teamLabel.rectTransform, c, c, new Vector2(0, 295), new Vector2(600, 40));
            slotSwatch = new Image[maxSlots];
            slotLabel = new Text[maxSlots];
            const float slot = 150f, slotGap = 20f;
            for (int i = 0; i < maxSlots; i++)
            {
                float x = (i - (maxSlots - 1) * 0.5f) * (slot + slotGap);
                var box = UiKit.NewImage(t, "Slot" + i, new Color(1f, 1f, 1f, 0.08f));
                UiKit.Place(box.rectTransform, c, c, new Vector2(x, 190), new Vector2(slot, slot));
                slotSwatch[i] = UiKit.NewImage(box.transform, "Swatch", Color.white);
                UiKit.Place(slotSwatch[i].rectTransform, top, top, new Vector2(0, -15), new Vector2(80, 80));
                slotLabel[i] = UiKit.NewText(box.transform, "Label", "", 24, TextAnchor.MiddleCenter, Color.white);
                UiKit.Place(slotLabel[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(slot, 30));
            }

            // การ์ดตัวละคร (ที่ปลดล็อก + LOCKED)
            var availLabel = UiKit.NewText(t, "AvailableLabel", "AVAILABLE UNITS  (click to add / remove)", 28, TextAnchor.MiddleCenter, GoldColor);
            UiKit.Place(availLabel.rectTransform, c, c, new Vector2(0, 60), new Vector2(900, 40));
            int lockedCount = Mathf.Max(0, maxSlots - availableKinds.Length);
            int total = availableKinds.Length + lockedCount;
            const float cw = 240f, ch = 260f, cgap = 30f;
            for (int i = 0; i < total; i++)
            {
                float x = (i - (total - 1) * 0.5f) * (cw + cgap);
                if (i < availableKinds.Length) BuildCard(t, availableKinds[i], new Vector2(x, -100), new Vector2(cw, ch));
                else BuildLockedCard(t, new Vector2(x, -100), new Vector2(cw, ch));
            }

            // ปุ่มเริ่ม
            startButton = UiKit.NewButton(t, "StartButton", new Color(0.9f, 0.7f, 0.1f), out startBg);
            UiKit.Place(startBg.rectTransform, new Vector2(0.5f, 0f), c, new Vector2(0, 100), new Vector2(360, 100));
            var st = UiKit.NewText(startBg.transform, "Label", "START", 48, TextAnchor.MiddleCenter, Color.black);
            UiKit.Stretch(st.rectTransform);
            startButton.onClick.AddListener(Confirm);

            root.transform.SetAsLastSibling();
        }

        void BuildCard(Transform parent, UnitKind kind, Vector2 pos, Vector2 size)
        {
            var btn = UiKit.NewButton(parent, "Card_" + kind, CardOff, out Image bg);
            Vector2 c = new Vector2(0.5f, 0.5f);
            UiKit.Place(bg.rectTransform, c, c, pos, size);
            btn.onClick.AddListener(() => Toggle(kind));

            var top = new Vector2(0.5f, 1f);
            var sw = UiKit.NewImage(bg.transform, "Swatch", UnitCatalog.Tint(kind));
            UiKit.Place(sw.rectTransform, top, top, new Vector2(0, -20), new Vector2(90, 90));
            var nameText = UiKit.NewText(bg.transform, "Name", UnitCatalog.Name(kind), 32, TextAnchor.MiddleCenter, Color.white);
            UiKit.Place(nameText.rectTransform, top, top, new Vector2(0, -125), new Vector2(size.x, 40));
            var desc = UiKit.NewText(bg.transform, "Desc", UnitCatalog.Description(kind), 18, TextAnchor.UpperCenter, new Color(0.85f, 0.85f, 0.85f));
            UiKit.Place(desc.rectTransform, top, top, new Vector2(0, -158), new Vector2(size.x, 50));
            var price = UiKit.NewText(bg.transform, "Price", "", 24, TextAnchor.MiddleCenter, GoldColor);
            UiKit.Place(price.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 42), new Vector2(size.x, 30));
            var tag = UiKit.NewText(bg.transform, "Tag", "", 22, TextAnchor.MiddleCenter, Color.white);
            UiKit.Place(tag.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 10), new Vector2(size.x, 30));

            cards.Add(new CardView { kind = kind, bg = bg, tag = tag, price = price });
        }

        void BuildLockedCard(Transform parent, Vector2 pos, Vector2 size)
        {
            var bg = UiKit.NewImage(parent, "Card_Locked", new Color(0.1f, 0.1f, 0.1f, 1f));
            Vector2 c = new Vector2(0.5f, 0.5f);
            UiKit.Place(bg.rectTransform, c, c, pos, size);
            var q = UiKit.NewText(bg.transform, "Q", "?", 110, TextAnchor.MiddleCenter, new Color(0.35f, 0.35f, 0.35f));
            UiKit.Place(q.rectTransform, c, c, new Vector2(0, 20), size);
            var l = UiKit.NewText(bg.transform, "Label", "LOCKED", 26, TextAnchor.MiddleCenter, new Color(0.5f, 0.5f, 0.5f));
            UiKit.Place(l.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 25), new Vector2(size.x, 30));
        }

        void Refresh()
        {
            if (!GameSession.IsModeUnlocked(GameSession.Mode)) GameSession.Mode = GameMode.Level1;
            for (int i = 0; i < Modes.Length; i++)
            {
                bool open = GameSession.IsModeUnlocked(Modes[i]);
                modeBgs[i].color = GameSession.Mode == Modes[i] ? CardOn : open ? ModeOff : new Color(0.1f, 0.1f, 0.1f, 1f);
                modeTexts[i].text = open ? ModeLabel(Modes[i]) : ModeLabel(Modes[i]) + "  (clear Level 1)";
                modeTexts[i].color = open ? Color.white : new Color(0.5f, 0.5f, 0.5f);
            }

            for (int i = 0; i < slotSwatch.Length; i++)
            {
                bool has = i < selected.Count;
                slotSwatch[i].enabled = has;
                if (has) slotSwatch[i].color = UnitCatalog.Tint(selected[i]);
                slotLabel[i].text = has ? UnitCatalog.Name(selected[i]) : "EMPTY";
                slotLabel[i].color = has ? Color.white : new Color(0.5f, 0.5f, 0.5f);
            }
            foreach (var cv in cards)
            {
                bool on = selected.Contains(cv.kind);
                bool unlocked = IsUnlocked(cv.kind);
                cv.bg.color = on ? CardOn : unlocked ? CardOff : new Color(0.08f, 0.08f, 0.08f, 1f);
                cv.tag.text = !unlocked ? "LOCKED IN THIS LEVEL" : on ? "SELECTED" : selected.Count >= maxSlots ? "TEAM FULL" : "+ ADD";
                cv.price.text = $"Cost {UnitCatalog.Price(cv.kind)} G";
            }
            bool canStart = selected.Count > 0;
            startButton.interactable = canStart;
            startBg.color = canStart ? new Color(0.9f, 0.7f, 0.1f) : new Color(0.4f, 0.4f, 0.4f);
        }
    }
}
