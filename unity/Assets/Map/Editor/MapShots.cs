// Game > Map > Take Pictures (#138): the Map scene seen as in Yusf's renders (art/map/fantasy/3d/unity-test),
// saved in unity/Logs/Map/high and light (git ignores it). In batch mode, with graphics:
//   Unity.exe -batchmode -quit -projectPath unity -executeMethod Game.Map.EditorTools.MapShots.Run
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Map.EditorTools
{
    public static class MapShots
    {
        [MenuItem("Game/Map/Take Pictures")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(MapSetup.ScenePath, OpenSceneMode.Single);
            var dressing = Object.FindAnyObjectByType<MapDressing>();
            if (dressing != null && !dressing.Built) dressing.Build();
            if (dressing != null)
                Debug.Log($"Map: {dressing.PropCount} trees and rocks, {dressing.BoulderCount} boulders, built in {dressing.BuildSeconds:0.00} s");

            var before = QualitySettings.GetQualityLevel();
            foreach (var level in new[] { MapQuality.Level.High, MapQuality.Level.Light })
            {
                var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Map", level.ToString().ToLowerInvariant()));
                Directory.CreateDirectory(folder);
                Take(dressing, level, folder);
                Debug.Log("Map: pictures saved in " + folder);
            }
            MapQuality.Use(MapQuality.Level.High, Camera.main);
            QualitySettings.SetQualityLevel(before, true);
        }

        /// <summary>The scene made again and seen at once, in one start of Unity.</summary>
        public static void SetupAndRun()
        {
            MapSetup.Run();
            Run();
        }

        private static void Take(MapDressing dressing, MapQuality.Level level, string folder)
        {
            var cam = Camera.main;
            var map = GameObject.Find("Map").transform;
            var (pos, rot) = (cam.transform.position, cam.transform.rotation);
            MapQuality.Use(level, cam);
            void Say(string view)
            {
                var (lands, props) = dressing.Triangles();
                Debug.Log($"Map: {level} {view}: {lands} triangles of land, {props} of trees and stones");
            }
            Shoot(cam, Path.Combine(folder, "map.png"));
            Say("whole map");
            cam.orthographicSize = 2.4f;
            cam.transform.position = new Vector3(-4.6f, 0.3f, 0.6f) - cam.transform.forward * 14f;
            Shoot(cam, Path.Combine(folder, "zoomed.png"));
            Say("zoomed in");
            cam.orthographicSize = 6.0f;
            cam.orthographic = false;
            cam.fieldOfView = 35f;
            Close(cam, map, "icewall", new Vector3(0.6f, 2.6f, -4.2f), new Vector3(0f, 0f, -0.4f), Path.Combine(folder, "close-icewall.png"));
            Close(cam, map, "pearlport", new Vector3(-1.5f, 2.2f, -3.2f), new Vector3(0.8f, 0f, 0f), Path.Combine(folder, "coast-pearlport.png"));
            Close(cam, map, "blackmarsh", new Vector3(-0.4f, 2.0f, -2.6f), new Vector3(0f, 0f, 0.2f), Path.Combine(folder, "swamp-blackmarsh.png"));
            Close(cam, map, "midvale", new Vector3(-0.4f, 1.9f, -2.4f), new Vector3(0f, 0f, 0.2f), Path.Combine(folder, "vale-midvale.png"));
            Say("vale");
            Close(cam, map, "mirage", new Vector3(0.9f, 0.9f, -3.0f), new Vector3(0.3f, -0.05f, -0.9f), Path.Combine(folder, "cliffs-mirage.png"));
            cam.transform.position = new Vector3(-6.25f, 2.65f, -1.95f);
            cam.transform.LookAt(new Vector3(-6.95f, 0.36f, 1.6f));
            Shoot(cam, Path.Combine(folder, "forest.png"));
            Say("forest");
            cam.transform.position = new Vector3(2.79f, 1.85f, -8.59f);
            cam.transform.LookAt(new Vector3(1.35f, 0.31f, -5.24f));
            Shoot(cam, Path.Combine(folder, "sails.png"));
            cam.orthographic = true;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        private static void Close(Camera cam, Transform map, string land, Vector3 from, Vector3 lookOffset, string path)
        {
            var label = Find(map, land + "-label").position;
            cam.transform.position = label + from;
            cam.transform.LookAt(label + lookOffset);
            Shoot(cam, path);
        }

        private static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform child in t)
            {
                var found = Find(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private static void Shoot(Camera cam, string path)
        {
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            img.Apply();
            File.WriteAllBytes(path, img.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(img);
        }
    }
}
