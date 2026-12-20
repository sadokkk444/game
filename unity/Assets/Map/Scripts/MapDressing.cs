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
            Props(riverPath);
            Boulders();
            Coast();
            BuildSeconds = (float)watch.Elapsed.TotalSeconds;
        }

        public void Clear()
        {
            foreach (var o in made) Kill(o);
            made.Clear();
            if (built != null) Kill(built);
            built = null;
            Grid = null;
            PropCount = BoulderCount = 0;
            if (water != null) water.SetPropertyBlock(null);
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

        // ------------------------------------------------------------ trees and rocks

        /// <summary>The spots of props.json, per kind [map x, map y, size], in chunks on a 4 x 3 grid so the
        /// camera can skip the ones it doesn't see.</summary>
        private void Props(List<RiverPoint> riverPath)
        {
            if (props == null) return;
            var chunks = new SortedDictionary<int, PropMesh>();
            var rng = new System.Random(5);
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
                    PropCount++;
                }
            }
            foreach (var chunk in chunks) Add("props-" + chunk.Key, Keep(chunk.Value.ToMesh("props-" + chunk.Key)), propsMaterial, ShadowCastingMode.On);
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
