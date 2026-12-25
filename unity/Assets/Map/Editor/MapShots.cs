// Game > Map > Take Pictures (#138): the Map scene seen as in Yusf's renders (art/map/fantasy/3d/unity-test),
// saved in unity/Logs/Map/high and light (git ignores it). In batch mode, with graphics:
//   Unity.exe -batchmode -quit -projectPath unity -executeMethod Game.Map.EditorTools.MapShots.Run
using System.IO;
using System.Linq;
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

        /// <summary>The town of every land, and the capital it could be, each with its largest army: unity/Logs/Map/towns.</summary>
        [MenuItem("Game/Map/Take Pictures Of Every Town")]
        public static void EveryTown()
        {
            EditorSceneManager.OpenScene(MapSetup.ScenePath, OpenSceneMode.Single);
            var dressing = Object.FindAnyObjectByType<MapDressing>();
            if (!dressing.Built) dressing.Build();
            var before = QualitySettings.GetQualityLevel();
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Map", "towns"));
            Directory.CreateDirectory(folder);
            var cam = Camera.main;
            MapQuality.Use(MapQuality.Level.High, cam);
            var owners = Match(dressing, true);
            dressing.Marks.Settled = true;
            foreach (var capital in new[] { false, true })
            {
                foreach (var (land, player) in owners) dressing.Live(land, new LandLife(MapView.PlayerColours[(player + 6) % 6], capital, 3, capital ? "mirell" : null));
                dressing.ShowLives();
                dressing.Marks.Step(100);
                foreach (var land in owners.Keys)
                {
                    See(dressing, cam, land, capital);
                    Shoot(cam, Path.Combine(folder, $"{(capital ? "capital" : "town")}-{land}.png"), 960, 540);
                }
            }
            MapQuality.Use(MapQuality.Level.High, cam);
            QualitySettings.SetQualityLevel(before, true);
            Debug.Log("Map: pictures of every town saved in " + folder);
        }

        // As the game's camera comes down to a land.
        private static void See(MapDressing dressing, Camera cam, string land, bool capital, float at_least = 0)
        {
            var site = dressing.SiteOf(land, capital);
            var box = Towns.Seen(site, capital, dressing.On);
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Clamp(Mathf.Max(box.height + 0.1f, at_least), MapCamera.Lowest, MapCamera.Highest) / 2;
            cam.transform.rotation = Quaternion.Euler(SeenLands.Turn, 0, 0);
            cam.transform.position = MapView.Place(box.center);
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
            // The same two views with a match on it: six players, one land chosen, and the lands next to it open.
            Match(dressing, true);
            Shoot(cam, Path.Combine(folder, "match-zoomed.png"));
            cam.orthographicSize = 6.0f;
            cam.transform.position = pos;
            Shoot(cam, Path.Combine(folder, "match.png"));
            // Red and pink side by side on the snow: the two players' colours that are hardest to tell apart there.
            foreach (var (land, player) in new[] { ("frosthold", 0), ("icewall", 5), ("whitefang", 1) }) dressing.Marks.Own(land, MapView.PlayerColours[player]);
            dressing.Marks.Step(100);
            Shoot(cam, Path.Combine(folder, "match-snow.png"));
            Match(dressing, true, new[] { "midvale", "goldfield", "wheatmoor", "highmeadow", "greystone" }, "midvale");
            Shoot(cam, Path.Combine(folder, "match-choose.png"));
            // After the split: natural ground, and one player's towns with their armies.
            var owners = Match(dressing, true);
            dressing.Marks.Settled = true;
            var army = 0;
            foreach (var (land, player) in owners)
            {
                if (player == 0) dressing.Live(land, new LandLife(MapView.PlayerColours[0], land == "ravenwood", land == "ravenwood" ? 3 : 1 + army++ % 3, land == "ravenwood" ? "mirell" : null));
                dressing.Marks.Look(land, false, false, player != 0);
            }
            dressing.ShowLives();
            dressing.Marks.Step(100);
            Shoot(cam, Path.Combine(folder, "own-lands.png"));
            See(dressing, cam, "ravenwood", true);
            Shoot(cam, Path.Combine(folder, "own-capital.png"));
            Say("capital");
            foreach (var land in owners.Where(o => o.Value == 0 && o.Key != "ravenwood").Select(o => o.Key).Take(3))
            {
                See(dressing, cam, land, false);
                Shoot(cam, Path.Combine(folder, $"own-{land}.png"));
            }
            foreach (var land in owners.Keys) dressing.Live(land, null);
            dressing.ShowLives();
            dressing.Marks.Settled = false;
            Match(dressing, false);
            cam.transform.SetPositionAndRotation(pos, rot);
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

        /// <summary>Lands shared out between six players, the same every time; or nobody's again.</summary>
        private static System.Collections.Generic.Dictionary<string, int> Match(MapDressing dressing, bool on, string[] open = null, string chosen = null)
        {
            var owners = new System.Collections.Generic.Dictionary<string, int>();
            var lands = dressing.Grid.Lands.Skip(1).OrderBy(l => l, System.StringComparer.Ordinal).ToArray();
            var middle = lands.ToDictionary(l => l, l => Find(GameObject.Find("Map").transform, l + "-label").position);
            var capitals = new System.Collections.Generic.List<string> { "ravenwood" };   // then each time the land furthest from the others'
            while (capitals.Count < MapView.PlayerColours.Length) capitals.Add(lands.OrderByDescending(l => capitals.Min(c => (middle[c] - middle[l]).sqrMagnitude)).First());
            foreach (var land in lands)
            {
                var player = Enumerable.Range(0, capitals.Count).OrderBy(i => (middle[capitals[i]] - middle[land]).sqrMagnitude).First();
                var free = open != null && System.Array.IndexOf(open, land) >= 0 || (middle[capitals[player]] - middle[land]).magnitude > 3.1f;
                owners[land] = on && !free ? player : -1;
                dressing.Marks.Own(land, on && !free ? MapView.PlayerColours[player] : null);
                dressing.Marks.Look(land, open != null && System.Array.IndexOf(open, land) >= 0, land == chosen, open != null && System.Array.IndexOf(open, land) < 0);
            }
            dressing.Marks.Step(100);
            return owners;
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

        private static void Shoot(Camera cam, string path, int wide = 1920, int high = 1080)
        {
            var rt = new RenderTexture(wide, high, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(wide, high, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, wide, high), 0, 0);
            img.Apply();
            File.WriteAllBytes(path, img.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(img);
        }
    }
}
