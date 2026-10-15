using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CastleDefense
{
    /// ขอบสีขาวรอบปุ่ม UI ตอนเอาเมาส์ชี้ (การ์ดซื้อ, ปุ่มร้านค้า, ปุ่ม SEND, ปุ่มในแผงต่างๆ)
    public class UiHoverOutline : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool IsHovered { get; private set; }
        Outline outline;

        public static UiHoverOutline AddTo(GameObject go)
        {
            var h = go.GetComponent<UiHoverOutline>();
            return h != null ? h : go.AddComponent<UiHoverOutline>();
        }

        void Awake()
        {
            outline = gameObject.AddComponent<Outline>();
            outline.effectColor = Color.white;
            outline.effectDistance = new Vector2(3f, -3f);
            outline.enabled = false;
        }

        public void OnPointerEnter(PointerEventData e) { IsHovered = true; outline.enabled = true; }
        public void OnPointerExit(PointerEventData e) { IsHovered = false; outline.enabled = false; }

        void OnDisable()
        {
            IsHovered = false;
            if (outline != null) outline.enabled = false;
        }
    }
}
