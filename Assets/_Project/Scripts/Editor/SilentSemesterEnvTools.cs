// Silent Semester - environment pack import tools (Unity 6 LTS, URP)
// Put this file in an "Editor" folder (e.g. Assets/_SilentSemester/Editor/), next to SilentSemesterAssetTools.cs.
// Needs SilentSemesterEnvRuntime.cs somewhere outside an Editor folder.
//
// Automatic on import of SM_*.fbx / MOD_*.fbx:
//   * scale 1, Bake Axis Conversion, no animation, lightmap UVs for MOD_ pieces
//   * UCX_* children  -> convex MeshCollider (UCX_*_Trigger_* -> trigger), renderer removed
//   * LIGHT_* empties -> Light components (fluorescent, exit sign, siren with rotation, lamps...)
//   * pickups spin and bob; static flags on architecture and furniture
// Menus (select a FOLDER or a layout JSON in the Project window first):
//   Tools > Silent Semester > Environment > Build Materials (Selected Folder)
//   Tools > Silent Semester > Environment > Create Prefabs (Selected Folder)
//   Tools > Silent Semester > Environment > Build Area From Selected Layout

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SilentSemester.Environment;
using UnityEditor;
using UnityEngine;

namespace SilentSemester.EditorTools
{
    public class SilentSemesterEnvPostprocessor : AssetPostprocessor
    {
        static bool IsEnv(string path)
        {
            var n = Path.GetFileNameWithoutExtension(path);
            return n.StartsWith("SM_") || n.StartsWith("MOD_");
        }

        void OnPreprocessModel()
        {
            if (!IsEnv(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            var n = Path.GetFileNameWithoutExtension(assetPath);
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = true;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.isReadable = false;
            mi.generateSecondaryUV = n.StartsWith("MOD_");
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
        }

        void OnPostprocessModel(GameObject g)
        {
            if (!IsEnv(assetPath)) return;
            var n = Path.GetFileNameWithoutExtension(assetPath);
            foreach (var t in g.GetComponentsInChildren<Transform>(true).ToArray())
            {
                if (t.name.StartsWith("UCX_"))
                {
                    var mf = t.GetComponent<MeshFilter>();
                    if (mf == null) continue;
                    var mc = t.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = true;
                    mc.isTrigger = t.name.Contains("_Trigger_");
                    var mr = t.GetComponent<MeshRenderer>();
                    if (mr) UnityEngine.Object.DestroyImmediate(mr);
                }
                else if (t.name.StartsWith("LIGHT_"))
                {
                    AddLight(t);
                }
            }

            bool pickup = n.StartsWith("SM_Pickup_") || n.StartsWith("SM_Decoy_");
            if (pickup)
            {
                var visual = g.GetComponent<MeshRenderer>() ? g.transform
                    : g.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.name.StartsWith("UCX_")).Select(r => r.transform).FirstOrDefault();
                if (visual)
                {
                    var rot = visual.gameObject.AddComponent<SSRotator>();
                    rot.axis = Vector3.up;
                    rot.degreesPerSecond = n.StartsWith("SM_Decoy_") ? 0f : 90f;
                    if (n.StartsWith("SM_Pickup_")) visual.gameObject.AddComponent<SSBobber>();
                }
            }

            bool dynamic = pickup || n.StartsWith("SM_Door_") || n.StartsWith("SM_Weapon_") || n.Contains("Chair");
            if (!dynamic)
            {
                var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
                            StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
                if (n.StartsWith("MOD_")) flags |= StaticEditorFlags.ContributeGI;
                GameObjectUtility.SetStaticEditorFlags(g, flags);
            }
        }

        static void AddLight(Transform t)
        {
            var type = t.name.Substring("LIGHT_".Length);
            var l = t.gameObject.AddComponent<Light>();
            l.shadows = LightShadows.None;
            switch (type)
            {
                case "Fluorescent":
                case "FluorescentFlicker":
                    l.type = LightType.Spot; l.spotAngle = 130; l.innerSpotAngle = 60;
                    l.color = new Color(0.87f, 0.91f, 0.94f); l.intensity = 3f; l.range = 7f;
                    t.localRotation = Quaternion.Euler(90, 0, 0);
                    l.shadows = LightShadows.Soft;
                    if (type == "FluorescentFlicker") t.gameObject.AddComponent<SSLightFlicker>();
                    break;
                case "Exit":
                    l.type = LightType.Point; l.color = new Color(0.25f, 0.75f, 0.44f); l.intensity = 1f; l.range = 3f;
                    break;
                case "Vending":
                    l.type = LightType.Point; l.color = new Color(0.7f, 0.82f, 1f); l.intensity = 1.5f; l.range = 3.5f;
                    break;
                case "DeskLamp":
                    l.type = LightType.Point; l.color = new Color(1f, 0.71f, 0.42f); l.intensity = 1.2f; l.range = 3f;
                    break;
                case "Upgrade":
                    l.type = LightType.Point; l.color = new Color(1f, 0.71f, 0.42f); l.intensity = 2f; l.range = 4.5f;
                    break;
                case "FuseBox":
                    l.type = LightType.Point; l.color = new Color(1f, 0.2f, 0.15f); l.intensity = 0.6f; l.range = 1.5f;
                    break;
                case "Siren":
                    l.type = LightType.Spot; l.spotAngle = 55; l.color = new Color(0.88f, 0.14f, 0.17f);
                    l.intensity = 8f; l.range = 15f;
                    t.localRotation = Quaternion.Euler(10, 0, 0);
                    var r = t.gameObject.AddComponent<SSRotator>();
                    r.axis = Vector3.up; r.degreesPerSecond = 270f;
                    l.enabled = false;     // switch on from gameplay when the Siren triggers
                    break;
                default:
                    l.type = LightType.Point; l.intensity = 1f; l.range = 3f;
                    break;
            }
        }
    }

