// Game > Map > Bake (#138): works out ahead what the map needs, so that a phone only has to read it: where every tree and stone
// stands, the river, the distance to the shore, the lands' far versions (Data/map.bytes), and the light on the ground
// (Data/shade.png: the sun never moves, so neither do the shadows). Run it after lands.glb, props.json or river.json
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
        public const string Shade = MapSetup.Folder + "/Data/shade.png";
        private const string PropsJson = MapSetup.Folder + "/Data/props.json", RiverJson = MapSetup.Folder + "/Data/river.json";
        private const int BakeVersion = 2;                   // one more when this file changes what it makes
        private const float FarGround = 0.17f, FarCliff = 0.30f;   // how much of the triangles is left far away

        /// <summary>A fingerprint of everything the bake starts from.</summary>
        public static string Source()
        {
            using var sha = SHA256.Create();
            var all = new List<byte>();
            foreach (var path in new[] { MapSetup.Glb, PropsJson, RiverJson }) all.AddRange(sha.ComputeHash(System.IO.File.ReadAllBytes(path)));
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
                var shapes = new PropShapes();
                var props = Spots(grid, path, shapes);
                file.TreesAndRocks = props.Count;
                Tufts(props, grid, shapes);
                Banks(props, path, grid, shapes);
                file.Boulders = Boulders(props, map.transform, shapes);
                file.Props = props.ToArray();
                Coast(file);
                file.Lands = FarLands(map.transform);
                System.IO.File.WriteAllBytes(File, file.Write());
                Light(file, shapes);
                foreach (var shape in shapes.All) Object.DestroyImmediate(shape.Mesh);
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

        private static float Rand(System.Random r, float a, float b) => PropMesh.Rand(r, a, b);

        private static Color Vary(Color c, System.Random r, float amount)
        {
            var k = 1f + Rand(r, -amount, amount);
            return new Color(c.r * k * (1 + Rand(r, -0.06f, 0.06f)), c.g * k, c.b * k * (1 + Rand(r, -0.06f, 0.06f)), 1);
        }

        private static Color Pick(System.Random r, Color a, Color b, Color c)
        {
            var k = r.Next(3);
            return k == 0 ? a : k == 1 ? b : c;
        }

        // The colours are picked as on screen; the tint is what a shape's own grey (PropShapes.Shine) must be multiplied by.
        private static Color Tint(Color c)
        {
            var from = new Color(PropShapes.Shine, PropShapes.Shine, PropShapes.Shine).linear.r;
            var to = c.linear;
            return new Color(to.r / from, to.g / from, to.b / from, 1);
        }

        private static Color Stone(System.Random r, bool sandy) => Vary(sandy
            ? Pick(r, new Color(0.66f, 0.46f, 0.29f), new Color(0.70f, 0.53f, 0.36f), new Color(0.58f, 0.39f, 0.25f))
            : Pick(r, new Color(0.60f, 0.49f, 0.37f), new Color(0.54f, 0.49f, 0.43f), new Color(0.48f, 0.37f, 0.28f)), r, 0.12f);

        private static Prop Make(PropShapes shapes, string kind, System.Random r, Vector3 at, float wide, float tall, Color tint)
        {
            var (first, count) = shapes.Of(kind);
            return new Prop { Shape = (byte)(first + r.Next(count)), At = at, Yaw = Rand(r, 0, 360), Wide = wide, Tall = tall, Tint = tint };
        }

        /// <summary>The spots of props.json, per kind [map x, map y, size].</summary>
        private static List<Prop> Spots(LandGrid grid, List<RiverPoint> river, PropShapes shapes)
        {
            var props = new List<Prop>();
            var r = new System.Random(5);
            foreach (Match km in Regex.Matches(System.IO.File.ReadAllText(PropsJson), "\"(\\w+)\":\\[(\\[[^\"]*?\\])\\]"))
            foreach (Match m in Regex.Matches(km.Groups[2].Value, @"\[(-?[\d.]+),(-?[\d.]+),(-?[\d.]+)\]"))
            {
                var kind = km.Groups[1].Value;
                var at = MapDressing.FromMap(Number(m, 1), Number(m, 2));
                var s = Number(m, 3);
                if (!grid.Sample(at.x, at.z, out var y, out _) || OnRiver(river, at)) continue;
                at.y = y;
                props.Add(kind switch
                {
                    "pine" => Make(shapes, "pine", r, at, s * Rand(r, 0.85f, 1.15f), s * Rand(r, 0.83f, 1.17f),
                        Tint(Vary(Pick(r, new Color(0.10f, 0.285f, 0.135f), new Color(0.195f, 0.355f, 0.102f), new Color(0.075f, 0.22f, 0.128f)), r, 0.15f))),
                    "snowpine" => Make(shapes, "snowpine", r, at, s * Rand(r, 0.85f, 1.15f), s * Rand(r, 0.83f, 1.17f), Vary(Color.white, r, 0.08f)),
                    "leafy" => Make(shapes, "leafy", r, at, s, s * Rand(r, 0.92f, 1.1f),
                        Tint(Vary(Pick(r, new Color(0.23f, 0.37f, 0.065f), new Color(0.32f, 0.42f, 0.085f), new Color(0.17f, 0.30f, 0.06f)), r, 0.15f))),
                    "autumn" => Make(shapes, "leafy", r, at, s * 0.91f, s * 0.91f * Rand(r, 0.92f, 1.1f),
                        Tint(Vary(Pick(r, new Color(0.66f, 0.285f, 0.046f), new Color(0.62f, 0.414f, 0.045f), new Color(0.47f, 0.137f, 0.039f)), r, 0.15f))),
                    "bush" => Make(shapes, "bush", r, at, s, s, Tint(Vary(Pick(r, new Color(0.20f, 0.27f, 0.08f), new Color(0.29f, 0.30f, 0.11f), new Color(0.14f, 0.20f, 0.06f)), r, 0.2f))),
                    "crag" => Make(shapes, "crag", r, at, s, s * Rand(r, 0.9f, 1.1f), Tint(Stone(r, false))),
                    "sandcrag" => Make(shapes, "crag", r, at, s, s * Rand(r, 0.9f, 1.1f), Tint(Stone(r, true))),
                    "snowcrag" => Make(shapes, "snowcrag", r, at, s, s * Rand(r, 0.9f, 1.1f), Vary(Color.white, r, 0.08f)),
                    "rock" => Make(shapes, "rock", r, at, s, s, Tint(Stone(r, false))),
                    _ => throw new InvalidDataException($"props.json has a kind the bake doesn't know: {kind}"),
                });
            }
            return props;
        }

        // Small clearings and forest margins get clusters of grass; only seen close up.
        private static void Tufts(List<Prop> props, LandGrid grid, PropShapes shapes)
        {
            var r = new System.Random(188);
            for (int i = 0, trees = props.Count; i < trees; i++)
            {
                var kind = shapes.All[props[i].Shape].Kind;
                if (!(kind == "bush" || kind == "leafy" || kind == "pine" && r.Next(4) == 0)) continue;
                var at = props[i].At;
                for (int j = 0, many = r.Next(2, 6); j < many; j++)
                {
                    var tuft = at + new Vector3(Rand(r, -0.11f, 0.11f), 0, Rand(r, -0.11f, 0.11f));
                    if (!grid.Sample(tuft.x, tuft.z, out var h, out _) || Mathf.Abs(h - at.y) > 0.024f) continue;
                    tuft.y = h;
                    var size = Rand(r, 0.014f, 0.032f) / 0.03f;
                    props.Add(Make(shapes, "tuft", r, tuft, size, size, Vary(Color.white, r, 0.15f)));
                }
            }
        }

        // Find the actual waterline in the height field. The river mesh overlaps the banks.
        private static void Banks(List<Prop> props, List<RiverPoint> path, LandGrid grid, PropShapes shapes)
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
                        if (r.NextDouble() < 0.63) props.Add(Make(shapes, "rock", r, v - side * (sign * 0.005f), 1.25f * s, 1.05f * s, Tint(Stone(r, false))));
                        if (r.NextDouble() < 0.69)
                        {
                            props.Add(Make(shapes, "tuft", r, v + side * (sign * 0.012f), 1.5f * s, 1.5f * s, Color.white));
                            if (s > 1.18f) props.Add(Make(shapes, "bush", r, v + side * (sign * 0.028f), 2.4f, 2.3f, Tint(new Color(0.32f, 0.43f, 0.113f))));
                        }
                        break;
                    }
                }
            }
        }

        /// <summary>Stones at the foot of the cliffs, half in the water: along the lowest row of the cliff faces, one to
        /// three each, pushed out to sea along the face.</summary>
        private static int Boulders(List<Prop> props, Transform lands, PropShapes shapes)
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
                        for (int q = 0, many = 1 + r.Next(3); q < many; q++)
                        {
                            var s = Mathf.Pow(Rand(r, 0.45f, 1.15f), 2f) * 1.25f;
                            var at = new Vector3(a.x, 0.07f, a.z) + side * (Rand(r, -0.01f, 0.035f) + 0.035f * q) + new Vector3(Rand(r, -0.04f, 0.04f), 0, Rand(r, -0.04f, 0.04f));
                            props.Add(Make(shapes, "rock", r, at, 2.7f * s, 3.2f * s, Tint(Stone(r, false) * 0.80f)));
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

        // ------------------------------------------------------------ light on the ground

        /// <summary>shade.png, seen from above like ground.jpg. Red: how much sunlight reaches the ground past the hills, the trees and
        /// the stones. Green: how open the sky is, darker in hollows and at the foot of trees.</summary>
        private static void Light(MapFile file, PropShapes shapes)
        {
            const int w = 2048, h = 1152;
            const float cell = 24f / w;                              // the picture covers the map, 24 x 13.5
            float X(float px) => -12f + px * cell;
            float Z(float py) => -6.75f + py * cell;
            var ground = new float[w * h];
            Parallel.For(0, h, y => { for (var x = 0; x < w; x++) ground[y * w + x] = file.Grid.SmoothHeight(X(x + 0.5f), Z(y + 0.5f)); });

            // What stands on the ground, as cones and domes, and the shade at its foot.
            var top = (float[])ground.Clone();
            var foot = new float[w * h];
            foreach (var prop in file.Props)
            {
                var (radius, height, dome) = shapes.All[prop.Shape].Kind switch
                {
                    "pine" or "snowpine" => (0.037f, 0.116f, false),
                    "leafy" => (0.050f, 0.085f, true),
                    "bush" => (0.018f, 0.016f, true),
                    "crag" or "snowcrag" => (0.050f, 0.080f, true),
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
                    if (far < Mathf.Max(body, 0.7f)) top[i] = Mathf.Max(top[i], prop.At.y + height * (dome ? Mathf.Sqrt(Mathf.Max(0, 1 - far * far / (body * body))) : 1 - far / body));
                    var close = Mathf.Clamp01(1 - far / Mathf.Max(reach, 1));
                    foot[i] = Mathf.Max(foot[i], close * close * (3 - 2 * close));
                }
            }

            var toSun = -(Quaternion.Euler(MapSetup.SunTurn) * Vector3.forward);
            var flat = new Vector2(toSun.x, toSun.z);
            var climb = toSun.y / flat.magnitude * cell;             // how much the ray rises per step of one pixel
            flat.Normalize();
            var highest = top.Max();
            var sun = new float[w * h];
            Parallel.For(0, h, y =>
            {
                for (var x = 0; x < w; x++)
                {
                    // The further the thing that stands in the light, the softer the edge of its shadow.
                    float up = ground[y * w + x] + 0.004f, dark = 0;
                    for (var k = 1; k < 400 && dark < 1; k++)
                    {
                        var ray = up + climb * k;
                        if (ray > highest) break;
                        float sx = x + flat.x * k, sy = y + flat.y * k;
                        if (sx < 0 || sy < 0 || sx >= w - 1 || sy >= h - 1) break;
                        int ix = (int)sx, iy = (int)sy, at = iy * w + ix;
                        float fx = sx - ix, fy = sy - iy;
                        var there = Mathf.Lerp(Mathf.Lerp(top[at], top[at + 1], fx), Mathf.Lerp(top[at + w], top[at + w + 1], fx), fy);
                        dark = Mathf.Max(dark, Mathf.Clamp01((there - ray) / (0.012f + 0.0016f * k)));
                    }
                    sun[y * w + x] = 1 - dark;
                }
            });

            var image = new Color32[w * h];
            Parallel.For(0, h, y =>
            {
                float At(float[] from, int x, int yy) => from[Mathf.Clamp(yy, 0, h - 1) * w + Mathf.Clamp(x, 0, w - 1)];
                for (var x = 0; x < w; x++)
                {
                    float soft = 0;
                    for (var j = -1; j <= 1; j++) for (var i = -1; i <= 1; i++) soft += At(sun, x + i, y + j) * (i == 0 ? 2 : 1) * (j == 0 ? 2 : 1) / 16f;
                    float here = ground[y * w + x], hollow = 0;
                    if (here > MapDressing.SeaLevel)
                    {
                        float Hollow(int dx, int dy) => Mathf.Max(0, At(ground, x - dx, y - dy) + At(ground, x + dx, y + dy) - 2 * here);
                        hollow = Mathf.Clamp01((Hollow(9, 0) + Hollow(0, 9)) * 2.5f + (Hollow(20, 20) + Hollow(20, -20) + Hollow(31, 0) + Hollow(0, 31)) * 0.85f);
                    }
                    var open = (1 - 0.55f * hollow) * (1 - 0.55f * foot[y * w + x]);
                    image[y * w + x] = new Color32((byte)Mathf.RoundToInt(255 * soft), (byte)Mathf.RoundToInt(255 * open), 0, 255);
                }
            });
            var picture = new Texture2D(w, h, TextureFormat.RGB24, false, true);
            picture.SetPixels32(image);
            System.IO.File.WriteAllBytes(Shade, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
        }
    }
}
