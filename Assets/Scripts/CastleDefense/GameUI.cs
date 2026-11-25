using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CastleDefense
{
    /// UI หลัก: สถานะเกม, ร้านค้า (ลานขวา), แผงประตู (ลอยข้างประตู), ปุ่มความเร็ว
    /// - ชี้เมาส์ที่นักธนู / ทหาร / Bomber / ประตู -> ขอบขาวรอบโมเดล / คลิก -> เลือก
    /// - ปุ่ม SEND ลอยอยู่หลังประตูทางออก
    /// สร้างระบบย่อยให้อัตโนมัติ: ArcherPlacer, UnitBar, UnitPanel, BomberDeploy, BellButtons,
    /// WaveWarning, PauseMenu, LoadoutScreen
    public class GameUI : MonoBehaviour
    {
        public WaveManager waveManager;
        public SoldierManager soldierManager;
        public Economy economy;

        [Header("Status")]
        public Text infoText;
        public Text gameOverText;

        [Header("Shop")]
        public Text shopText;
        public Text buyRepairLabel;

        [Header("Bells")]
        public Bell[] bells;
        public Text[] bellLabels;

        [Header("Door Panel")]
        public GameObject doorPanel;
        public Text doorTitleText;
        public Text doorOpenButtonLabel;
        public Text doorRepairButtonLabel;

        [Header("World Buttons")]
        [Tooltip("ปุ่มปล่อยทหาร: ห่างจากประตูเข้าไปทางปราสาทกี่หน่วย")]
        public float sendButtonInset = 4f;

        readonly StringBuilder sb = new StringBuilder();
        Door selectedDoor;
        Text speedLabel;

        void Awake()
        {
            if (GetComponent<HudBar>() == null) gameObject.AddComponent<HudBar>(); // HUD ล่างจอตามแบบ Figma (ต้องมาก่อน UnitBar / ShopUI)
            if (GetComponent<ArcherPlacer>() == null) gameObject.AddComponent<ArcherPlacer>();
            if (GetComponent<UnitBar>() == null) gameObject.AddComponent<UnitBar>();
            if (GetComponent<UnitPanel>() == null) gameObject.AddComponent<UnitPanel>();
            if (GetComponent<BomberDeploy>() == null) gameObject.AddComponent<BomberDeploy>();
            if (GetComponent<SendRoutes>() == null) gameObject.AddComponent<SendRoutes>(); // กดการ์ด -> กดทาง = ส่งตัวออก
            if (GetComponent<DummySkill>() == null) gameObject.AddComponent<DummySkill>();
            if (GetComponent<ShopUI>() == null) gameObject.AddComponent<ShopUI>();
            if (GetComponent<DoorPanelUI>() == null) gameObject.AddComponent<DoorPanelUI>();
            if (GetComponent<WaveRewardUI>() == null) gameObject.AddComponent<WaveRewardUI>();
            if (GetComponent<BellButtons>() == null) gameObject.AddComponent<BellButtons>();
            if (GetComponent<WaveWarning>() == null) gameObject.AddComponent<WaveWarning>();
            if (GetComponent<PauseMenu>() == null) gameObject.AddComponent<PauseMenu>();
            if (GetComponent<LoadoutScreen>() == null) gameObject.AddComponent<LoadoutScreen>(); // สร้างท้ายสุด ให้อยู่บนสุด
        }

        void Start()
        {
            if (economy == null) economy = Economy.Instance;
            if (gameOverText != null) gameOverText.gameObject.SetActive(false); // ใช้ข้อความใน PauseMenu แทน
            RemoveLegacyReviveButtons();
            SetupShop();
            SetupDoorPanel();
            SetupSendButtons();
            // HudBar มีปุ่ม SPEED / Settings ที่มุมขวาบน + WAVE ที่มุมซ้ายบนแล้ว -> ไม่ใช้ข้อความสถานะสีขาว
            if (HudBar.Instance != null) { if (infoText != null) infoText.gameObject.SetActive(false); }
            else BuildSpeedButton();
            // หน้าเลือกตัวละครต้องอยู่บนสุดเสมอ
            var overlay = transform.Find("LoadoutScreen");
            if (overlay != null) overlay.SetAsLastSibling();
        }

        // ซีนที่สร้างจากเวอร์ชันเก่ายังมีปุ่ม Revive -> ลบทิ้ง (ระบบชุบถูกตัดแล้ว)
        void RemoveLegacyReviveButtons()
        {
            foreach (var path in new[] { "ShopPanel/Btn_BuyRevive", "ShopPanel/Btn_UseRevive" })
            {
                var t = transform.Find(path);
                if (t != null) Destroy(t.gameObject);
            }
        }

        /// ร้านค้าแบบเก่า (สร้างจากเมนู Setup) ไม่ใช้แล้ว -> ซ่อน ใช้ ShopUI (2 ฝั่ง INVENTORY / SHOP) แทน
        void SetupShop()
        {
            var shop = transform.Find("ShopPanel");
            if (shop != null) shop.gameObject.SetActive(false);
        }

        /// แผงประตูแบบเก่า (สร้างจากเมนู Setup) ไม่ใช้แล้ว -> ซ่อน ใช้ DoorPanelUI แทน
        void SetupDoorPanel()
        {
            if (doorPanel != null) doorPanel.SetActive(false);
        }

        void SetupSendButtons()
        {
            if (soldierManager == null || soldierManager.routes == null) return;
            var routes = soldierManager.routes;
            // นับว่าแต่ละประตูมีกี่ปุ่ม (ประตูกลางมี 2: ไปซ้าย / ไปขวา)
            var perGate = new Dictionary<PathNode, int>();
            foreach (var r in routes)
                if (r.nodes != null && r.nodes.Length > 1 && r.nodes[1] != null)
                    perGate[r.nodes[1]] = perGate.TryGetValue(r.nodes[1], out int n) ? n + 1 : 1;
            var used = new Dictionary<PathNode, int>();

            for (int i = 0; i < routes.Length; i++)
            {
                var r = routes[i];
                if (r.nodes == null || r.nodes.Length < 2 || r.nodes[0] == null || r.nodes[1] == null) continue;
                var btn = transform.Find("Btn_" + r.name) as RectTransform;
                if (btn == null) continue;

                PathNode castle = r.nodes[0], gate = r.nodes[1];
                Vector3 inward = castle.Position - gate.Position; inward.y = 0f;
                int k = used.TryGetValue(gate, out int u) ? u : 0;
                used[gate] = k + 1;
                int total = perGate[gate];

                btn.sizeDelta = new Vector2(190f, 56f);
                var label = btn.GetComponentInChildren<Text>();
                if (label != null) { label.fontSize = 19; label.text = "SEND\n" + r.name; }
                UiHoverOutline.AddTo(btn.gameObject);
                var f = btn.gameObject.AddComponent<WorldFollower>();
                f.worldPoint = gate.Position + inward.normalized * sendButtonInset;
                f.worldOffset = Vector3.up;
                f.screenOffset = new Vector2((k - (total - 1) * 0.5f) * 200f, 0f);
            }
        }

        void BuildSpeedButton()
        {
            var btn = UiKit.NewButton(transform, "SpeedButton", new Color(0.15f, 0.15f, 0.2f, 0.9f), out Image bg);
            var top = new Vector2(0.5f, 1f);
            UiKit.Place(bg.rectTransform, top, top, new Vector2(0f, -20f), new Vector2(200f, 60f));
            speedLabel = UiKit.NewText(bg.transform, "Label", "", 28, TextAnchor.MiddleCenter, Color.white);
            UiKit.Stretch(speedLabel.rectTransform);
            UiHoverOutline.AddTo(bg.gameObject);
            btn.onClick.AddListener(GameSpeed.Toggle);
        }

        void Update()
        {
            HandleHoverAndClick();
            if (DoorPanelUI.Instance != null && DoorPanelUI.Instance.Selected == null) selectedDoor = null; // ปิดจากปุ่ม X
            if (UnitSelection.HasAny && selectedDoor != null) SelectDoor(null);
            RefreshInfo();
            RefreshShop();
            if (speedLabel != null) speedLabel.text = GameSpeed.Multiplier > 1f ? "SPEED  x2" : "SPEED  x1";
        }

        // ---------- ชี้ / คลิกในฉาก ----------
        void HandleHoverAndClick()
        {
            var mouse = Mouse.current;
            var cam = Camera.main;
            bool blocked = mouse == null || cam == null || PauseMenu.IsOpen
                || ArcherPlacer.IsPlacing || BomberDeploy.IsDragging || DummySkill.IsDragging || BarracksController.IsTargeting
                || (LoadoutScreen.Instance != null && !LoadoutScreen.Instance.IsConfirmed)
                || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());

            Pickable target = blocked ? null : Pickable.Raycast(cam.ScreenPointToRay(mouse.position.ReadValue()));
            if (target != null) Highlight.SetHover(target.gameObject, target.outlineWidth);
            else Highlight.SetHover(null);

            if (blocked || !mouse.leftButton.wasPressedThisFrame) return;
            if (ArcherPlacer.ConsumedClickFrame == Time.frameCount) return; // คลิกนี้ใช้ไปแล้ว

            if (target != null)
            {
                if (target.TryGetComponent(out Archer a)) { UnitSelection.Select(a); SelectDoor(null); return; }
                if (target.TryGetComponent(out Soldier s)) { UnitSelection.Select(s); SelectDoor(null); return; }
                if (target.TryGetComponent(out Door d)) { SelectDoor(d); return; }
            }
            // คลิกที่ว่าง -> ยกเลิกการเลือก
            SelectDoor(null);
            UnitSelection.Clear();
        }

        public void SelectDoor(Door d)
        {
            selectedDoor = d;
            if (d != null) UnitSelection.Clear();
            if (DoorPanelUI.Instance != null) DoorPanelUI.Instance.Select(d);
        }

        // ---------- ปุ่ม (ผูกไว้ใน Button.onClick) ----------
        public void OnToggleDoor() { if (selectedDoor != null) selectedDoor.ToggleOpen(); }
        public void OnRepairDoor() { if (selectedDoor != null && economy != null) economy.UseRepairKit(selectedDoor); }
        public void OnCloseDoorPanel() => SelectDoor(null);
        public void OnRingBell(int i) { if (bells != null && i >= 0 && i < bells.Length && bells[i] != null) bells[i].Ring(); }
        public void OnBuyRepairKit() { if (economy != null) economy.BuyRepairKit(); }
        public void OnBuySoldier() { if (soldierManager != null) soldierManager.BuySoldier(); }
        public void OnPlaceArcher() { if (ArcherPlacer.Instance != null) ArcherPlacer.Instance.TogglePlacing(); }
        public void OnToggleSpeed() => GameSpeed.Toggle();

        // ---------- แสดงผล ----------
        void RefreshInfo()
        {
            if (infoText == null) return;
            sb.Clear();
            if (economy != null && HudBar.Instance == null) sb.Append("Gold: ").Append(economy.Gold).AppendLine(); // มีกล่องเงินใน HudBar แล้ว
            if (waveManager != null)
            {
                sb.Append("Wave: ").Append(waveManager.CurrentWave);
                if (waveManager.TotalWaves > 0) sb.Append('/').Append(waveManager.TotalWaves);
                else sb.Append("  (Endless)");
                sb.Append("   Zombies alive: ").Append(waveManager.AliveCount)
                  .Append("   To spawn: ").Append(waveManager.RemainingToSpawn);
                if (waveManager.NextWaveTimer > 0f)
                    sb.Append("   Next wave in: ").Append(Mathf.CeilToInt(waveManager.NextWaveTimer)).Append("s");
                sb.AppendLine();
            }
            if (soldierManager != null)
            {
                sb.Append("Soldiers  castle: ").Append(soldierManager.Reserve.Count)
                  .Append("   outside: ").Append(soldierManager.Deployed.Count)
                  .Append("   S Soldier: ").Append(soldierManager.Ready(UnitKind.Elite))
                  .Append("   Bombers: ").Append(soldierManager.BombersReady)
                  .Append("   lost: ").Append(soldierManager.DeadCount);
            }
            var ap = ArcherPlacer.Instance;
            if (ap != null) sb.Append("   Archers: ").Append(ap.ArcherCount).Append('/').Append(ap.maxArchers)
                              .Append("   Frost: ").Append(ap.Count(UnitKind.FrostArcher)).Append('/').Append(ap.maxFrost);
            if (ArcherPlacer.IsPlacing)
                sb.AppendLine().Append($"Placing {UnitCatalog.Name(ArcherPlacer.Instance.PlacingKind)}: click on a yellow inner wall  (Right click / Esc = cancel)");
            else if (DummySkill.IsDragging)
                sb.AppendLine().Append("Drop the dummies on the path  (Right click / Esc = cancel)");
            else if (BomberDeploy.IsDragging)
                sb.AppendLine().Append("Drop the bomber on a path arrow  (Right click / Esc = cancel)");
            else
                sb.AppendLine().Append("Esc = pause / restart / menu");
            infoText.text = sb.ToString();
        }

        void RefreshShop()
        {
            // ร้านค้าย้ายไป ShopUI แล้ว (เก็บไว้เผื่อซีนเก่ายังผูกข้อความไว้)
            if (shopText != null && economy != null) shopText.text = $"Repair Kit: {economy.RepairKits}";
        }
    }
}
