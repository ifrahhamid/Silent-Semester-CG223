// Silent Semester - Player animation pack: import settings, weapon materials, Animator Controllers, prefabs.
// Put in Assets/.../Editor/. Unity 6 LTS (URP). Works alongside SilentSemesterAssetTools.cs from the player package
// (this postprocessor runs after it and overrides the settings for the animation-pack files).
//
// Menus:
//   Tools > Silent Semester > Player Animations > Reimport Animation Pack (Selected Folder)
//   Tools > Silent Semester > Player Animations > Build Weapon Materials (Selected Folder)
//   Tools > Silent Semester > Player Animations > Create Animator Controllers (Selected Folder)
//   Tools > Silent Semester > Player Animations > Create Player Prefabs (Selected Folder)
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SilentSemester.EditorTools
{
    public class SilentSemesterPlayerAnimPostprocessor : AssetPostprocessor
    {
        static readonly string[] TpClips = { "SK_Player_Idle", "SK_Player_Run", "SK_Player_Shoot", "SK_Player_Death" };
        static readonly string[] FpClips = { "FP_Idle", "FP_Run", "FP_Shoot", "FP_Death" };
        public override int GetPostprocessOrder() => 10;   // after the player package's postprocessor

        static bool IsTpModel(string n) => n == "SK_Player_Student_TP";
        static bool IsTpClip(string n) => TpClips.Contains(n);
        static bool IsFpModel(string n) => n == "SK_Player_FP_Arms";
        static bool IsFpClip(string n) => FpClips.Contains(n);

        void OnPreprocessModel()
        {
            var n = Path.GetFileNameWithoutExtension(assetPath);
            if (!(IsTpModel(n) || IsTpClip(n) || IsFpModel(n) || IsFpClip(n) || n == "SM_Weapon_Pistol")) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = true;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.skinWeights = ModelImporterSkinWeights.Standard;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.resampleCurves = true;
            mi.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            mi.animationRotationError = 0.1f;
            mi.animationPositionError = 0.1f;
            mi.animationScaleError = 0.5f;

            if (n == "SM_Weapon_Pistol")
            {
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                return;
            }
            bool fp = IsFpModel(n) || IsFpClip(n);
            bool model = IsTpModel(n) || IsFpModel(n);
            mi.animationType = fp ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.Human;
            mi.importAnimation = !model;
            // Clip files share the avatar of their model when it exists, otherwise create one (identical skeleton).
            string avatarSource = fp ? "SK_Player_FP_Arms" : "SK_Player_Student_TP";
            var src = model ? null : FindAvatar(Path.GetDirectoryName(assetPath), avatarSource);
            if (src != null) { mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; mi.sourceAvatar = src; }
            else mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            // Clip files only carry the animation: no materials. Models reuse the player's materials (M_Player_*).
            mi.materialImportMode = model ? ModelImporterMaterialImportMode.ImportViaMaterialDescription
                                          : ModelImporterMaterialImportMode.None;
        }

        static Avatar FindAvatar(string folder, string model)
        {
            var path = Path.Combine(folder, model + ".fbx").Replace('\\', '/');
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        }

        void OnPreprocessAnimation()
        {
            var n = Path.GetFileNameWithoutExtension(assetPath);
            if (!(IsTpClip(n) || IsFpClip(n))) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            bool loop = n.EndsWith("_Idle") || n.EndsWith("_Run");
            foreach (var c in clips)
            {
                c.name = n;
                c.loopTime = loop;
                c.loopPose = false;                 // first and last frames are already identical
                // In-place clips: root motion baked into the pose, keeping the authored orientation and height.
                c.lockRootRotation = true;   c.keepOriginalOrientation = true;
                c.lockRootHeightY = true;    c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
                c.maskType = ClipAnimationMaskType.CreateFromThisModel;   // keeps Weapon_R / FP_Camera / Weapon_Slide curves
            }
            mi.clipAnimations = clips;
        }

    }

    public static class SilentSemesterPlayerAnimMenu
    {
        const string Root = "Tools/Silent Semester/Player Animations/";

        static string SelectedFolder()
        {
            var o = Selection.activeObject;
            var p = o ? AssetDatabase.GetAssetPath(o) : "Assets";
            if (!AssetDatabase.IsValidFolder(p)) p = Path.GetDirectoryName(p).Replace('\\', '/');
            return p;
        }

        [MenuItem(Root + "Reimport Animation Pack (Selected Folder)")]
        static void Reimport()
        {
            var f = SelectedFolder();
            // models first so the clip files can copy their avatars
            foreach (var n in new[] { "SM_Weapon_Pistol", "SK_Player_Student_TP", "SK_Player_FP_Arms" })
            {
                var p = $"{f}/{n}.fbx";
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                // reuse project materials of the same name (M_Player_* from the player package, M_Weapon_* from
                // "Build Weapon Materials") instead of the embedded defaults
                if (AssetImporter.GetAtPath(p) is ModelImporter mi &&
                    mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere))
                    mi.SaveAndReimport();
            }
            foreach (var n in new[] { "SK_Player_Idle", "SK_Player_Run", "SK_Player_Shoot", "SK_Player_Death", "FP_Idle", "FP_Run", "FP_Shoot", "FP_Death" })
                AssetDatabase.ImportAsset($"{f}/{n}.fbx", ImportAssetOptions.ForceUpdate);
            Debug.Log("Silent Semester: animation pack reimported in " + f);
        }

        // ------------------------------------------------------------------ weapon materials
        [MenuItem(Root + "Build Weapon Materials (Selected Folder)")]
        static void BuildWeaponMaterials()
        {
            var f = SelectedFolder();
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) { Debug.LogError("URP Lit shader not found - is URP installed?"); return; }
            var matDir = f + "/Materials";
            if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(f, "Materials");
            foreach (var m in new[] { "M_Weapon_Polymer", "M_Weapon_Slide", "M_Weapon_Steel" })
            {
                var t = "T_" + m.Substring(2);
                var path = $"{matDir}/{m}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(shader) { name = m }; AssetDatabase.CreateAsset(mat, path); }
                mat.shader = shader;
                var bc = FindTex(t + "_BaseColor"); var nm = FindTex(t + "_Normal"); var ms = FindTex(t + "_MetallicSmoothness");
                if (bc) mat.SetTexture("_BaseMap", bc);
                if (nm) { mat.SetTexture("_BumpMap", nm); mat.EnableKeyword("_NORMALMAP"); }
                if (ms)
                {
                    mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetFloat("_Smoothness", 1f);
                }
                mat.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
            Reimport();
            Debug.Log("Silent Semester: weapon materials built in " + matDir);
        }

        static Texture2D FindTex(string name)
        {
            var g = AssetDatabase.FindAssets(name + " t:Texture2D").Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == name);
            return g == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(g);
        }

        // ------------------------------------------------------------------ animator controllers
        static AnimationClip Clip(string folder, string file)
        {
            return AssetDatabase.LoadAllAssetsAtPath($"{folder}/{file}.fbx").OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        [MenuItem(Root + "Create Animator Controllers (Selected Folder)")]
        public static void CreateControllers()
        {
            var f = SelectedFolder();
            var idle = Clip(f, "SK_Player_Idle"); var run = Clip(f, "SK_Player_Run");
            var shoot = Clip(f, "SK_Player_Shoot"); var death = Clip(f, "SK_Player_Death");
            var fIdle = Clip(f, "FP_Idle"); var fRun = Clip(f, "FP_Run"); var fShoot = Clip(f, "FP_Shoot"); var fDeath = Clip(f, "FP_Death");
            if (new Object[] { idle, run, shoot, death, fIdle, fRun, fShoot, fDeath }.Any(c => c == null))
            { Debug.LogError("Silent Semester: some clips are missing in " + f + " (run Reimport Animation Pack first)."); return; }

            // ---------------- third person (full body, Humanoid)
            var mask = new AvatarMask();
            foreach (AvatarMaskBodyPart p in System.Enum.GetValues(typeof(AvatarMaskBodyPart)))
            {
                if (p == AvatarMaskBodyPart.LastBodyPart) continue;
                bool upper = p == AvatarMaskBodyPart.Body || p == AvatarMaskBodyPart.Head || p == AvatarMaskBodyPart.LeftArm ||
                             p == AvatarMaskBodyPart.RightArm || p == AvatarMaskBodyPart.LeftFingers || p == AvatarMaskBodyPart.RightFingers;
                mask.SetHumanoidBodyPartActive(p, upper);
            }
            AssetDatabase.CreateAsset(mask, f + "/AM_Player_UpperBody.mask");

            var tp = AnimatorController.CreateAnimatorControllerAtPath(f + "/AC_Player_TP.controller");
            AddParams(tp);
            tp.AddParameter("RunSpeedMultiplier", AnimatorControllerParameterType.Float);
            tp.parameters = tp.parameters.Select(p => { if (p.name == "RunSpeedMultiplier") p.defaultFloat = 1f; return p; }).ToArray();
            var sm = tp.layers[0].stateMachine;
            var sIdle = sm.AddState("Idle"); sIdle.motion = idle; sIdle.iKOnFeet = true;
            var sRun = sm.AddState("Run"); sRun.motion = run; sRun.speedParameterActive = true; sRun.speedParameter = "RunSpeedMultiplier";
            var sDeath = sm.AddState("Death"); sDeath.motion = death;
            sm.defaultState = sIdle;
            Trans(sIdle, sRun, 0.15f).AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");
            Trans(sRun, sIdle, 0.20f).AddCondition(AnimatorConditionMode.Less, 0.2f, "Speed");
            var td = sm.AddAnyStateTransition(sDeath); td.duration = 0.08f; td.canTransitionToSelf = false;
            td.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            // upper-body shoot layer: Shoot plays over Idle or Run (legs keep running)
            tp.AddLayer("UpperBody");
            var layers = tp.layers;
            layers[1].avatarMask = mask;
            layers[1].defaultWeight = 1f;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            tp.layers = layers;
            layers = tp.layers;
            var um = layers[1].stateMachine;
            var uEmpty = um.AddState("Empty");
            var uShoot = um.AddState("Shoot"); uShoot.motion = shoot;
            um.defaultState = uEmpty;
            var ts = um.AddAnyStateTransition(uShoot); ts.duration = 0.04f; ts.canTransitionToSelf = true;
            ts.AddCondition(AnimatorConditionMode.If, 0, "Shoot"); ts.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            var tb = uShoot.AddTransition(uEmpty); tb.hasExitTime = true; tb.exitTime = 0.9f; tb.duration = 0.12f;
            var tdu = uShoot.AddTransition(uEmpty); tdu.duration = 0.05f; tdu.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            EditorUtility.SetDirty(tp);

            // ---------------- first person (viewmodel, Generic)
            var fp = AnimatorController.CreateAnimatorControllerAtPath(f + "/AC_Player_FP.controller");
            AddParams(fp);
            var fm = fp.layers[0].stateMachine;
            var fI = fm.AddState("FP_Idle"); fI.motion = fIdle;
            var fR = fm.AddState("FP_Run"); fR.motion = fRun;
            var fS = fm.AddState("FP_Shoot"); fS.motion = fShoot;
            var fD = fm.AddState("FP_Death"); fD.motion = fDeath;
            fm.defaultState = fI;
            Trans(fI, fR, 0.18f).AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");
            Trans(fR, fI, 0.22f).AddCondition(AnimatorConditionMode.Less, 0.2f, "Speed");
            var fs = fm.AddAnyStateTransition(fS); fs.duration = 0.03f; fs.canTransitionToSelf = true;
            fs.AddCondition(AnimatorConditionMode.If, 0, "Shoot"); fs.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            var fsi = fS.AddTransition(fI); fsi.hasExitTime = true; fsi.exitTime = 0.92f; fsi.duration = 0.1f;
            fsi.AddCondition(AnimatorConditionMode.Less, 0.25f, "Speed");
            var fsr = fS.AddTransition(fR); fsr.hasExitTime = true; fsr.exitTime = 0.92f; fsr.duration = 0.15f;
            fsr.AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");
            var fd = fm.AddAnyStateTransition(fD); fd.duration = 0.06f; fd.canTransitionToSelf = false;
            fd.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            EditorUtility.SetDirty(fp);
            AssetDatabase.SaveAssets();
            Debug.Log("Silent Semester: created AC_Player_TP, AC_Player_FP and AM_Player_UpperBody in " + f);
        }

        static void AddParams(AnimatorController c)
        {
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Dead", AnimatorControllerParameterType.Bool);
        }

        static AnimatorStateTransition Trans(AnimatorState a, AnimatorState b, float dur)
        {
            var t = a.AddTransition(b); t.hasExitTime = false; t.duration = dur; t.interruptionSource = TransitionInterruptionSource.Destination;
            return t;
        }

        // ------------------------------------------------------------------ prefabs
        [MenuItem(Root + "Create Player Prefabs (Selected Folder)")]
        static void CreatePrefabs()
        {
            var f = SelectedFolder();
            var tpCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(f + "/AC_Player_TP.controller");
            var fpCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(f + "/AC_Player_FP.controller");
            if (tpCtrl == null || fpCtrl == null) { CreateControllers(); tpCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(f + "/AC_Player_TP.controller"); fpCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(f + "/AC_Player_FP.controller"); }
            var tpModel = AssetDatabase.LoadAssetAtPath<GameObject>(f + "/SK_Player_Student_TP.fbx");
            var fpModel = AssetDatabase.LoadAssetAtPath<GameObject>(f + "/SK_Player_FP_Arms.fbx");
            if (tpModel == null || fpModel == null) { Debug.LogError("Silent Semester: models not found in " + f); return; }

            // third-person body (other players / shadows / cut-scenes / mirrors)
            var tp = (GameObject)PrefabUtility.InstantiatePrefab(tpModel);
            tp.name = "PF_Player_TP";
            var an = tp.GetComponent<Animator>() ?? tp.AddComponent<Animator>();
            an.runtimeAnimatorController = tpCtrl; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            PrefabUtility.SaveAsPrefabAsset(tp, f + "/PF_Player_TP.prefab");
            Object.DestroyImmediate(tp);

            // first-person rig: Player > CameraHolder > (MainCamera, FP_Viewmodel)
            var root = new GameObject("PF_Player_FP");
            root.AddComponent<CharacterController>().center = new Vector3(0, 0.9f, 0);
            var holder = new GameObject("CameraHolder"); holder.transform.SetParent(root.transform, false);
            holder.transform.localPosition = new Vector3(0, EyeHeight, EyeForward);
            var camGo = new GameObject("MainCamera"); camGo.transform.SetParent(holder.transform, false); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.01f; cam.fieldOfView = 60f;
            camGo.AddComponent<AudioListener>();
            var vm = (GameObject)PrefabUtility.InstantiatePrefab(fpModel);
            vm.name = "FP_Viewmodel"; vm.transform.SetParent(holder.transform, false);
            var van = vm.GetComponent<Animator>() ?? vm.AddComponent<Animator>();
            van.runtimeAnimatorController = fpCtrl; van.applyRootMotion = false; van.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var r in vm.GetComponentsInChildren<SkinnedMeshRenderer>()) { r.updateWhenOffscreen = true; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            var follow = camGo.AddComponent<SilentSemester.SSFPCameraFollow>();
            follow.viewmodelRoot = vm.transform;
            follow.cameraBone = FindDeep(vm.transform, "FP_Camera");
            var driver = root.AddComponent<SilentSemester.SSPlayerAnimDriver>();
            driver.fpAnimator = van;
            driver.muzzle = FindDeep(vm.transform, "Weapon_Muzzle");
            PrefabUtility.SaveAsPrefabAsset(root, f + "/PF_Player_FP.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("Silent Semester: created PF_Player_TP and PF_Player_FP in " + f);
        }

        // Eye height of the Silent Semester student (FP_Camera bone; see Validation_Report.json "fp_eye_height_m").
        // The FP viewmodel's origin IS the eye, so it sits at 0,0,0 under the camera holder.
        const float EyeHeight = 1.667f;
        const float EyeForward = 0.13f;     // eye is 13 cm in front of the feet centre

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r) return r; }
            return null;
        }
    }
}
