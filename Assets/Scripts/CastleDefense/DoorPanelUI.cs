using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// แผงประตูแบบเล็ก ลอยข้างประตูที่เลือก (ฝั่งที่ไม่บังทางเดิน และไม่หลุดขอบจอ) อยู่เหนือ UI อื่นทุกอย่าง ยกเว้นเมนู/หน้าเลือกตัว
    /// - ชื่อประตู + สถานะ + หลอด HP
    /// - ปุ่มเดียวสลับ OPEN / CLOSE ตามสถานะประตู
    /// - ปุ่ม REPAIR (ใช้ Repair Kit)
    /// - ปุ่มปิดวงกลมแดงกากบาท มุมขวาบน
    public class DoorPanelUI : MonoBehaviour
    {
        public static DoorPanelUI Instance { get; private set; }

        [Tooltip("ห่างจากขอบทางเดินออกไปกี่หน่วย")]
        public float gapFromLane = 1f;

        static readonly Vector2 Size = new Vector2(250f, 218f);
        static readonly Color PanelColor = new Color(0.05f, 0.05f, 0.08f, 0.85f);
        static readonly Color OpenColor = new Color(0.2f, 0.6f, 0.3f);
        static readonly Color CloseColor = new Color(0.55f, 0.35f, 0.15f);
        static readonly Color RepairColor = new Color(0.2f, 0.45f, 0.85f);
        static readonly Color MetalColor = new Color(0.5f, 0.55f, 0.62f);
        static readonly Color Disabled = new Color(0.3f, 0.3f, 0.3f);

        public Door Selected { get; private set; }

        GameObject root;
        WorldFollower follower;
        Text title, toggleLabel, repairLabel, metalLabel;
        Image hpFill, toggleBg, repairBg, metalBg;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start() => Build();

        void Build()
        {
            var bg = UiKit.NewImage(transform, "DoorPanel", PanelColor, true);
            root = bg.gameObject;
            UiKit.SetLayer(root, UiKit.LayerDoorPanel); // อยู่เหนือแถบทหาร / ร้านค้า
            bg.rectTransform.sizeDelta = Size;
            follower = root.AddComponent<WorldFollower>();
            var t = bg.transform;
            var top = new Vector2(0.5f, 1f);

            title = UiKit.NewText(t, "Title", "", 20, TextAnchor.MiddleCenter, Color.white);
            UiKit.Place(title.rectTransform, top, top, new Vector2(-10f, -18f), new Vector2(Size.x - 50f, 26f));

            // หลอด HP
            var hpBg = UiKit.NewImage(t, "HpBg", new Color(0f, 0f, 0f, 0.8f));
            UiKit.Place(hpBg.rectTransform, top, top, new Vector2(0f, -38f), new Vector2(Size.x - 30f, 12f));
            hpFill = UiKit.NewImage(hpBg.transform, "Fill", new Color(0.3f, 0.85f, 0.3f));
            var fr = hpFill.rectTransform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.pivot = new Vector2(0f, 0.5f);
            fr.offsetMin = new Vector2(2f, 2f); fr.offsetMax = new Vector2(-2f, -2f);

            var toggle = UiKit.NewButton(t, "Toggle", OpenColor, out toggleBg);
            UiKit.Place(toggleBg.rectTransform, top, top, new Vector2(0f, -78f), new Vector2(Size.x - 30f, 44f));
            toggleLabel = UiKit.NewText(toggleBg.transform, "Label", "", 22, TextAnchor.MiddleCenter, Color.white);
            UiKit.Stretch(toggleLabel.rectTransform);
            toggle.onClick.AddListener(() => { if (Selected != null) Selected.ToggleOpen(); });
            UiHoverOutline.AddTo(toggleBg.gameObject);

            var repair = UiKit.NewButton(t, "Repair", RepairColor, out repairBg);
            UiKit.Place(repairBg.rectTransform, top, top, new Vector2(0f, -128f), new Vector2(Size.x - 30f, 44f));
            repairLabel = UiKit.NewText(repairBg.transform, "Label", "", 20, TextAnchor.MiddleCenter, Color.white);
            UiKit.Stretch(repairLabel.rectTransform);
            repair.onClick.AddListener(() => { if (Selected != null && Economy.Instance != null) Economy.Instance.UseRepairKit(Selected); });
            UiHoverOutline.AddTo(repairBg.gameObject);

            // ใส่ Metal Door (HP +100 / HP สูงสุด +100)
            var metal = UiKit.NewButton(t, "Metal", MetalColor, out metalBg);
            UiKit.Place(metalBg.rectTransform, top, top, new Vector2(0f, -178f), new Vector2(Size.x - 30f, 44f));
            metalLabel = UiKit.NewText(metalBg.transform, "Label", "", 20, TextAnchor.MiddleCenter, Color.white);
            UiKit.Stretch(metalLabel.rectTransform);
            metal.onClick.AddListener(() => { if (Selected != null && Economy.Instance != null) Economy.Instance.UseMetalDoor(Selected); });
            UiHoverOutline.AddTo(metalBg.gameObject);

            // ปุ่มปิด: วงกลมแดง + X
            var close = UiKit.NewButton(t, "Close", new Color(0.85f, 0.15f, 0.15f), out Image closeBg);
            closeBg.sprite = UiKit.LoadSprite("CastleDefense/UI/circle");
            UiKit.Place(closeBg.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, -6f), new Vector2(34f, 34f));
            var x = UiKit.NewText(closeBg.transform, "X", "X", 20, TextAnchor.MiddleCenter, Color.white);
            x.fontStyle = FontStyle.Bold;
            UiKit.Stretch(x.rectTransform);
            close.onClick.AddListener(() => Select(null));
            UiHoverOutline.AddTo(closeBg.gameObject);

            root.SetActive(false);
        }

        public void Select(Door d)
        {
            Selected = d;
            if (root == null) return;
            root.SetActive(d != null);
            if (d != null) Place(d);
        }

        /// วางข้างประตู ฝั่งที่ห่างจากทางเดินมากกว่า แล้วให้แผงยื่นออกไปทางนั้น
        void Place(Door d)
        {
            Vector3 p = d.BlockPosition;
            LaneMap.DistanceToLane(p, out Vector3 center, out Vector3 dir);
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            float off = LaneMap.HalfWidth + gapFromLane;
            Vector3 a = center + side * off, b = center - side * off;
            Vector3 anchor = LaneMap.DistanceToLane(a, out _, out _) >= LaneMap.DistanceToLane(b, out _, out _) ? a : b;
            anchor.y = p.y;
            follower.worldPoint = anchor;

            Vector2 pivot = new Vector2(0.5f, 0.5f);
            var cam = Camera.main;
            if (cam != null)
            {
                Vector2 dp = (Vector2)cam.WorldToScreenPoint(anchor) - (Vector2)cam.WorldToScreenPoint(p);
                if (Mathf.Abs(dp.x) >= Mathf.Abs(dp.y)) pivot = dp.x >= 0f ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
                else pivot = dp.y >= 0f ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 1f);
            }
            follower.pivot = pivot;
        }

        void Update()
        {
            if (root == null || !root.activeSelf) return;
            var d = Selected;
            if (d == null) { Select(null); return; }

            string metalTag = d.IsMetal ? " METAL" : "";
            string state = d.IsRepairing ? "REPAIRING" : d.IsBroken ? "BROKEN" : d.IsOpen ? "OPEN" : "CLOSED";
            title.text = $"{d.DisplayName}{metalTag}  ({state})";
            float pct = Mathf.Clamp01(d.Health.Percent);
            hpFill.rectTransform.anchorMax = new Vector2(pct, 1f);
            hpFill.color = Color.Lerp(new Color(0.9f, 0.2f, 0.15f), new Color(0.3f, 0.85f, 0.3f), pct);

            if (d.IsBroken) { toggleLabel.text = "BROKEN"; toggleBg.color = Disabled; }
            else if (d.IsOpen) { toggleLabel.text = "CLOSE"; toggleBg.color = CloseColor; }
            else { toggleLabel.text = "OPEN"; toggleBg.color = OpenColor; }

            int kits = Economy.Instance != null ? Economy.Instance.RepairKits : 0;
            if (d.IsRepairing) repairLabel.text = $"REPAIRING... {Mathf.CeilToInt(d.RepairTimeLeft)}s";
            else if (d.CooldownLeft > 0f) repairLabel.text = $"COOLDOWN {Mathf.CeilToInt(d.CooldownLeft)}s";
            else repairLabel.text = $"REPAIR  (kit x{kits})";
            repairBg.color = d.CanRepair && kits > 0 ? RepairColor : Disabled;

            int metals = Economy.Instance != null ? Economy.Instance.MetalDoors : 0;
            if (d.IsMetal) metalLabel.text = "METAL DOOR  \u2713";
            else if (d.IsBroken || d.IsRepairing) metalLabel.text = "METAL DOOR (repair first)";
            else metalLabel.text = $"METAL DOOR  (x{metals})";
            metalBg.color = d.CanApplyMetal && metals > 0 ? MetalColor : Disabled;
        }
    }
}
