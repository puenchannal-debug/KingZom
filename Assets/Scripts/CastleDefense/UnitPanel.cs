using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// แผงตัวละครที่เลือก (มุมขวาบน มีปุ่ม X ปิด)
    /// - นักธนู: ค่าพลัง + ปุ่ม UPGRADE (3 ขั้น) + ปุ่ม SELL
    /// - ทหาร / Bomber: HP + สถานะ + ปุ่ม SELL
    /// + วงสีเหลืองในฉากรอบตัวที่เลือก (นักธนูแสดงเป็นระยะยิง)
    public class UnitPanel : MonoBehaviour
    {
        static readonly Color GoldColor = new Color(1f, 0.8f, 0.15f);
        static readonly Color UpgradeColor = UiStyle.Blue;
        static readonly Color SellColor = UiStyle.Red;
        static readonly Color DisabledColor = UiStyle.Disabled;
        static readonly Vector2 DesignSize = new Vector2(380f, 330f);

        GameObject root;
        Text title, info, upgradeLabel, sellLabel;
        Button upgradeBtn;
        Image upgradeBg;
        LineRenderer ring;

        void Start()
        {
            Build();
            BuildRing();
        }

        // สไตล์ตามเทมเพลต Figma (UiStyle) / อยู่ใต้ปุ่ม SPEED + Settings มุมขวาบน (ไม่บังกัน)
        void Build()
        {
            var bg = UiStyle.Panel(transform, "UnitPanel");
            root = bg.gameObject;
            float topY = HudBar.Instance != null ? -150f : -20f; // ใต้ปุ่ม SPEED / Settings (เว้นช่องไว้ไม่ให้ชิด)
            UiKit.Place(bg.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, topY), DesignSize);

            var t = bg.transform;
            var top = new Vector2(0.5f, 1f);
            title = UiStyle.GoldLabel(t, "Title", 28);
            UiKit.Place(title.rectTransform, top, top, new Vector2(-14f, -30f), new Vector2(DesignSize.x - 70f, 40f));
            info = UiStyle.Label(t, "Info", 22, 2f);
            info.alignment = TextAnchor.UpperCenter;
            UiKit.Place(info.rectTransform, top, top, new Vector2(0f, -72f), new Vector2(DesignSize.x - 30f, 100f));

            upgradeBtn = UiStyle.Button(t, "Upgrade", UpgradeColor, out upgradeBg);
            UiKit.Place(upgradeBg.rectTransform, top, top, new Vector2(0f, -170f), new Vector2(330f, 62f));
            upgradeLabel = UiStyle.Label(upgradeBg.transform, "Label", 26);
            UiKit.Stretch(upgradeLabel.rectTransform);
            upgradeLabel.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            upgradeBtn.onClick.AddListener(OnUpgrade);

            var sellBtn = UiStyle.Button(t, "Sell", SellColor, out Image sellBg);
            UiKit.Place(sellBg.rectTransform, top, top, new Vector2(0f, -242f), new Vector2(330f, 62f));
            sellLabel = UiStyle.Label(sellBg.transform, "Label", 26);
            UiKit.Stretch(sellLabel.rectTransform);
            sellLabel.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            sellBtn.onClick.AddListener(OnSell);

            var close = UiKit.NewButton(t, "Close", new Color(0.85f, 0.15f, 0.15f), out Image closeBg);
            closeBg.sprite = UiKit.LoadSprite("CastleDefense/UI/circle");
            UiKit.Place(closeBg.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-14f, -14f), new Vector2(38f, 38f));
            var x = UiStyle.Label(closeBg.transform, "X", 22, 2f);
            x.text = "X";
            UiKit.Stretch(x.rectTransform);
            close.onClick.AddListener(UnitSelection.Clear);
            UiHoverOutline.AddTo(closeBg.gameObject);

            root.SetActive(false);
        }

        void BuildRing()
        {
            var go = new GameObject("SelectionRing");
            ring = go.AddComponent<LineRenderer>();
            ring.sharedMaterial = UnitFactory.MakeMaterial(GoldColor);
            ring.loop = true;
            ring.useWorldSpace = false;
            ring.positionCount = 48;
            ring.startWidth = ring.endWidth = 0.15f;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.receiveShadows = false;
            go.SetActive(false);
        }

        void SetRing(Vector3 center, float radius)
        {
            ring.gameObject.SetActive(true);
            ring.transform.position = center + Vector3.up * 0.1f;
            for (int i = 0; i < ring.positionCount; i++)
            {
                float a = i * Mathf.PI * 2f / ring.positionCount;
                ring.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
        }

        void OnUpgrade()
        {
            if (UnitSelection.Archer != null) UnitSelection.Archer.TryUpgrade();
        }

        void OnSell()
        {
            if (UnitSelection.Archer != null) UnitSelection.Archer.Sell();
            else if (UnitSelection.Soldier != null && SoldierManager.Instance != null)
                SoldierManager.Instance.SellSoldier(UnitSelection.Soldier);
            UnitSelection.Clear();
        }

        void Update()
        {
            if (root == null) return;
            var a = UnitSelection.Archer;
            var s = UnitSelection.Soldier;
            if (a == null && s == null)
            {
                if (UnitSelection.HasAny) UnitSelection.Clear(); // ตัวที่เลือกถูกทำลายไปแล้ว
                root.SetActive(false);
                ring.gameObject.SetActive(false);
                return;
            }
            root.SetActive(true);
            var eco = Economy.Instance;

            if (a != null)
            {
                title.text = $"{UnitCatalog.Name(a.kind).ToUpper()}   upgrade {a.Level}/{Archer.MaxLevel}";
                info.text = $"Damage {a.damage:0}    Range {a.range:0.#}\nShots / sec {a.attackSpeed:0.##}";
                if (a.kind == UnitKind.FrostArcher) info.text += $"\nSlows {Mathf.RoundToInt((1f - a.slowFactor) * 100f)}% for {a.slowDuration:0}s";
                upgradeBtn.gameObject.SetActive(true);
                if (a.CanUpgrade)
                {
                    bool money = eco != null && eco.CanAfford(a.NextUpgradeCost);
                    upgradeLabel.text = $"UPGRADE   {a.NextUpgradeCost} G";
                    upgradeBg.color = money ? UpgradeColor : DisabledColor;
                }
                else
                {
                    upgradeLabel.text = "MAX LEVEL";
                    upgradeBg.color = DisabledColor;
                }
                sellLabel.text = $"SELL   +{a.SellValue} G";
                SetRing(a.transform.position, a.range);
            }
            else
            {
                var sm = SoldierManager.Instance;
                bool inCastle = sm != null && sm.IsInCastle(s);
                title.text = s.name.Replace('_', ' ').ToUpper();
                info.text = $"HP {Mathf.CeilToInt(s.Health.CurrentHP)} / {Mathf.CeilToInt(s.Health.maxHP)}\n{(inCastle ? "Resting in castle" : "Outside fighting")}";
                if (s.kind == UnitKind.Bomber) info.text += $"\nExplodes for {s.explodeDamage:0} when killed";
                upgradeBtn.gameObject.SetActive(false);
                sellLabel.text = $"SELL   +{(sm != null ? sm.RefundFor(s) : 0)} G";
                if (s.IsDeployed && s.gameObject.activeInHierarchy) SetRing(s.transform.position, 1.2f);
                else ring.gameObject.SetActive(false);
            }
        }
    }
}
