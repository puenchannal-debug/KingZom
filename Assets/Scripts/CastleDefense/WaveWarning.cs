using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// ระหว่างนับถอยหลังก่อน wave:
    /// - ป้ายเตือนธีมโชซอน (แผ่นไม้ลงรักแดง ขอบทอง หางชี้ลง) ขนาด 70% + วงแหวนแดงกระจาย + เวลาที่เหลือ
    ///   ที่หน้าทางเข้าที่ซอมบี้ wave ถัดไปจะออกมา (ไม่หลุดขอบจอ)
    /// - ลูกศรแดงไหลบนพื้น ตามทางเดินซอมบี้ ตั้งแต่จุดเกิดจนถึงประตูด้านใน
    /// - เตือนเฉพาะครั้งแรกที่ซอมบี้มาทางประตูนั้น (wave ต่อๆ ไปทางเดิมไม่เตือนซ้ำ)
    /// - ปุ่ม SKIP WAVE: ขึ้นทันทีที่ปล่อยซอมบี้ของ wave ครบ (ไม่ต้องรอตายหมด) กดแล้ว wave ถัดไปมาเลย
    ///   ได้เงินโบนัสตามเวลาที่เหลือ (เช่น เหลือ 20 วิ = +40G) ถ้ารอจนหมดเวลา wave ก็มาเอง แต่ไม่ได้เงิน
    public class WaveWarning : MonoBehaviour
    {
        public float heightAboveGate = 3f;
        [Tooltip("ป้ายเตือนอยู่ถัดจากจุดเกิดเข้ามาในทางเดินกี่หน่วย (จุดเกิดมักอยู่นอกจอ)")]
        public float inwardDistance = 12f;

        const float PlaqueSize = 70f;
        const float PlaqueY = 12f;
        const float RingPeriod = 1.3f;
        const float SignScale = 0.7f;

        [Header("Path Arrows")]
        [Tooltip("ระยะห่างระหว่างลูกศรบนพื้น")]
        public float arrowSpacing = 3f;
        [Tooltip("ความเร็วลูกศรไหล (หน่วย/วินาทีจริง)")]
        public float arrowSpeed = 5f;
        [Tooltip("ขนาดลูกศร")]
        public float arrowSize = 0.9f;
        static readonly Color ArrowColor = new Color(0.9f, 0.2f, 0.15f, 0.9f);

        // ประตูที่เคยเตือนไปแล้ว / ประตูที่กำลังเตือนในรอบนับถอยหลังนี้
        readonly HashSet<PathNode> warned = new HashSet<PathNode>();
        readonly HashSet<PathNode> warning = new HashSet<PathNode>();
        bool wasCounting;
        float arrowPhase;

        class Icon
        {
            public PathNode gate;
            public RectTransform root, visual, sign;
            public Image[] rings;
            public Text timer;
            public float shownAt;
            public readonly List<Vector3> pts = new List<Vector3>();
            public readonly List<float> cum = new List<float>();
            public float length;
            public readonly List<LineRenderer> arrows = new List<LineRenderer>();
        }
        readonly List<Icon> icons = new List<Icon>();
        GameObject callButton;
        Text callLabel;

        void Start()
        {
            var wm = WaveManager.Instance;
            if (wm != null && wm.lanes != null)
                foreach (var g in wm.lanes)
                    if (g != null && g.Gate != null) icons.Add(BuildIcon(g.Gate));
            if (HudBar.Instance == null) BuildCallButton(); // มีปุ่มใต้ WAVE ใน HudBar แล้ว
        }

        static Image Diamond(Transform parent, string name, Color c, Vector2 pos, float size)
        {
            var img = UiKit.NewImage(parent, name, c);
            UiKit.Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            return img;
        }

        Icon BuildIcon(PathNode gate)
        {
            var root = UiKit.NewRect(transform, "WaveWarning_" + gate.name);
            root.sizeDelta = new Vector2(120f, 160f);
            var f = root.gameObject.AddComponent<WorldFollower>();
            // เลื่อนจากจุดเกิดเข้ามาตามทางที่ซอมบี้จะเดิน = หน้าทางเข้า
            Vector3 p = gate.Position;
            PathNode next = gate.neighbors.Count > 0 ? gate.neighbors[0] : null;
            if (next != null)
            {
                Vector3 d = next.Position - p; d.y = 0f;
                p += d.normalized * Mathf.Min(inwardDistance, d.magnitude * 0.8f);
            }
            f.worldPoint = p;
            f.worldOffset = Vector3.up * heightAboveGate;

            var c = new Vector2(0.5f, 0.5f);
            var visual = UiKit.NewRect(root, "Visual");
            UiKit.Stretch(visual);

            // วงแหวนแดงกระจาย 2 วง (สลับจังหวะกัน)
            var rings = new Image[2];
            for (int i = 0; i < rings.Length; i++)
            {
                rings[i] = UiTheme.Icon(visual, "Ring" + i, "ring", UiTheme.Red);
                UiKit.Place(rings[i].rectTransform, c, c, new Vector2(0f, PlaqueY), new Vector2(96f, 96f));
            }

            // ป้าย (ส่ายได้ทั้งก้อน)
            var sign = UiKit.NewRect(visual, "Sign");
            UiKit.Place(sign, c, c, Vector2.zero, new Vector2(120f, 120f));
            // หางชี้ลง: สี่เหลี่ยมทองหมุน 45° อยู่หลังแผ่นป้าย
            Diamond(sign, "TailGold", UiTheme.GoldText, new Vector2(0f, PlaqueY - PlaqueSize * 0.5f), 26f);
            var plaque = UiTheme.Box(sign, "Plaque", UiTheme.Lacquer, UiTheme.GoldText, 10f);
            UiKit.Place(plaque.rectTransform, c, c, new Vector2(0f, PlaqueY), new Vector2(PlaqueSize, PlaqueSize));
            UiTheme.HardShadow(plaque, 4f, new Color(0f, 0f, 0f, 0.55f));
            // ไส้หางสีแดง ทับขอบล่างของป้ายให้ต่อเนื่องเป็นชิ้นเดียว
            Diamond(sign, "TailInner", UiTheme.Lacquer, new Vector2(0f, PlaqueY - PlaqueSize * 0.5f + 1f), 18f);
            // แถบเข้มด้านในให้มีมิติ
            var inner = UiTheme.Box(plaque.transform, "Inner", UiTheme.LacquerDark, new Color(0, 0, 0, 0), 7f);
            UiKit.Stretch(inner.rectTransform);
            inner.rectTransform.offsetMin = new Vector2(7f, 7f);
            inner.rectTransform.offsetMax = new Vector2(-7f, -7f);
            inner.color = new Color(UiTheme.LacquerDark.r, UiTheme.LacquerDark.g, UiTheme.LacquerDark.b, 0.55f);
            // หมุดทองด้านบน
            Diamond(sign, "Stud", UiTheme.GoldText, new Vector2(0f, PlaqueY + PlaqueSize * 0.5f), 14f);

            var mark = UiTheme.Title(sign, "Mark", 50, UiTheme.Cream, UiTheme.Night, 2f, new Vector2(0f, -3f));
            mark.text = "!";
            UiKit.Place(mark.rectTransform, c, c, new Vector2(0f, PlaqueY + 1f), new Vector2(PlaqueSize, PlaqueSize));

            // เวลาที่เหลือใต้ป้าย
            var timer = UiTheme.Title(visual, "Timer", 26, UiTheme.GoldText, UiTheme.Night, 2.5f, new Vector2(0f, -3f));
            UiKit.Place(timer.rectTransform, c, c, new Vector2(0f, PlaqueY - PlaqueSize * 0.5f - 34f), new Vector2(120f, 32f));

            root.gameObject.SetActive(false);
            var icon = new Icon { gate = gate, root = root, visual = visual, sign = sign, rings = rings, timer = timer };
            BuildTrail(icon);
            return icon;
        }

        /// ลูกศรบนพื้น: ทางเดินซอมบี้จากจุดเกิด ถึงประตูด้านใน (ไม่รวมจุดกลางปราสาท)
        void BuildTrail(Icon ic)
        {
            var wm = WaveManager.Instance;
            if (wm == null || wm.castleNode == null) return;
            var nodes = PathNode.FindPath(ic.gate, wm.castleNode);
            if (nodes.Count > 2) nodes.RemoveAt(nodes.Count - 1);
            if (nodes.Count < 2) return;
            foreach (var n in nodes) ic.pts.Add(n.Position + Vector3.up * 0.25f);
            ic.cum.Add(0f);
            for (int k = 1; k < ic.pts.Count; k++) ic.cum.Add(ic.cum[k - 1] + Vector3.Distance(ic.pts[k - 1], ic.pts[k]));
            ic.length = ic.cum[ic.cum.Count - 1];
            if (ic.length <= 0.01f) return;

            var mat = Highlight.Ghost(ArrowColor);
            int count = Mathf.Max(1, Mathf.FloorToInt(ic.length / arrowSpacing));
            for (int k = 0; k < count; k++)
            {
                var go = new GameObject($"WarnArrow_{ic.gate.name}_{k}");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 3;
                lr.numCapVertices = 2;
                lr.numCornerVertices = 2;
                lr.startWidth = lr.endWidth = 0.32f;
                lr.sharedMaterial = mat;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                ic.arrows.Add(lr);
            }
        }

        bool PointAt(Icon ic, float dist, out Vector3 pos, out Vector3 dir)
        {
            pos = Vector3.zero; dir = Vector3.forward;
            for (int i = 1; i < ic.pts.Count; i++)
            {
                if (dist > ic.cum[i]) continue;
                float seg = ic.cum[i] - ic.cum[i - 1];
                float t = seg > 0f ? (dist - ic.cum[i - 1]) / seg : 0f;
                pos = Vector3.Lerp(ic.pts[i - 1], ic.pts[i], t);
                dir = ic.pts[i] - ic.pts[i - 1]; dir.y = 0f;
                dir = dir.sqrMagnitude > 0f ? dir.normalized : Vector3.forward;
                return true;
            }
            return false;
        }

        void SetArrows(Icon ic, bool on)
        {
            foreach (var a in ic.arrows) if (a.enabled != on) a.enabled = on;
        }

        void UpdateArrows(Icon ic)
        {
            if (ic.length <= 0.01f) return;
            float fade = 1f;
            for (int k = 0; k < ic.arrows.Count; k++)
            {
                var a = ic.arrows[k];
                float dist = Mathf.Repeat(k * arrowSpacing + arrowPhase, ic.length);
                if (!PointAt(ic, dist, out Vector3 pos, out Vector3 dir)) continue;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                // ลูกศรตัว V ชี้ไปทางที่ซอมบี้จะเดิน
                a.SetPosition(0, pos - dir * arrowSize + right * arrowSize * 0.8f);
                a.SetPosition(1, pos);
                a.SetPosition(2, pos - dir * arrowSize - right * arrowSize * 0.8f);
                // จางตอนเริ่ม/จบเส้น ไม่ให้โผล่/หายแบบกระตุก
                fade = Mathf.Clamp01(Mathf.Min(dist, ic.length - dist) / (arrowSpacing * 0.8f));
                var c = ArrowColor; c.a *= fade;
                a.startColor = a.endColor = c;
            }
        }

        void BuildCallButton()
        {
            var btn = UiKit.NewButton(transform, "CallWaveButton", new Color(0.75f, 0.2f, 0.15f, 0.95f), out Image bg);
            var top = new Vector2(0.5f, 1f);
            UiKit.Place(bg.rectTransform, top, top, new Vector2(0f, -90f), new Vector2(300f, 56f));
            callLabel = UiKit.NewText(bg.transform, "Label", "", 24, TextAnchor.MiddleCenter, Color.white);
            UiKit.Stretch(callLabel.rectTransform);
            UiHoverOutline.AddTo(bg.gameObject);
            btn.onClick.AddListener(() => { if (WaveManager.Instance != null) WaveManager.Instance.CallWaveNow(); });
            callButton = bg.gameObject;
            callButton.SetActive(false);
        }

        // เด้งเกินแล้วกลับ (ตอนป้ายโผล่)
        static float BackOut(float x)
        {
            x = Mathf.Clamp01(x);
            const float s = 2.2f;
            x -= 1f;
            return x * x * ((s + 1f) * x + s) + 1f;
        }

        void Update()
        {
            var wm = WaveManager.Instance;
            bool counting = wm != null && wm.IsCountingDown && (Castle.Instance == null || !Castle.Instance.IsEnded);

            // ใช้เวลาจริง ไม่ขึ้นกับ x2
            float t = Time.unscaledTime;
            int secs = counting ? Mathf.CeilToInt(wm.NextWaveTimer) : 0;
            bool urgent = counting && secs <= 3;

            // เตือนเฉพาะประตูที่ยังไม่เคยเตือน: จำไว้ตอนเริ่มนับถอยหลัง, จบนับ = ถือว่าเตือนแล้ว
            if (counting)
                foreach (var g in wm.UpcomingGates)
                    if (g != null && !warned.Contains(g)) warning.Add(g);
            if (wasCounting && !counting)
            {
                warned.UnionWith(warning);
                warning.Clear();
            }
            wasCounting = counting;
            arrowPhase += Time.unscaledDeltaTime * arrowSpeed;

            foreach (var ic in icons)
            {
                bool show = counting && warning.Contains(ic.gate);
                SetArrows(ic, show);
                if (show) UpdateArrows(ic);
                if (ic.root.gameObject.activeSelf != show)
                {
                    ic.root.gameObject.SetActive(show);
                    if (show) ic.shownAt = t;
                }
                if (!show) continue;

                // โผล่: เด้งขยายจาก 0 → 1 ใน 0.4 วิ
                float pop = BackOut((t - ic.shownAt) / 0.4f);
                // ลอยขึ้นลงนุ่มๆ + เต้นเบาๆ (ใกล้หมดเวลาเต้นเร็ว/แรงขึ้น)
                float beat = urgent ? 1f + 0.12f * Mathf.Abs(Mathf.Sin(t * 9f)) : 1f + 0.04f * Mathf.Sin(t * 4f);
                ic.visual.localScale = Vector3.one * (pop * beat * SignScale);
                ic.visual.anchoredPosition = new Vector2(0f, Mathf.Sin(t * 2.6f) * 5f);
                ic.sign.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2.2f) * 5f);

                // วงแหวนกระจายออก + จางหาย
                float period = urgent ? RingPeriod * 0.6f : RingPeriod;
                for (int i = 0; i < ic.rings.Length; i++)
                {
                    float k = Mathf.Repeat(t / period + i / (float)ic.rings.Length, 1f);
                    ic.rings[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.9f, k);
                    var rc = UiTheme.Red;
                    rc.a = (1f - k) * 0.85f;
                    ic.rings[i].color = rc;
                }

                ic.timer.text = secs + "s";
                ic.timer.color = urgent ? UiTheme.Red : UiTheme.GoldText;
            }

            if (callButton == null) return;
            if (callButton.activeSelf != counting) callButton.SetActive(counting);
            if (counting) callLabel.text = wm.CurrentWave == 0 ? $"START WAVE 1   +{wm.CallBonus} G" : $"SKIP TO WAVE {wm.CurrentWave + 1}   +{wm.CallBonus} G";
        }
    }
}
