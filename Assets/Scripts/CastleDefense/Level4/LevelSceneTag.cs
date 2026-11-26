using UnityEngine;

namespace CastleDefense
{
    /// ติดไว้ในซีนของด่านที่ใช้แมพแยก (ด่าน 4 = ซีน Level4)
    /// - เปิดซีนนี้ตรงๆ (หรือกลับมาหน้าเลือกด่าน) -> เลือกด่านของซีนนี้ไว้ให้
    /// - สร้างแผงของบ้านติดเชื้อ / ช่องสร้างตึก (Level4PanelUI)
    /// ทำงานก่อนสคริปต์อื่นทั้งหมด เพื่อให้หน้าเลือกด่าน (LoadoutScreen) เห็นด่านที่ถูกต้อง
    [DefaultExecutionOrder(-1000)]
    public class LevelSceneTag : MonoBehaviour
    {
        [Tooltip("ด่านที่ซีนนี้ใช้เล่น")]
        public GameMode mode = GameMode.Level4;

        void Awake()
        {
            string want = GameSession.SceneFor(GameSession.Mode);
            if (!GameSession.SkipLoadoutOnce && want != gameObject.scene.name) GameSession.Mode = mode;
            if (mode == GameMode.Level4 && Level4PanelUI.Instance == null) gameObject.AddComponent<Level4PanelUI>();
            // แมพใหม่: ด่าน 1 ยังไม่มีบาร์แลก (ซ่อนช่องเหลือง) / ด่าน 2 ขึ้นไปสร้างบาร์แลกได้
            if (mode == GameMode.Level5)
            {
                bool barracks = GameSession.IsNewMapMode(GameSession.Mode) && GameSession.Mode != GameMode.Level1;
                if (barracks && BarracksController.Instance == null) gameObject.AddComponent<BarracksController>();
                if (!barracks)
                    foreach (var s in FindObjectsByType<BarrackSpot>())
                    {
                        foreach (var r in s.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                        var p = s.GetComponent<Pickable>(); if (p != null) p.enabled = false;
                    }
            }
        }
    }
}
