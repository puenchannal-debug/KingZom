using UnityEngine;

namespace CastleDefense
{
    /// คุมเวลาเกมไว้ที่เดียว: ความเร็ว x1 / x2 + หยุดเกม (หน้าเลือกตัวละคร / เมนู ESC / จบเกม)
    /// ห้ามเขียน Time.timeScale ตรงๆ ที่อื่น ไม่งั้นค่าความเร็วจะเด้งกลับเป็น x1 หรือเกมไม่หยุดตอนจบ
    /// ตัวอย่าง: เปิด x2 อยู่แล้วแพ้ -> timeScale = 0 / ถ้ายังไม่จบแล้วกด x1 -> timeScale = 1
    public static class GameSpeed
    {
        public static float Multiplier { get; private set; } = 1f;
        static bool loadoutPause;
        static bool endPause;
        static bool menuPause;
        static bool rewardPause;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Multiplier = 1f;
            loadoutPause = false;
            endPause = false;
            menuPause = false;
            rewardPause = false;
        }

        public static bool IsPaused => loadoutPause || endPause || menuPause || rewardPause;
        /// หยุดเกมระหว่างเลือกรางวัลหลังจบ wave (เลือกแล้วค่อยเล่นต่อ)
        public static bool IsRewardPaused => rewardPause;

        public static void SetLoadoutPause(bool paused) { loadoutPause = paused; Apply(); }
        public static void SetEndPause(bool paused) { endPause = paused; Apply(); }
        public static void SetMenuPause(bool paused) { menuPause = paused; Apply(); }
        public static void SetRewardPause(bool paused) { rewardPause = paused; Apply(); }

        /// สลับ x1 <-> x2
        public static void Toggle()
        {
            Multiplier = Multiplier > 1f ? 1f : 2f;
            Apply();
        }

        public static void ResetAll()
        {
            ResetStatics();
            Apply();
        }

        static void Apply() => Time.timeScale = IsPaused ? 0f : Multiplier;
    }
}
