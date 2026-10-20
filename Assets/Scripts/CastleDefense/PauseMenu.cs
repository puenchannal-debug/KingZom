using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CastleDefense
{
    /// เมนู ESC / จบเกม
    /// - กด ESC ระหว่างเล่น: หยุดเกม -> RESUME / RESTART / MENU (กด ESC อีกครั้ง = เล่นต่อ)
    /// - แพ้หรือชนะ: ขึ้น GAME OVER / VICTORY พร้อม RESTART / MENU
    /// RESTART = เล่นด่านเดิมด้วยทีมเดิม (ข้ามหน้าเลือกตัว) / MENU = กลับไปเลือกด่านและตัวละครใหม่
    /// NEXT LEVEL (ตอนชนะ) = ไปหน้าเลือกตัวละครของด่านถัดไป
    public class PauseMenu : MonoBehaviour
    {
        static readonly Color Dim = new Color(0f, 0f, 0f, 0.7f);
        static readonly Color ButtonColor = new Color(0.18f, 0.18f, 0.24f, 0.95f);

        GameObject overlay;
        Text title;
        GameObject resumeButton;
        GameObject nextButton;
        bool paused;
        bool endShown;

        public static bool IsOpen { get; private set; }
        public static PauseMenu Instance { get; private set; }

        void Awake() => Instance = this;
        void Start() => Build();

        void Build()
        {
            var bg = UiKit.NewImage(transform, "PauseMenu", Dim, true);
            UiKit.Stretch(bg.rectTransform);
            overlay = bg.gameObject;
            UiKit.SetLayer(overlay, UiKit.LayerPauseMenu);
            var c = new Vector2(0.5f, 0.5f);

            title = UiKit.NewText(bg.transform, "Title", "PAUSED", 90, TextAnchor.MiddleCenter, Color.white);
            UiKit.Place(title.rectTransform, c, c, new Vector2(0f, 200f), new Vector2(1200f, 140f));
            title.gameObject.AddComponent<Shadow>().effectColor = Color.black;

            resumeButton = MakeButton(bg.transform, "RESUME", new Vector2(0f, 40f), Resume);
            nextButton = MakeButton(bg.transform, "NEXT LEVEL", new Vector2(0f, 40f), NextLevel);
            nextButton.SetActive(false);
            MakeButton(bg.transform, "RESTART", new Vector2(0f, -60f), Restart);
            MakeButton(bg.transform, "MENU", new Vector2(0f, -160f), BackToMenu);
            var hint = UiKit.NewText(bg.transform, "Hint", "RESTART = same level & team     MENU = choose level & units again", 22, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.8f));
            UiKit.Place(hint.rectTransform, c, c, new Vector2(0f, -250f), new Vector2(1200f, 30f));

            overlay.SetActive(false);
        }

        GameObject MakeButton(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction action)
        {
            var btn = UiKit.NewButton(parent, "Btn_" + label, ButtonColor, out Image bg);
            var c = new Vector2(0.5f, 0.5f);
            UiKit.Place(bg.rectTransform, c, c, pos, new Vector2(380f, 80f));
            var t = UiKit.NewText(bg.transform, "Label", label, 36, TextAnchor.MiddleCenter, Color.white);
            UiKit.Stretch(t.rectTransform);
            UiHoverOutline.AddTo(bg.gameObject);
            btn.onClick.AddListener(action);
            return bg.gameObject;
        }

        void Update()
        {
            if (overlay == null) return;
            var castle = Castle.Instance;
            bool ended = castle != null && castle.IsEnded;

            if (ended)
            {
                if (!endShown)
                {
                    endShown = true;
                    paused = false;
                    GameSpeed.SetMenuPause(false);
                    title.text = castle.IsVictory ? "VICTORY!" : "GAME OVER";
                    title.color = castle.IsVictory ? new Color(0.35f, 1f, 0.45f) : new Color(1f, 0.25f, 0.2f);
                    resumeButton.SetActive(false);
                    nextButton.SetActive(castle.IsVictory && GameSession.TryNextLevel(GameSession.Mode, out _));
                    Show(true);
                }
                return;
            }

            bool inLoadout = LoadoutScreen.Instance != null && !LoadoutScreen.Instance.IsConfirmed;
            var kb = Keyboard.current;
            if (inLoadout || kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            // ESC ที่ใช้ยกเลิกการวางนักธนู / ลาก Bomber ไม่นับ
            if (ArcherPlacer.IsPlacing || ArcherPlacer.ConsumedClickFrame == Time.frameCount || BomberDeploy.IsDragging || DummySkill.IsDragging) return;

            TogglePause();
        }

        /// เปิด/ปิดเมนูหยุดเกม (ESC หรือปุ่ม Settings มุมขวาบน)
        public void TogglePause()
        {
            if (overlay == null || endShown) return;
            if (LoadoutScreen.Instance != null && !LoadoutScreen.Instance.IsConfirmed) return;
            if (paused) { Resume(); return; }
            paused = true;
            title.text = "PAUSED";
            title.color = Color.white;
            resumeButton.SetActive(true);
            GameSpeed.SetMenuPause(true);
            Show(true);
        }

        void Show(bool on)
        {
            overlay.SetActive(on);
            IsOpen = on;
            if (on) overlay.transform.SetAsLastSibling();
        }

        void Resume()
        {
            paused = false;
            GameSpeed.SetMenuPause(false);
            Show(false);
        }

        void Restart()
        {
            GameSession.SkipLoadoutOnce = true;
            Reload();
        }

        /// ไปด่านถัดไป: กลับหน้าเลือกตัวละครโดยเลือกด่านถัดไปไว้แล้ว (ด่านใหม่ปลดล็อกตัวละครเพิ่ม)
        void NextLevel()
        {
            if (!GameSession.TryNextLevel(GameSession.Mode, out var next)) return;
            GameSession.Mode = next;
            GameSession.SkipLoadoutOnce = false;
            Reload();
        }

        void BackToMenu()
        {
            GameSession.SkipLoadoutOnce = false;
            Reload();
        }

        static void Reload()
        {
            IsOpen = false;
            GameSpeed.ResetAll();
            LaneMap.Invalidate();
            UnitSelection.Clear();
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }

        void OnDestroy()
        {
            IsOpen = false;
            if (Instance == this) Instance = null;
        }
    }
}
