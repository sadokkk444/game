// Builds the Android app from the command line (#131), from the repo root:
//   "<Unity 6000.3.30f1>/Editor/Unity.exe" -batchmode -quit -projectPath unity -buildTarget Android
//       -executeMethod Game.Build.AndroidBuild.Apk -logFile -
// The APK goes to unity/Builds/game.apk, which git ignores. It is signed with Unity's debug key:
// the release key for Google Play comes later and is never committed.
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Build
{
    public static class AndroidBuild
    {
        const string Path = "Builds/game.apk";

        public static void Apk()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            var size = summary.result == BuildResult.Succeeded ? new System.IO.FileInfo(Path).Length / (1024 * 1024) : 0;
            Debug.Log($"Android build: {summary.result}, {Path} {size} MB, {summary.totalTime}");
            if (summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
