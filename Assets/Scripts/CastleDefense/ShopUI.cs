using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// แถบ SKILL (บนสุด): สกิลของ Soldier II แต่ละตัว กดค้างแล้วลากไปวางบนทางเดิน (DummySkill)
    /// ร้านค้า 2 ฝั่ง อยู่ในลานขวา (ตรงข้ามแถบทหาร)
    /// - ซ้าย INVENTORY: ของที่มี (Repair Kit / Heal +30 [USE] / Heal +50 [USE] / Metal Door)
    ///   Repair Kit กับ Metal Door ใช้จากแผงประตู (คลิกที่ประตู)
    /// - ขวา SHOP: ปุ่มซื้อ (สีเทา = เงินไม่พอ)
    public class ShopUI : MonoBehaviour
    {
        static readonly Vector2 FullSize = new Vector2(540f, 470f);
        const float SkillH = 110f; // ความสูงแถบ SKILL
        // ร้านค้า + กระเป๋าย้ายไปเป็นช่องไอเทมใน HudBar (ขวาล่างจอ) แล้ว -> ลานขวาเหลือแค่แถบ SKILL
        static bool Compact => HudBar.Instance != null;
        static Vector2 DesignSize => Compact ? new Vector2(FullSize.x, SkillH) : FullSize;
        bool built;
        const float ColW = 250f, RowH = 58f, RowGap = 10f, HeaderY = -58f - SkillH;

        static readonly Color PanelColor = new Color(0.05f, 0.05f, 0.08f, 0.8f);
        static readonly Color GoldColor = new Color(1f, 0.8f, 0.15f);
        static readonly Color SlotColor = new Color(0.16f, 0.16f, 0.2f, 1f);
        static readonly Color BuyColor = new Color(0.75f, 0.55f, 0.1f);
        static readonly Color HealCommonColor = new Color(0.25f, 0.7f, 0.3f);
        static readonly Color HealRareColor = new Color(0.25f, 0.5f, 0.95f);
        static readonly Color Disabled = new Color(0.3f, 0.3f, 0.3f);

        Text goldText;
        Text invRepair, invHealC, invHealR, invMetal;
        Image useHealCBg, useHealRBg;
        readonly Image[] buyBg = new Image[4];
        readonly Text[] buyLabel = new Text[4];

        class SkillView { public Image bg; public Text label; public Soldier elite; }
        readonly List<SkillView> skills = new List<SkillView>();
        readonly List<Soldier> elites = new List<Soldier>();
        Text skillHint;

        void Start() => Build();

        void Build()
        {
            // ร้านค้า/กระเป๋า -> ช่องไอเทมใน HudBar, สกิล -> ปุ่มข้างไอคอน Soldier II ในรายชื่อทหารของ HudBar
            if (Compact) return;
            var bg = UiKit.NewImage(transform, "Shop", PanelColor, true);
            bg.rectTransform.sizeDelta = DesignSize;
            var fit = bg.gameObject.AddComponent<BlockFitter>();
            fit.blockIndex = 1;
            fit.designSize = DesignSize;
            fit.maxScale = 1f;
            var t = bg.transform;
            var top = new Vector2(0.5f, 1f);

            BuildSkillBar(t);
            built = true;
            if (Compact) return;

            goldText = UiKit.NewText(t, "Gold", "", 26, TextAnchor.MiddleCenter, GoldColor);
            UiKit.Place(goldText.rectTransform, top, top, new Vector2(0f, -20f - SkillH), new Vector2(DesignSize.x, 32f));

            float lx = -(ColW / 2f + 8f), rx = ColW / 2f + 8f;
            Header(t, "INVENTORY", lx);
            Header(t, "SHOP", rx);

            // ---------- ซ้าย: ของที่มี ----------
            invRepair = Slot(t, lx, 0, out _);
            invHealC = Slot(t, lx, 1, out var c1);
            useHealCBg = UseButton(c1, () => Economy.Instance?.UseHealPack(false));
            invHealR = Slot(t, lx, 2, out var c2);
            useHealRBg = UseButton(c2, () => Economy.Instance?.UseHealPack(true));
            invMetal = Slot(t, lx, 3, out _);

            // ---------- ขวา: ซื้อ ----------
            BuyRow(t, rx, 0, () => Economy.Instance?.BuyRepairKit());
            BuyRow(t, rx, 1, () => Economy.Instance?.BuyHealPack(false));
            BuyRow(t, rx, 2, () => Economy.Instance?.BuyHealPack(true));
            BuyRow(t, rx, 3, () => Economy.Instance?.BuyMetalDoor());
        }

        // ---------- แถบ SKILL ----------
        void BuildSkillBar(Transform t)
        {
            var top = new Vector2(0.5f, 1f);
            var strip = UiKit.NewImage(t, "SkillBar", new Color(0.25f, 0.1f, 0.4f, 0.6f));
            UiKit.Place(strip.rectTransform, top, top, new Vector2(0f, -6f), new Vector2(DesignSize.x - 12f, SkillH - 10f));
            var title = UiKit.NewText(strip.transform, "Title", "SKILL", 22, TextAnchor.MiddleCenter, new Color(0.85f, 0.7f, 1f));
            title.fontStyle = FontStyle.Bold;
            UiKit.Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(70f, 30f));
            skillStrip = strip.transform;

            // รู้ว่ามี Soldier II ไหมหลังกด START ที่หน้าเลือกตัว
            var ls = LoadoutScreen.Instance;
            if (ls != null && !ls.IsConfirmed) ls.OnConfirmed += BuildSkillButtons;
            else BuildSkillButtons();
        }

        Transform skillStrip;
        bool skillsBuilt;

        void OnDestroy()
        {
            if (LoadoutScreen.Instance != null) LoadoutScreen.Instance.OnConfirmed -= BuildSkillButtons;
        }

        void BuildSkillButtons()
        {
            if (skillsBuilt || skillStrip == null) return;
            skillsBuilt = true;
            var strip = skillStrip;
            var sm = SoldierManager.Instance;
            bool hasElite = LoadoutScreen.Instance == null || LoadoutScreen.Instance.Has(UnitKind.Elite);
            int n = hasElite && sm != null ? sm.eliteLimit : 0;
            float w = (DesignSize.x - 12f - 90f - 10f * Mathf.Max(0, n - 1)) / Mathf.Max(1, n);
            for (int i = 0; i < n; i++)
            {
                var view = new SkillView();
                var left = new Vector2(0f, 0.5f);
                UiKit.NewButton(strip.transform, "Skill" + i, DummySkill.SkillColor, out view.bg);
                UiKit.Place(view.bg.rectTransform, left, left, new Vector2(84f + i * (w + 10f), 0f), new Vector2(w, SkillH - 24f));
                view.label = UiKit.NewText(view.bg.transform, "Label", "", 18, TextAnchor.MiddleCenter, Color.white);
                UiKit.Stretch(view.label.rectTransform, 4f);
                UiHoverOutline.AddTo(view.bg.gameObject);
                view.bg.gameObject.AddComponent<DummySkillDrag>().getCaster = () => view.elite;
                skills.Add(view);
            }
            if (n == 0)
            {
                skillHint = UiKit.NewText(strip.transform, "Hint", "Bring Soldier II to unlock skills", 18, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.8f));
                UiKit.Place(skillHint.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(84f, 0f), new Vector2(DesignSize.x - 110f, 30f));
            }
        }

        void RefreshSkills()
        {
            if (skills.Count == 0) return;
            DummySkill.Elites(elites);
            float cd = DummySkill.Instance != null ? DummySkill.Instance.cooldown : 45f;
            for (int i = 0; i < skills.Count; i++)
            {
                var v = skills[i];
                v.elite = i < elites.Count ? elites[i] : null;
                var e = v.elite;
                string who = $"SOLDIER II #{i + 1}";
                if (e == null) { v.label.text = $"{who}\n(not bought)"; v.bg.color = Disabled; continue; }
                float left = DummySkill.CooldownLeft(e);
                if (left > 0f) v.label.text = $"{who}\nCOOLDOWN {Mathf.CeilToInt(left)}s";
                else if (!DummySkill.OnField(e)) v.label.text = $"{who}\nsend out to use";
                else v.label.text = $"{who}\nDRAG: CALL 2 DUMMIES";
                bool ready = DummySkill.CanCast(e);
                v.bg.color = ready ? DummySkill.SkillColor : Disabled;
                // แถบคูลดาวน์: ไล่สีจากเทากลับเป็นม่วง
                if (left > 0f) v.bg.color = Color.Lerp(DummySkill.SkillColor, Disabled, Mathf.Clamp01(left / Mathf.Max(1f, cd)) * 0.6f + 0.4f);
            }
        }

        static float RowY(int row) => HeaderY - 30f - row * (RowH + RowGap);

        void Header(Transform t, string text, float x)
        {
            var top = new Vector2(0.5f, 1f);
            var h = UiKit.NewText(t, "Header_" + text, text, 22, TextAnchor.MiddleCenter, new Color(0.85f, 0.85f, 0.85f));
            h.fontStyle = FontStyle.Bold;
            UiKit.Place(h.rectTransform, top, top, new Vector2(x, HeaderY), new Vector2(ColW, 28f));
        }

        Text Slot(Transform t, float x, int row, out Image slotBg)
        {
            var top = new Vector2(0.5f, 1f);
            slotBg = UiKit.NewImage(t, "Inv" + row, SlotColor);
            UiKit.Place(slotBg.rectTransform, top, top, new Vector2(x, RowY(row)), new Vector2(ColW, RowH));
            var label = UiKit.NewText(slotBg.transform, "Label", "", 20, TextAnchor.MiddleLeft, Color.white);
            UiKit.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(12f, 0f);
            return label;
        }

        Image UseButton(Image slot, Action onClick)
        {
            var right = new Vector2(1f, 0.5f);
            var btn = UiKit.NewButton(slot.transform, "Use", HealCommonColor, out Image b);
            UiKit.Place(b.rectTransform, right, right, new Vector2(-6f, 0f), new Vector2(76f, RowH - 12f));
            var l = UiKit.NewText(b.transform, "Label", "USE", 20, TextAnchor.MiddleCenter, Color.white);
            l.fontStyle = FontStyle.Bold;
            UiKit.Stretch(l.rectTransform);
            btn.onClick.AddListener(() => onClick());
            UiHoverOutline.AddTo(b.gameObject);
            return b;
        }

        void BuyRow(Transform t, float x, int row, Action onClick)
        {
            var top = new Vector2(0.5f, 1f);
            var btn = UiKit.NewButton(t, "Buy" + row, BuyColor, out Image b);
            UiKit.Place(b.rectTransform, top, top, new Vector2(x, RowY(row)), new Vector2(ColW, RowH));
            var l = UiKit.NewText(b.transform, "Label", "", 20, TextAnchor.MiddleCenter, Color.white);
            UiKit.Stretch(l.rectTransform);
            btn.onClick.AddListener(() => onClick());
            UiHoverOutline.AddTo(b.gameObject);
            buyBg[row] = b;
            buyLabel[row] = l;
        }

        void Update()
        {
            if (!built) return;
            RefreshSkills();
            if (goldText == null) return;
            var e = Economy.Instance;
            if (e == null) return;
            goldText.text = $"Gold: {e.Gold}";

            invRepair.text = $"Repair Kit  x{e.RepairKits}";
            invHealC.text = $"Heal +{e.healCommonAmount:0}  x{e.HealCommon}";
            invHealR.text = $"Heal +{e.healRareAmount:0}  x{e.HealRare}";
            invMetal.text = $"Metal Door  x{e.MetalDoors}";
            useHealCBg.color = e.HealCommon > 0 ? HealCommonColor : Disabled;
            useHealRBg.color = e.HealRare > 0 ? HealRareColor : Disabled;

            SetBuy(0, "Repair Kit", e.repairKitPrice, e);
            SetBuy(1, $"Heal +{e.healCommonAmount:0}", e.healCommonCost, e);
            SetBuy(2, $"Heal +{e.healRareAmount:0}", e.healRareCost, e);
            SetBuy(3, "Metal Door", e.metalDoorCost, e);
        }

        void SetBuy(int i, string name, int price, Economy e)
        {
            buyLabel[i].text = $"{name}   {price} G";
            buyBg[i].color = e.CanAfford(price) ? BuyColor : Disabled;
        }
    }
}
