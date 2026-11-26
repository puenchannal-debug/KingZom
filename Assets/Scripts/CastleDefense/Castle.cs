using UnityEngine;

namespace CastleDefense
{
    /// ปราสาท: ไม่มี HP — ซอมบี้เดินเข้าถึงปราสาทเมื่อไหร่ = แพ้ทันที
    /// รอดครบทุก wave ของด่าน = ชนะ (Victory)
    public class Castle : MonoBehaviour
    {
        public static Castle Instance { get; private set; }
        public bool IsGameOver { get; private set; }
        public bool IsVictory { get; private set; }
        public bool IsEnded => IsGameOver || IsVictory;

        void Awake() => Instance = this;

        public void GameOver()
        {
            if (IsEnded) return;
            IsGameOver = true;
            SfxManager.Play(Sfx.Lose);
            GameSpeed.SetEndPause(true);
            Debug.Log("GAME OVER - ซอมบี้บุกเข้าปราสาท");
        }

        public void Victory()
        {
            if (IsEnded) return;
            IsVictory = true;
            SfxManager.Play(Sfx.Win);
            GameSession.MarkCleared(GameSession.Mode);
            GameSpeed.SetEndPause(true);
            Debug.Log("VICTORY - รอดครบทุก wave");
        }

        void OnDestroy() => GameSpeed.ResetAll();
    }
}
