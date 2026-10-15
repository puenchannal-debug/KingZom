using UnityEngine;

namespace CastleDefense
{
    /// แปลงตำแหน่งจอ (pixel) เป็นตำแหน่งใน Canvas
    static class CanvasMath
    {
        public static float Scale(Canvas c) => c != null && c.rootCanvas.scaleFactor > 0f ? c.rootCanvas.scaleFactor : 1f;
    }

    /// วาง UI ให้อยู่ในลานในกำแพง (บล็อกด้านในระหว่างทางเดิน 0 = ซ้าย, 1 = ขวา) ตามมุมกล้องจริง
    /// UI ออกแบบไว้ขนาด designSize แล้วย่อ/ขยายให้พอดีลาน
    public class BlockFitter : MonoBehaviour
    {
        public int blockIndex;
        public Vector2 designSize = new Vector2(400f, 400f);
        [Tooltip("ใช้พื้นที่ลานกี่ % (เผื่อขอบกำแพง)")]
        [Range(0.3f, 1f)] public float fill = 0.85f;
        public float minScale = 0.35f;
        public float maxScale = 1.3f;

        RectTransform rt;
        Canvas canvas;
        readonly Vector3[] tmp = new Vector3[4];

        void Awake()
        {
            rt = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            var ap = ArcherPlacer.Instance;
            if (cam == null || ap == null || canvas == null) return;
            if (!ap.TryGetBlockCorners(blockIndex, out var corners)) return;

            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 sp = cam.WorldToScreenPoint(corners[i]);
                if (sp.z <= 0f) return; // อยู่หลังกล้อง
                tmp[i] = sp;
                min = Vector2.Min(min, sp);
                max = Vector2.Max(max, sp);
            }
            float sf = CanvasMath.Scale(canvas);
            Vector2 size = (max - min) / sf;
            Vector2 center = (min + max) * 0.5f / sf;
            float s = Mathf.Min(size.x / designSize.x, size.y / designSize.y) * fill;

            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = designSize;
            rt.anchoredPosition = center;
            rt.localScale = Vector3.one * Mathf.Clamp(s, minScale, maxScale);
        }
    }
}
