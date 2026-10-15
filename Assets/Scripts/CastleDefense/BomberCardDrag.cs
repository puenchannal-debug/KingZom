using UnityEngine;
using UnityEngine.EventSystems;

namespace CastleDefense
{
    /// ติดกับการ์ด Bomber / Soldier II: คลิก = ซื้อ (ปุ่มปกติ) / กดค้างแล้วลาก = ส่งออกไป (BomberDeploy)
    public class BomberCardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public UnitKind kind = UnitKind.Bomber;

        /// เฟรมล่าสุดที่การลากจบ (กันไม่ให้ปล่อยเมาส์แล้วนับเป็นคลิกซื้อ)
        public static int LastDragEndFrame = -1;

        public void OnBeginDrag(PointerEventData e)
        {
            if (BomberDeploy.Instance != null) BomberDeploy.Instance.Begin(kind);
        }

        public void OnDrag(PointerEventData e) { } // ต้องมีถึงจะได้ OnBeginDrag / OnEndDrag

        public void OnEndDrag(PointerEventData e)
        {
            LastDragEndFrame = Time.frameCount;
            bool overUI = e.pointerCurrentRaycast.gameObject != null;
            if (BomberDeploy.Instance != null) BomberDeploy.Instance.End(overUI);
        }

        /// ใช้ตอนคลิก: true = คลิกนี้มาจากการลาก ไม่ต้องซื้อ
        public static bool ClickWasDrag => BomberDeploy.IsDragging || LastDragEndFrame == Time.frameCount;
    }
}
