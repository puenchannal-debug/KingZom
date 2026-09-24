using UnityEngine;

namespace CastleDefense
{
    [RequireComponent(typeof(Health))]
    public class Castle : MonoBehaviour
    {
        public static Castle Instance { get; private set; }
        public Health Health { get; private set; }
        public bool IsGameOver { get; private set; }

        void Awake()
        {
            Instance = this;
            Health = GetComponent<Health>();
            Health.OnDied += _ =>
            {
                IsGameOver = true;
                Time.timeScale = 0f;
                Debug.Log("GAME OVER - ปราสาทถูกทำลาย");
            };
        }

        void OnDestroy() => Time.timeScale = 1f;
    }
}
