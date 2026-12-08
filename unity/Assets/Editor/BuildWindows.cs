#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace UNTAMED.Editor
{
    public static class BuildAndroid
    {
        public static void Build()
        {
            Configure();
            Directory.CreateDirectory("Build/Android");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = "Build/Android/UNTAMED.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.Exception("Android build failed: " + report.summary.result);
            Debug.Log("UNTAMED APK created: " + report.summary.totalSize + " bytes");
        }

        static void Configure()
        {
            PlayerSettings.productName = "UNTAMED";
            PlayerSettings.companyName = "Jayden1337";
            PlayerSettings.applicationIdentifier = "com.jayden1337.untamed";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = Android最低();
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildType = AndroidBuildType.Debug;
        }

        static Android最低() { return Android最低Api(); }
        static AndroidSdkVersions Android最低Api() { return AndroidSdkVersions.AndroidApiLevel23; }
    }

    public static class BuildWindows
    {
        public static void Build()
        {
            PlayerSettings.productName = "UNTAMED";
            Directory.CreateDirectory("Build/Windows");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = "Build/Windows/UNTAMED.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.Exception("Windows build failed: " + report.summary.result);
        }
    }
}
#endif
