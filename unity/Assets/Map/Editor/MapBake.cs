// Game > Map > Bake (#138): works out ahead what the map needs, so that a phone only has to read it: where every tree and stone
// stands, the river, the distance to the shore, the lands' far versions (Data/map.bytes), and the light on the ground
// (Data/shade.png: the sun never moves, so neither do the shadows), how far each point is from the borders (Data/borders.png), and
// where a town and its army have room on each land (#148). Run it after lands.glb, props.json, river.json, towns.json, biomes.png or peaks.png
// change; a test says so when it was forgotten. The spots are Yusf's (art/map/fantasy/3d), same seeds, so the map
// looks the same every time. In batch mode: -executeMethod Game.Map.EditorTools.MapBake.Run
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Game.Map.EditorTools
{
    public static class MapBake
    {
        public const string File = MapSetup.Folder + "/Data/map.bytes";
        public const string Shade = MapSetup.Folder + "/Data/shade.png", Borders = MapSetup.Folder + "/Data/borders.png";
        public const float BorderMax = 0.5f;                 // map units; Shaders/Marks.shader has it too
        private const string PropsJson = MapSetup.Folder + "/Data/props.json", RiverJson = MapSetup.Folder + "/Data/river.json", TreesJson = MapSetup.Folder + "/Data/trees.json";
        private const string TownsJson = MapSetup.Folder + "/Data/towns.json", Biomes = MapSetup.Folder + "/Data/biomes.png", Peaks = MapSetup.Folder + "/Data/peaks.png";
        private const int BakeVersion = 6;                   // one more when this file changes what it makes
        private const float FarGround = 0.17f, FarCliff = 0.30f;   // how much of the triangles is left far away

        /// <summary>A fingerprint of everything the bake starts from.</summary>
        public static string Source()
        {
            using var sha = SHA256.Create();
            var all = new List<byte>();
            foreach (var path in new[] { MapSetup.Glb, PropsJson, RiverJson, TreesJson, TownsJson, Biomes, Peaks }) all.AddRange(sha.ComputeHash(System.IO.File.ReadAllBytes(path)));
            all.Add(BakeVersion);
            return System.BitConverter.ToString(sha.ComputeHash(all.ToArray())).Replace("-", "").Substring(0, 24);
        }

        [MenuItem("Game/Map/Bake")]
        public static void Run()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(MapSetup.Glb), Vector3.zero, Quaternion.Euler(0, 180, 0));
            try
            {
                map.name = "Map";
                var grid = LandGrid.From(map.transform);
                var file = new MapFile { Source = Source(), Grid = grid };
                var path = River(file);
                var pictures = new Pictures();
                file.Sprites = pictures.All;
                var props = Spots(grid, path, pictures);
                file.TreesAndRocks = props.Count;
                Banks(props, path, grid, pictures);
                file.Boulders = Boulders(props, map.transform, pictures);
                for (var i = 0; i < MapDressing.Ships.Length; i++) props.AddRange(pictures.Ship(i));
                file.Props = props.OrderByDescending(p => p.At.z).ToArray();
                InTheHillsShadow(file);
                Coast(file);
                file.Lands = FarLands(map.transform);
                Sites(file, map.transform, path);
                Edges(map.transform, file);
                See(file);
                System.IO.File.WriteAllBytes(File, file.Write());
                Light(file);
                int far = file.Lands.Sum(l => l.Triangles.Sum(t => t.Length / 3)), near = map.GetComponentsInChildren<MeshFilter>().Sum(f => (int)(f.sharedMesh.triangles.Length / 3));
                Debug.Log($"Map: baked in {watch.Elapsed.TotalSeconds:0.0} s: {file.TreesAndRocks} trees and rocks, {file.Boulders} boulders, {file.Props.Length} props in all, "
                    + $"lands {near} -> {far} triangles, map.bytes {new FileInfo(File).Length / 1024} KB, shade.png {new FileInfo(Shade).Length / 1024} KB");
            }
            finally
            {
                Object.DestroyImmediate(map);
            }
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------ the river

        private readonly struct RiverPoint
        {
            public readonly Vector3 At;
            public readonly float Half;
            public RiverPoint(Vector3 at, float half) { At = at; Half = half; }
        }

        private static float Number(Match m, int group) => float.Parse(m.Groups[group].Value, CultureInfo.InvariantCulture);

        /// <summary>A ribbon along the river's path at its water level (river.json: map x, y, water level, half-width).</summary>
        private static List<RiverPoint> River(MapFile file)
        {
            var path = new List<RiverPoint>();
            foreach (Match m in Regex.Matches(System.IO.File.ReadAllText(RiverJson), @"\[(-?[\d.]+),(-?[\d.]+),(-?[\d.]+),(-?[\d.]+)\]"))
                path.Add(new RiverPoint(MapDressing.FromMap(Number(m, 1), Number(m, 2), Number(m, 3) + 0.004f), Number(m, 4) / 40f));   // the banks of the land cut its edge
            var corners = new List<Vector3>();
            var uv = new List<Vector2>();
            var along = 0f;
            for (var i = 0; i < path.Count; i++)
            {
                var dir = path[Mathf.Min(i + 1, path.Count - 1)].At - path[Mathf.Max(i - 1, 0)].At;
                dir.y = 0;
                dir.Normalize();
                var side = new Vector3(-dir.z, 0, dir.x);
                if (i > 0) along += Vector3.Distance(path[i].At, path[i - 1].At);
                corners.Add(path[i].At - side * path[i].Half);
                corners.Add(path[i].At + side * path[i].Half);
                uv.Add(new Vector2(0, along));
                uv.Add(new Vector2(1, along));
            }
            (file.RiverCorners, file.RiverUv) = (corners.ToArray(), uv.ToArray());
            return path;
        }

        private static bool OnRiver(List<RiverPoint> path, Vector3 p)
        {
            for (var i = 1; i < path.Count; i++)
            {
                Vector2 a = new(path[i - 1].At.x, path[i - 1].At.z), b = new(path[i].At.x, path[i].At.z), q = new(p.x, p.z);
                var half = Mathf.Max(path[i - 1].Half, path[i].Half);
                if (q.x < Mathf.Min(a.x, b.x) - half || q.x > Mathf.Max(a.x, b.x) + half || q.y < Mathf.Min(a.y, b.y) - half || q.y > Mathf.Max(a.y, b.y) + half) continue;
                var ab = b - a;
                var t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
                if ((a + ab * t - q).magnitude < Mathf.Lerp(path[i - 1].Half, path[i].Half, t)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------ trees and stones

        private static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        /// <summary>The pictures in Data/trees.png, as art/map/fantasy/3d/props/pack.py lists them.</summary>
        private sealed class Pictures
        {
#pragma warning disable 0649   // filled from the file
            [System.Serializable] private sealed class List { public One[] sprites; }
            [System.Serializable] private sealed class One { public string kind; public float u, v, w, h, x, y, width, height; }
#pragma warning restore 0649
            public readonly PropSprite[] All;

            public Pictures() => All = JsonUtility.FromJson<List>(System.IO.File.ReadAllText(TreesJson)).sprites.Select(s => new PropSprite
            {
                Kind = s.kind, Uv = new Rect(s.u, s.v, s.w, s.h), Low = new Vector2(s.x, s.y), Size = new Vector2(s.width, s.height),
                Sways = !(s.kind.EndsWith("crag") || s.kind is "rock" or "ship" or "wake"),
            }).ToArray();

            /// <summary>A ship, and the foam behind it, which is drawn first.</summary>
            public IEnumerable<Prop> Ship(int number)
            {
                var (x, z, _, size) = MapDressing.Ships[number];
                byte plain = (byte)Mathf.RoundToInt(255 * PropSprite.Plain);
                foreach (var kind in new[] { "wake", "ship" })
                    yield return new Prop { Sprite = (byte)Enumerable.Range(0, All.Length).Where(i => All[i].Kind == kind).ElementAt(number), At = new Vector3(x, MapDressing.SeaLevel, z), Wide = size, Tall = size, Tint = new Color32(plain, plain, plain, 255) };
            }

            public Prop Make(string kind, System.Random r, Vector3 at, float wide, float tall, Color? colour = null)
            {
                var of = Enumerable.Range(0, All.Length).Where(i => All[i].Kind == kind).ToArray();
                if (of.Length == 0) throw new InvalidDataException($"trees.json has no picture of a {kind}");
                // A little lighter or darker, a little warmer or cooler, so that no two neighbours look alike.
                const float vary = 0.10f;
                float light = PropSprite.Plain * (1 + Rand(r, -vary, vary)), warm = Rand(r, -vary, vary) * 0.6f;
                var c = colour ?? Color.white;
                return new Prop { Sprite = (byte)of[r.Next(of.Length)], At = at, Wide = wide, Tall = tall, Tint = new Color(c.r * light * (1 + warm), c.g * light, c.b * light * (1 - warm)) };
            }
        }

        /// <summary>What kind of ground each land has, from the game's map data.</summary>
        private static Dictionary<string, string> Terrains()
        {
            var data = System.IO.File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data", "fantasy", "governorates.json")));
            return Regex.Matches(data, "\"id\":\\s*\"([a-z-]+)\"[^}]*}[^}]*\"terrain\":\\s*\"(\\w+)\"").ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        }

        /// <summary>The spots of props.json, per kind [map x, map y, size]. What grows there depends on the land.</summary>
        private static List<Prop> Spots(LandGrid grid, List<RiverPoint> river, Pictures pictures)
        {
            var props = new List<Prop>();
            var terrains = Terrains();
            var r = new System.Random(5);
            void Put(string kind, Vector3 at, float s)
            {
                if (!grid.Sample(at.x, at.z, out at.y, out var land) || OnRiver(river, at)) return;
                var terrain = terrains[grid.Lands[land]];
                var tree = kind is "pine" or "leafy" or "autumn";
                if (terrain == "desert" && (tree || kind == "bush")) kind = "drybush";
                else if (terrain == "swamp" && tree && r.NextDouble() < 0.7) kind = "swamp";
                else if (kind == "autumn" && r.NextDouble() < 0.6) kind = "leafy";
                else if (terrain is "plains" or "coast" or "forest" or "swamp" && kind == "crag")
                {
                    if (r.NextDouble() < 0.6) return;   // the open country is not littered with stones
                    s *= 0.75f;
                }
                props.Add(pictures.Make(kind, r, at, s * Rand(r, 0.92f, 1.08f), s * Rand(r, 0.88f, 1.12f)));
                if (terrain == "forest" && tree)       // a forest is closed: young trees between the others
                    for (int i = 0, more = r.Next(1, 3); i < more; i++)
                    {
                        var near = at + new Vector3(Rand(r, -0.09f, 0.09f), 0, Rand(r, -0.09f, 0.09f));
                        if (!grid.Sample(near.x, near.z, out near.y, out var there) || there != land || OnRiver(river, near)) continue;
                        var young = s * Rand(r, 0.6f, 0.95f);
                        props.Add(pictures.Make(r.NextDouble() < 0.3 ? "leafy" : kind, r, near, young, young * Rand(r, 0.9f, 1.1f)));
                    }
            }
            foreach (Match km in Regex.Matches(System.IO.File.ReadAllText(PropsJson), "\"(\\w+)\":\\[(\\[[^\"]*?\\])\\]"))
            foreach (Match m in Regex.Matches(km.Groups[2].Value, @"\[(-?[\d.]+),(-?[\d.]+),(-?[\d.]+)\]"))
                Put(km.Groups[1].Value, MapDressing.FromMap(Number(m, 1), Number(m, 2)), Number(m, 3));
            return props;
        }

        // The pictures have the sun on them. Those that stand in the shadow of a hill are darkened and cooled.
        private static void InTheHillsShadow(MapFile file)
        {
            var toSun = -(Quaternion.Euler(MapSetup.SunTurn) * Vector3.forward);
            var flat = new Vector2(toSun.x, toSun.z);
            var climb = toSun.y / flat.magnitude;
            flat.Normalize();
            Parallel.For(0, file.Props.Length, i =>
            {
                ref var prop = ref file.Props[i];
                float dark = 0, from = prop.At.y + 0.05f;
                for (var far = 0.04f; far < 3f && dark < 1; far += 0.02f)
                    dark = Mathf.Max(dark, Mathf.Clamp01((file.Grid.SmoothHeight(prop.At.x + flat.x * far, prop.At.z + flat.y * far) - from - climb * far) / 0.04f));
                prop.Tint = new Color32((byte)(prop.Tint.r * Mathf.Lerp(1, 0.50f, dark)), (byte)(prop.Tint.g * Mathf.Lerp(1, 0.57f, dark)), (byte)(prop.Tint.b * Mathf.Lerp(1, 0.72f, dark)), 255);
            });
        }

        // Find the actual waterline in the height field. The river mesh overlaps the banks.
        private static void Banks(List<Prop> props, List<RiverPoint> path, LandGrid grid, Pictures pictures)
        {
            var r = new System.Random(317);
            for (int i = 1; i + 1 < path.Count; i++)
            {
                var p = path[i];
                var side = Vector3.Cross(Vector3.up, path[i + 1].At - path[i - 1].At).normalized;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    if (r.NextDouble() < 0.33) continue;
                    for (float d = 0.01f; d < p.Half + 0.03f; d += 0.01f)
                    {
                        var v = p.At + side * (sign * d);
                        if (!grid.Sample(v.x, v.z, out float y, out _) || y < p.At.y) continue;
                        if (y - p.At.y > 0.035f) break;
                        v.y = y;
                        float s = Rand(r, 0.52f, 1.5f);
                        if (r.NextDouble() < 0.63) props.Add(pictures.Make("rock", r, v - side * (sign * 0.005f), 1.25f * s, 1.05f * s));
                        if (r.NextDouble() < 0.35) props.Add(pictures.Make("bush", r, v + side * (sign * 0.028f), 2.0f * s, 1.9f * s));
                        break;
                    }
                }
            }
        }

        /// <summary>Stones at the foot of the cliffs, half in the water: along the lowest row of the cliff faces, one to
        /// three each, pushed out to sea along the face.</summary>
        private static int Boulders(List<Prop> props, Transform lands, Pictures pictures)
        {
            var r = new System.Random(77);
            var places = 0;
            foreach (var renderer in lands.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                var materials = renderer.sharedMaterials;
                var toWorld = renderer.transform.localToWorldMatrix;
                var v = mesh.vertices;
                var normals = mesh.normals;
                for (var sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    if (!IsCliff(materials[sub])) continue;
                    var tri = mesh.GetTriangles(sub);
                    for (var k = 0; k < tri.Length; k += 3)
                    {
                        Vector3 a = toWorld.MultiplyPoint3x4(v[tri[k]]), b = toWorld.MultiplyPoint3x4(v[tri[k + 1]]), c = toWorld.MultiplyPoint3x4(v[tri[k + 2]]);
                        if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > 0.01f || r.NextDouble() > 0.13) continue;   // the lowest row of the face
                        var side = toWorld.MultiplyVector(normals[tri[k]]);
                        side.y = 0;
                        side.Normalize();
                        if (side.z > 0.15f) continue;   // behind the land: the camera looks from the south
                        for (int q = 0, many = 1 + r.Next(3); q < many; q++)
                        {
                            var s = Mathf.Pow(Rand(r, 0.45f, 1.15f), 2f) * 1.25f;
                            var at = new Vector3(a.x, 0.07f, a.z) + side * (Rand(r, -0.01f, 0.035f) + 0.035f * q) + new Vector3(Rand(r, -0.04f, 0.04f), 0, Rand(r, -0.04f, 0.04f));
                            props.Add(pictures.Make("rock", r, at, 2.2f * s, 2.3f * s, new Color(0.86f, 0.72f, 0.56f)));   // wet, and of the cliff's stone
                        }
                        places++;
                    }
                }
            }
            return places;
        }

        private static bool IsCliff(Material m) => m != null && m.name.StartsWith("cliff", System.StringComparison.OrdinalIgnoreCase);

        // ------------------------------------------------------------ the sea

        /// <summary>Distance from each water point to the nearest land, over CoastMax (0 on land), for the water's shallows and foam.</summary>
        private static void Coast(MapFile file)
        {
            var rect = MapDressing.CoastRect;
            int w = file.CoastWidth = Mathf.RoundToInt(rect.z / MapDressing.CoastCell), h = file.CoastDepth = Mathf.RoundToInt(rect.w / MapDressing.CoastCell);
            var d = new float[w * h];
            for (var z = 0; z < h; z++)
            for (var x = 0; x < w; x++)
                d[z * w + x] = file.Grid.Sample(rect.x + (x + 0.5f) * MapDressing.CoastCell, rect.y + (z + 0.5f) * MapDressing.CoastCell, out var y, out _) && y > 0.085f ? 0 : 1e9f;   // land under water (the river) is water
            const float D1 = 1f, D2 = 1.4142f;   // chamfer distance, two passes
            for (var z = 0; z < h; z++)
            for (var x = 0; x < w; x++)
            {
                int i = z * w + x; var v = d[i];
                if (x > 0) v = Mathf.Min(v, d[i - 1] + D1);
                if (z > 0) { v = Mathf.Min(v, d[i - w] + D1); if (x > 0) v = Mathf.Min(v, d[i - w - 1] + D2); if (x < w - 1) v = Mathf.Min(v, d[i - w + 1] + D2); }
                d[i] = v;
            }
            for (var z = h - 1; z >= 0; z--)
            for (var x = w - 1; x >= 0; x--)
            {
                int i = z * w + x; var v = d[i];
                if (x < w - 1) v = Mathf.Min(v, d[i + 1] + D1);
                if (z < h - 1) { v = Mathf.Min(v, d[i + w] + D1); if (x < w - 1) v = Mathf.Min(v, d[i + w + 1] + D2); if (x > 0) v = Mathf.Min(v, d[i + w - 1] + D2); }
                d[i] = v;
            }
            file.Coast = d.Select(v => Mathf.FloatToHalf(Mathf.Min(1f, v * MapDressing.CoastCell / MapDressing.CoastMax))).ToArray();
        }

        // ------------------------------------------------------------ the lands far away

        private static MapFile.FarLand[] FarLands(Transform map)
        {
            var filters = map.GetComponentsInChildren<MeshFilter>();
            var lands = new MapFile.FarLand[filters.Length];
            var source = filters.Select(f => (id: f.name, p: f.sharedMesh.vertices, n: f.sharedMesh.normals, uv: f.sharedMesh.uv,
                parts: Enumerable.Range(0, f.sharedMesh.subMeshCount).Select(i => (triangles: f.sharedMesh.GetTriangles(i), cliff: IsCliff(f.GetComponent<MeshRenderer>().sharedMaterials[i]))).ToArray())).ToArray();
            Parallel.For(0, lands.Length, l =>
            {
                var (id, p, n, uv, parts) = source[l];
                var index = new Dictionary<int, ushort>();
                var kept = new List<int>();
                var land = new MapFile.FarLand { Id = id, Triangles = new ushort[parts.Length][] };
                for (var i = 0; i < parts.Length; i++)
                {
                    var (triangles, cliff) = parts[i];
                    var left = LandSimplify.Reduce(p, triangles, (int)(triangles.Length / 3 * (cliff ? FarCliff : FarGround)));
                    land.Triangles[i] = left.Select(v =>
                    {
                        if (!index.TryGetValue(v, out var at)) { index[v] = at = checked((ushort)kept.Count); kept.Add(v); }
                        return at;
                    }).ToArray();
                }
                land.Corners = kept.Select(v => p[v]).ToArray();
                land.Normals = kept.Select(v => n[v]).ToArray();
                land.Uv = kept.Select(v => uv.Length > 0 ? uv[v] : Vector2.zero).ToArray();
                lands[l] = land;
            });
            return lands;
        }

        // ------------------------------------------------------------ the borders

        /// <summary>borders.png, seen from above like ground.jpg: how far each point is from the nearest border between two lands (red), from the
        /// nearest coast (green) and from the next border (blue), up to BorderMax. Measured to the outlines of the lands themselves, so the lines
        /// are smooth. Which borders these are goes into map.bytes.</summary>
        private static void Edges(Transform map, MapFile file)
        {
            const int w = 2048, h = 1152;
            const float cell = 24f / w;
            var grid = file.Grid;
            var pairs = new List<(byte one, byte other)> { default };        // the borders, numbered from 1: which two lands meet there
            var border = new Lines();
            var coast = new Lines();
            foreach (var filter in map.GetComponentsInChildren<MeshFilter>())
            {
                var toWorld = filter.transform.localToWorldMatrix;
                var p = filter.sharedMesh.vertices.Select(v => toWorld.MultiplyPoint3x4(v)).ToArray();
                var triangles = filter.sharedMesh.GetTriangles(0);   // the ground; the cliffs come after it
                // The same place can have several corners in the mesh: count the edges between places.
                var places = new Dictionary<Vector3Int, int>();
                var place = p.Select(v =>
                {
                    var key = Vector3Int.RoundToInt(v * 5000);
                    if (!places.TryGetValue(key, out var n)) places[key] = n = places.Count;
                    return n;
                }).ToArray();
                var edges = new Dictionary<(int, int), (int a, int b, int times)>();
                for (var i = 0; i < triangles.Length; i++)
                {
                    int a = triangles[i], b = triangles[i % 3 == 2 ? i - 2 : i + 1];
                    var key = place[a] < place[b] ? (place[a], place[b]) : (place[b], place[a]);
                    edges[key] = edges.TryGetValue(key, out var e) ? (e.a, e.b, e.times + 1) : (a, b, 1);
                }
                var cliff = new HashSet<int>();                      // the places where the ground turns into a cliff
                for (var part = 1; part < filter.sharedMesh.subMeshCount; part++) cliff.UnionWith(filter.sharedMesh.GetTriangles(part).Select(i => Vector3Int.RoundToInt(p[i] * 5000)).Where(places.ContainsKey).Select(k => places[k]));
                foreach (var (a, b, times) in edges.Values)
                {
                    if (times != 1) continue;                        // inside the land
                    Vector2 from = new(p[a].x, p[a].z), to = new(p[b].x, p[b].z), middle = (from + to) / 2;
                    var side = new Vector2(-(to - from).y, (to - from).x).normalized * 0.04f;
                    string one = grid.LandAt(middle.x + side.x, middle.y + side.y), other = grid.LandAt(middle.x - side.x, middle.y - side.y);
                    if (one != null && other != null && one != other)
                    {
                        byte a1 = (byte)System.Array.IndexOf(grid.Lands, one), b1 = (byte)System.Array.IndexOf(grid.Lands, other);
                        var pair = (System.Math.Min(a1, b1), System.Math.Max(a1, b1));
                        if (!pairs.Contains(pair)) pairs.Add(pair);
                        border.Add(from, to, (byte)pairs.IndexOf(pair));
                    }
                    else if (one != other || cliff.Contains(place[a]) && cliff.Contains(place[b])) coast.Add(from, to);   // the rest is a fold of the mesh
                }
            }
            var image = new Color32[w * h];
            Parallel.For(0, h, y =>
            {
                for (var x = 0; x < w; x++)
                {
                    var at = new Vector2(-12f + (x + 0.5f) * cell, -6.75f + (y + 0.5f) * cell);
                    var (first, _, next, _) = border.Two(at);
                    image[y * w + x] = new Color32(first, coast.Two(at).far, next, 255);
                }
            });
            file.Borders = pairs.ToArray();
            file.Fronts = new byte[MapFile.FrontsWidth * MapFile.FrontsDepth * 2];
            const float wide = 24f / MapFile.FrontsWidth;
            Parallel.For(0, MapFile.FrontsDepth, y =>
            {
                for (var x = 0; x < MapFile.FrontsWidth; x++)
                {
                    var i = (y * MapFile.FrontsWidth + x) * 2;
                    (_, file.Fronts[i], _, file.Fronts[i + 1]) = border.Two(new Vector2(-12f + (x + 0.5f) * wide, -6.75f + (y + 0.5f) * wide));
                }
            });
            var picture = new Texture2D(w, h, TextureFormat.RGB24, false, true);
            picture.SetPixels32(image);
            System.IO.File.WriteAllBytes(Borders, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            Debug.Log($"Map: {pairs.Count - 1} borders in {border.Count} pieces, {coast.Count} of coast, borders.png {new FileInfo(Borders).Length / 1024} KB");
        }

        /// <summary>Many short lines, sorted into squares as wide as BorderMax, to find the nearest one quickly.</summary>
        private sealed class Lines
        {
            private readonly Dictionary<Vector2Int, List<(Vector2 from, Vector2 to, byte number)>> squares = new();
            public int Count { get; private set; }

            private static Vector2Int Square(Vector2 p) => Vector2Int.FloorToInt(p / BorderMax);

            public void Add(Vector2 from, Vector2 to, byte number = 1)
            {
                Count++;
                Vector2Int a = Square(Vector2.Min(from, to)), b = Square(Vector2.Max(from, to));
                for (var y = a.y; y <= b.y; y++)
                for (var x = a.x; x <= b.x; x++)
                {
                    if (!squares.TryGetValue(new Vector2Int(x, y), out var list)) squares[new Vector2Int(x, y)] = list = new();
                    list.Add((from, to, number));
                }
            }

            /// <summary>The nearest line and its number, and the nearest one with another number. The distances are 0 to 255 for 0 to BorderMax.</summary>
            public (byte far, byte number, byte farNext, byte numberNext) Two(Vector2 p)
            {
                float first = BorderMax * BorderMax, second = first;
                byte one = 0, two = 0;
                var middle = Square(p);
                for (var y = -1; y <= 1; y++)
                for (var x = -1; x <= 1; x++)
                {
                    if (!squares.TryGetValue(middle + new Vector2Int(x, y), out var list)) continue;
                    foreach (var (from, to, number) in list)
                    {
                        var along = to - from;
                        var t = Mathf.Clamp01(Vector2.Dot(p - from, along) / Mathf.Max(along.sqrMagnitude, 1e-12f));
                        var far = (from + along * t - p).sqrMagnitude;
                        if (number == one) first = Mathf.Min(first, far);
                        else if (far < first) (second, two, first, one) = (first, one, far, number);
                        else if (far < second) (second, two) = (far, number);
                    }
                }
                static byte Share(float square) => (byte)Mathf.RoundToInt(255 * Mathf.Sqrt(square) / BorderMax);
                return (Share(first), one, Share(second), two);
            }
        }

        // ------------------------------------------------------------ the towns

#pragma warning disable 0649   // filled from the file
        [System.Serializable] private sealed class TownList { public OneTown[] pictures; }
        [System.Serializable] private sealed class OneTown { public string kind; public float u, v, w, h, x, y, width, height, halfWidth, halfDepth; }
#pragma warning restore 0649

        /// <summary>A place on each land for a town, for a capital, and for the largest army before its gate.</summary>
        private static void Sites(MapFile file, Transform map, List<RiverPoint> river)
        {
            file.Towns = JsonUtility.FromJson<TownList>(System.IO.File.ReadAllText(TownsJson)).pictures.Select(t => new TownPicture
            {
                Kind = t.kind, Uv = new Rect(t.u, t.v, t.w, t.h), Box = new Rect(t.x, t.y, t.width, t.height), Half = new Vector2(t.halfWidth, t.halfDepth),
            }).ToArray();
            var terrains = Terrains();
            var middles = map.GetComponentsInChildren<Transform>().Where(t => t.name.EndsWith("-label")).ToDictionary(t => t.name.Substring(0, t.name.Length - 6), t => new Vector2(t.position.x, t.position.z));
            var ground = new GroundPictures();
            // The high rocks, as they are seen: the ground at their foot, and their picture on the camera's axes.
            var rocks = file.Props.Where(p => !file.Sprites[p.Sprite].Sways && file.Sprites[p.Sprite].Size.y * p.Tall > 0.13f).Select(p =>
            {
                var picture = file.Sprites[p.Sprite];
                return (new Vector2(p.At.x, p.At.z), new Rect(SeenLands.Flat(p.At) + Vector2.Scale(picture.Low, new Vector2(p.Wide, p.Tall)), Vector2.Scale(picture.Size, new Vector2(p.Wide, p.Tall))));
            }).ToArray();
            var lands = file.Grid.Lands.Skip(1).ToArray();
            file.Sites = new MapFile.LandTowns[lands.Length];
            var told = new string[lands.Length];
            Parallel.For(0, lands.Length, i =>
            {
                var land = lands[i];
                TownSite For(string kind, out float fit, out float under)
                {
                    var half = file.Towns.First(t => t.Kind == kind).Half * Towns.Metre;
                    return Site(file.Grid, river, ground, rocks, land, middles[land], kind, half, out fit, out under);
                }
                var town = For(Kind(land, terrains[land]), out var fit1, out var peaks1);
                var capital = For("capital", out var fit2, out var peaks2);
                file.Sites[i] = new MapFile.LandTowns { Land = land, Town = town, Capital = capital };
                told[i] = System.FormattableString.Invariant($"{land} {town.Kind} {fit1:0.00} {peaks1:0.00}, capital {fit2:0.00} {peaks2:0.00}");
            });
            Debug.Log("Map: the towns' room (1.00 = all they need), and how much of it was mountains or still water: " + string.Join("; ", told));
        }

        /// <summary>The town that belongs on a land: its ground, and the red desert has houses of its own earth.</summary>
        private static string Kind(string land, string terrain) => land == "sunscar" ? "red" : terrain switch
        {
            "mountains" => "rock", "desert" => "sand", "forest" or "plains" or "coast" or "snow" or "swamp" => terrain,
            _ => throw new InvalidDataException($"no town for {terrain}"),
        };

        /// <summary>The pictures that say what the ground looks like, as numbers.</summary>
        private sealed class GroundPictures
        {
            private readonly (int w, int h, Color32[] at) biomes = Load(Biomes), peaks = Load(Peaks);

            private static (int, int, Color32[]) Load(string path)
            {
                var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                picture.LoadImage(System.IO.File.ReadAllBytes(path));
                var loaded = (picture.width, picture.height, picture.GetPixels32());
                Object.DestroyImmediate(picture);
                return loaded;
            }

            private static Color32 At((int w, int h, Color32[] at) picture, float u, float v) =>
                picture.at[Mathf.Clamp((int)(v * picture.h), 0, picture.h - 1) * picture.w + Mathf.Clamp((int)(u * picture.w), 0, picture.w - 1)];

            /// <summary>Still water in a swamp.</summary>
            public bool Pool(float x, float z) => At(biomes, x / 24f + 0.5f, z / 13.5f + 0.5f).r > 0.74f * 255;

            /// <summary>How much the picture of the mountains covers a point: PeaksUV in Shaders/Ground.shader.</summary>
            public float Peak(Vector3 p)
            {
                var flat = SeenLands.Flat(p);
                float u = (flat.x + 7.2f) / 18f, v = (flat.y + 2.6f) / 9f;
                return u < 0 || u > 1 || v < 0 || v > 1 ? 0 : At(peaks, u, v).a / 255f;
            }
        }

        // Level, dry, on the land itself, and as near its middle as can be.
        private static TownSite Site(LandGrid grid, List<RiverPoint> river, GroundPictures ground, (Vector2 foot, Rect seen)[] rocks, string land, Vector2 middle, string kind, Vector2 half, out float fitted, out float lost)
        {
            var (town, army) = (half * Towns.Walls, Towns.Room[2]);
            bool Fits(float x, float z, Vector2 room, float fit, out float rise)
            {
                float low = 9, high = -9;
                rise = 0;
                for (var k = 0; k < 32; k++)
                {
                    var (a, far) = (k * Mathf.PI / 8, k < 16 ? fit : 0.55f);
                    float px = x + Mathf.Cos(a) * room.x * far, pz = z + Mathf.Sin(a) * room.y * far;
                    if (grid.LandAt(px, pz) != land) return false;
                    var y = grid.SmoothHeight(px, pz);
                    (low, high) = (Mathf.Min(low, y), Mathf.Max(high, y));
                }
                rise = high - low;
                return Dry(x, z, room * fit);
            }
            bool Dry(float x, float z, Vector2 room)
            {
                foreach (var p in river)
                    if (Mathf.Pow((p.At.x - x) / (room.x + p.Half), 2) + Mathf.Pow((p.At.z - z) / (room.y + p.Half), 2) < 1) return false;
                return true;
            }
            // Mountains and still water give way to a town (Shaders/Ground.shader), but it looks best where there are none.
            float Lost(float x, float z, Vector2 room)
            {
                var sum = 0f;
                for (var k = 0; k < 24; k++)
                {
                    float a = k * Mathf.PI / 4, far = 0.3f + 0.3f * (k / 8), px = x + Mathf.Cos(a) * room.x * far, pz = z + Mathf.Sin(a) * room.y * far;
                    sum += Mathf.Max(ground.Peak(new Vector3(px, grid.SmoothHeight(px, pz), pz)), ground.Pool(px, pz) ? 1 : 0) / 24;
                }
                return sum;
            }
            Vector3 On(Vector2 at) => new(at.x, grid.SmoothHeight(at.x, at.y), at.y);
            // A town and an army cover what is behind them. A high rock that stands before them should cover them, and does not: better far from it.
            float Rocks(TownSite site)
            {
                float deep = SeenLands.Up.z, cost = 0;
                var men = Towns.Army(site, 3);
                foreach (var (foot, seen) in rocks)
                {
                    if (Mathf.Abs(foot.x - site.At.x) > 2.5f || Mathf.Abs(foot.y - site.At.y) > 2.5f || Towns.Inside(site, foot.x, foot.y) > 0) continue;
                    foreach (var (at, room) in new[] { (site.At, town * 0.9f), (men, army * 0.9f) })
                        if (foot.y < at.y && new Rect(SeenLands.Flat(On(at)) - new Vector2(room.x, room.y * deep), 2 * new Vector2(room.x, room.y * deep)).Overlaps(seen)) cost += 0.3f;
                }
                return cost;
            }
            const float Little = 0.05f;                              // of the army on the roofs, or behind a hill
            var found = new TownSite { Kind = kind, At = middle, Half = half, Gate = -Mathf.PI / 2 };
            var best = float.MaxValue;
            (fitted, lost) = (0, 0);
            foreach (var fit in new[] { 1f, 0.92f, 0.84f, 0.76f, 0.68f, 0.6f })
            {
                for (var dx = -1.28f; dx <= 1.29f; dx += 0.08f)
                for (var dz = -0.96f; dz <= 0.97f; dz += 0.08f)
                {
                    float x = middle.x + dx, z = middle.y + dz;
                    if (!Fits(x, z, town, fit, out var under)) continue;
                    var painted = Lost(x, z, town);
                    for (var k = 0; k < 15; k++)
                    {
                        var site = new TownSite { Kind = kind, At = new Vector2(x, z), Half = half, Gate = Mathf.Deg2Rad * (-180 + k * 12.857f) };   // from the west, by the south, to the east
                        var at = Towns.Army(site, 3);
                        if (!Fits(at.x, at.y, army, fit, out var below)) continue;
                        var off = (2 * site.At + at) / 3 - middle;
                        float s = Mathf.Sin(site.Gate), high = SeenLands.Flat(On(site.At)).y - SeenLands.Flat(On(at)).y + 0.63f * town.y + 0.55f;   // on the screen, from the army to the roofs
                        var hero = Towns.Hero(site, 3);
                        var before = grid.LandAt(hero.x, hero.y);
                        if (before == null || Towns.Seen(site, kind == "capital", On).height > 0.95f * MapCamera.Highest) continue;   // the hero in the sea, or too high for one view
                        var cost = under * 12 + below * 8 + 0.5f * off.sqrMagnitude + 0.12f * s * s + 0.9f * Mathf.Max(0, high - 1) + (s > -0.30f ? 0.25f : 0) + 0.9f * painted;
                        if (before != land) cost += 0.2f;
                        if (cost < best && (cost += Rocks(site)) < best && Towns.OnRoofs(site, On) <= Little && Towns.Behind(site, On) <= Little) (best, found, lost) = (cost, site, painted);
                    }
                }
                if (best == float.MaxValue) continue;
                fitted = fit;
                return found;
            }
            Debug.LogError($"Map: no place for the {kind} of {land}");
            return found;
        }

        /// <summary>Which land the game camera sees where: SeenLands.</summary>
        private static void See(MapFile file)
        {
            var cells = new byte[SeenLands.Width * SeenLands.Height];
            var lands = file.Grid.Lands;
            Parallel.For(0, SeenLands.Height, y =>
            {
                for (var x = 0; x < SeenLands.Width; x++)
                {
                    var at = SeenLands.Middle(y * SeenLands.Width + x);
                    var land = file.Grid.LandUnder(new Ray(SeenLands.Right * at.x + SeenLands.Up * at.y - SeenLands.Forward * 14f, SeenLands.Forward));
                    if (land != null) cells[y * SeenLands.Width + x] = (byte)System.Array.IndexOf(lands, land);
                }
            });
            file.Seen = new SeenLands(lands, cells);
        }

        // ------------------------------------------------------------ light on the ground

        /// <summary>shade.png, seen from above like ground.jpg. Red: how much sunlight reaches the ground past the hills, the trees and
        /// the stones. Green: how open the sky is, darker in hollows and at the foot of trees. Blue: the shade of the trees and stones
        /// alone, for the mountains, whose picture has their own. Alpha: the sunlight again, without the trees in the places for the towns.</summary>
        private static void Light(MapFile file)
        {
            const int w = 2048, h = 1152;
            const float cell = 24f / w;                              // the picture covers the map, 24 x 13.5
            float X(float px) => -12f + px * cell;
            float Z(float py) => -6.75f + py * cell;
            var ground = new float[w * h];
            Parallel.For(0, h, y => { for (var x = 0; x < w; x++) ground[y * w + x] = file.Grid.SmoothHeight(X(x + 0.5f), Z(y + 0.5f)); });

            // What stands on the ground, as cones and domes, and the shade at its foot.
            float[] top = (float[])ground.Clone(), left = (float[])ground.Clone();       // left: what stays when all the towns are there
            var foot = new float[w * h];
            var sites = file.Sites.SelectMany(s => new[] { s.Town, s.Capital }).ToArray();
            var goes = new bool[file.Props.Length];
            Parallel.For(0, goes.Length, i => goes[i] = sites.Any(s => Towns.Inside(s, file.Props[i].At.x, file.Props[i].At.z) > 0));
            for (var number = 0; number < file.Props.Length; number++)
            {
                var prop = file.Props[number];
                var (radius, height, dome) = file.Sprites[prop.Sprite].Kind switch
                {
                    "pine" or "snowpine" => (0.037f, 0.116f, false),
                    "leafy" or "autumn" => (0.050f, 0.085f, true),
                    "swamp" => (0.038f, 0.085f, true),
                    "bush" or "drybush" => (0.018f, 0.016f, true),
                    "crag" or "snowcrag" or "sandcrag" => (0.050f, 0.080f, true),
                    "rock" => (0.018f, 0.011f, true),
                    _ => (0f, 0f, false),
                };
                if (radius == 0) continue;
                radius *= prop.Wide; height *= prop.Tall;
                float cx = (prop.At.x + 12f) / cell - 0.5f, cy = (prop.At.z + 6.75f) / cell - 0.5f, reach = radius * 1.7f / cell, body = radius / cell;
                for (var y = Mathf.Max(0, (int)(cy - reach)); y <= Mathf.Min(h - 1, (int)(cy + reach) + 1); y++)
                for (var x = Mathf.Max(0, (int)(cx - reach)); x <= Mathf.Min(w - 1, (int)(cx + reach) + 1); x++)
                {
                    var far = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    var i = y * w + x;
                    if (far < Mathf.Max(body, 0.7f))
                    {
                        var high = prop.At.y + height * (dome ? Mathf.Sqrt(Mathf.Max(0, 1 - far * far / (body * body))) : 1 - far / body);
                        top[i] = Mathf.Max(top[i], high);
                        if (!goes[number]) left[i] = Mathf.Max(left[i], high);
                    }
                    var close = Mathf.Clamp01(1 - far / Mathf.Max(reach, 1));
                    foot[i] = Mathf.Max(foot[i], close * close * (3 - 2 * close));
                }
            }

            var toSun = -(Quaternion.Euler(MapSetup.SunTurn) * Vector3.forward);
            var flat = new Vector2(toSun.x, toSun.z);
            var climb = toSun.y / flat.magnitude * cell;             // how much the ray rises per step of one pixel
            flat.Normalize();
            var highest = top.Max();
            float[] sun = new float[w * h], trees = new float[w * h], bare = new float[w * h];
            float Between(float[] from, int at, float fx, float fy) => Mathf.Lerp(Mathf.Lerp(from[at], from[at + 1], fx), Mathf.Lerp(from[at + w], from[at + w + 1], fx), fy);
            Parallel.For(0, h, y =>
            {
                for (var x = 0; x < w; x++)
                {
                    // The further the thing that stands in the light, the softer the edge of its shadow.
                    float up = ground[y * w + x] + 0.004f, dark = 0, tree = 0, still = 0;
                    for (var k = 1; k < 400 && (dark < 1 || still < 1); k++)
                    {
                        var ray = up + climb * k;
                        if (ray > highest) break;
                        float sx = x + flat.x * k, sy = y + flat.y * k;
                        if (sx < 0 || sy < 0 || sx >= w - 1 || sy >= h - 1) break;
                        int ix = (int)sx, iy = (int)sy, at = iy * w + ix;
                        float fx = sx - ix, fy = sy - iy, soft = 0.012f + 0.0016f * k;
                        still = Mathf.Max(still, Mathf.Clamp01((Between(left, at, fx, fy) - ray) / soft));
                        if (dark >= 1) continue;
                        var there = Between(top, at, fx, fy);
                        var shadow = Mathf.Clamp01((there - ray) / soft);
                        dark = Mathf.Max(dark, shadow);
                        if (shadow > tree && there - Between(ground, at, fx, fy) > 0.006f) tree = shadow;
                    }
                    sun[y * w + x] = 1 - dark;
                    bare[y * w + x] = 1 - still;
                    trees[y * w + x] = (1 - tree) * (1 - 0.5f * foot[y * w + x]);
                }
            });

            var image = new Color32[w * h];
            Parallel.For(0, h, y =>
            {
                float At(float[] from, int x, int yy) => from[Mathf.Clamp(yy, 0, h - 1) * w + Mathf.Clamp(x, 0, w - 1)];
                for (var x = 0; x < w; x++)
                {
                    float soft = 0, softTrees = 0, softBare = 0;
                    for (var j = -1; j <= 1; j++)
                    for (var i = -1; i <= 1; i++)
                    {
                        var share = (i == 0 ? 2 : 1) * (j == 0 ? 2 : 1) / 16f;
                        soft += At(sun, x + i, y + j) * share;
                        softTrees += At(trees, x + i, y + j) * share;
                        softBare += At(bare, x + i, y + j) * share;
                    }
                    float here = ground[y * w + x], hollow = 0;
                    if (here > MapDressing.SeaLevel)
                    {
                        float Hollow(int dx, int dy) => Mathf.Max(0, At(ground, x - dx, y - dy) + At(ground, x + dx, y + dy) - 2 * here);
                        hollow = Mathf.Clamp01((Hollow(9, 0) + Hollow(0, 9)) * 2.5f + (Hollow(20, 20) + Hollow(20, -20) + Hollow(31, 0) + Hollow(0, 31)) * 0.85f);
                    }
                    var open = (1 - 0.55f * hollow) * (1 - 0.55f * foot[y * w + x]);
                    image[y * w + x] = new Color32((byte)Mathf.RoundToInt(255 * soft), (byte)Mathf.RoundToInt(255 * open), (byte)Mathf.RoundToInt(255 * softTrees), (byte)Mathf.RoundToInt(255 * softBare));
                }
            });
            var picture = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            picture.SetPixels32(image);
            System.IO.File.WriteAllBytes(Shade, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
        }
    }
}
