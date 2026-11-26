using UnityEditor;
using UnityEditor.SceneManagement;

namespace CastleDefense.EditorTools
{
    /// เปิดซีนเกมให้อัตโนมัติ เมื่อเปิดโปรเจคครั้งแรกแล้ว Unity ขึ้นซีนเปล่า (Untitled)
    /// (ซีนที่เปิดล่าสุดถูกเก็บในโฟลเดอร์ Library ซึ่งไม่ได้ขึ้น Git คนที่ clone ไปจึงเจอซีนว่าง)
    [InitializeOnLoad]
    static class AutoOpenMainScene
    {
        const string MainScene = "Assets/Scenes/Level5.unity"; // ทุกด่านเล่นบนแมพใหม่
        const string SessionKey = "CastleDefense_AutoOpenedScene";

        static AutoOpenMainScene()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(SessionKey, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                SessionState.SetBool(SessionKey, true);

                var active = EditorSceneManager.GetActiveScene();
                bool untitled = string.IsNullOrEmpty(active.path);
                if (untitled && !active.isDirty && AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScene) != null)
                    EditorSceneManager.OpenScene(MainScene);
            };
        }
    }
}
