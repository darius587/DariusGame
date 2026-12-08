using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Zhuzbai.Platformer.Editor
{
    internal static class AndroidReleaseBuild
    {
        [MenuItem("Tools/Zhuzbai/Android/Build Signed Release AAB")]
        public static void BuildBundle() => Build(true);

        [MenuItem("Tools/Zhuzbai/Android/Build Signed Release APK")]
        public static void BuildApk() => Build(false);

        private static void Build(bool bundle)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Switch the active platform to Android first.");
            if (!PlayerSettings.Android.useCustomKeystore)
                throw new InvalidOperationException("Select the authorized upload keystore under Android Publishing Settings.");

            bool restoreBundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
                EditorUserBuildSettings.buildAppBundle = bundle;
                Directory.CreateDirectory("build/Release");
                string output = "build/Release/DariusGame-1.1.0." + (bundle ? "aab" : "apk");
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                    locationPathName = output,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("Android release build failed: " + report.summary.result);
                Debug.Log("Android release built: " + output);
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = restoreBundle;
            }
        }
    }
}
