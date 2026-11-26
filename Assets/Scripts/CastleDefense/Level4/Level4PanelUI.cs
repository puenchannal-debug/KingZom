using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CastleDefense
{
    /// แผงลอยของด่าน 4: คลิกบ้านติดเชื้อ (InfectedHouse) หรือช่องสร้างตึก (BuildSlot) ในฉาก -> แผงนี้โผล่เหนือของชิ้นนั้น
    /// - บ้านติดเชื้อ: ปุ่มส่งทหารจากปราสาทเข้าไปรักษา
    /// - บ้านที่หายแล้ว: ปุ่มส่งทหารออก 2 ทาง + เรียกทหารจากปราสาทมาเติม
    /// - ช่องสร้างตึก: เลือกตึก (ตอนนี้มีตึกนักธนู) / ตึกที่สร้างแล้ว: ใส่นักธนู
    /// คลิกที่อื่น หรือปุ่ม X = ปิด (LevelSceneTag สร้างคอมโพเนนต์นี้ให้อัตโนมัติ)
    public class Level4PanelUI : MonoBehaviour
    {
        public static Level4PanelUI Instance { get; private set; }

        static readonly Vector2 Size = new Vector2(340f, 270f);
        static readonly Color DisabledFill = UiTheme.Hex("4A3A36");
        const int ButtonCount = 3;

        InfectedHouse house;
        BuildSlot slot;

        Canvas canvas;
        GameObject root;
        WorldFollower follower;
        Text title, status;
        readonly Image[] bgs = new Image[ButtonCount];
        readonly Text[] labels = new Text[ButtonCount];
        readonly System.Action[] actions = new System.Action[ButtonCount];

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (canvas != null) Destroy(canvas.gameObject);
        }

        void Start() => Build();

        void Build()
        {
            canvas = HudBar.CreateCanvas("Level4Panel");
            canvas.sortingOrder = 6; // เหนือ HUD (5)
            var bg = UiTheme.Box(canvas.transform, "Panel", UiTheme.WoodDark, UiTheme.Gold, 12f, true);
            root = bg.gameObject;
            bg.rectTransform.sizeDelta = Size;
            follower = root.AddComponent<WorldFollower>();
            follower.pivot = new Vector2(0.5f, 0f);
            follower.screenOffset = new Vector2(0f, 40f);
            var t = bg.transform;
            var top = new Vector2(0.5f, 1f);

            title = UiTheme.Title(t, "Title", 24, UiTheme.GoldText, UiTheme.Night, 0f, Vector2.zero);
            UiKit.Place(title.rectTransform, top, top, new Vector2(0f, -12f), new Vector2(Size.x - 90f, 32f));

            status = UiTheme.Body(t, "Status", 17, UiTheme.Cream);
            UiKit.Place(status.rectTransform, top, top, new Vector2(0f, -48f), new Vector2(Size.x - 30f, 46f));

            for (int i = 0; i < ButtonCount; i++)
            {
                int k = i;
                var b = UiTheme.Button(t, "Button" + i, i == 0, "", 19, out bgs[i], out labels[i]);
                UiKit.Place(bgs[i].rectTransform, top, top, new Vector2(0f, -102f - i * 54f), new Vector2(Size.x - 36f, 46f));
                b.onClick.AddListener(() => { if (actions[k] != null) actions[k](); });
            }

            var close = UiTheme.Button(t, "Close", false, "X", 18, out Image closeBg, out Text _);
            UiKit.Place(closeBg.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(34f, 34f));
            close.onClick.AddListener(Hide);

            root.SetActive(false);
        }

        public void Select(InfectedHouse h, BuildSlot s)
        {
            house = h;
            slot = s;
            if (root == null) return;
            bool show = h != null || s != null;
            root.SetActive(show);
            if (!show) return;
            follower.target = h != null ? h.transform : s.transform;
            follower.worldOffset = Vector3.up * 2f;
            Refresh();
        }

        public void Hide() => Select(null, null);

        void Update()
        {
            if (root == null) return;
            HandleClick();
            if (!root.activeSelf) return;
            if ((house == null && slot == null) || (Castle.Instance != null && Castle.Instance.IsEnded)) { Hide(); return; }
            Refresh();
        }

        // ---------- คลิกในฉาก ----------
        void HandleClick()
        {
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null || !mouse.leftButton.wasPressedThisFrame) return;
            if (PauseMenu.IsOpen || ArcherPlacer.IsPlacing || BomberDeploy.IsDragging || DummySkill.IsDragging || SendRoutes.IsPicking) return;
            if (LoadoutScreen.Instance != null && !LoadoutScreen.Instance.IsConfirmed) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return; // คลิกโดน UI
            if (ArcherPlacer.ConsumedClickFrame == Time.frameCount) return;

            Pickable hit = Pickable.Raycast(cam.ScreenPointToRay(mouse.position.ReadValue()));
            InfectedHouse h = hit != null ? hit.GetComponent<InfectedHouse>() : null;
            BuildSlot s = hit != null ? hit.GetComponent<BuildSlot>() : null;
            Select(h, s); // คลิกที่อื่น = ปิด
        }

        // ---------- แสดงผล ----------
        void Refresh()
        {
            if (house != null) RefreshHouse(house);
            else if (slot != null) RefreshSlot(slot);
        }

        void RefreshHouse(InfectedHouse h)
        {
            title.text = h.displayName.ToUpper();
            var sm = SoldierManager.Instance;
            int ready = sm != null ? sm.Ready(UnitKind.Soldier) : 0;
            int inside = h.GarrisonCount, coming = h.IncomingCount;
            string comingText = coming > 0 ? $"  (+{coming} coming)" : "";

            switch (h.State)
            {
                case InfectedHouse.HouseState.Infected:
                    status.text = $"INFECTED - spawns {h.zombiesPerWave} zombies every wave\nSoldiers inside: {inside} / {h.soldiersNeeded}{comingText}";
                    SetButton(0, true, $"SEND SOLDIER  (castle: {ready})", h.CanCallSoldier, () => h.CallSoldier());
                    SetButton(1, false, "", false, null);
                    SetButton(2, false, "", false, null);
                    break;
                case InfectedHouse.HouseState.Curing:
                    status.text = $"CURING...  {Mathf.CeilToInt(h.CureTimeLeft)}s";
                    SetButton(0, false, "", false, null);
                    SetButton(1, false, "", false, null);
                    SetButton(2, false, "", false, null);
                    break;
                default:
                    status.text = $"OUTPOST\nSoldiers inside: {inside} / {h.capacity}{comingText}";
                    SetButton(0, true, "SEND OUT: " + h.routeAName, inside > 0, () => h.SendOut(0));
                    SetButton(1, true, "SEND OUT: " + h.routeBName, inside > 0, () => h.SendOut(1));
                    SetButton(2, true, $"CALL FROM CASTLE  ({ready})", h.CanCallSoldier, () => h.CallSoldier());
                    break;
            }
        }

        void RefreshSlot(BuildSlot s)
        {
            title.text = s.displayName.ToUpper();
            if (!s.IsBuilt)
            {
                status.text = "EMPTY BUILD SITE\nChoose a building";
                SetButton(0, true, $"ARCHER TOWER   {s.archerTowerCost} G", s.CanBuildArcherTower, () => s.BuildArcherTower());
                SetButton(1, true, "BOMB TOWER  (SOON)", false, null);
                SetButton(2, false, "", false, null);
                return;
            }

            status.text = $"ARCHER TOWER\nArchers: {s.ArcherCount} / {s.archerSlots}   Range x{s.rangeMultiplier:0.0}";
            SetButton(0, true, ArcherLabel(UnitKind.Archer), s.CanAddArcher(UnitKind.Archer), () => s.AddArcher(UnitKind.Archer));
            bool hasFrost = LoadoutScreen.Instance == null || LoadoutScreen.Instance.Has(UnitKind.FrostArcher);
            SetButton(1, hasFrost, ArcherLabel(UnitKind.FrostArcher), s.CanAddArcher(UnitKind.FrostArcher), () => s.AddArcher(UnitKind.FrostArcher));
            SetButton(2, false, "", false, null);
        }

        static string ArcherLabel(UnitKind kind)
        {
            var ap = ArcherPlacer.Instance;
            string name = UnitCatalog.Name(kind).ToUpper();
            if (ap == null) return name;
            int stock = ap.Stock(kind);
            return stock > 0 ? $"PLACE {name}  (stock {stock})" : $"ADD {name}   {ap.Price(kind)} G";
        }

        void SetButton(int i, bool show, string text, bool enabled, System.Action action)
        {
            bgs[i].gameObject.SetActive(show);
            actions[i] = show && enabled ? action : null;
            if (!show) return;
            labels[i].text = text;
            bool primary = i == 0;
            UiTheme.SetBox(bgs[i], enabled ? (primary ? UiTheme.Lacquer : UiTheme.Wood) : DisabledFill,
                                   enabled ? (primary ? UiTheme.GoldText : UiTheme.Bronze) : UiTheme.Line);
            labels[i].color = enabled ? UiTheme.Cream : UiTheme.Muted;
        }
    }
}