    [Serializable] public class EnvMaterialInfo { public string name; public float emissionIntensity; public bool transparent; public float tileMetres; }
    [Serializable] public class EnvMaterialList { public EnvMaterialInfo[] materials; }
    [Serializable] public class LayoutItem { public string asset; public float[] position; public float[] rotation; }
    [Serializable] public class Layout { public string area; public LayoutItem[] items; }

    public static class SilentSemesterEnvMenu
    {
        static string SelectedFolder()
        {
            var p = Selection.activeObject ? AssetDatabase.GetAssetPath(Selection.activeObject) : null;
            if (string.IsNullOrEmpty(p) || !AssetDatabase.IsValidFolder(p))
            {
                EditorUtility.DisplayDialog("Silent Semester", "Select the Environment folder in the Project window first.", "OK");
                return null;
            }
            return p;
        }

        [MenuItem("Tools/Silent Semester/Environment/Build Materials (Selected Folder)")]
        static void BuildMaterials()
        {
            var root = SelectedFolder();
            if (root == null) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var matDir = root + "/Materials";
            if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(root, "Materials");
            var manifest = new Dictionary<string, EnvMaterialInfo>();
            var mpath = root + "/Env_Materials.json";
            if (File.Exists(mpath))
                foreach (var m in JsonUtility.FromJson<EnvMaterialList>(File.ReadAllText(mpath)).materials) manifest[m.name] = m;

            var made = new Dictionary<string, Material>();
            int models = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null || !Path.GetFileName(path).StartsWith("SM_") && !Path.GetFileName(path).StartsWith("MOD_")) continue;
                foreach (var src in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                {
                    if (!made.TryGetValue(src.name, out var mat))
                    {
                        mat = GetOrCreate(matDir, src.name, shader, root, manifest);
                        made[src.name] = mat;
                    }
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name), mat);
                }
                imp.SaveAndReimport();
                models++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Silent Semester] {made.Count} shared environment materials, {models} models remapped.");
        }

        static Material GetOrCreate(string matDir, string name, Shader shader, string root, Dictionary<string, EnvMaterialInfo> manifest)
        {
            var path = matDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader) { name = name }; AssetDatabase.CreateAsset(mat, path); }
            mat.shader = shader;
            var tb = "T_" + name.Substring(2);
            var baseMap = Find(root, tb + "_BaseColor");
            var normal = Find(root, tb + "_Normal");
            var ms = Find(root, tb + "_MetallicSmoothness");
            var emis = Find(root, tb + "_Emission");
            mat.SetColor("_BaseColor", Color.white);
            if (baseMap) mat.SetTexture("_BaseMap", baseMap);
            if (normal) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            if (ms)
            {
                mat.SetTexture("_MetallicGlossMap", ms);
                mat.SetFloat("_Smoothness", 1f);
                mat.SetFloat("_SmoothnessTextureChannel", 0f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            manifest.TryGetValue(name, out var info);
            if (emis)
            {
                float k = info != null && info.emissionIntensity > 0 ? info.emissionIntensity : 1f;
                mat.SetTexture("_EmissionMap", emis);
                mat.SetColor("_EmissionColor", Color.white * k);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (info != null && info.transparent)
            {
                mat.SetFloat("_Surface", 1f);        // Transparent
                mat.SetFloat("_Blend", 0f);          // Alpha
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D Find(string root, string texName)
        {
            foreach (var g in AssetDatabase.FindAssets(texName + " t:Texture2D", new[] { root }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == texName) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            return null;
        }

        [MenuItem("Tools/Silent Semester/Environment/Create Prefabs (Selected Folder)")]
        static void CreatePrefabs()
        {
            var root = SelectedFolder();
            if (root == null) return;
            int count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var name = Path.GetFileNameWithoutExtension(path);
                if (!name.StartsWith("SM_") && !name.StartsWith("MOD_")) continue;
                var rel = Path.GetDirectoryName(path).Replace('\\', '/').Substring(root.Length).TrimStart('/');
                var dir = root + "/Prefabs" + (rel.Length > 0 ? "/" + rel : "");
                EnsureFolder(dir);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.SaveAsPrefabAsset(inst, dir + "/PF_" + name + ".prefab");
                UnityEngine.Object.DestroyImmediate(inst);
                count++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Silent Semester] Created {count} prefabs under {root}/Prefabs");
        }

        static void EnsureFolder(string dir)
        {
            var parts = dir.Split('/');
            var cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                var next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        [MenuItem("Tools/Silent Semester/Environment/Build Area From Selected Layout")]
        static void BuildArea()
        {
            var ta = Selection.activeObject as TextAsset;
            if (ta == null)
            {
                EditorUtility.DisplayDialog("Silent Semester", "Select a Layout_<Area>.json file in the Project window first.", "OK");
                return;
            }
            var layout = JsonUtility.FromJson<Layout>(ta.text);
            var parent = new GameObject("Area_" + layout.area);
            Undo.RegisterCreatedObjectUndo(parent, "Build area");
            var cache = new Dictionary<string, GameObject>();
            int missing = 0;
            foreach (var it in layout.items)
            {
                if (!cache.TryGetValue(it.asset, out var src))
                {
                    src = FindAsset("PF_" + it.asset, "t:Prefab") ?? FindAsset(it.asset, "t:Model");
                    cache[it.asset] = src;
                }
                if (src == null) { missing++; continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent.transform);
                go.transform.localPosition = new Vector3(it.position[0], it.position[1], it.position[2]);
                var layoutRot = new Quaternion(it.rotation[0], it.rotation[1], it.rotation[2], it.rotation[3]);
                // Blender FBX meshes import with +90 X rotation facing +X/+Z, while Layout_*.json
                // assumes Blender's converted -X/-Z span (180 deg around Unity Y).
                go.transform.localRotation = layoutRot * Quaternion.Euler(0f, 180f, 0f) * go.transform.localRotation;
            }
            Selection.activeGameObject = parent;
            Debug.Log($"[Silent Semester] Built {layout.area}: {layout.items.Length - missing} pieces" + (missing > 0 ? $", {missing} assets not found" : ""));
        }

        static GameObject FindAsset(string name, string filter)
        {
            foreach (var g in AssetDatabase.FindAssets(name + " " + filter))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<GameObject>(p);
            }
            return null;
        }
    }
}
