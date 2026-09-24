using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CastleDefense
{
    /// UI หลัก: สถานะเกม, ร้านค้า/ไอเทม, แผงควบคุมประตู (คลิกที่ประตูในฉาก)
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
        public Text buyReviveLabel;

        [Header("Bells")]
        public Bell[] bells;
        public Text[] bellLabels;

        [Header("Door Panel")]
        public GameObject doorPanel;
        public Text doorTitleText;
        public Text doorOpenButtonLabel;
        public Text doorRepairButtonLabel;

        readonly StringBuilder sb = new StringBuilder();
        Door selectedDoor;

        void Start()
        {
            if (economy == null) economy = Economy.Instance;
            if (doorPanel != null) doorPanel.SetActive(false);
        }

        void Update()
        {
            HandleDoorClick();
            RefreshInfo();
            RefreshShop();
            RefreshDoorPanel();
            RefreshBells();

            if (gameOverText != null)
                gameOverText.gameObject.SetActive(Castle.Instance != null && Castle.Instance.IsGameOver);
        }

        // ---------- คลิกเลือกประตู ----------
        void HandleDoorClick()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return; // คลิกโดน UI
            var cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            foreach (var hit in Physics.RaycastAll(ray, 1000f, ~0, QueryTriggerInteraction.Collide))
            {
                var t = hit.collider.GetComponent<DoorClickTarget>();
                if (t != null && t.door != null) { SelectDoor(t.door); return; }
            }
            SelectDoor(null);
        }

        public void SelectDoor(Door d)
        {
            selectedDoor = d;
            if (doorPanel != null) doorPanel.SetActive(d != null);
        }

        // ---------- ปุ่ม (ผูกไว้ใน Button.onClick) ----------
        public void OnToggleDoor() { if (selectedDoor != null) selectedDoor.ToggleOpen(); }
        public void OnRepairDoor() { if (selectedDoor != null && economy != null) economy.UseRepairKit(selectedDoor); }
        public void OnCloseDoorPanel() => SelectDoor(null);
        public void OnRingBell(int i) { if (bells != null && i >= 0 && i < bells.Length && bells[i] != null) bells[i].Ring(); }
        public void OnBuyRepairKit() { if (economy != null) economy.BuyRepairKit(); }
        public void OnBuyRevive() { if (economy != null) economy.BuyReviveItem(); }
        public void OnUseRevive() { if (economy != null) economy.UseReviveItem(); }

        // ---------- แสดงผล ----------
        void RefreshInfo()
        {
            if (infoText == null) return;
            sb.Clear();
            if (economy != null) sb.Append("Gold: ").Append(economy.Gold).AppendLine();
            if (waveManager != null)
            {
                sb.Append("Wave: ").Append(waveManager.CurrentWave)
                  .Append("   Zombies alive: ").Append(waveManager.AliveCount)
                  .Append("   To spawn: ").Append(waveManager.RemainingToSpawn);
                if (waveManager.NextWaveTimer > 0f)
                    sb.Append("   Next wave in: ").Append(Mathf.CeilToInt(waveManager.NextWaveTimer)).Append("s");
                sb.AppendLine();
            }
            if (soldierManager != null)
            {
                sb.Append("Soldiers in castle: ").Append(soldierManager.Reserve.Count).Append("  [");
                for (int i = 0; i < soldierManager.Reserve.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(Mathf.CeilToInt(soldierManager.Reserve[i].Health.CurrentHP));
                }
                sb.Append("]   Outside: ").Append(soldierManager.Deployed.Count)
                  .Append("   Dead: ").Append(soldierManager.DeadCount);
            }
            infoText.text = sb.ToString();
        }

        void RefreshBells()
        {
            if (bells == null || bellLabels == null) return;
            var wm = WaveManager.Instance;
            string uses = wm != null ? $"({wm.BellUsesLeft}/{wm.bellUsesPerWave})" : "";
            for (int i = 0; i < bells.Length && i < bellLabels.Length; i++)
            {
                if (bells[i] == null || bellLabels[i] == null) continue;
                var b = bells[i];
                bellLabels[i].text = b.IsRinging ? $"{b.displayName}: RINGING {b.RingTimeLeft:0.0}s"
                                                 : $"Bell {b.displayName} {uses}";
            }
        }

        void RefreshShop()
        {
            if (shopText == null || economy == null) return;
            shopText.text = $"Repair Kit: {economy.RepairKits}\nRevive: {economy.ReviveItems}";
            if (buyRepairLabel != null) buyRepairLabel.text = $"Buy Repair Kit ({economy.repairKitPrice}G)";
            if (buyReviveLabel != null) buyReviveLabel.text = $"Buy Revive ({economy.revivePrice}G)";
        }

        void RefreshDoorPanel()
        {
            if (doorPanel == null || !doorPanel.activeSelf) return;
            if (selectedDoor == null) { SelectDoor(null); return; }

            string state = selectedDoor.IsRepairing ? $"REPAIRING {Mathf.CeilToInt(selectedDoor.RepairTimeLeft)}s"
                         : selectedDoor.IsBroken ? "BROKEN" : selectedDoor.IsOpen ? "OPEN" : "CLOSED";
            if (doorTitleText != null)
                doorTitleText.text = $"{selectedDoor.DisplayName}\nHP {Mathf.CeilToInt(selectedDoor.Health.CurrentHP)}/{Mathf.CeilToInt(selectedDoor.Health.maxHP)}  ({state})";
            if (doorOpenButtonLabel != null)
                doorOpenButtonLabel.text = selectedDoor.IsBroken ? "-" : selectedDoor.IsOpen ? "Close Door" : "Open Door";
            if (doorRepairButtonLabel != null)
            {
                int kits = economy != null ? economy.RepairKits : 0;
                doorRepairButtonLabel.text = selectedDoor.IsRepairing ? $"Repairing... {Mathf.CeilToInt(selectedDoor.RepairTimeLeft)}s"
                    : selectedDoor.CooldownLeft > 0f ? $"Cooldown {Mathf.CeilToInt(selectedDoor.CooldownLeft)}s"
                    : $"Repair (Kit x{kits})";
            }
        }
    }
}
