// What the 3D map wears on top of its lands (#138): the trees and rocks of props.json, the boulders at the foot
// of the cliffs, the river's water from river.json, and the distance to the coast that gives the sea its
// shallows and foam. Yusf made them in his test project (art/map/fantasy/3d/unity-test, as of #139); here they are built
// when the map loads, and in the editor too, but never saved in the scene: thousands of generated meshes
// would put tens of megabytes of text into git. Same seeds, so the map looks the same every time.
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Map
{
    [ExecuteAlways]
    public sealed class MapDressing : MonoBehaviour
    {
        public const float SeaLevel = 0.08f;
        /// <summary>Map units (art/map/fantasy/3d: 960 x 540) to world units, with the map turned so north is +Z.</summary>
        public static Vector3 FromMap(float mx, float my, float y = 0) => new((mx - 480f) / 40f, y, -(my - 270f) / 40f);

        private static readonly Vector4 CoastRect = new(-16f, -10f, 32f, 20f);   // x min, z min, width, depth
        private const float CoastCell = 0.025f;
        private const float CoastMax = 3f;

        [SerializeField] private Transform lands;
        [SerializeField] private TextAsset props;
        [SerializeField] private TextAsset river;
        [SerializeField] private Material propsMaterial;
        [SerializeField] private Material riverMaterial;
        [SerializeField] private Renderer water;

        private static readonly int ContactId = Shader.PropertyToID("_StrategyMapContact");
        private static readonly int TerrainId = Shader.PropertyToID("_StrategyMapTerrain");
        private Texture2D contact, terrain;
        private GameObject built;
        private readonly List<Object> made = new();

        public LandGrid Grid { get; private set; }
        public int PropCount { get; private set; }
        public int BoulderCount { get; private set; }
        public float BuildSeconds { get; private set; }
        public bool Built => built != null;

        private void OnEnable() => Build();
        private void OnDisable() => Clear();

        public void Build()
        {
            Clear();
            if (lands == null) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Grid = LandGrid.From(lands);
            built = new GameObject("Dressing (built at load)") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
            built.transform.SetParent(transform, false);
            var riverPath = River();
            TerrainShading();
            Props(riverPath);
            RiverBanks(riverPath);
            Boulders();
            Coast();
            var ships = new PropMesh();
            var routes = new (float x, float z, float heading, float scale)[]
            {
                (-7.55f, 5.55f, -28, 0.84f),
                (1.38f, 5.9f, 156, 1.06f),
                (3.28f, 4.60f, 143, 0.65f),
                (10.7f, -3.55f, 31, 0.93f),
                (1.5f, -5.82f, -21, 1.12f),
                (-7.85f, -3.92f, 205, 0.79f),
            };
            // Pack each boat's inverse planar transform for the foam in Water.shader.
            var wakes = new Vector4[routes.Length];
            for (int i = 0; i < routes.Length; i++)
            {
                var (x, z, heading, scale) = routes[i];
                ships.Boat(x, z, heading, scale);
                float yaw = heading * Mathf.Deg2Rad;
                wakes[i] = new Vector4(x, z, Mathf.Cos(yaw) / scale, -Mathf.Sin(yaw) / scale);
            }
            if (water != null)
            {
                var block = new MaterialPropertyBlock();
                water.GetPropertyBlock(block);
                block.SetVectorArray("_Wakes", wakes);
                water.SetPropertyBlock(block);
            }
            Add("Trading sails", Keep(ships.ToMesh("Trading sails")), propsMaterial, ShadowCastingMode.On);
            BuildSeconds = (float)watch.Elapsed.TotalSeconds;
        }

        public void Clear()
        {
            if (contact != null && Shader.GetGlobalTexture(ContactId) == contact)
                Shader.SetGlobalTexture(ContactId, Texture2D.blackTexture);
            if (terrain != null && Shader.GetGlobalTexture(TerrainId) == terrain)
                Shader.SetGlobalTexture(TerrainId, Texture2D.blackTexture);
            terrain = contact = null;
            foreach (var o in made) Kill(o);
            made.Clear();
            if (built != null) Kill(built);
            built = null;
            Grid = null;
            PropCount = BoulderCount = 0;
            if (water != null) water.SetPropertyBlock(null);
        }

        // Red holds the riverbed height. Green measures how enclosed a point is by nearby slopes.
        // Work on the same grid as picking so the shading continues across territory borders.
        private void TerrainShading()
        {
            int w = Grid.Width, h = Grid.Depth;
            var data = new Color[w * h];
            for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                Grid.Sample(LandGrid.Area.xMin + (x + 0.5f) * LandGrid.Cell,
                    LandGrid.Area.yMin + (z + 0.5f) * LandGrid.Cell, out float y, out _);
                data[z * w + x].r = y;
            }
            for (int z = 18; z < h - 18; z++)
            for (int x = 18; x < w - 18; x++)
            {
                int i = z * w + x;
                float y = data[i].r;
                if (y <= SeaLevel) continue;
                float Hollow(int dx, int dz)
                {
                    int offset = dx + dz * w;
                    return Mathf.Max(0, data[i - offset].r + data[i + offset].r - 2 * y);
                }
                data[i].g = Mathf.Clamp01((Hollow(5, 0) + Hollow(0, 5)) * 2.5f
                    + (Hollow(12, 12) + Hollow(12, -12) + Hollow(18, 0) + Hollow(0, 18)) * 0.85f);
            }
            terrain = Keep(new Texture2D(w, h, TextureFormat.RGHalf, false, true)
                { name = "Riverbed and slope occlusion", wrapMode = TextureWrapMode.Clamp });
            terrain.SetPixels(data);
            terrain.Apply(false, true);
            Shader.SetGlobalTexture(TerrainId, terrain);
        }

        // ------------------------------------------------------------ the river

        private readonly struct RiverPoint
        {
            public readonly Vector3 At;
            public readonly float Half;
            public RiverPoint(Vector3 at, float half) { At = at; Half = half; }
        }

        /// <summary>A ribbon along the river's path at its water level (river.json: map x, y, water level, half-width).</summary>
        private List<RiverPoint> River()
        {
            var path = new List<RiverPoint>();
            if (river == null) return path;
            foreach (Match m in Regex.Matches(river.text, @"\[(-?[\d.]+),(-?[\d.]+),(-?[\d.]+),(-?[\d.]+)\]"))
            {
                float F(int i) => float.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
                path.Add(new RiverPoint(FromMap(F(1), F(2), F(3) + 0.004f), F(4) / 40f));   // the banks of the land cut its edge
            }
            if (path.Count < 2) return path;

            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            var along = 0f;
            for (var i = 0; i < path.Count; i++)
            {
                var dir = path[Mathf.Min(i + 1, path.Count - 1)].At - path[Mathf.Max(i - 1, 0)].At;
                dir.y = 0;
                dir.Normalize();
                var side = new Vector3(-dir.z, 0, dir.x);
                if (i > 0) along += Vector3.Distance(path[i].At, path[i - 1].At);
                vertices.Add(path[i].At - side * path[i].Half);
                vertices.Add(path[i].At + side * path[i].Half);
                uv.Add(new Vector2(0, along));
                uv.Add(new Vector2(1, along));
                if (i > 0) { var a = 2 * i - 2; triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            }
            var mesh = Keep(new Mesh { name = "River" });
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            if (mesh.normals[0].y < 0) { triangles.Reverse(); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); }   // facing up
            Add("River", mesh, riverMaterial, ShadowCastingMode.Off);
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

        // Find the actual waterline in the height field. The river mesh overlaps the banks.
        private void RiverBanks(List<RiverPoint> path)
        {
            var bank = new PropMesh();
            var rng = new System.Random(317);
            for (int i = 1; i + 1 < path.Count; i++)
            {
                var p = path[i];
                var side = Vector3.Cross(Vector3.up, path[i + 1].At - path[i - 1].At).normalized;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    if (rng.NextDouble() < 0.33) continue;
                    for (float d = 0.01f; d < p.Half + 0.03f; d += 0.01f)
                    {
                        var v = p.At + side * (sign * d);
                        if (!Grid.Sample(v.x, v.z, out float y, out _) || y < p.At.y) continue;
                        if (y - p.At.y > 0.035f) break;
                        v.y = y;
                        float s = PropMesh.Rand(rng, 0.52f, 1.5f);
                        if (rng.NextDouble() < 0.63)
                        {
                            bank.Stone(v - side * (sign * 0.005f), Quaternion.Euler(0, rng.Next(360), 0),
                                new Vector3(0.024f, 0.014f, 0.02f) * s, PropMesh.StoneColour(rng, false), rng, 0);
                        }
                        if (rng.NextDouble() < 0.69)
                        {
                            bank.Tuft(v + side * (sign * 0.012f), 0.046f * s, rng);
                            if (s > 1.18f)
                                bank.Clump(v + side * (sign * 0.028f), Quaternion.identity, new Vector3(0.043f, 0.033f, 0.044f),
                                    new Color(0.32f, 0.43f, 0.113f), rng);
                        }
                        break;
                    }
                }
            }
            if (bank.VertexCount != 0)
                Add("Reeds and gravel", Keep(bank.ToMesh("Reeds and gravel")), propsMaterial, ShadowCastingMode.On);
        }

        // ------------------------------------------------------------ trees and rocks

        /// <summary>The spots of props.json, per kind [map x, map y, size], in chunks on a 4 x 3 grid so the
        /// camera can skip the ones it doesn't see.</summary>
        private void Props(List<RiverPoint> riverPath)
        {
            if (props == null) return;
            var chunks = new SortedDictionary<int, PropMesh>();
            var shade = new byte[ShadeWidth * ShadeHeight];
            var rng = new System.Random(5);
            var grass = new System.Random(188);
            foreach (Match km in Regex.Matches(props.text, "\"(\\w+)\":\\[(\\[[^\"]*?\\])\\]"))
            {
                var kind = km.Groups[1].Value;
                foreach (Match m in Regex.Matches(km.Groups[2].Value, @"\[(-?[\d.]+),(-?[\d.]+),(-?[\d.]+)\]"))
                {
                    var mx = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    var my = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    var size = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                    var at = FromMap(mx, my);
                    if (!Grid.Sample(at.x, at.z, out var y, out _) || OnRiver(riverPath, at)) continue;
                    at.y = y;
                    var key = Mathf.Clamp((int)(mx / 240f), 0, 3) + 4 * Mathf.Clamp((int)(my / 180f), 0, 2);
                    if (!chunks.TryGetValue(key, out var chunk)) chunks[key] = chunk = new PropMesh();
                    chunk.Natural(kind, at, size, rng);
                    // Small clearings and forest margins get clusters of grass. Reuse the original
                    // vegetation mask and an independent random stream to keep the trees unchanged.
                    if (kind == "bush" || kind == "leafy" || kind == "autumn" || kind == "pine" && grass.Next(4) == 0)
                    {
                        int count = grass.Next(2, 6);
                        for (int j = 0; j < count; j++)
                        {
                            var tuft = at + new Vector3(PropMesh.Rand(grass, -0.11f, 0.11f), 0, PropMesh.Rand(grass, -0.11f, 0.11f));
                            if (!Grid.Sample(tuft.x, tuft.z, out float h, out _) || Mathf.Abs(h - y) > 0.024f) continue;
                            tuft.y = h;
                            chunk.Tuft(tuft, PropMesh.Rand(grass, 0.014f, 0.032f), grass);
                        }
                    }
                    float radius = kind switch
                    {
                        "bush" or "rock" => 1.1f,
                        "crag" or "snowcrag" or "sandcrag" => 3.8f,
                        _ => 2.65f
                    };
                    StampShade(shade, mx, my, size * radius);
                    PropCount++;
                }
            }
            // One shared map for every land, including across their borders. Drop the CPU copy.
            contact = Keep(new Texture2D(ShadeWidth, ShadeHeight, TextureFormat.R8, true, true)
            {
                name = "Map contact shade", wrapMode = TextureWrapMode.Clamp
            });
            contact.SetPixelData(shade, 0);
            contact.Apply(true, true);
            Shader.SetGlobalTexture(ContactId, contact);
            foreach (var chunk in chunks) Add("props-" + chunk.Key, Keep(chunk.Value.ToMesh("props-" + chunk.Key)), propsMaterial, ShadowCastingMode.On);
        }

        // Map coordinates start in the north-west. Offset the soft footprint away from the sun.
        private const int ShadeWidth = 1440, ShadeHeight = 810;
        private static void StampShade(byte[] shade, float x, float y, float radius)
        {
            float cx = (x + radius * 0.32f) * 1.5f;
            float cy = ShadeHeight - (y - radius * 0.17f) * 1.5f;
            float rx = radius * 2.25f, ry = radius * 1.5f;
            int right = Mathf.Min(ShadeWidth - 1, (int)(cx + rx));
            int top = Mathf.Min(ShadeHeight - 1, (int)(cy + ry));
            for (int row = Mathf.Max(0, (int)(cy - ry)); row <= top; row++)
            {
                float dy = (row + 0.5f - cy) / ry;
                for (int col = Mathf.Max(0, (int)(cx - rx)); col <= right; col++)
                {
                    float dx = (col + 0.5f - cx) / rx;
                    float falloff = 1 - dx * dx - dy * dy;
                    if (falloff <= 0) continue;
                    int pixel = row * ShadeWidth + col;
                    shade[pixel] = (byte)Mathf.Max(shade[pixel], 255f * falloff * falloff);
                }
            }
        }

        /// <summary>Stones at the foot of the cliffs, half in the water: along the lowest row of the cliff faces, one to
        /// three each, pushed out to sea along the face.</summary>
        private void Boulders()
        {
            var rng = new System.Random(77);
            var shapes = new PropMesh();
            foreach (var r in lands.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var materials = r.sharedMaterials;
                var toWorld = r.transform.localToWorldMatrix;
                var v = mesh.vertices;
                var normals = mesh.normals;
                for (var sub = 0; sub < materials.Length && sub < mesh.subMeshCount; sub++)
                {
                    if (materials[sub] == null || !materials[sub].name.StartsWith("Cliff")) continue;
                    var tri = mesh.GetTriangles(sub);
                    for (var k = 0; k < tri.Length; k += 3)
                    {
                        Vector3 a = toWorld.MultiplyPoint3x4(v[tri[k]]), b = toWorld.MultiplyPoint3x4(v[tri[k + 1]]), c = toWorld.MultiplyPoint3x4(v[tri[k + 2]]);
                        if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > 0.01f || rng.NextDouble() > 0.17) continue;   // the lowest row of the face
                        var side = toWorld.MultiplyVector(normals[tri[k]]);
                        side.y = 0;
                        side.Normalize();
                        var many = 1 + rng.Next(3);
                        for (var q = 0; q < many; q++)
                        {
                            var s = Mathf.Pow(PropMesh.Rand(rng, 0.45f, 1.15f), 2f) * 1.25f;
                            var at = new Vector3(a.x, 0.07f, a.z) + side * (PropMesh.Rand(rng, 0f, 0.07f) + 0.05f * q)
                                     + new Vector3(PropMesh.Rand(rng, -0.04f, 0.04f), 0, PropMesh.Rand(rng, -0.04f, 0.04f));
                            shapes.Stone(at, Quaternion.Euler(PropMesh.Rand(rng, -20, 20), PropMesh.Rand(rng, 0, 360), PropMesh.Rand(rng, -20, 20)),
                                         new Vector3(0.05f, 0.042f, 0.042f) * s, PropMesh.StoneColour(rng, false) * 0.62f, rng, 0);
                        }
                        BoulderCount++;
                    }
                }
            }
            if (BoulderCount > 0) Add("Boulders", Keep(shapes.ToMesh("Boulders")), propsMaterial, ShadowCastingMode.On);
        }

        // ------------------------------------------------------------ the sea

        /// <summary>Distance from each water point to the nearest land, over <see cref="CoastMax"/> (0 on land),
        /// for the Map/Water shader's shallows and foam.</summary>
        private void Coast()
        {
            if (water == null) return;
            int w = Mathf.RoundToInt(CoastRect.z / CoastCell), h = Mathf.RoundToInt(CoastRect.w / CoastCell);
            var d = new float[w * h];
            for (var z = 0; z < h; z++)
            for (var x = 0; x < w; x++)
            {
                float wx = CoastRect.x + (x + 0.5f) * CoastCell, wz = CoastRect.y + (z + 0.5f) * CoastCell;
                d[z * w + x] = Grid.Sample(wx, wz, out var y, out _) && y > 0.085f ? 0 : 1e9f;   // land under water (the river) is water
            }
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
            var texture = Keep(new Texture2D(w, h, TextureFormat.RHalf, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "CoastDistance" });
            var pixels = new Color[w * h];
            for (var i = 0; i < pixels.Length; i++) pixels[i] = new Color(Mathf.Min(1f, d[i] * CoastCell / CoastMax), 0, 0, 1);
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            var block = new MaterialPropertyBlock();
            block.SetTexture("_CoastDistance", texture);
            block.SetVector("_MapRect", CoastRect);
            block.SetFloat("_MaxDistance", CoastMax);
            water.SetPropertyBlock(block);
        }

        // ------------------------------------------------------------ helpers

        private void Add(string name, Mesh mesh, Material material, ShadowCastingMode shadows)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
            go.transform.SetParent(built.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows;
        }

        private T Keep<T>(T thing) where T : Object
        {
            thing.hideFlags = HideFlags.DontSave;
            made.Add(thing);
            return thing;
        }

        private static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
