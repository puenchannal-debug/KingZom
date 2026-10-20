using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// ระหว่างนับถอยหลังก่อน wave:
    /// - ไอคอน "!" กะพริบเด้งที่หน้าทางเข้าที่ซอมบี้ wave ถัดไปจะออกมา (ไม่หลุดขอบจอ)
    /// - ปุ่ม SKIP WAVE: ขึ้นทันทีที่ปล่อยซอมบี้ของ wave ครบ (ไม่ต้องรอตายหมด) กดแล้ว wave ถัดไปมาเลย
    ///   ได้เงินโบนัสตามเวลาที่เหลือ (เช่น เหลือ 20 วิ = +40G) ถ้ารอจนหมดเวลา wave ก็มาเอง แต่ไม่ได้เงิน
    public class WaveWarning : MonoBehaviour
    {
        public float heightAboveGate = 3f;
        [Tooltip("ป้ายเตือนอยู่ถัดจากจุดเกิดเข้ามาในทางเดินกี่หน่วย (จุดเกิดมักอยู่นอกจอ)")]
        public float inwardDistance = 12f;

        static readonly Color WarnRed = new Color(0.9f, 0.15f, 0.1f);
        static readonly Color WarnYellow = new Color(1f, 0.85f, 0.15f);

        class Icon { public PathNode gate; public RectTransform root; public RectTransform visual; }
        readonly List<Icon> icons = new List<Icon>();
        GameObject callButton;
        Text callLabel;

        void Start()
        {
            var wm = WaveManager.Instance;
            if (wm != null && wm.spawnPoints != null)
                foreach (var g in wm.spawnPoints)
                    if (g != null) icons.Add(BuildIcon(g));
            if (HudBar.Instance == null) BuildCallButton(); // มีปุ่มใต้ WAVE ใน HudBar แล้ว
        }

        Icon BuildIcon(PathNode gate)
        {
            var root = UiKit.NewRect(transform, "WaveWarning_" + gate.name);
            root.sizeDelta = new Vector2(90f, 90f);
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

            var visual = UiKit.NewRect(root, "Visual");
            UiKit.Stretch(visual);
            // สี่เหลี่ยมหมุน 45 องศา = ป้ายเตือน
            var diamond = UiKit.NewImage(visual, "Diamond", WarnRed);
            UiKit.Place(diamond.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(62f, 62f));
            diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var outline = diamond.gameObject.AddComponent<Outline>();
            outline.effectColor = WarnYellow;
            outline.effectDistance = new Vector2(4f, -4f);
            var mark = UiKit.NewText(visual, "Mark", "!", 64, TextAnchor.MiddleCenter, Color.white);
            UiKit.Stretch(mark.rectTransform);
            mark.fontStyle = FontStyle.Bold;
            mark.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);

            root.gameObject.SetActive(false);
            return new Icon { gate = gate, root = root, visual = visual };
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

        void Update()
        {
            var wm = WaveManager.Instance;
            bool counting = wm != null && wm.IsCountingDown && (Castle.Instance == null || !Castle.Instance.IsEnded);

            // เด้งตกใจ: ขยาย-หด + ส่ายเล็กน้อย (ใช้เวลาจริง ไม่ขึ้นกับ x2)
            float t = Time.unscaledTime;
            float pulse = 1f + 0.18f * Mathf.Abs(Mathf.Sin(t * 6f));
            float shake = Mathf.Sin(t * 30f) * 6f;
            foreach (var ic in icons)
            {
                bool show = counting && wm.UpcomingGates.Contains(ic.gate);
                if (ic.root.gameObject.activeSelf != show) ic.root.gameObject.SetActive(show);
                if (!show) continue;
                ic.visual.localScale = Vector3.one * pulse;
                ic.visual.localRotation = Quaternion.Euler(0f, 0f, shake);
            }

            if (callButton == null) return;
            if (callButton.activeSelf != counting) callButton.SetActive(counting);
            if (counting) callLabel.text = wm.CurrentWave == 0 ? $"START WAVE 1   +{wm.CallBonus} G" : $"SKIP TO WAVE {wm.CurrentWave + 1}   +{wm.CallBonus} G";
        }
    }
}
