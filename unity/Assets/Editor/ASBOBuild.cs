#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ASBO.EditorTools
{
    /// <summary>Android test builds (APK for side-loading), driven from the menu or the job runner.</summary>
    public static class ASBOBuild
    {
        const string Scene = "Assets/Scenes/AbbotsWend_Test.unity", Out = "Builds/ASBO_test.apk";

        [MenuItem("ASBO/Build/Check Android Setup")]
        public static void Check()
        {
            bool ok = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);
            string sdk = "?", ndk = "?", jdk = "?";
            var t = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditor.Android.AndroidExternalToolsSettings")).FirstOrDefault(x => x != null);
            if (t != null)
            {
                string P(string n) { var p = t.GetProperty(n, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public); return p != null ? (string)p.GetValue(null) : "n/a"; }
                sdk = P("sdkRootPath"); ndk = P("ndkRootPath"); jdk = P("jdkRootPath");
            }
            Debug.Log($"[ASBO] android supported={ok} active={EditorUserBuildSettings.activeBuildTarget} sdk='{sdk}' ndk='{ndk}' jdk='{jdk}'");
        }

        [MenuItem("ASBO/Build/Android APK (test)")]
        /// <summary>Back to the PC target (after an Android switch).</summary>
        public static void SwitchPc()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            Debug.Log("[ASBO] target: " + EditorUserBuildSettings.activeBuildTarget);
        }
        public static void BuildApk()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                // the player scripts must be compiled for Android first: switch, then run again after the reload
                Debug.Log("[ASBO] switching to Android, apk build queued after the reload");
                File.WriteAllText("Library/asbo_job.txt", "call ASBO.EditorTools.ASBOBuild.BuildApk");
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                return;
            }
            var nt = NamedBuildTarget.Android;
            PlayerSettings.SetScriptingBackend(nt, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true; PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.overrideTextureCompression = OverrideTextureCompression.ForceFastCompressor; // quicker test builds
            EditorUserBuildSettings.overrideMaxTextureSize = 1024; // phones: the character system ships 4K maps; 1K is plenty at this view distance
            Directory.CreateDirectory("Builds");
            var opts = new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = Out, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None };
            Debug.Log("[ASBO] build starting");
            var rep = BuildPipeline.BuildPlayer(opts);
            var s = rep.summary;
            Debug.Log($"[ASBO] build {s.result}: {s.totalSize / 1048576f:F1} MB in {s.totalTime.TotalMinutes:F1} min, {s.totalErrors} errors, {s.totalWarnings} warnings -> {Out}");
            foreach (var st in rep.steps) foreach (var m in st.messages) if (m.type == LogType.Error || m.type == LogType.Exception) Debug.Log("[ASBO] build error: " + m.content);
            File.WriteAllText("Builds/last_build.txt", $"{s.result} {s.totalSize} {s.totalTime.TotalMinutes:F1} {s.totalErrors}\n");
        }

        /// <summary>The PC version (Windows, 64-bit): Builds/PC/ASBO.exe, full-size textures, controller and mouse/keyboard.</summary>
        [MenuItem("ASBO/Build/Windows PC")]
        public static void BuildPc()
        {
            const string outPc = "Builds/PC/ASBO.exe";
            bool ok = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            Debug.Log($"[ASBO] windows supported={ok}");
            if (!ok) { File.WriteAllText("Builds/last_build.txt", "NoWindowsSupport 0 0 1\n"); return; }
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x); // quick to build; IL2CPP later for release
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.defaultIsNativeResolution = true; PlayerSettings.runInBackground = false;
            PlayerSettings.resizableWindow = true;
            EditorUserBuildSettings.overrideMaxTextureSize = 2048; // PC: sharper than phones, and keeps the data files well under 2 GB each
            Directory.CreateDirectory("Builds/PC");
            var opts = new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = outPc, target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone, options = System.Environment.GetEnvironmentVariable("ASBO_DEV") == "1" || File.Exists("Builds/pc_dev") ? BuildOptions.Development : BuildOptions.None };
            Debug.Log("[ASBO] pc build starting");
            var rep = BuildPipeline.BuildPlayer(opts);
            var s = rep.summary;
            Debug.Log($"[ASBO] pc build {s.result}: {s.totalSize / 1048576f:F1} MB in {s.totalTime.TotalMinutes:F1} min, {s.totalErrors} errors -> {outPc}");
            foreach (var st in rep.steps) foreach (var m in st.messages) if (m.type == LogType.Error || m.type == LogType.Exception) Debug.Log("[ASBO] build error: " + m.content);
            File.WriteAllText("Builds/last_build.txt", $"{s.result} {s.totalSize} {s.totalTime.TotalMinutes:F1} {s.totalErrors} pc\n");
        }
    }
}
#endif
