// Silent Semester - FPS weapon pack: import settings, URP materials, arms Animator Controller + per-weapon
// overrides, weapon prefabs (first person + world pickup) and a ready first-person player rig.
// Unity 6 LTS + URP. Put in an Editor folder. Select the imported "Weapons" folder before using the menus:
//   Tools > Silent Semester > Weapons > 1  Build Materials
//   Tools > Silent Semester > Weapons > 2  Create Arms Animator + Overrides
//   Tools > Silent Semester > Weapons > 3  Create Weapon Prefabs
//   Tools > Silent Semester > Weapons > 4  Create FP Player Rig
//   Tools > Silent Semester > Weapons > Run All Steps
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SilentSemester.EditorTools
{
    public class SilentSemesterWeaponPostprocessor : AssetPostprocessor
    {
        static readonly Regex FpModel = new Regex(@"^SK_(Pistol|MicroSMG|AssaultRifle)$");
        static readonly Regex WorldModel = new Regex(@"^SK_(Pistol|MicroSMG|AssaultRifle)_World$");
        static readonly Regex ArmsClip = new Regex(@"^FP_(Pistol|MicroSMG|AssaultRifle)_(Idle|Run|Shoot|Reload|Equip|Unequip|Inspect|Death)$");
        public override int GetPostprocessOrder() => 20;     // after the player / animation pack postprocessors

        void OnPreprocessTexture()
        {
            var n = Path.GetFileNameWithoutExtension(assetPath);
            if (!assetPath.Contains("/Weapons/") || !n.StartsWith("T_")) return;
            var ti = (TextureImporter)assetImporter;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            if (n.EndsWith("_Normal")) { ti.textureType = TextureImporterType.NormalMap; ti.sRGBTexture = false; }
            else if (n.EndsWith("_MetallicSmoothness")) { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; }
            else { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; }
            ti.alphaIsTransparency = n.Contains("_Glass_BaseColor");
        }

        void OnPreprocessModel()
        {
            var n = Path.GetFileNameWithoutExtension(assetPath);
            bool fp = FpModel.IsMatch(n), world = WorldModel.IsMatch(n), arms = n == "SK_FP_Arms", clip = ArmsClip.IsMatch(n);
            if (!(fp || world || arms || clip)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true;
            mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.Import;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.skinWeights = ModelImporterSkinWeights.Standard;
            if (fp || world)
            {
                mi.animationType = ModelImporterAnimationType.None;   // moving parts are driven by SSWeapon
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                mi.isReadable = world;                                // convex MeshCollider cooking at runtime
            }
            else if (arms)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            }
            else
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                var avatar = FindArmsAvatar();
                if (avatar) { mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; mi.sourceAvatar = avatar; }
                else mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.resampleCurves = true;
                mi.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
                mi.animationRotationError = 0.1f; mi.animationPositionError = 0.1f; mi.animationScaleError = 0.5f;
            }
        }

        static Avatar FindArmsAvatar()
        {
            var g = AssetDatabase.FindAssets("SK_FP_Arms t:Model").Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == "SK_FP_Arms");
            return g == null ? null : AssetDatabase.LoadAllAssetsAtPath(g).OfType<Avatar>().FirstOrDefault();
        }

        void OnPreprocessAnimation()
        {
            var n = Path.GetFileNameWithoutExtension(assetPath);
            var m = ArmsClip.Match(n);
            if (!m.Success) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            bool loop = m.Groups[2].Value == "Idle" || m.Groups[2].Value == "Run";
            foreach (var c in clips)
            {
                c.name = n; c.loopTime = loop; c.loopPose = false;
                c.lockRootRotation = true; c.keepOriginalOrientation = true;
                c.lockRootHeightY = true; c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
                c.maskType = ClipAnimationMaskType.CreateFromThisModel;
            }
            mi.clipAnimations = clips;
        }

        void OnPostprocessModel(GameObject root)
        {
            var n = Path.GetFileNameWithoutExtension(assetPath);
            if (!WorldModel.IsMatch(n)) return;
            // UCX_ children -> convex mesh colliders (no renderer); SOCKET_ empties stay as transforms
            foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("UCX_")).ToList())
            {
                var mf = t.GetComponent<MeshFilter>();
                if (!mf) continue;
                var mc = t.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = true;
                var r = t.GetComponent<MeshRenderer>();
                if (r) Object.DestroyImmediate(r);
                Object.DestroyImmediate(mf);
            }
        }
    }

    [System.Serializable]
    public class WeaponUnityJson
    {
        public string weaponName, shortName, slideBone, chargingBone, selectorBone;
        public float damage, fireRateRPM, range, spreadDegrees, recoilPitch, recoilYaw, equipTime, reloadTime;
        public bool automatic, hasOptic;
        public int magazineSize, reserveAmmo;
        public float slideTravel, chargingTravel, triggerPullDegrees, magShowDistance, reloadMagDrop, reloadMagShow,
            reloadMagInsert, massKg;
        public float[] magDropDirection;
    }

    public static class SilentSemesterWeaponMenu
    {
        const string Root = "Tools/Silent Semester/Weapons/";
        static readonly string[] Weapons = { "Pistol", "MicroSMG", "AssaultRifle" };
        static readonly string[] ClipNames = { "Idle", "Run", "Shoot", "Reload", "Equip", "Unequip", "Inspect", "Death" };

        static string WeaponsFolder()
        {
            var o = Selection.activeObject;
            var p = o ? AssetDatabase.GetAssetPath(o) : "";
            if (!string.IsNullOrEmpty(p) && !AssetDatabase.IsValidFolder(p)) p = Path.GetDirectoryName(p).Replace('\\', '/');
            while (!string.IsNullOrEmpty(p) && Path.GetFileName(p) != "Weapons") p = Path.GetDirectoryName(p)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(p))
            {
                var guess = AssetDatabase.FindAssets("SK_FP_Arms t:Model").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
                if (guess != null) p = Path.GetDirectoryName(Path.GetDirectoryName(guess)).Replace('\\', '/');
            }
            if (string.IsNullOrEmpty(p)) Debug.LogError("Silent Semester: select the imported Weapons folder first.");
            return p;
        }

        static WeaponUnityJson ReadJson(string folder, string w)
        {
            var path = $"{folder}/{w}/{w}_Unity.json";
            return File.Exists(path) ? JsonUtility.FromJson<WeaponUnityJson>(File.ReadAllText(path)) : null;
        }

        [MenuItem(Root + "Run All Steps")]
        static void RunAll() { BuildMaterials(); CreateAnimator(); CreatePrefabs(); CreatePlayerRig(); }

        // ------------------------------------------------------------------ 1 materials
        [MenuItem(Root + "1  Build Materials")]
        static void BuildMaterials()
        {
            var f = WeaponsFolder(); if (string.IsNullOrEmpty(f)) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) { Debug.LogError("URP Lit shader not found - is URP installed?"); return; }
            foreach (var w in Weapons)
            {
                var wf = $"{f}/{w}";
                if (!AssetDatabase.IsValidFolder(wf)) continue;
                if (!AssetDatabase.IsValidFolder(wf + "/Materials")) AssetDatabase.CreateFolder(wf, "Materials");
                foreach (var bc in AssetDatabase.FindAssets("t:Texture2D", new[] { wf + "/Textures" }).Select(AssetDatabase.GUIDToAssetPath)
                             .Where(p => p.EndsWith("_BaseColor.png")))
                {
                    var tname = Path.GetFileNameWithoutExtension(bc).Replace("_BaseColor", "");   // T_AR_Metal
                    var mname = "M_" + tname.Substring(2);
                    var mpath = $"{wf}/Materials/{mname}.mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(mpath);
                    if (!mat) { mat = new Material(shader) { name = mname }; AssetDatabase.CreateAsset(mat, mpath); }
                    mat.shader = shader;
                    var dir = Path.GetDirectoryName(bc).Replace('\\', '/');
                    Texture2D T(string s) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{tname}_{s}.png");
                    mat.SetColor("_BaseColor", Color.white);
                    mat.SetTexture("_BaseMap", T("BaseColor"));
                    var n = T("Normal"); if (n) { mat.SetTexture("_BumpMap", n); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP"); }
                    var ms = T("MetallicSmoothness");
                    if (ms) { mat.SetTexture("_MetallicGlossMap", ms); mat.SetFloat("_Smoothness", 1f); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                    var e = T("Emission");
                    if (e)
                    {
                        mat.SetTexture("_EmissionMap", e); mat.SetColor("_EmissionColor", Color.white * 6f);
                        mat.EnableKeyword("_EMISSION"); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    }
                    if (mname.EndsWith("_Glass"))
                    {
                        mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
                        mat.SetOverrideTag("RenderType", "Transparent");
                        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        mat.SetFloat("_ZWrite", 0f); mat.renderQueue = (int)RenderQueue.Transparent;
                        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    }
                    EditorUtility.SetDirty(mat);
                }
            }
            AssetDatabase.SaveAssets();
            // remap the FBX materials to the new ones (by name)
            foreach (var p in AssetDatabase.FindAssets("t:Model", new[] { f }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var n = Path.GetFileNameWithoutExtension(p);
                if (!n.StartsWith("SK_")) continue;
                if (AssetImporter.GetAtPath(p) is ModelImporter mi &&
                    mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere))
                    mi.SaveAndReimport();
            }
            Debug.Log("Silent Semester: weapon materials built and remapped under " + f);
        }

        // ------------------------------------------------------------------ 2 animator
        static AnimationClip Clip(string folder, string w, string c)
        {
            var path = $"{folder}/{w}/Animations/FP_{w}_{c}.fbx";
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(a => !a.name.StartsWith("__preview__"));
        }

        [MenuItem(Root + "2  Create Arms Animator + Overrides")]
        static void CreateAnimator()
        {
            var f = WeaponsFolder(); if (string.IsNullOrEmpty(f)) return;
            var baseClips = ClipNames.ToDictionary(c => c, c => Clip(f, "Pistol", c));
            if (baseClips.Values.Any(c => c == null)) { Debug.LogError("Silent Semester: Pistol arms clips missing (Weapons/Pistol/Animations)."); return; }
            if (!AssetDatabase.IsValidFolder(f + "/Shared")) AssetDatabase.CreateFolder(f, "Shared");
            var ac = AnimatorController.CreateAnimatorControllerAtPath(f + "/Shared/AC_FP_Weapons.controller");
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            foreach (var t in new[] { "Shoot", "Reload", "Inspect", "Unequip" }) ac.AddParameter(t, AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            var sm = ac.layers[0].stateMachine;
            var S = ClipNames.ToDictionary(c => c, c => { var s = sm.AddState(c); s.motion = baseClips[c]; return s; });
            sm.defaultState = S["Equip"];
            AnimatorStateTransition T(AnimatorState a, AnimatorState b, float dur, bool exit = false, float exitT = 0.95f)
            {
                var t = a.AddTransition(b); t.duration = dur; t.hasExitTime = exit; t.exitTime = exitT; t.hasFixedDuration = true;
                t.interruptionSource = TransitionInterruptionSource.Destination; return t;
            }
            AnimatorStateTransition Any(AnimatorState b, float dur, bool self)
            {
                var t = sm.AddAnyStateTransition(b); t.duration = dur; t.canTransitionToSelf = self; t.hasFixedDuration = true; return t;
            }
            T(S["Equip"], S["Idle"], 0.08f, true, 0.92f);
            T(S["Idle"], S["Run"], 0.18f).AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");
            T(S["Run"], S["Idle"], 0.22f).AddCondition(AnimatorConditionMode.Less, 0.2f, "Speed");
            var sh = Any(S["Shoot"], 0.02f, true);
            sh.AddCondition(AnimatorConditionMode.If, 0, "Shoot"); sh.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            T(S["Shoot"], S["Idle"], 0.08f, true, 0.9f).AddCondition(AnimatorConditionMode.Less, 0.25f, "Speed");
            T(S["Shoot"], S["Run"], 0.15f, true, 0.9f).AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");
            var rl = Any(S["Reload"], 0.10f, false);
            rl.AddCondition(AnimatorConditionMode.If, 0, "Reload"); rl.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            T(S["Reload"], S["Idle"], 0.12f, true, 0.97f);
            var ins = Any(S["Inspect"], 0.15f, false);
            ins.AddCondition(AnimatorConditionMode.If, 0, "Inspect"); ins.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            T(S["Inspect"], S["Idle"], 0.15f, true, 0.95f);
            var inspectCancel = T(S["Inspect"], S["Shoot"], 0.05f); inspectCancel.AddCondition(AnimatorConditionMode.If, 0, "Shoot");
            var un = Any(S["Unequip"], 0.06f, false);
            un.AddCondition(AnimatorConditionMode.If, 0, "Unequip");
            var de = Any(S["Death"], 0.06f, false); de.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            EditorUtility.SetDirty(ac);
            // one override controller per weapon (same states, that weapon's clips)
            foreach (var w in Weapons)
            {
                if (!AssetDatabase.IsValidFolder($"{f}/{w}")) continue;
                var aoc = new AnimatorOverrideController(ac) { name = $"AOC_{w}" };
                var list = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                foreach (var c in ClipNames) list.Add(new KeyValuePair<AnimationClip, AnimationClip>(baseClips[c], Clip(f, w, c)));
                aoc.ApplyOverrides(list);
                var path = $"{f}/{w}/AOC_{w}.overrideController";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(aoc, path);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Silent Semester: AC_FP_Weapons + AOC_<Weapon> created.");
        }

        // ------------------------------------------------------------------ 3 prefabs
        [MenuItem(Root + "3  Create Weapon Prefabs")]
        static void CreatePrefabs()
        {
            var f = WeaponsFolder(); if (string.IsNullOrEmpty(f)) return;
            foreach (var w in Weapons)
            {
                var j = ReadJson(f, w);
                var fpModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{f}/{w}/SK_{w}.fbx");
                var worldModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{f}/{w}/SK_{w}_World.fbx");
                if (j == null || !fpModel || !worldModel) { Debug.LogWarning($"Silent Semester: skipped {w} (files missing)."); continue; }
                // first-person prefab
                var fp = (GameObject)PrefabUtility.InstantiatePrefab(fpModel);
                fp.name = $"PF_{w}_FP";
                var sw = fp.AddComponent<SilentSemester.SSWeapon>();
                Apply(sw, j);
                sw.armsOverride = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>($"{f}/{w}/AOC_{w}.overrideController");
                var src = fp.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 0f; sw.audioSource = src;
                var muzzle = fp.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Socket_Muzzle");
                if (muzzle)
                {
                    var lg = new GameObject("MuzzleLight"); lg.transform.SetParent(muzzle, false);
                    var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 4f; l.intensity = 2.5f;
                    l.color = new Color(1f, 0.78f, 0.45f); l.shadows = LightShadows.None; l.enabled = false;
                    sw.muzzleLight = l;
                }
                foreach (var r in fp.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.updateWhenOffscreen = true;
                var fpPath = $"{f}/{w}/PF_{w}_FP.prefab";
                var fpPrefab = PrefabUtility.SaveAsPrefabAsset(fp, fpPath);
                Object.DestroyImmediate(fp);
                // world / pickup prefab
                var wo = (GameObject)PrefabUtility.InstantiatePrefab(worldModel);
                wo.name = $"PF_{w}_World";
                var rb = wo.AddComponent<Rigidbody>(); rb.mass = j.massKg; rb.interpolation = RigidbodyInterpolation.Interpolate;
                var pk = wo.AddComponent<SilentSemester.SSWeaponPickup>();
                pk.fpPrefab = fpPrefab.GetComponent<SilentSemester.SSWeapon>();
                pk.ammoInMag = j.magazineSize; pk.ammoReserve = j.magazineSize;
                if (!wo.GetComponentInChildren<Collider>())
                {
                    var b = wo.AddComponent<BoxCollider>();
                    var rend = wo.GetComponentInChildren<Renderer>();
                    if (rend) { b.center = wo.transform.InverseTransformPoint(rend.bounds.center); b.size = rend.bounds.size; }
                }
                var trig = wo.AddComponent<SphereCollider>(); trig.isTrigger = true; trig.radius = 0.6f;   // easy to aim at for pickup
                var worldPrefab = PrefabUtility.SaveAsPrefabAsset(wo, $"{f}/{w}/PF_{w}_World.prefab");
                Object.DestroyImmediate(wo);
                // link FP -> world
                var fpEdit = PrefabUtility.LoadPrefabContents(fpPath);
                fpEdit.GetComponent<SilentSemester.SSWeapon>().worldPrefab = worldPrefab;
                PrefabUtility.SaveAsPrefabAsset(fpEdit, fpPath);
                PrefabUtility.UnloadPrefabContents(fpEdit);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Silent Semester: weapon prefabs created (PF_<Weapon>_FP, PF_<Weapon>_World).");
        }

        static void Apply(SilentSemester.SSWeapon s, WeaponUnityJson j)
        {
            s.weaponName = j.weaponName; s.shortName = j.shortName;
            s.damage = j.damage; s.fireRateRPM = j.fireRateRPM; s.automatic = j.automatic;
            s.magazineSize = j.magazineSize; s.reserveAmmo = j.reserveAmmo; s.range = j.range; s.spreadDegrees = j.spreadDegrees;
            s.recoilPitch = j.recoilPitch; s.recoilYaw = j.recoilYaw; s.equipTime = j.equipTime; s.reloadTime = j.reloadTime;
            s.slideBone = j.slideBone; s.slideTravel = j.slideTravel; s.chargingBone = j.chargingBone; s.chargingTravel = j.chargingTravel;
            s.selectorBone = j.selectorBone; s.triggerPullDegrees = j.triggerPullDegrees;
            if (j.magDropDirection != null && j.magDropDirection.Length == 3)
                s.magDropDirection = new Vector3(j.magDropDirection[0], j.magDropDirection[1], j.magDropDirection[2]);
            s.magShowDistance = j.magShowDistance; s.reloadMagDrop = j.reloadMagDrop; s.reloadMagShow = j.reloadMagShow;
            s.reloadMagInsert = j.reloadMagInsert;
        }

        // ------------------------------------------------------------------ 4 player rig
        const float EyeHeight = 1.667f, EyeForward = 0.13f;

        [MenuItem(Root + "4  Create FP Player Rig")]
        static void CreatePlayerRig()
        {
            var f = WeaponsFolder(); if (string.IsNullOrEmpty(f)) return;
            var armsModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{f}/Shared/SK_FP_Arms.fbx");
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{f}/Shared/AC_FP_Weapons.controller");
            var pistol = AssetDatabase.LoadAssetAtPath<GameObject>($"{f}/Pistol/PF_Pistol_FP.prefab");
            if (!armsModel || !ctrl) { Debug.LogError("Silent Semester: run steps 2 and 3 first (arms model / controller missing)."); return; }
            int layer = EnsureLayer("Viewmodel");
            var root = new GameObject("PF_Player_Weapons");
            var cc = root.AddComponent<CharacterController>(); cc.center = new Vector3(0, 0.9f, 0); cc.height = 1.8f; cc.radius = 0.3f;
            var holder = new GameObject("CameraHolder"); holder.transform.SetParent(root.transform, false);
            holder.transform.localPosition = new Vector3(0, EyeHeight, EyeForward);
            var camGo = new GameObject("MainCamera") { tag = "MainCamera" }; camGo.transform.SetParent(holder.transform, false);
            var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f;
            if (layer >= 0) cam.cullingMask &= ~(1 << layer);
            camGo.AddComponent<AudioListener>();
            var baseData = cam.GetUniversalAdditionalCameraData(); baseData.renderType = CameraRenderType.Base;
            var vmGo = new GameObject("ViewmodelCamera"); vmGo.transform.SetParent(camGo.transform, false);
            var vm = vmGo.AddComponent<Camera>(); vm.fieldOfView = 50f; vm.nearClipPlane = 0.01f; vm.farClipPlane = 10f;
            vm.cullingMask = layer >= 0 ? 1 << layer : 0;
            var vmData = vm.GetUniversalAdditionalCameraData(); vmData.renderType = CameraRenderType.Overlay;
            vmData.renderShadows = false;
            baseData.cameraStack.Add(vm);
            var arms = (GameObject)PrefabUtility.InstantiatePrefab(armsModel);
            arms.name = "SK_FP_Arms"; arms.transform.SetParent(holder.transform, false);
            var an = arms.GetComponent<Animator>() ?? arms.AddComponent<Animator>();
            an.runtimeAnimatorController = ctrl; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var t in arms.GetComponentsInChildren<Transform>(true)) if (layer >= 0) t.gameObject.layer = layer;
            foreach (var r in arms.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            { r.updateWhenOffscreen = true; r.shadowCastingMode = ShadowCastingMode.Off; }
            var mgr = root.AddComponent<SilentSemester.SSWeaponManager>();
            mgr.arms = an; mgr.cameraHolder = holder.transform; mgr.mainCamera = cam;
            if (pistol) mgr.startingWeapons.Add(pistol.GetComponent<SilentSemester.SSWeapon>());
            PrefabUtility.SaveAsPrefabAsset(root, $"{f}/Shared/PF_Player_Weapons.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("Silent Semester: PF_Player_Weapons created (Weapons/Shared). Add your movement + mouse-look scripts to it.");
        }

        static int EnsureLayer(string name)
        {
            int l = LayerMask.NameToLayer(name);
            if (l >= 0) return l;
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                var p = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(p.stringValue)) { p.stringValue = name; tm.ApplyModifiedProperties(); return i; }
            }
            Debug.LogWarning("Silent Semester: no free layer for 'Viewmodel' - add it by hand (Project Settings > Tags and Layers).");
            return -1;
        }
    }
}
