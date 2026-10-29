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

        // สไตล์ตามเทมเพลต Figma (UiStyle): การ์ดกรอบศาลา + พื้นลายคลื่น + ปุ่มกล่องขอบมน + ฟอนต์ Fredoka
        static readonly Color CardOff = Color.white;
        static readonly Color CardOn = new Color(0.55f, 1f, 0.6f, 1f);
        static readonly Color CardLocked = new Color(0.4f, 0.4f, 0.4f, 1f);
        static readonly Color GoldColor = new Color(1f, 0.8f, 0.15f);
        static readonly Color ModeOff = UiStyle.Gray;

        class CardView { public UnitKind kind; public Image bg; public Image art; public Text tag; public Text price; }
        readonly List<CardView> cards = new List<CardView>();
        Image[] slotSwatch;
        Text[] slotLabel;
        Image[] slotBox;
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
            var root = UiKit.NewImage(transform, "LoadoutScreen", new Color(0.03f, 0.03f, 0.05f, 0.88f), true);
            UiKit.Stretch(root.rectTransform);
            overlay = root.gameObject;
            UiKit.SetLayer(overlay, UiKit.LayerLoadout); // อยู่บนสุดเสมอ
            var t = root.transform;
            Vector2 c = new Vector2(0.5f, 0.5f);
            Vector2 top = new Vector2(0.5f, 1f);

            var title = UiStyle.GoldLabel(t, "Title", 60);
            title.text = "CHOOSE LEVEL & UNITS";
            UiKit.Place(title.rectTransform, top, c, new Vector2(0, -66), new Vector2(1600, 80));
            var sub = UiStyle.Label(t, "Subtitle", 24, 2f);
            sub.text = $"Bring up to {maxSlots} unit types";
            UiKit.Place(sub.rectTransform, top, c, new Vector2(0, -118), new Vector2(1600, 36));

            // เลือกโหมด: LEVEL 1 / LEVEL 2 (ต้องชนะด่าน 1 ก่อน) / ENDLESS
            for (int i = 0; i < Modes.Length; i++)
            {
                var mode = Modes[i];
                var btn = UiStyle.Button(t, "Mode_" + mode, ModeOff, out modeBgs[i]);
                UiKit.Place(modeBgs[i].rectTransform, top, c, new Vector2((i - 1) * 300f, -184), new Vector2(280, 62));
                modeTexts[i] = UiStyle.Label(modeBgs[i].transform, "Label", 24);
                modeTexts[i].text = ModeLabel(mode);
                UiKit.Stretch(modeTexts[i].rectTransform);
                modeTexts[i].rectTransform.anchoredPosition = new Vector2(0f, 2f);
                btn.onClick.AddListener(() =>
                {
                    if (!GameSession.IsModeUnlocked(mode)) return;
                    GameSession.Mode = mode;
                    selected.RemoveAll(k => !IsUnlocked(k));
                    Refresh();
                });
            }

            // ช่องทีม: การ์ดกรอบศาลาขนาดเล็ก
            var teamLabel = UiStyle.GoldLabel(t, "TeamLabel", 30);
            teamLabel.text = "YOUR TEAM";
            UiKit.Place(teamLabel.rectTransform, c, c, new Vector2(0, 300), new Vector2(600, 40));
            slotSwatch = new Image[maxSlots];
            slotLabel = new Text[maxSlots];
            slotBox = new Image[maxSlots];
            const float slot = 150f, slotGap = 24f;
            for (int i = 0; i < maxSlots; i++)
            {
                float x = (i - (maxSlots - 1) * 0.5f) * (slot + slotGap);
                var box = UiStyle.Panel(t, "Slot" + i, false);
                UiKit.Place(box.rectTransform, c, c, new Vector2(x, 186), new Vector2(slot, slot + 20f));
                slotBox[i] = box;
                slotSwatch[i] = UiKit.NewImage(box.transform, "Card", Color.white);
                slotSwatch[i].preserveAspect = true;
                UiKit.Place(slotSwatch[i].rectTransform, top, top, new Vector2(0, -6), new Vector2(124, 124));
                slotLabel[i] = UiStyle.Label(box.transform, "Label", 20, 2f);
                UiKit.Place(slotLabel[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 10), new Vector2(slot, 28));
            }

            // การ์ดตัวละคร (ที่ปลดล็อก + LOCKED)
            var availLabel = UiStyle.GoldLabel(t, "AvailableLabel", 28);
            availLabel.text = "AVAILABLE UNITS  (click to add / remove)";
            UiKit.Place(availLabel.rectTransform, c, c, new Vector2(0, 66), new Vector2(1000, 40));
            int lockedCount = Mathf.Max(0, maxSlots - availableKinds.Length);
            int total = availableKinds.Length + lockedCount;
            const float cw = 250f, ch = 330f, cgap = 26f;
            for (int i = 0; i < total; i++)
            {
                float x = (i - (total - 1) * 0.5f) * (cw + cgap);
                if (i < availableKinds.Length) BuildCard(t, availableKinds[i], new Vector2(x, -130), new Vector2(cw, ch));
                else BuildLockedCard(t, new Vector2(x, -130), new Vector2(cw, ch));
            }

            // ปุ่มเริ่ม
            startButton = UiStyle.Button(t, "StartButton", UiStyle.Gold, out startBg);
            UiKit.Place(startBg.rectTransform, new Vector2(0.5f, 0f), c, new Vector2(0, 80), new Vector2(380, 100));
            var st = UiStyle.Label(startBg.transform, "Label", 50, 4f);
            st.text = "START";
            UiKit.Stretch(st.rectTransform);
            st.rectTransform.anchoredPosition = new Vector2(0f, 3f);
            startButton.onClick.AddListener(Confirm);

            root.transform.SetAsLastSibling();
        }

        void BuildCard(Transform parent, UnitKind kind, Vector2 pos, Vector2 size)
        {
            var bg = UiStyle.Panel(parent, "Card_" + kind);
            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            UiHoverOutline.AddTo(bg.gameObject);
            Vector2 c = new Vector2(0.5f, 0.5f);
            UiKit.Place(bg.rectTransform, c, c, pos, size);
            btn.onClick.AddListener(() => Toggle(kind));

            var top = new Vector2(0.5f, 1f);
            var art = UiKit.NewImage(bg.transform, "Card", Color.white);
            art.sprite = UiStyle.Sprite(UiStyle.CardSprite(kind));
            art.preserveAspect = true;
            if (kind == UnitKind.FrostArcher) art.color = UiStyle.FrostTint;
            UiKit.Place(art.rectTransform, top, top, new Vector2(0, -4), new Vector2(170, 170));
            var nameText = UiStyle.Label(bg.transform, "Name", 28);
            nameText.text = UnitCatalog.Name(kind);
            UiKit.Place(nameText.rectTransform, top, top, new Vector2(0, -176), new Vector2(size.x, 34));
            var desc = UiStyle.Label(bg.transform, "Desc", 16, 1.5f);
            desc.text = UnitCatalog.Description(kind);
            desc.alignment = TextAnchor.UpperCenter;
            UiKit.Place(desc.rectTransform, top, top, new Vector2(0, -210), new Vector2(size.x - 16f, 44));
            var price = UiStyle.GoldLabel(bg.transform, "Price", 26);
            UiKit.Place(price.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 46), new Vector2(size.x, 32));
            var tag = UiStyle.Label(bg.transform, "Tag", 18, 2f);
            UiKit.Place(tag.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 18), new Vector2(size.x, 26));

            cards.Add(new CardView { kind = kind, bg = bg, art = art, tag = tag, price = price });
        }

        void BuildLockedCard(Transform parent, Vector2 pos, Vector2 size)
        {
            var bg = UiStyle.Panel(parent, "Card_Locked", false);
            bg.color = CardLocked;
            Vector2 c = new Vector2(0.5f, 0.5f);
            UiKit.Place(bg.rectTransform, c, c, pos, size);
            var art = UiKit.NewImage(bg.transform, "Card", new Color(0.35f, 0.35f, 0.35f));
            art.sprite = UiStyle.Sprite("card_blank");
            art.preserveAspect = true;
            UiKit.Place(art.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -4), new Vector2(170, 170));
            var q = UiStyle.Label(art.transform, "Q", 90, 4f);
            q.text = "?";
            UiKit.Stretch(q.rectTransform);
            var l = UiStyle.Label(bg.transform, "Label", 24);
            l.text = "LOCKED";
            UiKit.Place(l.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(size.x, 30));
        }

        void Refresh()
        {
            if (!GameSession.IsModeUnlocked(GameSession.Mode)) GameSession.Mode = GameMode.Level1;
            for (int i = 0; i < Modes.Length; i++)
            {
                bool open = GameSession.IsModeUnlocked(Modes[i]);
                modeBgs[i].color = GameSession.Mode == Modes[i] ? UiStyle.Green : open ? ModeOff : UiStyle.Disabled;
                modeTexts[i].text = open ? ModeLabel(Modes[i]) : ModeLabel(Modes[i]) + "  (clear Level 1)";
                UiStyle.SetColors(modeTexts[i], open ? Color.white : new Color(0.6f, 0.6f, 0.6f), open ? Color.white : new Color(0.6f, 0.6f, 0.6f));
            }

            for (int i = 0; i < slotSwatch.Length; i++)
            {
                bool has = i < selected.Count;
                slotSwatch[i].sprite = UiStyle.Sprite(has ? UiStyle.CardSprite(selected[i]) : "card_blank");
                slotSwatch[i].color = !has ? new Color(0.35f, 0.35f, 0.35f, 0.8f) : selected[i] == UnitKind.FrostArcher ? UiStyle.FrostTint : Color.white;
                slotLabel[i].text = has ? UnitCatalog.Name(selected[i]) : "EMPTY";
                slotBox[i].color = has ? Color.white : new Color(0.6f, 0.6f, 0.6f, 0.8f);
            }
            foreach (var cv in cards)
            {
                bool on = selected.Contains(cv.kind);
                bool unlocked = IsUnlocked(cv.kind);
                cv.bg.color = on ? CardOn : unlocked ? CardOff : CardLocked;
                cv.art.color = (cv.kind == UnitKind.FrostArcher ? UiStyle.FrostTint : Color.white) * (unlocked ? Color.white : new Color(0.45f, 0.45f, 0.45f, 1f));
                cv.tag.text = !unlocked ? "LOCKED IN THIS LEVEL" : on ? "SELECTED" : selected.Count >= maxSlots ? "TEAM FULL" : "+ ADD";
                UiStyle.SetColors(cv.tag, on ? new Color(0.6f, 1f, 0.6f) : Color.white, on ? new Color(0.3f, 0.85f, 0.35f) : Color.white);
                cv.price.text = $"{UnitCatalog.Price(cv.kind)} G";
            }
            bool canStart = selected.Count > 0;
            startButton.interactable = canStart;
            startBg.color = canStart ? UiStyle.Gold : UiStyle.Disabled;
        }
    }
}
