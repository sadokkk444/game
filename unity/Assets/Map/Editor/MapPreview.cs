using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Map.EditorTools
{
    // Inspect the actual map on a device without changing the scenes in the game's build settings. The app goes round the map by
    // itself and shows how fast the phone drew it (Scripts/MapTour.cs).
    public static class MapPreview
    {
        [MenuItem("Game/Map/Build Android Map Preview")]
        public static void Apk()
        {
            const string path = "Builds/map-preview.apk";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MapSetup.ScenePath },
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { "MAP_TOUR" }
            });
            var result = report.summary;
            Debug.Log($"Map: preview build {result.result}, {path}, {result.totalSize} bytes, {result.totalTime}");
            if (result.result != BuildResult.Succeeded)
                throw new BuildFailedException("Map preview build failed");
        }
    }
}
