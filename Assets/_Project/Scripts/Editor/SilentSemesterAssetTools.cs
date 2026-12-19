// Silent Semester - asset import tools (Unity 6 LTS, URP)
// Put this file in any folder named "Editor" inside Assets/, e.g. Assets/_SilentSemester/Editor/.
//
// What it does automatically:
//   * Textures named *_Normal            -> Normal Map type
//   * Textures named *_MetallicSmoothness, *_AO, *_Mask -> linear (sRGB off)
//   * Models named SK_*.fbx              -> Humanoid rig, avatar from this model, Bake Axis Conversion,
//                                           no animation import, Standard 4-bone skinning
//   * Models named A_*.fbx (Mixamo clips) -> Humanoid, animation import on
// Menu: Tools > Silent Semester > Build URP Materials For Selected Model
//   Creates URP/Lit materials from T_<Name>_BaseColor / _Normal / _MetallicSmoothness textures that sit in
//   the model's folder or its "Textures" subfolder, saves them in a "Materials" subfolder and remaps the
//   FBX's materials (M_<Name>) to them. If <ModelName>_Materials.json sits next to the FBX, the tiling fabric
//   weave is added as URP Detail maps (Detail Albedo x2 + Detail Normal) with the tiling stored in that file.
//   *_Emission textures are wired to the Emission slot (zombie eyes, Screamer pustules).
//   Animation FBX files A_*.fbx: Humanoid; _Idle/_Walk/_Run loop; root motion baked into the pose (in place).
// Menu: Tools > Silent Semester > Create Animator Controller For Selected Model
//   Builds AC_<Name> next to the model from the A_<Name>_<Clip>.fbx files in its Animations folder:
//   states Idle/Walk/Run/Attack(or Scream)/Hit/Death; parameters Speed (float), Attack (trigger),
//   Hit (trigger), Dead (bool).

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SilentSemester.EditorTools
{
    public class SilentSemesterAssetPostprocessor : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            var name = Path.GetFileNameWithoutExtension(assetPath);
            if (!name.StartsWith("T_")) return;
            var ti = (TextureImporter)assetImporter;
            if (name.EndsWith("_Normal") || name.EndsWith("_DetailNormal"))
            {
                ti.textureType = TextureImporterType.NormalMap;
            }
            else if (name.EndsWith("_MetallicSmoothness") || name.EndsWith("_AO") || name.EndsWith("_Mask") ||
                     name.EndsWith("_DetailAlbedo"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
            }
            else
            {
                ti.sRGBTexture = true;
            }
            ti.wrapMode = TextureWrapMode.Repeat;   // clothes use tiling, world-scaled UVs
            ti.anisoLevel = 4;
            ti.mipmapEnabled = true;
        }

        void OnPreprocessModel()
        {
            var name = Path.GetFileNameWithoutExtension(assetPath);
            var mi = (ModelImporter)assetImporter;
            if (name.StartsWith("SK_"))
            {
                mi.globalScale = 1f;
                mi.useFileScale = true;
                mi.bakeAxisConversion = true;
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.skinWeights = ModelImporterSkinWeights.Standard;
                mi.importNormals = ModelImporterNormals.Import;
                mi.importTangents = ModelImporterTangents.CalculateMikk;
                mi.meshCompression = ModelImporterMeshCompression.Off;
                mi.isReadable = false;
            }
            else if (name.StartsWith("A_"))
            {
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.bakeAxisConversion = true;
                mi.animationType = ModelImporterAnimationType.Human;
                mi.importAnimation = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
            }
        }
    }

    public class SilentSemesterAnimationPostprocessor : AssetPostprocessor
    {
        void OnPreprocessAnimation()
        {
            var name = Path.GetFileNameWithoutExtension(assetPath);
            if (!name.StartsWith("A_")) return;
            var mi = (ModelImporter)assetImporter;
            bool loop = name.EndsWith("_Idle") || name.EndsWith("_Walk") || name.EndsWith("_Run");
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = name.Substring(2);                 // e.g. Zombie_Walker_Walk
                c.loopTime = loop;
                c.loopPose = loop;
                c.lockRootRotation = true;  c.keepOriginalOrientation = true;
                c.lockRootHeightY = true;   c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
        }
    }

    [Serializable]
    public class MaterialDetailInfo
    {
        public string name;
        public float detailTiling = 1f;
        public string detailAlbedo;
        public string detailNormal;
        public float detailNormalScale = 0.6f;
        public float emissionIntensity = 0f;
    }

    [Serializable]
    public class MaterialDetailList
    {
        public MaterialDetailInfo[] materials;
    }

    public static class SilentSemesterMenu
    {
        [MenuItem("Tools/Silent Semester/Build URP Materials For Selected Model")]
        static void BuildMaterials()
        {
            var obj = Selection.activeObject;
            var path = obj ? AssetDatabase.GetAssetPath(obj) : null;
            var importer = string.IsNullOrEmpty(path) ? null : AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                EditorUtility.DisplayDialog("Silent Semester", "Select an FBX model in the Project window first.", "OK");
                return;
            }
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                EditorUtility.DisplayDialog("Silent Semester", "URP Lit shader not found. Is the project using URP?", "OK");
                return;
            }

            var dir = Path.GetDirectoryName(path).Replace('\\', '/');
            var matDir = dir + "/Materials";
            if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(dir, "Materials");

            MaterialDetailList details = null;
            var jsonPath = dir + "/" + Path.GetFileNameWithoutExtension(path) + "_Materials.json";
            if (File.Exists(jsonPath))
                details = JsonUtility.FromJson<MaterialDetailList>(File.ReadAllText(jsonPath));

            int made = 0;
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(sub is Material src)) continue;
                var matName = src.name;                         // e.g. M_Player_Hoodie
                var texBase = matName.StartsWith("M_") ? "T_" + matName.Substring(2) : "T_" + matName;
                var matPath = matDir + "/" + matName + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(shader) { name = matName };
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                mat.shader = shader;

                var baseMap = FindTexture(dir, texBase + "_BaseColor");
                var normal = FindTexture(dir, texBase + "_Normal");
                var ms = FindTexture(dir, texBase + "_MetallicSmoothness");

                mat.SetColor("_BaseColor", Color.white);
                if (baseMap) mat.SetTexture("_BaseMap", baseMap);
                if (normal)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetFloat("_BumpScale", 1f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (ms)
                {
                    mat.SetTexture("_MetallicGlossMap", ms);
                    mat.SetFloat("_Smoothness", 1f);                 // multiplier on the alpha channel
                    mat.SetFloat("_SmoothnessTextureChannel", 0f);   // 0 = Metallic Alpha
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                mat.SetFloat("_WorkflowMode", 1f);                   // metallic

                var info = details?.materials == null ? null : Array.Find(details.materials, m => m.name == matName);
                var emission = FindTexture(dir, texBase + "_Emission");
                if (emission)
                {
                    float intensity = info != null && info.emissionIntensity > 0 ? info.emissionIntensity : 1f;
                    mat.SetTexture("_EmissionMap", emission);
                    mat.SetColor("_EmissionColor", Color.white * intensity);
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                if (info != null && info.detailTiling > 0)
                {
                    var dAlb = FindTexture(dir, info.detailAlbedo);
                    var dNrm = FindTexture(dir, info.detailNormal);
                    if (dAlb) mat.SetTexture("_DetailAlbedoMap", dAlb);
                    if (dNrm) mat.SetTexture("_DetailNormalMap", dNrm);
                    mat.SetFloat("_DetailAlbedoMapScale", 1f);
                    mat.SetFloat("_DetailNormalMapScale", info.detailNormalScale);
                    mat.SetTextureScale("_DetailAlbedoMap", new Vector2(info.detailTiling, info.detailTiling));
                    mat.EnableKeyword("_DETAIL_MULX2");
                }
                EditorUtility.SetDirty(mat);

                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matName), mat);
                made++;
            }
            AssetDatabase.SaveAssets();
            importer.SaveAndReimport();
            Debug.Log($"[Silent Semester] Built and remapped {made} URP materials for {path}");
        }

        [MenuItem("Tools/Silent Semester/Create Animator Controller For Selected Model")]
        static void CreateController()
        {
            var obj = Selection.activeObject;
            var path = obj ? AssetDatabase.GetAssetPath(obj) : null;
            if (string.IsNullOrEmpty(path) || !(AssetImporter.GetAtPath(path) is ModelImporter))
            {
                EditorUtility.DisplayDialog("Silent Semester", "Select a character FBX (SK_*.fbx) first.", "OK");
                return;
            }
            var dir = Path.GetDirectoryName(path).Replace('\\', '/');
            var baseName = Path.GetFileNameWithoutExtension(path).Replace("SK_", "");   // e.g. Zombie_Walker
            AnimationClip Clip(string n)
            {
                var guids = AssetDatabase.FindAssets("A_" + baseName + "_" + n, new[] { dir });
                foreach (var g in guids)
                {
                    var p = AssetDatabase.GUIDToAssetPath(g);
                    if (Path.GetFileNameWithoutExtension(p) != "A_" + baseName + "_" + n) continue;
                    var c = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>()
                        .FirstOrDefault(a => !a.name.StartsWith("__preview__"));
                    if (c) return c;
                }
                return null;
            }

            var ctrlPath = dir + "/AC_" + baseName + ".controller";
            var ac = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            var sm = ac.layers[0].stateMachine;

            var idle = sm.AddState("Idle"); idle.motion = Clip("Idle");
            sm.defaultState = idle;
            var walkClip = Clip("Walk");
            var runClip = Clip("Run");
            var attackClip = Clip("Attack") ?? Clip("Scream");
            AnimatorState walk = null, run = null;
            if (walkClip)
            {
                walk = sm.AddState("Walk"); walk.motion = walkClip;
                Link(idle, walk, AnimatorConditionMode.Greater, "Speed", 0.1f);
                Link(walk, idle, AnimatorConditionMode.Less, "Speed", 0.1f);
            }
            if (runClip)
            {
                run = sm.AddState("Run"); run.motion = runClip;
                var from = walk ?? idle;
                Link(from, run, AnimatorConditionMode.Greater, "Speed", 2.5f);
                Link(run, from, AnimatorConditionMode.Less, "Speed", 2.5f);
            }
            if (attackClip)
            {
                var atk = sm.AddState(attackClip.name.EndsWith("Scream") ? "Scream" : "Attack");
                atk.motion = attackClip;
                var t = sm.AddAnyStateTransition(atk);
                t.AddCondition(AnimatorConditionMode.If, 0, "Attack");
                t.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                t.duration = 0.1f; t.canTransitionToSelf = false;
                var back = atk.AddTransition(idle); back.hasExitTime = true; back.exitTime = 0.95f; back.duration = 0.15f;
            }
            var hit = sm.AddState("Hit"); hit.motion = Clip("Hit");
            var th = sm.AddAnyStateTransition(hit);
            th.AddCondition(AnimatorConditionMode.If, 0, "Hit");
            th.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            th.duration = 0.05f;
            var hb = hit.AddTransition(idle); hb.hasExitTime = true; hb.exitTime = 0.9f; hb.duration = 0.1f;
            var death = sm.AddState("Death"); death.motion = Clip("Death");
            var td = sm.AddAnyStateTransition(death);
            td.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            td.duration = 0.1f; td.canTransitionToSelf = false;
            AssetDatabase.SaveAssets();
            Debug.Log("[Silent Semester] Created " + ctrlPath);
        }

        static void Link(AnimatorState a, AnimatorState b, AnimatorConditionMode mode, string param, float v)
        {
            var t = a.AddTransition(b);
            t.hasExitTime = false;
            t.duration = 0.2f;
            t.AddCondition(mode, v, param);
        }

        static Texture2D FindTexture(string modelDir, string texName)
        {
            foreach (var d in new[] { modelDir + "/Textures", modelDir })
            {
                var p = d + "/" + texName + ".png";
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                if (t) return t;
            }
            var guids = AssetDatabase.FindAssets(texName + " t:Texture2D");
            foreach (var g in guids)
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == texName) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            return null;
        }
    }
}
