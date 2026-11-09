using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleDefense.EditorTools
{
    /// ตั้งค่าโมเดลที่มีริกจาก Blender (Assets/NewModels/Rigged) ให้เป็น Humanoid + ท่า Idle/Walk/Attack/Die
    /// แล้วใส่ลง prefab ตัวละครเดิม (สคริปต์/ค่าเดิมอยู่ครบ)
    /// เมนู: Tools > Castle Defense > Setup Rigged Units
    public class RiggedModelImport : AssetPostprocessor
    {
        static bool IsRigged(string p) => p.Replace('\\', '/').Contains("/NewModels/Rigged/");

        void OnPreprocessModel()
        {
            if (!IsRigged(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.optimizeGameObjects = false; // ต้องเห็นกระดูก Weapon_L/R
        }

        void OnPreprocessAnimation()
        {
            if (!IsRigged(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            // ใช้ mask เดิม (ที่ RigSetup สร้างไว้) -> เก็บคีย์ของกระดูกที่ไม่ใช่ Humanoid เช่น Weapon_L/R
            var mask = RigSetup.MaskFromExisting(mi.clipAnimations);
            foreach (var c in clips)
            {
                string n = c.takeName;
                bool loop = n.EndsWith("Idle") || n.EndsWith("Walk");
                c.name = n.Contains("|") ? n.Substring(n.LastIndexOf('|') + 1) : n;
                c.loopTime = loop;
                c.loopPose = false;
                c.lockRootRotation = true; c.keepOriginalOrientation = true;
                c.lockRootHeightY = true; c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
                if (mask != null) c.ConfigureClipFromMask(mask);
                c.maskType = ClipAnimationMaskType.CreateFromThisModel;
            }
            mi.clipAnimations = clips;
        }
    }

    public static class RigSetup
    {
        const string Rigged = "Assets/NewModels/Rigged";
        const string AnimDir = "Assets/NewModels/Animation";
        const string MatDir = "Assets/NewModels/Materials";
        const string PrefabDir = "Assets/Prefabs";
        static readonly string[] Clips = { "Idle", "Walk", "Attack", "Die" };

        [MenuItem("Tools/Castle Defense/Setup Rigged Units")]
        public static void Run()
        {
            AssetDatabase.Refresh();
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { Rigged }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            }
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { Rigged }))
                EnsureFullMask(AssetDatabase.GUIDToAssetPath(g));
            NewModelSwap.MakeMaterialsDoubleSided();
            var blue = EnsureColorMaterial("_Blue", new Color(0.1249f, 0.1144f, 0.8f));

            if (!AssetDatabase.IsValidFolder(AnimDir)) AssetDatabase.CreateFolder("Assets/NewModels", "Animation");
            var baseCtrl = BuildController("Soldier");
            if (baseCtrl == null) return;

            var report = new List<string>();
            report.Add(Swap("Soldier.prefab", "Soldier", baseCtrl));
            report.Add(Swap("SSoldier.prefab", "SSoldier", baseCtrl));
            report.Add(Swap("Bomber.prefab", "Bomber", baseCtrl));
            report.Add(Swap("Archer.prefab", "Archer", baseCtrl));
            report.Add(Swap("King.prefab", "King", baseCtrl, copyFrom: "Soldier.prefab"));
            report.Add(Swap("Zombie.prefab", "Zombie", baseCtrl));
            report.Add(Swap("BomberZombie.prefab", "Zombie", baseCtrl, bodyMat: Load($"{MatDir}/Material.007.mat")));
            report.Add(Swap("WarpZombie.prefab", "Zombie", baseCtrl, copyFrom: "Zombie.prefab", bodyMat: blue));
            report.Add(Swap("BossZombie.prefab", "Boss", baseCtrl));
            AssetDatabase.SaveAssets();
            Debug.Log("[Rig] " + string.Join(" | ", report));
        }

        static Material Load(string p) => AssetDatabase.LoadAssetAtPath<Material>(p);

        /// สร้าง AvatarMask จาก mask ที่เก็บไว้ใน clip เดิม (ถ้ามี)
        public static AvatarMask MaskFromExisting(ModelImporterClipAnimation[] existing)
        {
            if (existing == null) return null;
            foreach (var e in existing)
            {
                var m = new AvatarMask();
                e.ConfigureMaskFromClip(ref m);
                if (m.transformCount > 0) return m;
            }
            return null;
        }

        /// ครั้งแรก: สร้าง mask ที่เปิดทุกกระดูก (รวม Weapon) จากโมเดลจริง แล้ว import ใหม่
        static bool EnsureFullMask(string fbxPath)
        {
            var mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (mi == null || model == null) return false;
            var mask = new AvatarMask();
            mask.AddTransformPath(model.transform, true);
            var clips = mi.clipAnimations;
            if (clips == null || clips.Length == 0) return false;
            foreach (var c in clips) { c.ConfigureClipFromMask(mask); c.maskType = ClipAnimationMaskType.CreateFromThisModel; }
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
            return true;
        }

        static Material EnsureColorMaterial(string name, Color c)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = Load(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", c); m.color = c;
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static AnimationClip Clip(string ch, string clip)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"{Rigged}/{ch}.fbx"))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__") && (c.name == clip || c.name.EndsWith("|" + clip)))
                    return c;
            Debug.LogError($"[Rig] ไม่เจอท่า {clip} ใน {ch}.fbx");
            return null;
        }

        /// Controller หลัก: Idle <-> Walk (Speed), Attack (trigger), Die (trigger)
        static AnimatorController BuildController(string ch)
        {
            string path = $"{AnimDir}/KZ_Unit.controller";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            var sm = ctrl.layers[0].stateMachine;
            var idle = sm.AddState("Idle"); idle.motion = Clip(ch, "Idle");
            var walk = sm.AddState("Walk"); walk.motion = Clip(ch, "Walk");
            var atk = sm.AddState("Attack"); atk.motion = Clip(ch, "Attack");
            var die = sm.AddState("Die"); die.motion = Clip(ch, "Die");
            sm.defaultState = idle;

            var t = idle.AddTransition(walk); t.hasExitTime = false; t.duration = 0.12f; t.AddCondition(AnimatorConditionMode.Greater, 0.01f, "Speed");
            t = walk.AddTransition(idle); t.hasExitTime = false; t.duration = 0.15f; t.AddCondition(AnimatorConditionMode.Less, 0.01f, "Speed");
            t = sm.AddAnyStateTransition(atk); t.hasExitTime = false; t.duration = 0.05f; t.canTransitionToSelf = true; t.AddCondition(AnimatorConditionMode.If, 0, "Attack");
            t = atk.AddTransition(idle); t.hasExitTime = true; t.exitTime = 0.92f; t.duration = 0.1f;
            t = sm.AddAnyStateTransition(die); t.hasExitTime = false; t.duration = 0.08f; t.canTransitionToSelf = false; t.AddCondition(AnimatorConditionMode.If, 0, "Die");
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static RuntimeAnimatorController OverrideFor(string ch, AnimatorController baseCtrl)
        {
            if (ch == "Soldier") return baseCtrl;
            string path = $"{AnimDir}/KZ_{ch}.overrideController";
            var ov = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (ov == null) { ov = new AnimatorOverrideController(baseCtrl); AssetDatabase.CreateAsset(ov, path); }
            ov.runtimeAnimatorController = baseCtrl;
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            foreach (var name in Clips)
            {
                var src = Clip("Soldier", name);
                if (src != null) pairs.Add(new KeyValuePair<AnimationClip, AnimationClip>(src, Clip(ch, name)));
            }
            ov.ApplyOverrides(pairs);
            EditorUtility.SetDirty(ov);
            return ov;
        }

        static string Swap(string prefabFile, string ch, AnimatorController baseCtrl, string copyFrom = null, Material bodyMat = null)
        {
            string prefabPath = $"{PrefabDir}/{prefabFile}";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                if (copyFrom == null || !AssetDatabase.CopyAsset($"{PrefabDir}/{copyFrom}", prefabPath)) return $"{prefabFile}: ไม่มี prefab";
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Rigged}/{ch}.fbx");
            if (model == null) return $"{prefabFile}: ไม่เจอ {ch}.fbx";

            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            var old = root.transform.Find("Model");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var vis = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            vis.name = "Model";
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = Quaternion.identity;
            vis.transform.SetAsFirstSibling();

            var anim = vis.GetComponent<Animator>();
            if (anim == null) anim = vis.AddComponent<Animator>();
            anim.runtimeAnimatorController = OverrideFor(ch, baseCtrl);
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            if (bodyMat != null)
                foreach (var r in vis.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var mats = r.sharedMaterials;
                    int slot = 0;
                    for (int i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].name == "Material.006") slot = i;
                    if (mats.Length > 0) { mats[slot] = bodyMat; r.sharedMaterials = mats; }
                }

            if (root.GetComponent<UnitAnimator>() == null) root.AddComponent<UnitAnimator>();
            var avatar = anim.avatar;
            bool human = avatar != null && avatar.isHuman, valid = avatar != null && avatar.isValid;
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            return $"{prefabFile}: ok (human={human}, valid={valid})";
        }
    }
}
