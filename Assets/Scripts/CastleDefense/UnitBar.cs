using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// แผงซื้อตัวละคร + รายชื่อทหาร (อยู่ในลานซ้าย ระหว่างทางเดิน)
    /// - การ์ดซื้อ: บนสุด = จำนวนที่มี/สูงสุด (เช่น 4/10) ถัดลงมา = เหรียญ + ราคา
    /// - รายชื่อทหาร: 1 ช่อง = ทหาร 1 ตัว หลอดเลือดแนวตั้งสีเขียว/เหลือง/แดง เรียงเลือดมาก -> น้อย
    ///   ตัวที่อยู่ข้างนอกแสดงจาง + OUT / คลิกไอคอน = เลือกตัวนั้น (ขายได้ที่แผงขวาบน)
    /// - ชี้เมาส์ที่การ์ด: ขอบขาว + ป้าย BUY! ลอยตามเมาส์
    /// - การ์ด Bomber: คลิก = ซื้อเก็บไว้ / กดค้างแล้วลากไปวางบนเส้นทาง = ส่งออกไป
    public class UnitBar : MonoBehaviour
    {
        static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.55f);
        static readonly Color CardColor = new Color(0.14f, 0.14f, 0.18f, 0.95f);
        static readonly Color CardDisabled = new Color(0.08f, 0.08f, 0.08f, 0.95f);
        static readonly Color GoldColor = new Color(1f, 0.8f, 0.15f);
        static readonly Color NoMoneyColor = new Color(1f, 0.35f, 0.3f);
        static readonly Color HpHigh = new Color(0.2f, 0.85f, 0.25f);
        static readonly Color HpMid = new Color(0.95f, 0.8f, 0.15f);
        static readonly Color HpLow = new Color(0.9f, 0.2f, 0.15f);

        const float CardW = 130f, CardH = 175f, Gap = 10f;
        const float IconW = 54f, IconH = 90f, IconGap = 6f;
        const int Cols = 5;

        class Card { public UnitKind kind; public Image bg; public Text count; public Text price; public Text name; public Text ready; public Outline outline; public UiHoverOutline hover; }
        class Icon { public Button button; public Image bg; public Image fill; public Text label; public Outline outline; public Outline frame; public Soldier soldier; public bool inCastle; }
        static readonly Color EliteFrame = new Color(0.7f, 0.3f, 1f);

        readonly List<Card> cards = new List<Card>();
        readonly List<Icon> icons = new List<Icon>();
        readonly List<Soldier> sorted = new List<Soldier>();
        Text rosterTitle, rosterHint;
        bool built;
        RectTransform buyCursor;
        Text buyCursorHint;
        Canvas canvas;

        static readonly System.Comparison<Soldier> ByHpDesc = (a, b) => b.Health.CurrentHP.CompareTo(a.Health.CurrentHP);
        static readonly IComparer<Soldier> ByHpDescComparer = Comparer<Soldier>.Create(ByHpDesc);

        void Start()
        {
            var ls = LoadoutScreen.Instance;
            if (ls != null && !ls.IsConfirmed) ls.OnConfirmed += Build;
            else Build();
        }

        void OnDestroy()
        {
            if (LoadoutScreen.Instance != null) LoadoutScreen.Instance.OnConfirmed -= Build;
        }

        // ---------- สร้าง UI ----------
        void Build()
        {
            if (built) return;
            built = true;
            if (HudBar.Instance != null) return; // การ์ด + รายชื่อทหารย้ายไปอยู่ HudBar แล้ว

            IReadOnlyList<UnitKind> kinds = LoadoutScreen.Instance != null
                ? LoadoutScreen.Instance.Selected
                : new[] { UnitKind.Soldier, UnitKind.Archer };
            bool hasSoldier = false, hasElite = false;
            foreach (var k in kinds) { if (k == UnitKind.Soldier) hasSoldier = true; if (k == UnitKind.Elite) hasElite = true; }
            var sm = SoldierManager.Instance;
            // การ์ดซื้อย้ายไปอยู่ HudBar (ซ้ายล่างจอ) แล้ว -> แผงนี้เหลือแค่รายชื่อทหาร
            bool hudCards = HudBar.Instance != null;
            IReadOnlyList<UnitKind> cardKinds = hudCards ? (IReadOnlyList<UnitKind>)System.Array.Empty<UnitKind>() : kinds;
            // แผงเลือด: Soldier II (ขอบม่วง) อยู่หน้าสุด แล้วต่อด้วยทหารธรรมดา
            int iconCount = sm == null ? 0 : (hasSoldier ? sm.maxSoldiers : 0) + (hasElite ? sm.sSoldierMax : 0);
            int rows = Mathf.CeilToInt(iconCount / (float)Cols);

            // การ์ดเรียง 2 คอลัมน์ (3-4 ประเภท = 2 แถว) ให้แผงไม่กว้างเกินลาน
            int cardCols = Mathf.Min(2, Mathf.Max(1, cardKinds.Count));
            int cardRows = Mathf.CeilToInt(cardKinds.Count / (float)cardCols);
            float cardsW = cardCols * (CardW + Gap) - Gap;
            float cardsH = cardRows > 0 ? cardRows * (CardH + Gap) - Gap : -Gap;
            float iconsW = Cols * (IconW + IconGap) - IconGap;
            float width = Mathf.Max(cardsW, iconCount > 0 ? iconsW : 0f, 280f) + Gap * 2f;
            float height = Gap + cardsH + Gap;
            if (iconCount > 0) height += 30f + rows * (IconH + IconGap) + 26f;

            var panel = UiKit.NewImage(transform, "UnitBar", PanelColor, true);
            var size = new Vector2(width, height);
            UiKit.Place(panel.rectTransform, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(20f, 125f) + size * 0.5f, size);
            var fit = panel.gameObject.AddComponent<BlockFitter>();
            fit.blockIndex = 0;
            fit.designSize = size;

            float cx = (width - cardsW) * 0.5f;
            if (hudCards && iconCount == 0) panel.gameObject.SetActive(false); // ไม่มีทหารให้แสดง
            for (int i = 0; i < cardKinds.Count; i++)
                BuildCard(panel.transform, cardKinds[i], new Vector2(cx + (i % cardCols) * (CardW + Gap), -Gap - (i / cardCols) * (CardH + Gap)));

            if (iconCount > 0)
                BuildRoster(panel.transform, (width - iconsW) * 0.5f, -(Gap + cardsH + Gap), iconCount);
            if (!hudCards) BuildBuyCursor();
        }

        /// ป้าย BUY! ที่ลอยตามเมาส์ตอนชี้การ์ด
        void BuildBuyCursor()
        {
            canvas = GetComponentInParent<Canvas>();
            var img = UiKit.NewImage(transform, "BuyCursor", Color.white);
            img.sprite = UiKit.LoadSprite("CastleDefense/UI/buy");
            img.preserveAspect = true;
            buyCursor = img.rectTransform;
            UiKit.SetLayer(img.gameObject, UiKit.LayerCursor);
            buyCursor.anchorMin = buyCursor.anchorMax = Vector2.zero;
            buyCursor.pivot = new Vector2(0f, 0f);
            buyCursor.sizeDelta = new Vector2(140f, 70f);
            buyCursorHint = UiKit.NewText(buyCursor, "Hint", "", 18, TextAnchor.UpperLeft, Color.white);
            UiKit.Place(buyCursorHint.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(4f, -2f), new Vector2(260f, 24f));
            buyCursorHint.gameObject.AddComponent<Shadow>().effectColor = Color.black;
            buyCursor.gameObject.SetActive(false);
        }

        void RefreshBuyCursor()
        {
            if (buyCursor == null) return;
            Card hovered = null;
            foreach (var c in cards) if (c.hover.IsHovered) hovered = c;
            bool show = hovered != null && !BomberDeploy.IsDragging && !ArcherPlacer.IsPlacing;
            if (buyCursor.gameObject.activeSelf != show) buyCursor.gameObject.SetActive(show);
            if (!show) return;
            buyCursor.SetAsLastSibling();
            var mouse = UnityEngine.InputSystem.Mouse.current;
            float sf = canvas != null && canvas.rootCanvas.scaleFactor > 0f ? canvas.rootCanvas.scaleFactor : 1f;
            if (mouse != null) buyCursor.anchoredPosition = mouse.position.ReadValue() / sf + new Vector2(18f, 14f);
            var sm = SoldierManager.Instance;
            buyCursorHint.text = SoldierManager.IsDragDeployed(hovered.kind) && sm != null && sm.Ready(hovered.kind) > 0 ? "hold & drag = send" : "";
        }

        void BuildCard(Transform parent, UnitKind kind, Vector2 topLeft)
        {
            var tl = new Vector2(0f, 1f);
            var btn = UiKit.NewButton(parent, "Card_" + kind, CardColor, out Image bg);
            UiKit.Place(bg.rectTransform, tl, tl, topLeft, new Vector2(CardW, CardH));
            var outline = bg.gameObject.AddComponent<Outline>();
            outline.effectColor = GoldColor;
            outline.effectDistance = new Vector2(4f, -4f);
            outline.enabled = false;

            var top = new Vector2(0.5f, 1f);
            // 1) จำนวนที่มี / สูงสุด
            var count = UiKit.NewText(bg.transform, "Count", "", 22, TextAnchor.MiddleCenter, Color.white);
            UiKit.Place(count.rectTransform, top, top, new Vector2(0f, -6f), new Vector2(CardW, 26f));
            // 2) เหรียญ + ราคา
            var coin = UiKit.NewImage(bg.transform, "Coin", GoldColor);
            UiKit.Place(coin.rectTransform, top, new Vector2(0.5f, 0.5f), new Vector2(-24f, -46f), new Vector2(16f, 16f));
            coin.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var price = UiKit.NewText(bg.transform, "Price", "", 26, TextAnchor.MiddleLeft, GoldColor);
            UiKit.Place(price.rectTransform, top, new Vector2(0f, 0.5f), new Vector2(-10f, -46f), new Vector2(70f, 30f));
            // 3) รูปแทนตัวละคร
            var sw = UiKit.NewImage(bg.transform, "Swatch", UnitCatalog.Tint(kind));
            UiKit.Place(sw.rectTransform, top, top, new Vector2(0f, -66f), new Vector2(64f, 64f));
            // 4) ชื่อ
            // จำนวนที่พร้อมส่ง (Bomber)
            var ready = UiKit.NewText(sw.transform, "Ready", "", 22, TextAnchor.LowerRight, Color.white);
            UiKit.Stretch(ready.rectTransform, 2f);
            ready.gameObject.AddComponent<Shadow>().effectColor = Color.black;
            // 4) ชื่อ
            var nameText = UiKit.NewText(bg.transform, "Name", UnitCatalog.Name(kind), 22, TextAnchor.MiddleCenter, Color.white);
            UiKit.Place(nameText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(CardW, 30f));

            var hover = UiHoverOutline.AddTo(bg.gameObject);
            if (SoldierManager.IsDragDeployed(kind)) bg.gameObject.AddComponent<BomberCardDrag>().kind = kind;
            btn.onClick.AddListener(() => OnCardClicked(kind));
            cards.Add(new Card { kind = kind, bg = bg, count = count, price = price, name = nameText, ready = ready, outline = outline, hover = hover });
        }

        void BuildRoster(Transform parent, float x, float y, int count)
        {
            var tl = new Vector2(0f, 1f);
            rosterTitle = UiKit.NewText(parent, "RosterTitle", "", 20, TextAnchor.MiddleCenter, Color.white);
            UiKit.Place(rosterTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(400f, 26f));
            float iy = y - 30f;

            for (int i = 0; i < count; i++)
            {
                int col = i % Cols, row = i / Cols;
                var btn = UiKit.NewButton(parent, "Soldier" + i, new Color(0.1f, 0.1f, 0.1f, 0.9f), out Image bg);
                UiKit.Place(bg.rectTransform, tl, tl, new Vector2(x + col * (IconW + IconGap), iy - row * (IconH + IconGap)), new Vector2(IconW, IconH));
                var outline = bg.gameObject.AddComponent<Outline>();
                outline.effectColor = GoldColor;
                outline.effectDistance = new Vector2(5f, -5f);
                outline.enabled = false;
                var frame = bg.gameObject.AddComponent<Outline>();
                frame.effectColor = EliteFrame;
                frame.effectDistance = new Vector2(3f, -3f);
                frame.enabled = false;

                // หลอดเลือดแนวตั้ง เติมจากล่างขึ้นบน
                var fill = UiKit.NewImage(bg.transform, "Fill", HpHigh);
                var fr = fill.rectTransform;
                fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.pivot = new Vector2(0.5f, 0f);
                fr.offsetMin = new Vector2(4f, 4f); fr.offsetMax = new Vector2(-4f, -4f);

                var label = UiKit.NewText(bg.transform, "Label", "", 18, TextAnchor.MiddleCenter, Color.white);
                UiKit.Stretch(label.rectTransform);
                var shadow = label.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);

                var icon = new Icon { button = btn, bg = bg, fill = fill, label = label, outline = outline, frame = frame };
                btn.onClick.AddListener(() => { if (icon.soldier != null) UnitSelection.Select(icon.soldier); });
                icons.Add(icon);
            }

            rosterHint = UiKit.NewText(parent, "RosterHint", "Click a soldier (here or on the map) to sell", 17, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.8f));
            UiKit.Place(rosterHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(400f, 22f));
        }

        // ---------- ปุ่ม ----------
        void OnCardClicked(UnitKind kind)
        {
            switch (kind)
            {
                case UnitKind.Soldier:
                    if (SoldierManager.Instance != null) SoldierManager.Instance.BuySoldier();
                    break;
                case UnitKind.Archer:
                    if (ArcherPlacer.Instance != null) ArcherPlacer.Instance.TogglePlacing(UnitKind.Archer);
                    break;
                case UnitKind.FrostArcher:
                    if (ArcherPlacer.Instance != null) ArcherPlacer.Instance.TogglePlacing(UnitKind.FrostArcher);
                    break;
                case UnitKind.Bomber:
                case UnitKind.Elite:
                    if (!BomberCardDrag.ClickWasDrag && SoldierManager.Instance != null) SoldierManager.Instance.BuySoldier(kind);
                    break;
            }
        }

        // ---------- อัปเดตทุกเฟรม ----------
        void Update()
        {
            if (!built) return;
            RefreshCards();
            RefreshRoster();
            RefreshBuyCursor();
        }

        void RefreshCards()
        {
            var eco = Economy.Instance;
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
                c.ready.text = drag && sm != null && sm.Ready(c.kind) > 0 ? $"x{sm.Ready(c.kind)}" : "";
                bool full = have >= max;

                c.count.text = $"{have}/{max}";
                c.count.color = full ? NoMoneyColor : Color.white;
                c.price.text = price.ToString();
                c.price.color = money ? GoldColor : NoMoneyColor;
                c.bg.color = money && !full ? CardColor : CardDisabled;
                c.name.text = full ? "FULL" : UnitCatalog.Name(c.kind);
                c.outline.enabled = (ArcherPlacer.IsPlacing && ArcherPlacer.Instance.PlacingKind == c.kind) || (BomberDeploy.IsDragging && BomberDeploy.Instance.Kind == c.kind);
            }
        }

        void RefreshRoster()
        {
            var sm = SoldierManager.Instance;
            if (sm == null || icons.Count == 0) return;

            // ลำดับ: Soldier II (ในปราสาท -> ข้างนอก) แล้วทหาร (ในปราสาท -> ข้างนอก) เรียงเลือดมากไปน้อยในแต่ละกลุ่ม
            sorted.Clear();
            int inCastle = 0;
            foreach (var k in new[] { UnitKind.Elite, UnitKind.Soldier })
            {
                int a = sorted.Count;
                sorted.AddRange(sm.ReserveOf(k));
                sorted.Sort(a, sorted.Count - a, ByHpDescComparer);
                inCastle += sorted.Count - a;
                int b = sorted.Count;
                sorted.AddRange(sm.DeployedOf(k));
                sorted.Sort(b, sorted.Count - b, ByHpDescComparer);
            }

            for (int i = 0; i < icons.Count; i++)
            {
                var icon = icons[i];
                bool show = i < sorted.Count;
                icon.bg.gameObject.SetActive(show);
                if (!show) { icon.soldier = null; continue; }

                var s = sorted[i];
                icon.soldier = s;
                icon.inCastle = sm.IsInCastle(s);
                bool elite = s.kind == UnitKind.Elite;
                icon.frame.enabled = elite;
                float pct = Mathf.Clamp01(s.Health.Percent);
                Color col = pct > 0.6f ? HpHigh : pct > 0.3f ? HpMid : HpLow;

                icon.fill.rectTransform.anchorMax = new Vector2(1f, pct);
                icon.fill.color = icon.inCastle ? col : new Color(col.r, col.g, col.b, 0.35f);
                icon.bg.color = icon.inCastle ? new Color(0.1f, 0.1f, 0.1f, 0.9f) : new Color(0.1f, 0.1f, 0.1f, 0.4f);
                icon.outline.enabled = UnitSelection.Soldier == s;
                int p = Mathf.RoundToInt(pct * 100f);
                string tag = elite ? "SII\n" : "";
                icon.label.text = icon.inCastle ? $"{tag}{p}%" : $"{tag}OUT\n{p}%";
            }

            rosterTitle.text = $"SOLDIERS   castle {inCastle}   out {sorted.Count - inCastle}";
        }
    }
}
