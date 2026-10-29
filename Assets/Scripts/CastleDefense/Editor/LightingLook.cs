using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CastleDefense.EditorTools
{
    /// Tools > Castle Defense > Apply Warm/Cool Lighting
    /// โทนแสงตามทฤษฎีสี (warm light / cool shadow) แบบสว่าง:
    /// - แสงแดด (Directional Light): ขาวอมเหลืองนิดๆ สว่าง / ส่องจากกึ่งกลางล่างของจอเข้าหาปราสาท
    ///   (หันทิศเดียวกับกล้อง -> เงาซ้าย/ขวาเท่ากัน ทอดขึ้นไปทางบนจอ)
    /// - เงานุ่ม (Soft Shadows คุณภาพสูง + shadow map ความละเอียดต่ำลง = ขอบเงาเบลอขึ้น) และเงาไม่ดำสนิท
    /// - แสงรอบข้าง (Ambient): สว่าง อมน้ำเงินม่วงอ่อนๆ ในเงา
    /// - Global Volume: Split Toning เบาๆ (เงาน้ำเงินม่วง / ส่วนสว่างเหลืองอ่อน)
    /// ปรับค่าได้ที่ค่าคงที่ด้านล่าง แล้วกดเมนูอีกครั้ง
    [InitializeOnLoad]
    public static class LightingLook
    {
        const string Marker = "Assets/NewModels/.lighting_v4_done";

        public static readonly Color SunColor = new Color(1f, 0.98f, 0.93f);         // #FFFAED ขาวอมเหลืองนิดๆ
        public const float SunIntensity = 2.4f;
        public const float SunPitch = 58f;                                             // มุมก้ม (90 = ตรงลงมา)
        public const float ShadowStrength = 0.65f;                                     // เงาไม่ดำสนิท
        public static readonly Color SkyAmbient = new Color(0.95f, 0.95f, 1f);         // สว่าง อมม่วงอ่อน
        public static readonly Color EquatorAmbient = new Color(0.8f, 0.78f, 0.92f);
        public static readonly Color GroundAmbient = new Color(0.58f, 0.55f, 0.75f);   // ในเงา: น้ำเงินม่วง
        public static readonly Color ShadowTone = new Color(0.45f, 0.4f, 0.78f);       // Split Toning: เงา
        public static readonly Color HighlightTone = new Color(1f, 0.96f, 0.84f);      // Split Toning: ส่วนสว่าง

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
            // แสงแดด: หันทิศเดียวกับกล้อง (มุมมองจากบน) -> แสงส่องจากกึ่งกลางล่างจอขึ้นไป ซ้าย/ขวาเท่ากัน
            // ทิศ "ขึ้นจอ" ในโลก = แสงวิ่งจากประตูกลาง (ล่างจอ) ขึ้นไปหาปราสาท (บนจอ) -> ซ้าย/ขวาสมมาตร
            var cam = Camera.main;
            Vector3 up = cam != null ? cam.transform.up : Vector3.back;
            up.y = 0f;
            float yaw = up.sqrMagnitude > 0.0001f ? Mathf.Atan2(up.x, up.z) * Mathf.Rad2Deg : 180f;
            yaw = Mathf.Round(yaw / 90f) * 90f; // ล็อกให้ตรงแกนพอดี (ไม่เอียงซ้าย/ขวา)
            foreach (var l in Object.FindObjectsByType<Light>())
            {
                if (l.type != LightType.Directional) continue;
                Undo.RecordObject(l, "Sun");
                Undo.RecordObject(l.transform, "Sun direction");
                l.useColorTemperature = false; // เดิมตั้ง 5000K ทำให้แสงเหลืองจัด
                l.color = SunColor;
                l.intensity = SunIntensity;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = ShadowStrength;
                l.transform.rotation = Quaternion.Euler(SunPitch, yaw, 0f);
                var data = l.GetComponent<UniversalAdditionalLightData>();
                if (data != null)
                {
                    var dso = new SerializedObject(data);
                    var sq = dso.FindProperty("m_SoftShadowQuality");
                    if (sq != null) { sq.intValue = 3; dso.ApplyModifiedProperties(); } // 3 = High
                }
                EditorUtility.SetDirty(l);
            }

            // ขอบเงาเบลอขึ้น: soft shadow คุณภาพสูง + shadow map 1024 (ยิ่งต่ำยิ่งนุ่ม) / ระยะเงาครอบทั้งแมพ
            foreach (var asset in new[] { GraphicsSettings.defaultRenderPipeline, QualitySettings.renderPipeline })
            {
                if (!(asset is UniversalRenderPipelineAsset urp)) continue;
                var so = new SerializedObject(urp);
                SetFloat(so, "m_ShadowDistance", 90f);
                SetInt(so, "m_ShadowCascadeCount", 1);
                SetInt(so, "m_MainLightShadowmapResolution", 1024);
                var soft = so.FindProperty("m_SoftShadowsSupported");
                if (soft != null) soft.boolValue = true;
                var q = so.FindProperty("m_SoftShadowQuality");
                if (q != null) q.intValue = 3; // High
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(urp);
            }

            // แสงรอบข้าง (สีในเงา)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = SkyAmbient;
            RenderSettings.ambientEquatorColor = EquatorAmbient;
            RenderSettings.ambientGroundColor = GroundAmbient;
            RenderSettings.ambientIntensity = 1.15f;

            // Split Toning ใน Global Volume (เบาๆ ไม่ให้ภาพมืด)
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
                st.balance.value = 0f;
                EditorUtility.SetDirty(p);
            }

            if (cam == null) Debug.LogWarning("[Lighting] ไม่เจอ Main Camera -> ใช้ทิศแสง 180 องศา");
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Marker, System.DateTime.Now.ToString("s"));
            Debug.Log("[Lighting] ใส่โทนแสงใหม่: แดดขาวอมเหลือง สว่าง / เงานุ่ม อมน้ำเงินม่วง / แสงส่องจากกึ่งกลาง");
        }

        static void SetFloat(SerializedObject so, string name, float v) { var p = so.FindProperty(name); if (p != null) p.floatValue = v; }
        static void SetInt(SerializedObject so, string name, int v) { var p = so.FindProperty(name); if (p != null) p.intValue = v; }
    }
}
