using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// รางวัลหลังผ่าน wave: สุ่มของ 2 ชิ้น (คนละประเภท) ให้เลือกฟรี 1 ชิ้น
    /// เกมหยุดทั้งหมด (wave ถัดไปไม่นับถอยหลัง) จนกว่าจะเลือก แล้วค่อยเล่นต่อ
    ///
    ///   ของ           Common (75%)   Rare (25%)
    ///   Repair Kit    x1             x2
    ///   Heal Pack     +30 HP         +50 HP      (เก็บไว้ในร้านค้า กดใช้ทีหลัง)
    ///   Metal Door    -              x1          (มีเฉพาะ Rare)
    public class WaveRewardUI : MonoBehaviour
    {
        public enum RewardType { RepairKit, HealPack, MetalDoor }

        [Tooltip("เวลาให้เลือก (วินาทีจริง ไม่ขึ้นกับ x2 / หยุดนับตอนกด ESC)")]
        public float choiceTime = 15f;
        [Range(0f, 1f)] public float rareChance = 0.25f;
        public int repairCommon = 1, repairRare = 2;

        static readonly Color PanelColor = new Color(0.05f, 0.05f, 0.08f, 0.9f);
        static readonly Color CommonColor = new Color(0.75f, 0.75f, 0.75f);
        static readonly Color RareColor = new Color(0.45f, 0.65f, 1f);
        static readonly Color CardColor = new Color(0.15f, 0.15f, 0.2f, 1f);

        struct Offer { public RewardType type; public bool rare; }

        class CardView { public Image bg; public Text rarity, name, amount; public Outline rareGlow; }

        GameObject root;
        Text title;
        Image timerFill;
        readonly CardView[] views = new CardView[2];
        readonly Offer[] offers = new Offer[2];
        float timeLeft;
        bool subscribed;

        void Start()
        {
            Build();
            TrySubscribe();
        }

        void TrySubscribe()
        {
            if (subscribed || WaveManager.Instance == null) return;
            WaveManager.Instance.OnWaveCleared += Show;
            subscribed = true;
        }

        void OnDestroy()
        {
            if (subscribed && WaveManager.Instance != null) WaveManager.Instance.OnWaveCleared -= Show;
        }

        // ---------- UI ----------
        void Build()
        {
            var bg = UiKit.NewImage(transform, "WaveReward", PanelColor, true);
            root = bg.gameObject;
            UiKit.SetLayer(root, UiKit.LayerReward);
            var top = new Vector2(0.5f, 1f);
            UiKit.Place(bg.rectTransform, top, top, new Vector2(0f, -160f), new Vector2(560f, 250f));
            var t = bg.transform;

            title = UiKit.NewText(t, "Title", "", 26, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.2f));
            UiKit.Place(title.rectTransform, top, top, new Vector2(0f, -22f), new Vector2(540f, 30f));

            // แถบเวลาที่เหลือ
            var barBg = UiKit.NewImage(t, "TimerBg", new Color(0f, 0f, 0f, 0.8f));
            UiKit.Place(barBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(520f, 10f));
            timerFill = UiKit.NewImage(barBg.transform, "Fill", new Color(1f, 0.85f, 0.2f));
            var fr = timerFill.rectTransform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.pivot = new Vector2(0f, 0.5f);
            fr.offsetMin = Vector2.zero; fr.offsetMax = Vector2.zero;

            for (int i = 0; i < 2; i++)
            {
                int idx = i;
                var btn = UiKit.NewButton(t, "Offer" + i, CardColor, out Image cbg);
                UiKit.Place(cbg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 0.5f) * 265f, -8f), new Vector2(245f, 150f));
                var glow = cbg.gameObject.AddComponent<Outline>();
                glow.effectColor = RareColor;
                glow.effectDistance = new Vector2(4f, -4f);
                UiHoverOutline.AddTo(cbg.gameObject);

                var v = new CardView { bg = cbg, rareGlow = glow };
                v.rarity = UiKit.NewText(cbg.transform, "Rarity", "", 18, TextAnchor.MiddleCenter, CommonColor);
                UiKit.Place(v.rarity.rectTransform, top, top, new Vector2(0f, -16f), new Vector2(240f, 24f));
                v.name = UiKit.NewText(cbg.transform, "Name", "", 28, TextAnchor.MiddleCenter, Color.white);
                UiKit.Place(v.name.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(240f, 34f));
                v.amount = UiKit.NewText(cbg.transform, "Amount", "", 24, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.2f));
                UiKit.Place(v.amount.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(240f, 30f));
                btn.onClick.AddListener(() => Pick(idx));
                views[i] = v;
            }
            root.SetActive(false);
        }

        // ---------- สุ่ม / แสดง ----------
        void Show(int clearedWave)
        {
            var used = new List<RewardType>();
            for (int i = 0; i < 2; i++)
            {
                bool rare = Random.value < rareChance;
                var pool = new List<RewardType>();
                foreach (RewardType t in System.Enum.GetValues(typeof(RewardType)))
                    if (!used.Contains(t) && (rare || t != RewardType.MetalDoor)) pool.Add(t); // Metal Door มีแค่ Rare
                var type = pool[Random.Range(0, pool.Count)];
                used.Add(type); // 2 ชิ้นไม่ซ้ำประเภท
                offers[i] = new Offer { type = type, rare = rare };
                Fill(views[i], offers[i]);
            }
            title.text = $"WAVE {clearedWave} CLEARED!  Pick 1 free reward to continue";
            timeLeft = choiceTime;
            if (timerFill != null) timerFill.transform.parent.gameObject.SetActive(false); // ไม่มีจับเวลาแล้ว
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            GameSpeed.SetRewardPause(true);
        }

        void Fill(CardView v, Offer o)
        {
            v.rarity.text = o.rare ? "RARE" : "COMMON";
            v.rarity.color = o.rare ? RareColor : CommonColor;
            v.rareGlow.enabled = o.rare;
            switch (o.type)
            {
                case RewardType.RepairKit:
                    v.name.text = "Repair Kit";
                    v.amount.text = $"x{(o.rare ? repairRare : repairCommon)}";
                    break;
                case RewardType.HealPack:
                    v.name.text = "Heal Pack";
                    var eco = Economy.Instance;
                    float amt = eco == null ? 0f : o.rare ? eco.healRareAmount : eco.healCommonAmount;
                    v.amount.text = $"+{amt:0} HP (keep, use later)";
                    break;
                default:
                    v.name.text = "Metal Door";
                    var e2 = Economy.Instance;
                    v.amount.text = $"x1  (door +{(e2 != null ? e2.metalDoorBonus : 100f):0} HP)";
                    break;
            }
        }

        void Pick(int i)
        {
            if (!root.activeSelf) return;
            var o = offers[i];
            switch (o.type)
            {
                case RewardType.RepairKit:
                    if (Economy.Instance != null) Economy.Instance.AddRepairKits(o.rare ? repairRare : repairCommon);
                    break;
                case RewardType.HealPack:
                    if (Economy.Instance != null) Economy.Instance.AddHealPack(o.rare);
                    break;
                default:
                    if (Economy.Instance != null) Economy.Instance.AddMetalDoors(1);
                    break;
            }
            Close();
        }

        void Close()
        {
            root.SetActive(false);
            GameSpeed.SetRewardPause(false);
        }

        void Update()
        {
            TrySubscribe();
            if (root == null || !root.activeSelf) return;
            if (Castle.Instance != null && Castle.Instance.IsEnded) { Close(); return; }
            // ไม่มีจับเวลา: เกมหยุดรอจนกว่าจะเลือก
        }
    }
}
