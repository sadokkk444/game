// What the 3D map wears on top of its lands (#138): the trees and stones, the river's water, the boats, the lands' far versions,
// the towns with their armies (#148), and the pictures the shaders read (the shore, the river's bed, the light on the ground). All of it was worked out
// ahead (Data/map.bytes, see Editor/MapBake.cs); here it is only read and handed to the graphics card, when the map loads
// and in the editor too, but never saved in the scene. Before each camera draws, it picks what is near and what is far.
using System.Collections.Generic;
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

        public static readonly Vector4 CoastRect = new(-16f, -10f, 32f, 20f);   // x min, z min, width, depth
        public const float CoastCell = 0.025f;
        public const float CoastMax = 3f;

        [SerializeField] private Transform lands;
        [SerializeField] private TextAsset baked;
        [SerializeField] private Texture2D shade, noise, biomes, waves;
        [SerializeField] private Material treesMaterial;
        [SerializeField] private Material riverMaterial;
        [SerializeField] private Material marksMaterial;
        [SerializeField] private Material townsMaterial;
        [SerializeField] private string[] snowy;                // the lands under snow: owners' colours need more paint there
        [SerializeField] private Renderer water;
        [SerializeField] private Camera view;                    // the map's own: the scene may be loaded next to another one

        private static readonly int ShadeId = Shader.PropertyToID("_MapShade"), NoiseId = Shader.PropertyToID("_MapNoise");
        private static readonly int BiomesId = Shader.PropertyToID("_MapBiomes"), WavesId = Shader.PropertyToID("_MapWaves"), TerrainId = Shader.PropertyToID("_StrategyMapTerrain");
        private static readonly int ClearId = Shader.PropertyToID("_MapClear"), FrontsId = Shader.PropertyToID("_Fronts");

        private sealed class Land
        {
            public MeshRenderer Near, Far;
            public MeshFilter Marks;                             // on the shape that is shown
            public Mesh NearShape, FarShape;
            public Bounds Bounds;
        }

        private GameObject built;
        private PropField field;
        private readonly List<Land> landPairs = new();
        private readonly List<Object> made = new();
        private readonly Plane[] sides = new Plane[6];
        private readonly Dictionary<string, MapFile.LandTowns> sites = new();
        private readonly Dictionary<string, LandLife> lives = new();
        private readonly Clearings clearings = new();
        private Texture2D clear;
        private HashSet<TownSite> cleared = new();
        private bool livesMoved;

        public LandGrid Grid { get; private set; }
        /// <summary>Which land the game camera sees where, whatever its zoom.</summary>
        public SeenLands Seen { get; private set; }
        public TownField Standing { get; private set; }
        /// <summary>The borders, the owners' colours and the chosen land; null until the map is built.</summary>
        public LandMarks Marks { get; private set; }
        public IReadOnlyList<string> Snowy => snowy;
        public int PropCount { get; private set; }
        public int BoulderCount { get; private set; }
        public float BuildSeconds { get; private set; }
        public string Source { get; private set; }
        public bool Built => built != null;

        private void OnEnable()
        {
            Build();
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            Clear();
        }

#if !MAP_TOUR   // the preview app goes through both levels itself
        private readonly SlowFrames slow = new();

        private void Start()
        {
            if (Application.isPlaying) MapQuality.Use(MapQuality.Suggested(), view);
        }

        private void Update()
        {
            if (!Application.isPlaying || MapQuality.Now == MapQuality.Level.Light || !slow.Add(Time.unscaledDeltaTime)) return;
            MapQuality.Use(MapQuality.Level.Light, view);
            if (Application.isMobilePlatform) MapQuality.Remember(MapQuality.Level.Light);
        }
