using UnityEngine;

namespace CastleDefense
{
    /// ปราสาท: ไม่มี HP — ซอมบี้เดินเข้าถึงปราสาทเมื่อไหร่ = แพ้ทันที
    public class Castle : MonoBehaviour
    {
        public static Castle Instance { get; private set; }
        public bool IsGameOver { get; private set; }

        void Awake() => Instance = this;

        public void GameOver()
        {
            if (IsGameOver) return;
            IsGameOver = true;
            Time.timeScale = 0f;
            Debug.Log("GAME OVER - ซอมบี้บุกเข้าปราสาท");
        }

        void OnDestroy() => Time.timeScale = 1f;
    }
}
