using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// ให้เห็น HUD ใหม่ (HudBar) ในหน้า Game ตอนยังไม่กด Play
    /// - สร้าง Canvas ตัวอย่างแบบซ่อน + ไม่บันทึกลงซีน (HideAndDontSave) -> ไม่ทำให้ซีนเปลี่ยน
    /// - ซ่อน UI เก่าใน Canvas "UI" ด้วย CanvasRenderer.cull (ไม่ถูกบันทึกเช่นกัน)
    /// - กด Play: ลบตัวอย่างทิ้ง แล้ว HudBar ตัวจริงสร้างใหม่ตอนเล่น
    /// รีเฟรชเองได้ที่เมนู Tools > Castle Defense > Refresh HUD Preview
    [InitializeOnLoad]
    static class HudPreview
    {
        const string PreviewName = "HudPreview (edit mode only)";

        static HudPreview()
        {
            EditorApplication.delayCall += Refresh;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) Clear();
                else if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Refresh;
            };
            EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += Refresh;
            EditorSceneManager.sceneClosing += (scene, removing) => Clear();
        }

        [MenuItem("Tools/Castle Defense/Refresh HUD Preview")]
        static void Refresh()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Clear();
            var ui = Object.FindAnyObjectByType<GameUI>();
            if (ui == null) return;

            var canvas = HudBar.CreateCanvas(PreviewName);
            var hud = canvas.gameObject.AddComponent<HudBar>();
            hud.BuildPreview();
            foreach (var t in canvas.GetComponentsInChildren<Transform>(true))
                t.gameObject.hideFlags = HideFlags.HideAndDontSave;

            SetCull(ui, true);
        }

        [MenuItem("Tools/Castle Defense/Clear HUD Preview")]
        static void Clear()
        {
            foreach (var c in Resources.FindObjectsOfTypeAll<Canvas>())
                if (c != null && c.name == PreviewName && !EditorUtility.IsPersistent(c)) Object.DestroyImmediate(c.gameObject);
            var ui = Object.FindAnyObjectByType<GameUI>();
            if (ui != null) SetCull(ui, false);
        }

        static void SetCull(GameUI ui, bool cull)
        {
            foreach (var g in ui.GetComponentsInChildren<Graphic>(true))
                if (g != null && g.canvasRenderer != null) g.canvasRenderer.cull = cull;
        }
    }
}