#endif

        public void Build()
        {
            Clear();
            if (lands == null || baked == null) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var file = MapFile.Read(baked.bytes);
            (Grid, Source, PropCount, BoulderCount) = (file.Grid, file.Source, file.TreesAndRocks, file.Boulders);
            built = new GameObject("Dressing (built at load)") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
            built.transform.SetParent(transform, false);

            if (shade != null) Shader.SetGlobalTexture(ShadeId, shade);
            if (noise != null) Shader.SetGlobalTexture(NoiseId, noise);
            if (biomes != null) Shader.SetGlobalTexture(BiomesId, biomes);
            if (waves != null) Shader.SetGlobalTexture(WavesId, waves);
            Seen = file.Seen;
            Bed();
            River(file);
            FarLands(file);
            field = new PropField(file.Props, file.Sprites, (name, mesh) => Add(name, mesh, treesMaterial, ShadowCastingMode.Off), mesh => Keep(mesh));   // their shadows are in shade.png
            Life(file);
            Sea(file);
            BuildSeconds = (float)watch.Elapsed.TotalSeconds;
        }

        public void Clear()
        {
            foreach (var land in landPairs) if (land.Near != null) land.Near.forceRenderingOff = false;
            landPairs.Clear();
            field = null;
            foreach (var o in made) Kill(o);
            made.Clear();
            if (built != null) Kill(built);
            built = null;
            Grid = null;
            Seen = null;
            Marks = null;
            Standing = null;
            sites.Clear();
            lives.Clear();
            cleared.Clear();
            PropCount = BoulderCount = 0;
            if (water != null) water.SetPropertyBlock(null);
        }

        // ------------------------------------------------------------ near and far

        private void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (field == null || camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection) return;
            Show(camera);
        }

        private void Show(Camera camera)
        {
            var level = MapQuality.Current;
            var pixelsHigh = camera.pixelHeight * MapQuality.RenderScale;
            GeometryUtility.CalculateFrustumPlanes(camera, sides);
            foreach (var land in landPairs)
            {
                var near = PropField.PixelsPerUnit(camera, pixelsHigh, land.Bounds) > level.NearLandPixels;
                land.Near.forceRenderingOff = !near;
                land.Far.forceRenderingOff = near;
                var shape = near ? land.NearShape : land.FarShape;
                if (land.Marks.sharedMesh != shape) land.Marks.sharedMesh = shape;
                land.Near.shadowCastingMode = land.Far.shadowCastingMode = level.Shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
        }

        /// <summary>Triangles in view for the camera that drew last, without the shadows.</summary>
        public (int lands, int props) Triangles()
        {
            var count = 0;
            foreach (var land in landPairs)
            {
                if (!GeometryUtility.TestPlanesAABB(sides, land.Bounds)) continue;
                var mesh = (land.Near.forceRenderingOff ? land.Far : land.Near).GetComponent<MeshFilter>().sharedMesh;
                for (var i = 0; i < mesh.subMeshCount; i++) count += (int)mesh.GetIndexCount(i) / 3;
            }
            return field == null ? (count, 0) : (count, field.TrianglesIn(sides));
        }

        private void FarLands(MapFile file)
        {
            var near = new Dictionary<string, MeshRenderer>();
            foreach (var filter in lands.GetComponentsInChildren<MeshFilter>()) near[filter.name] = filter.GetComponent<MeshRenderer>();
            string Name(byte number) => number == 0 ? null : file.Grid.Lands[number];
            Marks = new LandMarks(System.Array.ConvertAll(file.Borders, b => (Name(b.one), Name(b.other))));
            var fronts = Keep(new Texture2D(MapFile.FrontsWidth, MapFile.FrontsDepth, TextureFormat.RG16, false, true) { name = "The nearest borders", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point });
            fronts.SetPixelData(file.Fronts, 0);
            fronts.Apply(false, true);
            foreach (var land in file.Lands)
            {
                if (!near.TryGetValue(land.Id, out var renderer)) continue;
                var far = Add(land.Id + " (far)", Keep(MapFile.ToMesh(land)), renderer.sharedMaterial, ShadowCastingMode.On);
                far.sharedMaterials = renderer.sharedMaterials;
                far.transform.SetPositionAndRotation(renderer.transform.position, renderer.transform.rotation);
                // One material on a land with two parts draws the first part only: the ground, not the cliffs.
                var own = Keep(new Material(marksMaterial));
                own.SetTexture(FrontsId, fronts);
                var marks = Add(land.Id + " (marks)", far.GetComponent<MeshFilter>().sharedMesh, own, ShadowCastingMode.Off);
                marks.sortingOrder = PropField.Rows + 1;         // over the trees
                marks.transform.SetPositionAndRotation(renderer.transform.position, renderer.transform.rotation);
                if (System.Array.IndexOf(snowy, land.Id) >= 0) own.SetFloat("_Snow", 1);
                Marks.Add(land.Id, own);
                landPairs.Add(new Land
                {
                    Near = renderer, Far = far, Marks = marks.GetComponent<MeshFilter>(), Bounds = renderer.bounds,
                    NearShape = renderer.GetComponent<MeshFilter>().sharedMesh, FarShape = far.GetComponent<MeshFilter>().sharedMesh,
                });
#if !UNITY_EDITOR
                renderer.GetComponent<MeshFilter>().sharedMesh.UploadMeshData(true);   // the grid is baked: no need for a copy in memory
#endif
            }
        }

        // ------------------------------------------------------------ towns, armies, heroes

        private void Life(MapFile file)
        {
            foreach (var site in file.Sites) sites[site.Land] = site;
            clear = Keep(new Texture2D(Clearings.Width, Clearings.Depth, TextureFormat.RG16, false, true) { name = "Ground cleared for the towns", wrapMode = TextureWrapMode.Clamp });
            clear.SetPixelData(clearings.Draw(new TownSite[0], Vector2.up), 0);
            clear.Apply(false, false);
            Shader.SetGlobalTexture(ClearId, clear);
            var mesh = Keep(new Mesh { name = "Towns" });
            var shown = Add("Towns", mesh, townsMaterial, ShadowCastingMode.Off);
            shown.sortingOrder = PropField.Rows + 2;             // over the trees and the marks
            Standing = new TownField(file.Towns, mesh, shown);
        }

        /// <summary>What stands on a land from now on; null for nothing. It is drawn with the next ShowLives.</summary>
        public void Live(string land, LandLife? life)
        {
            if (!sites.ContainsKey(land)) return;
            if (life == null ? lives.Remove(land) : !lives.TryGetValue(land, out var before) || !before.Equals(life.Value)) livesMoved = true;
            if (life != null) lives[land] = life.Value;
        }

        /// <summary>What stands on a land, or null.</summary>
        public LandLife? LifeOf(string land) => lives.TryGetValue(land, out var life) ? life : null;

        /// <summary>The place where a land's town stands, or would stand.</summary>
        public TownSite SiteOf(string land, bool capital) => capital ? sites[land].Capital : sites[land].Town;

        public Vector3 On(Vector2 at) => new(at.x, Grid.SmoothHeight(at.x, at.y), at.y);

        /// <summary>Draws what changed since the last time; true when something did.</summary>
        public bool ShowLives()
        {
            if (!livesMoved || Standing == null) return false;
            livesMoved = false;
            Standing.Clear();
            var now = new HashSet<TownSite>();
            foreach (var (land, life) in lives)
            {
                var site = SiteOf(land, life.Capital);
                now.Add(site);
                Standing.Put(site.Kind, On(site.At), life.Colour);
                if (life.Army > 0) Standing.Put(Towns.Armies[life.Army - 1], On(Towns.Army(site, life.Army)), life.Colour);
                if (Standing.Has(life.Hero)) Standing.Put(life.Hero, On(Towns.Hero(site, life.Army)), life.Colour, HeroSize);
            }
            Standing.Build();
            if (now.SetEquals(cleared)) return true;
            cleared = now;
            var toSun = -(Quaternion.Euler(Sun) * Vector3.forward);
            clear.SetPixelData(clearings.Draw(cleared, new Vector2(toSun.x, toSun.z)), 0);
            clear.Apply(false, false);
            return true;
        }

        private const float HeroSize = 1.25f;                    // a little bigger than the soldiers: one person must be found among fifty
        /// <summary>Where the sun stands. The light on the ground and the pictures are made with it.</summary>
        public static readonly Vector3 Sun = new(33f, 70f, 0f);

        // ------------------------------------------------------------ water

        // The height of the ground, half as fine as the grid, for the depth of the river.
        private void Bed()
        {
            int w = Grid.Width / 2, h = Grid.Depth / 2;
            var heights = new ushort[w * h];
            for (var z = 0; z < h; z++)
            for (var x = 0; x < w; x++)
                heights[z * w + x] = Mathf.FloatToHalf(Grid.HeightAt(2 * x, 2 * z));
            var bed = Keep(new Texture2D(w, h, TextureFormat.RHalf, false, true) { name = "The river's bed", wrapMode = TextureWrapMode.Clamp });
            bed.SetPixelData(heights, 0);
            bed.Apply(false, true);
            Shader.SetGlobalTexture(TerrainId, bed);
        }

        private void River(MapFile file)
        {
            var triangles = new int[(file.RiverCorners.Length / 2 - 1) * 6];
            for (int i = 0, a = 0; i < triangles.Length; i += 6, a += 2)
                (triangles[i], triangles[i + 1], triangles[i + 2], triangles[i + 3], triangles[i + 4], triangles[i + 5]) = (a, a + 1, a + 2, a + 1, a + 3, a + 2);
            var mesh = Keep(new Mesh { name = "River" });
            mesh.SetVertices(file.RiverCorners);
            mesh.SetUVs(0, file.RiverUv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            if (mesh.normals[0].y < 0) { System.Array.Reverse(triangles); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); }   // facing up
            Add("River", mesh, riverMaterial, ShadowCastingMode.Off);
        }

        /// <summary>The ships at sea; each has its own picture, for its own heading (degrees, 0 = the bow to the east).</summary>
        public static readonly (float x, float z, float heading, float size)[] Ships =
        {
            (-7.55f, 5.55f, -28, 0.85f), (1.38f, 5.9f, 156, 1.0f), (3.28f, 4.60f, 143, 0.75f),
            (10.7f, -3.55f, 31, 0.95f), (1.5f, -5.62f, -21, 1.0f), (-7.85f, -3.92f, 205, 0.80f),
        };

        private void Sea(MapFile file)
        {
            if (water == null) return;
            var shore = Keep(new Texture2D(file.CoastWidth, file.CoastDepth, TextureFormat.RHalf, false, true) { wrapMode = TextureWrapMode.Clamp, name = "Distance to the shore" });
            shore.SetPixelData(file.Coast, 0);
            shore.Apply(false, true);
            var block = new MaterialPropertyBlock();
            block.SetTexture("_CoastDistance", shore);
            block.SetVector("_MapRect", CoastRect);
            block.SetFloat("_MaxDistance", CoastMax);
            water.SetPropertyBlock(block);
        }

        // ------------------------------------------------------------ helpers

        private MeshRenderer Add(string name, Mesh mesh, Material material, ShadowCastingMode shadows)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
            go.transform.SetParent(built.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows;
            return r;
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
