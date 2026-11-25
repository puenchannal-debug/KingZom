using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CastleDefense
{
    /// เมนู ESC / จบเกม ธีม "FINAL" (แผงกลางจอในกรอบหลังคาศาลา)
    /// - กด ESC ระหว่างเล่น: หยุดเกม -> RESUME / RESTART / MENU (กด ESC อีกครั้ง = เล่นต่อ)
    /// - แพ้หรือชนะ: ขึ้น GAME OVER / VICTORY! + จำนวนเวฟที่รอด พร้อม (NEXT LEVEL) / RESTART / MENU
    /// RESTART = เล่นด่านเดิมด้วยทีมเดิม (ข้ามหน้าเลือกตัว) / MENU = กลับไปเลือกด่านและตัวละครใหม่
    /// NEXT LEVEL (ตอนชนะ) = ไปหน้าเลือกตัวละครของด่านถัดไป
    public class PauseMenu : MonoBehaviour
    {
        const float PanelW = 780f, Roof = 87f;
        const int MaxPips = 10;

        GameObject overlay;
        Image dim;
        Text title, subtitle, wavesCount;
        GameObject stats;
        GameObject pipRow;
        readonly List<Image> pips = new List<Image>();
        Image primaryBg;
        Text primaryText;
        GameObject secondaryRow;
        Image secABg, secBBg;
        Text secAText, secBText;
        System.Action primaryAction, secAAction, secBAction;
        bool paused;
        bool endShown;

        public static bool IsOpen { get; private set; }
        public static PauseMenu Instance { get; private set; }

        void Awake() => Instance = this;
        void Start() => Build();

        void Build()
        {
            dim = UiKit.NewImage(transform, "PauseMenu", new Color(0.08f, 0.05f, 0.04f, 0.72f), true);
            UiKit.Stretch(dim.rectTransform);
            overlay = dim.gameObject;
            UiKit.SetLayer(overlay, UiKit.LayerPauseMenu);
            var c = new Vector2(0.5f, 0.5f);

            UiTheme.RoofPanel(dim.transform, "Panel", Roof, UiTheme.Wood, out var box);
            UiKit.Place(box, c, c, Vector2.zero, new Vector2(PanelW, 600f));
            foreach (Transform ch in box) ch.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            float side = UiTheme.RoofSide(Roof), bottom = UiTheme.RoofBottom(Roof);
            var lay = box.gameObject.AddComponent<VerticalLayoutGroup>();
            lay.padding = new RectOffset(Mathf.RoundToInt(side + 54f), Mathf.RoundToInt(side + 54f), Mathf.RoundToInt(Roof + 33f), Mathf.RoundToInt(bottom + 30f));
            lay.spacing = 0f;
            lay.childAlignment = TextAnchor.UpperCenter;
            lay.childControlWidth = true; lay.childControlHeight = true;
            lay.childForceExpandWidth = true; lay.childForceExpandHeight = false;
            var fit = box.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var t = box.transform;

            title = UiTheme.Title(t, "Title", 90, UiTheme.Price, UiTheme.PriceShadow, 3f, new Vector2(6f, -6f));
            Fixed(title.gameObject, 96f);
            subtitle = UiTheme.Body(t, "Subtitle", 24, UiTheme.Hex("E8DCC2"));
            Fixed(subtitle.gameObject, 44f);

            var stripeWrap = UiKit.NewRect(t, "StripeRow");
            Fixed(stripeWrap.gameObject, 44f);
            var stripe = UiTheme.Stripe(stripeWrap, "Stripe", 8f);
            UiKit.Place(stripe.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(450f, 8f));

            // กล่องสถิติ: เวฟที่รอด
            var statBox = UiTheme.Box(t, "Stats", UiTheme.WoodDark, UiTheme.Line, 12f);
            Fixed(statBox.gameObject, 126f);
            stats = statBox.gameObject;
            var cap = UiTheme.Body(statBox.transform, "Caption", 18, UiTheme.Hex("CDBB98"));
            cap.text = "WAVES SURVIVED";
            UiKit.Place(cap.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(500f, 24f));
            var pr = UiKit.NewRect(statBox.transform, "Pips");
            UiKit.Place(pr, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(500f, 30f));
            var pl = pr.gameObject.AddComponent<HorizontalLayoutGroup>();
            pl.spacing = 16f;
            pl.childAlignment = TextAnchor.MiddleCenter;
            pl.childControlWidth = false; pl.childControlHeight = false;
            pl.childForceExpandWidth = false; pl.childForceExpandHeight = false;
            pipRow = pr.gameObject;
            for (int i = 0; i < MaxPips; i++)
            {
                var holder = UiKit.NewRect(pr, "Pip" + i);
                holder.sizeDelta = new Vector2(24f, 24f);
                var p = UiKit.NewImage(holder, "Diamond", UiTheme.GoldText);
                UiKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
                p.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var o = p.gameObject.AddComponent<Outline>();
                o.effectDistance = new Vector2(2f, -2f);
                pips.Add(p);
            }
            wavesCount = UiTheme.Title(statBox.transform, "Count", 33, UiTheme.Price, UiTheme.PriceShadow, 0f, Vector2.zero);
            UiKit.Place(wavesCount.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(500f, 38f));

            var gap = UiKit.NewRect(t, "Gap");
            Fixed(gap.gameObject, 33f);

            // ปุ่มหลัก + ปุ่มรอง 2 ปุ่ม
            var primRow = UiKit.NewRect(t, "PrimaryRow");
            Fixed(primRow.gameObject, 78f);
            var pb = UiTheme.Button(primRow, "Primary", true, "", 36, out primaryBg, out primaryText);
            UiKit.Place(primaryBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(450f, 78f));
            UiTheme.HardShadow(primaryBg, 7f, UiTheme.LacquerDark);
            pb.onClick.AddListener(() => primaryAction?.Invoke());

            var gap2 = UiKit.NewRect(t, "Gap2");
            Fixed(gap2.gameObject, 18f);

            var sr = UiKit.NewRect(t, "SecondaryRow");
            Fixed(sr.gameObject, 63f);
            secondaryRow = sr.gameObject;
            var sl = sr.gameObject.AddComponent<HorizontalLayoutGroup>();
            sl.spacing = 21f;
            sl.childAlignment = TextAnchor.MiddleCenter;
            sl.childControlWidth = false; sl.childControlHeight = false;
            sl.childForceExpandWidth = false; sl.childForceExpandHeight = false;
            var a = UiTheme.Button(sr, "SecondaryA", false, "", 27, out secABg, out secAText);
            secABg.rectTransform.sizeDelta = new Vector2(214f, 63f);
            UiTheme.HardShadow(secABg, 6f, UiTheme.Night);
            a.onClick.AddListener(() => secAAction?.Invoke());
            var b = UiTheme.Button(sr, "SecondaryB", false, "", 27, out secBBg, out secBText);
            secBBg.rectTransform.sizeDelta = new Vector2(214f, 63f);
            UiTheme.HardShadow(secBBg, 6f, UiTheme.Night);
            b.onClick.AddListener(() => secBAction?.Invoke());

            var hint = UiTheme.Body(t, "Hint", 17, UiTheme.Muted);
            hint.text = "RESTART = same level & team  ·  MENU = choose level & units again";
            Fixed(hint.gameObject, 48f);
            hint.alignment = TextAnchor.LowerCenter;

            overlay.SetActive(false);
        }

        static void Fixed(GameObject go, float height)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
        }

        /// ตั้งปุ่ม: หลัก 1 ปุ่ม + รอง 1-2 ปุ่ม (secB = null = ซ่อน, ปุ่มรองเดี่ยวจะกว้างเท่าปุ่มหลัก)
        void SetButtons(string primary, System.Action pAct, string secA, System.Action aAct, string secB, System.Action bAct)
        {
            primaryText.text = primary; primaryAction = pAct;
            secAText.text = secA; secAAction = aAct;
            bool two = secB != null;
            secBBg.gameObject.SetActive(two);
            if (two) { secBText.text = secB; secBAction = bAct; }
            secABg.rectTransform.sizeDelta = new Vector2(two ? 214f : 450f, 63f);
        }

        void ShowStats(int survived, int total, int reached)
        {
            stats.SetActive(true);
            bool endless = total <= 0;
            pipRow.SetActive(!endless);
            for (int i = 0; i < pips.Count; i++)
            {
                var holder = pips[i].transform.parent.gameObject;
                bool show = !endless && i < Mathf.Min(total, MaxPips);
                holder.SetActive(show);
                if (!show) continue;
                bool got = i < survived;
                pips[i].color = got ? UiTheme.GoldText : UiTheme.Hex("3A2E28");
                pips[i].GetComponent<Outline>().effectColor = got ? UiTheme.Cream : UiTheme.Hex("5A4030");
            }
            wavesCount.text = endless ? $"WAVE {reached}" : $"{survived} / {total}";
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
                    ShowEnd(castle.IsVictory);
                    Show(true);
                }
                return;
            }

            bool inLoadout = LoadoutScreen.Instance != null && !LoadoutScreen.Instance.IsConfirmed;
            var kb = Keyboard.current;
            if (inLoadout || kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            // ESC ที่ใช้ยกเลิกการวางนักธนู / ลาก Bomber ไม่นับ
            if (ArcherPlacer.IsPlacing || ArcherPlacer.ConsumedClickFrame == Time.frameCount || BomberDeploy.IsDragging || DummySkill.IsDragging || BarracksController.IsBusy
                || SendRoutes.IsPicking || SendRoutes.CancelFrame == Time.frameCount) return;

            TogglePause();
        }

        void ShowEnd(bool victory)
        {
            var wm = WaveManager.Instance;
            int total = wm != null ? wm.TotalWaves : 0;
            int current = wm != null ? wm.CurrentWave : 0;
            int survived = victory ? (total > 0 ? total : current) : Mathf.Max(0, current - 1);

            title.text = victory ? "VICTORY!" : "GAME OVER";
            title.color = victory ? UiTheme.Price : UiTheme.Red;
            title.GetComponent<UiTextOutline>().color = victory ? UiTheme.PriceShadow : UiTheme.Hex("2A0608");
            subtitle.text = victory ? "All waves survived — the castle stands!" : "The zombies broke into the castle";
            dim.color = victory ? new Color(0.08f, 0.05f, 0.04f, 0.6f) : new Color(0.05f, 0.05f, 0.05f, 0.8f);
            ShowStats(survived, total, current);

            bool hasNext = victory && GameSession.TryNextLevel(GameSession.Mode, out _);
            if (hasNext) SetButtons("NEXT LEVEL", NextLevel, "RESTART", Restart, "MENU", BackToMenu);
            else SetButtons("RESTART", Restart, "MENU", BackToMenu, null, null);
        }

        /// เปิด/ปิดเมนูหยุดเกม (ESC หรือปุ่ม Settings มุมขวาบน)
        public void TogglePause()
        {
            if (overlay == null || endShown) return;
            if (LoadoutScreen.Instance != null && !LoadoutScreen.Instance.IsConfirmed) return;
            if (paused) { Resume(); return; }
            paused = true;
            title.text = "PAUSED";
            title.color = UiTheme.Cream;
            title.GetComponent<UiTextOutline>().color = UiTheme.Night;
            subtitle.text = "Press ESC to continue";
            dim.color = new Color(0.08f, 0.05f, 0.04f, 0.72f);
            stats.SetActive(false);
            SetButtons("RESUME", Resume, "RESTART", Restart, "MENU", BackToMenu);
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
