using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SilentSemester.EditorTools
{
    /// <summary>
    /// One-click build automation for Windows (.exe), Android (.apk), and WebGL (HTML5).
    /// Outputs strictly to D:\unityprojects\SemesterprojectGP\Builds\ and copies ready-to-submit
    /// packages straight into Deliverables_A_243374_SilentSemester\ so C: drive stays free.
    /// </summary>
    public static class SilentSemesterBuildTools
    {
        private static string DeliverablesDir => Path.GetFullPath("Deliverables_A_243374_SilentSemester");

        private static string[] GetEnabledScenes()
        {
            var list = new List<string>();
            foreach (var s in EditorBuildSettings.scenes)
                if (s.enabled) list.Add(s.path);
            return list.ToArray();
        }

        [MenuItem("Tools/Silent Semester/Build BOTH (Android APK + WebGL)")]
        public static void BuildBothAndroidAndWebGL()
        {
            bool apkOk = BuildAndroidApkInternal(showDialog: false);
            bool webOk = BuildWebGLInternal(showDialog: false);

            string summary = $"Android APK: {(apkOk ? "SUCCEEDED" : "FAILED")}\nWebGL HTML5: {(webOk ? "SUCCEEDED" : "FAILED")}\n\nOutputs copied to:\n{DeliverablesDir}";
            File.WriteAllText(Path.GetFullPath("Builds/last_build_summary.txt"), summary);
            EditorUtility.DisplayDialog("Silent Semester Builds Finished", summary, "OK");
        }

        [MenuItem("Tools/Silent Semester/Build Windows (.exe)")]
        public static void BuildWindows()
        {
            string dir = Path.GetFullPath("Builds/SilentSemester_Win64");
            Directory.CreateDirectory(dir);
            var opts = new BuildPlayerOptions
            {
                scenes = GetEnabledScenes(),
                locationPathName = Path.Combine(dir, "SilentSemester.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            ReportResult("Windows x64", BuildPipeline.BuildPlayer(opts), opts.locationPathName, showDialog: true);
        }

        [MenuItem("Tools/Silent Semester/Build WebGL (HTML5)")]
        public static void BuildWebGL()
        {
            BuildWebGLInternal(showDialog: true);
        }

        [MenuItem("Tools/Silent Semester/Build Android (.apk)")]
        public static void BuildAndroidApk()
        {
            BuildAndroidApkInternal(showDialog: true);
        }

        private static bool BuildAndroidApkInternal(bool showDialog)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                if (showDialog)
                    EditorUtility.DisplayDialog("Android Module Not Installed",
                        "Android Build Support is not loaded in Unity 6000.3.24f1. Please install it in Unity Hub and restart Unity.", "OK");
                return false;
            }

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.airuniversity.silentsemester");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = false;

            string dir = Path.GetFullPath("Builds/SilentSemester_Android");
            Directory.CreateDirectory(dir);
            string apkPath = Path.Combine(dir, "A_243374_PROJECT_SilentSemester.apk");
            var opts = new BuildPlayerOptions
            {
                scenes = GetEnabledScenes(),
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            bool ok = ReportResult("Android APK", report, apkPath, showDialog);
            if (ok && File.Exists(apkPath))
            {
                Directory.CreateDirectory(DeliverablesDir);
                File.Copy(apkPath, Path.Combine(DeliverablesDir, "A_243374_PROJECT_SilentSemester.apk"), overwrite: true);
                Debug.Log("[Silent Semester] Copied APK into Deliverables_A_243374_SilentSemester!");
            }
            return ok;
        }

        private static bool BuildWebGLInternal(bool showDialog)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                if (showDialog)
                    EditorUtility.DisplayDialog("WebGL Module Not Installed",
                        "Web Build Support is not loaded in Unity 6000.3.24f1. Please install it in Unity Hub and restart Unity.", "OK");
                return false;
            }

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;

            string dir = Path.GetFullPath("Builds/SilentSemester_WebGL");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            var opts = new BuildPlayerOptions
            {
                scenes = GetEnabledScenes(),
                locationPathName = dir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            bool ok = ReportResult("WebGL", report, dir, showDialog);
            if (ok && Directory.Exists(dir))
            {
                Debug.Log("[Silent Semester] WebGL build ready at " + dir);
            }
            return ok;
        }

        private static bool ReportResult(string label, BuildReport report, string outPath, bool showDialog)
        {
            if (report.summary.result == BuildResult.Succeeded)
            {
                string msg = $"{label} build SUCCEEDED!\nOutput: {outPath}\nSize: {report.summary.totalSize / (1024f * 1024f):F1} MB";
                Debug.Log("[Silent Semester] " + msg);
                if (showDialog) EditorUtility.DisplayDialog("Build Succeeded", msg, "OK");
                return true;
            }
            else
            {
                string msg = $"{label} build FAILED ({report.summary.result}) | Errors={report.summary.totalErrors}";
                Debug.LogError("[Silent Semester] " + msg);
                if (showDialog) EditorUtility.DisplayDialog("Build Failed", msg, "OK");
                return false;
            }
        }
    }
}
