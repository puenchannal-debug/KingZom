using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CastleDefense.EditorTools
{
    /// Tools > Castle Defense > Apply Warm/Cool Lighting
    /// โทนแสงตามทฤษฎีสี (warm light / cool shadow — สีคู่ตรงข้ามเหลือง <-> น้ำเงินม่วง)
    /// - แสงแดด (Directional Light): เหลืองสว่างอ่อนๆ
    /// - แสงรอบข้าง (Ambient, เข้าไปในเงา): น้ำเงินม่วงเข้ม
    /// - Global Volume: Split Toning เงา = น้ำเงินม่วง / ส่วนสว่าง = เหลืองอ่อน
    /// ปรับค่าเองได้ที่ Directional Light, Window > Rendering > Lighting > Environment และ Global Volume > Split Toning
    [InitializeOnLoad]
    public static class LightingLook
    {
        const string Marker = "Assets/NewModels/.lighting_done";

        public static readonly Color SunColor = new Color(1f, 0.95f, 0.78f);        // #FFF2C7 เหลืองสว่าง ไม่จัด
        public static readonly Color SkyAmbient = new Color(0.52f, 0.5f, 0.78f);    // ฟ้าม่วงอ่อน (ด้านบน)
        public static readonly Color EquatorAmbient = new Color(0.36f, 0.32f, 0.58f);
        public static readonly Color GroundAmbient = new Color(0.2f, 0.16f, 0.36f); // น้ำเงินม่วงเข้ม (ด้านล่าง/ในเงา)
        public static readonly Color ShadowTone = new Color(0.33f, 0.24f, 0.7f);    // Split Toning: เงา
        public static readonly Color HighlightTone = new Color(1f, 0.88f, 0.55f);   // Split Toning: ส่วนสว่าง

        static LightingLook() { EditorApplication.delayCall += AutoRun; }

        static void AutoRun()
        {
            if (File.Exists(Marker)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += AutoRun; return; }
            if (Object.FindAnyObjectByType<GameUI>() == null) return; // ไม่ใช่ซีนเกม
            if (EditorSceneManager.GetActiveScene().isDirty)
            {
                Debug.LogWarning("[Lighting] ซีนมีงานที่ยังไม่ save -> save ก่อน แล้วกด Tools > Castle Defense > Apply Warm/Cool Lighting");
                return;
            }
            Apply();
        }

        [MenuItem("Tools/Castle Defense/Apply Warm/Cool Lighting")]
        public static void Apply()
        {
            // แสงแดด
            foreach (var l in Object.FindObjectsByType<Light>())
            {
                if (l.type != LightType.Directional) continue;
                Undo.RecordObject(l, "Warm sun");
                l.color = SunColor;
                EditorUtility.SetDirty(l);
            }

            // แสงรอบข้าง (สีในเงา)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = SkyAmbient;
            RenderSettings.ambientEquatorColor = EquatorAmbient;
            RenderSettings.ambientGroundColor = GroundAmbient;

            // Split Toning ใน Global Volume
            foreach (var v in Object.FindObjectsByType<Volume>())
            {
                if (!v.isGlobal || v.sharedProfile == null) continue;
                var p = v.sharedProfile;
                if (!p.TryGet(out SplitToning st)) st = p.Add<SplitToning>(true);
                st.active = true;
                st.shadows.overrideState = true;
                st.shadows.value = ShadowTone;
                st.highlights.overrideState = true;
                st.highlights.value = HighlightTone;
                st.balance.overrideState = true;
                st.balance.value = -15f; // ให้น้ำหนักเงามากกว่านิดหน่อย
                EditorUtility.SetDirty(p);
            }

            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Marker, System.DateTime.Now.ToString("s"));
            Debug.Log("[Lighting] ใส่โทนแสง: แดดเหลืองสว่าง / เงาน้ำเงินม่วง (Ambient Trilight + Split Toning)");
        }
    }
}
