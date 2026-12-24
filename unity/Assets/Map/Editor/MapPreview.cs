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
            foreach (var picture in MapSetup.Pictures)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(picture);
                Debug.Log($"Map: {picture} is {texture.width} x {texture.height}, {texture.format}");
                if (texture.width > 256 && EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android && !texture.format.ToString().StartsWith("ASTC"))
                    throw new BuildFailedException($"Map: {picture} would be uncompressed on a phone; run Game > Map > Set Up Map Scene");
            }
            var before = PlayerSettings.enableFrameTimingStats;
            PlayerSettings.enableFrameTimingStats = true;   // only here: the tour shows the graphics card's own time
            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { MapSetup.ScenePath },
                    locationPathName = path,
                    target = BuildTarget.Android,
                    options = BuildOptions.None,
                    extraScriptingDefines = new[] { "MAP_TOUR" }
                });
            }
            finally
            {
                PlayerSettings.enableFrameTimingStats = before;
            }
            var result = report.summary;
            Debug.Log($"Map: preview build {result.result}, {path}, {result.totalSize} bytes, {result.totalTime}");
            if (result.result != BuildResult.Succeeded)
                throw new BuildFailedException("Map preview build failed");
        }
    }
}
