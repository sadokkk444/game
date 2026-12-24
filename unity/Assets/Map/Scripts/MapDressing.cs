// What the 3D map wears on top of its lands (#138): the trees and stones, the river's water, the boats, the lands' far versions,
// and the pictures the shaders read (the shore, the river's bed, the light on the ground). All of it was worked out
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
        [SerializeField] private Texture2D shade, noise, biomes;
        [SerializeField] private Material propsMaterial;
        [SerializeField] private Material riverMaterial;
        [SerializeField] private Renderer water;

        private static readonly int ShadeId = Shader.PropertyToID("_MapShade"), NoiseId = Shader.PropertyToID("_MapNoise");
        private static readonly int BiomesId = Shader.PropertyToID("_MapBiomes"), TerrainId = Shader.PropertyToID("_StrategyMapTerrain");

        private sealed class Land
        {
            public MeshRenderer Near, Far;
            public Bounds Bounds;
        }

        private GameObject built;
        private PropField field;
        private MeshRenderer simpleWakes;
        private readonly List<Land> landPairs = new();
        private readonly List<Object> made = new();
        private readonly Plane[] sides = new Plane[6];

        public LandGrid Grid { get; private set; }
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
            if (Application.isPlaying) MapQuality.Use(MapQuality.Suggested(), Camera.main);
        }

        private void Update()
        {
            if (!Application.isPlaying || MapQuality.Now == MapQuality.Level.Light || !slow.Add(Time.unscaledDeltaTime)) return;
            MapQuality.Use(MapQuality.Level.Light, Camera.main);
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
            Bed();
            River(file);
            FarLands(file);
            field = new PropField(file.Props, new PropShapes(), propsMaterial,
                (name, mesh) => Add(name, mesh, propsMaterial, ShadowCastingMode.On), mesh => Keep(mesh));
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
                land.Near.shadowCastingMode = land.Far.shadowCastingMode = level.Shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            simpleWakes.forceRenderingOff = level.Shadows;
            field.Show(camera, pixelsHigh, level.NearPropPixels, sides, level.Shadows);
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
            return field == null ? (count, 0) : (count, field.FarTriangles + field.NearTriangles);
        }

        private void FarLands(MapFile file)
        {
            var near = new Dictionary<string, MeshRenderer>();
            foreach (var filter in lands.GetComponentsInChildren<MeshFilter>()) near[filter.name] = filter.GetComponent<MeshRenderer>();
            foreach (var land in file.Lands)
            {
                if (!near.TryGetValue(land.Id, out var renderer)) continue;
                var far = Add(land.Id + " (far)", Keep(MapFile.ToMesh(land)), renderer.sharedMaterial, ShadowCastingMode.On);
                far.sharedMaterials = renderer.sharedMaterials;
                far.transform.SetPositionAndRotation(renderer.transform.position, renderer.transform.rotation);
                landPairs.Add(new Land { Near = renderer, Far = far, Bounds = renderer.bounds });
#if !UNITY_EDITOR
                renderer.GetComponent<MeshFilter>().sharedMesh.UploadMeshData(true);   // the grid is baked: no need for a copy in memory
#endif
            }
        }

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

        private static readonly (float x, float z, float heading, float scale)[] Boats =
        {
            (-7.55f, 5.55f, -28, 0.55f), (1.38f, 5.9f, 156, 0.68f), (3.28f, 4.60f, 143, 0.45f),
            (10.7f, -3.55f, 31, 0.60f), (1.5f, -5.82f, -21, 0.70f), (-7.85f, -3.92f, 205, 0.52f),
        };

        private void Sea(MapFile file)
        {
            PropMesh ships = new(), foam = new();
            var wakes = new Vector4[Boats.Length];   // each boat's inverse planar transform, for the foam in Water.shader
            for (var i = 0; i < Boats.Length; i++)
            {
                var (x, z, heading, scale) = Boats[i];
                ships.Boat(x, z, heading, scale);
                foam.Wake(x, z, heading, scale);
                var yaw = heading * Mathf.Deg2Rad;
                wakes[i] = new Vector4(x, z, Mathf.Cos(yaw) / scale, -Mathf.Sin(yaw) / scale);
            }
            Add("Trading sails", Keep(ships.ToMesh("Trading sails")), propsMaterial, ShadowCastingMode.On);
            simpleWakes = Add("Wakes", Keep(foam.ToMesh("Wakes")), propsMaterial, ShadowCastingMode.Off);   // the high level's water draws its own

            if (water == null) return;
            var shore = Keep(new Texture2D(file.CoastWidth, file.CoastDepth, TextureFormat.RHalf, false, true) { wrapMode = TextureWrapMode.Clamp, name = "Distance to the shore" });
            shore.SetPixelData(file.Coast, 0);
            shore.Apply(false, true);
            var block = new MaterialPropertyBlock();
            block.SetTexture("_CoastDistance", shore);
            block.SetVector("_MapRect", CoastRect);
            block.SetFloat("_MaxDistance", CoastMax);
            block.SetVectorArray("_Wakes", wakes);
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
