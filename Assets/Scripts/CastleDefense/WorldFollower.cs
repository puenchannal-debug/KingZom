using UnityEngine;

namespace CastleDefense
{
    /// ให้ UI ลอยตามตำแหน่งในฉาก (ปุ่มกระดิ่ง / ปุ่ม SEND / แผงประตู / ป้ายเตือน)
    /// clampToScreen: ถ้าตำแหน่งในฉากอยู่ชิดขอบหรือนอกจอ จะดัน UI กลับเข้ามาให้เห็นครบทั้งชิ้น
    public class WorldFollower : MonoBehaviour
    {
        public Transform target;
        public Vector3 worldPoint;
        public Vector3 worldOffset;
        [Tooltip("เลื่อนบนจอ (หน่วย Canvas)")]
        public Vector2 screenOffset;
        [Tooltip("จุดยึดของ UI (0.5,0.5 = กึ่งกลางอยู่ที่ตำแหน่งในฉาก)")]
        public Vector2 pivot = new Vector2(0.5f, 0.5f);
        [Tooltip("ขนาด UI")]
        public float scale = 1f;
        [Tooltip("ห้ามหลุดขอบจอ")]
        public bool clampToScreen = true;
        [Tooltip("ระยะห่างจากขอบจอ (หน่วย Canvas)")]
        public float screenMargin = 10f;

        RectTransform rt;
        Canvas canvas;

        void Awake()
        {
            rt = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || canvas == null) return;
            Vector3 world = (target != null ? target.position : worldPoint) + worldOffset;
            Vector3 sp = cam.WorldToScreenPoint(world);
            float sf = CanvasMath.Scale(canvas);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.zero; rt.pivot = pivot;
            rt.localScale = sp.z > 0f ? Vector3.one * scale : Vector3.zero; // อยู่หลังกล้อง -> ซ่อน

            Vector2 pos = (Vector2)sp / sf + screenOffset;
            if (clampToScreen)
            {
                var root = (RectTransform)canvas.rootCanvas.transform;
                Vector2 view = root.rect.size;
                Vector2 size = rt.rect.size * scale;
                float minX = screenMargin + size.x * pivot.x, maxX = view.x - screenMargin - size.x * (1f - pivot.x);
                float minY = screenMargin + size.y * pivot.y, maxY = view.y - screenMargin - size.y * (1f - pivot.y);
                pos.x = minX <= maxX ? Mathf.Clamp(pos.x, minX, maxX) : view.x * 0.5f;
                pos.y = minY <= maxY ? Mathf.Clamp(pos.y, minY, maxY) : view.y * 0.5f;
            }
            rt.anchoredPosition = pos;
        }
    }
}
