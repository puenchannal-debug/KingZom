using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// แสดงสถานะเกม (wave, HP ปราสาท, ทหาร)
    public class GameUI : MonoBehaviour
    {
        public WaveManager waveManager;
        public SoldierManager soldierManager;
        public Text infoText;
        public Text gameOverText;

        readonly StringBuilder sb = new StringBuilder();

        void Update()
        {
            if (infoText == null) return;
            sb.Clear();
            if (waveManager != null)
            {
                sb.Append("Wave: ").Append(waveManager.CurrentWave)
                  .Append("   Zombies alive: ").Append(waveManager.AliveCount)
                  .Append("   To spawn: ").Append(waveManager.RemainingToSpawn);
                if (waveManager.NextWaveTimer > 0f)
                    sb.Append("   Next wave in: ").Append(Mathf.CeilToInt(waveManager.NextWaveTimer)).Append("s");
                sb.AppendLine();
            }
            if (Castle.Instance != null)
                sb.Append("Castle HP: ").Append(Mathf.CeilToInt(Castle.Instance.Health.CurrentHP))
                  .Append("/").Append(Mathf.CeilToInt(Castle.Instance.Health.maxHP)).AppendLine();
            if (soldierManager != null)
            {
                sb.Append("Soldiers in castle: ").Append(soldierManager.Reserve.Count).Append("  [");
                for (int i = 0; i < soldierManager.Reserve.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(Mathf.CeilToInt(soldierManager.Reserve[i].Health.CurrentHP));
                }
                sb.Append("]   Outside: ").Append(soldierManager.Deployed.Count);
            }
            infoText.text = sb.ToString();

            if (gameOverText != null)
                gameOverText.gameObject.SetActive(Castle.Instance != null && Castle.Instance.IsGameOver);
        }
    }
}
