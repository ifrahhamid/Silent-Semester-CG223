using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SilentSemester.EditorTools
{
    /// <summary>
    /// One-click build automation for Windows (.exe), WebGL (HTML5), and Android (.apk).
    /// Outputs strictly to D:\unityprojects\SemesterprojectGP\Builds\ so C: drive stays free.
    /// </summary>
    public static class SilentSemesterBuildTools
    {
        private static string[] GetEnabledScenes()
        {
            var list = new List<string>();
            foreach (var s in EditorBuildSettings.scenes)
                if (s.enabled) list.Add(s.path);
            return list.ToArray();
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
            ReportResult("Windows x64", BuildPipeline.BuildPlayer(opts), opts.locationPathName);
        }

        [MenuItem("Tools/Silent Semester/Build WebGL (HTML5)")]
        public static void BuildWebGL()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog("WebGL Module Not Installed",
                    "WebGL Build Support is not installed for Unity 6000.3.24f1.\n\n" +
                    "Open Unity Hub -> Installs -> 6000.3.24f1 (gear icon) -> Add Modules -> check 'WebGL Build Support' -> Install, then run this menu item again.",
                    "OK");
                return;
            }

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;

            string dir = Path.GetFullPath("Builds/SilentSemester_WebGL");
            Directory.CreateDirectory(dir);
            var opts = new BuildPlayerOptions
            {
                scenes = GetEnabledScenes(),
                locationPathName = dir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };
            ReportResult("WebGL", BuildPipeline.BuildPlayer(opts), dir);
        }

        [MenuItem("Tools/Silent Semester/Build Android (.apk)")]
        public static void BuildAndroidApk()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                EditorUtility.DisplayDialog("Android Module Not Installed",
                    "Android Build Support is not installed for Unity 6000.3.24f1.\n\n" +
                    "Open Unity Hub -> Installs -> 6000.3.24f1 (gear icon) -> Add Modules -> check 'Android Build Support' (plus OpenJDK and Android SDK & NDK Tools) -> Install, then run this menu item again.",
                    "OK");
                return;
            }

            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.airuniversity.silentsemester");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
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
            ReportResult("Android APK", BuildPipeline.BuildPlayer(opts), apkPath);
        }

        private static void ReportResult(string label, BuildReport report, string outPath)
        {
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Silent Semester] {label} build SUCCEEDED -> {outPath} ({report.summary.totalSize / (1024f * 1024f):F1} MB)");
            }
            else
            {
                Debug.LogError($"[Silent Semester] {label} build FAILED ({report.summary.result}) | Errors={report.summary.totalErrors}");
            }
        }
    }
}
