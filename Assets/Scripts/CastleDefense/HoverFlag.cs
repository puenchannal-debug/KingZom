using UnityEngine;
using UnityEngine.EventSystems;

namespace CastleDefense
{
    /// บอกว่าเมาส์ชี้อยู่บน UI ชิ้นนี้ไหม (ใช้โชว์ "SELL" ตอนชี้ไอคอนทหาร)
    public class HoverFlag : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool IsHovered { get; private set; }
        public void OnPointerEnter(PointerEventData e) => IsHovered = true;
        public void OnPointerExit(PointerEventData e) => IsHovered = false;
        void OnDisable() => IsHovered = false;
    }
}
