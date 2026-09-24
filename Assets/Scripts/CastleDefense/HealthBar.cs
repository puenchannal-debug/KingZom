using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// หลอดเลือดลอยเหนือหัว (world-space canvas) หันหากล้องตลอด
    /// สร้างอัตโนมัติจาก Health (ติ๊ก showHealthBar)
    public class HealthBar : MonoBehaviour
    {
        Health health;
        Transform target;
        Vector3 localOffset;
        RectTransform fill;
        Image fillImage;
        Camera cam;
        bool isStatic;
        Vector3 staticPos;

        static readonly Color Full = new Color(0.2f, 0.85f, 0.2f);
        static readonly Color Low = new Color(0.9f, 0.15f, 0.1f);

        public static HealthBar Create(Health h)
        {
            var go = new GameObject("HealthBar", typeof(RectTransform));
            var bar = go.AddComponent<HealthBar>();
            bar.Setup(h);
            return bar;
        }

        void Setup(Health h)
        {
            health = h;
            target = h.transform;

            // ความสูง = จุดบนสุดของโมเดล
            float top = target.position.y + 2f;
            var rs = target.GetComponentsInChildren<Renderer>();
            Vector3 center = target.position;
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                top = b.max.y;
                center = b.center;
            }
            // เก็บ offset แบบ world แล้วแปลงเป็น local ของ target (ประตู pivot เพี้ยน)
            localOffset = target.InverseTransformVector(new Vector3(center.x, top + h.healthBarOffset, center.z) - target.position);

            // ประตูอยู่กับที่ (แต่ขยับขึ้นลงตอนเปิด/ปิด) -> ไม่ผูกกับ transform ของประตู
            isStatic = h.GetComponent<Door>() != null;
            staticPos = new Vector3(center.x, top + h.healthBarOffset, center.z);
            if (!isStatic) transform.SetParent(target, true); // ถ้า target ถูกปิด (ทหารในปราสาท) หลอดก็ถูกปิดด้วย

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(100f, 100f * h.healthBarHeight / h.healthBarWidth);
            SetWorldScale(h.healthBarWidth / 100f);

            var bg = NewImage("BG", rt, new Color(0f, 0f, 0f, 0.7f));
            Stretch(bg.rectTransform, 0f);
            fillImage = NewImage("Fill", rt, Full);
            fill = fillImage.rectTransform;
            Stretch(fill, 4f);

            health.OnChanged += Refresh;
            health.OnDied += Refresh;
            Refresh(health);
        }

        void SetWorldScale(float s)
        {
            Vector3 p = transform.parent ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(s / Mathf.Max(0.0001f, p.x), s / Mathf.Max(0.0001f, p.y), s / Mathf.Max(0.0001f, p.z));
        }

        void OnDestroy()
        {
            if (health == null) return;
            health.OnChanged -= Refresh;
            health.OnDied -= Refresh;
        }

        void Refresh(Health h)
        {
            float p = Mathf.Clamp01(h.Percent);
            fill.anchorMax = new Vector2(p, 1f);
            fillImage.color = Color.Lerp(Low, Full, p);
            fillImage.enabled = p > 0f;
        }

        void LateUpdate()
        {
            if (target == null) { Destroy(gameObject); return; }
            transform.position = isStatic ? staticPos : target.position + target.TransformVector(localOffset);
            if (cam == null) cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
        }

        static Image NewImage(string name, RectTransform parent, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        static void Stretch(RectTransform r, float pad)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0f, 0.5f);
            r.offsetMin = new Vector2(pad, pad); r.offsetMax = new Vector2(-pad, -pad);
        }
    }
}
