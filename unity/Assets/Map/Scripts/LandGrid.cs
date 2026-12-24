// The map seen from above (#138): the height of the ground and which land is there, on a fine grid, worked out from
// the land meshes when the map is baked. The trees and rocks stand on it, the sea's foam comes from it, and
// later a tap on the map can find its land with it. No physics is needed.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Game.Map
{
    public sealed class LandGrid
    {
        public const float Cell = 0.02f;                     // world units: half a map unit
        public static readonly Rect Area = new Rect(-12.5f, -7.25f, 25f, 14.5f);   // the map is 24 x 13.5, centred

        public readonly int Width;
        public readonly int Depth;
        public readonly string[] Lands;                      // index 1.. in Land; 0 is the sea
        private readonly ushort[] height;                    // steps of HeightStep above Lowest
        private readonly byte[] land;
        // A cell right on the edge between two triangles must fall in one of them: rounding used to leave some in neither,
        // little holes of sea in the middle of a land.
        private const float Edge = -1e-3f;
        private const float Lowest = -1f, HeightStep = 5f / 65535;

        private LandGrid(string[] lands, ushort[] heights = null)
        {
            Lands = lands;
            Width = Mathf.CeilToInt(Area.width / Cell);
            Depth = Mathf.CeilToInt(Area.height / Cell);
            height = heights ?? new ushort[Width * Depth];
            land = new byte[Width * Depth];
        }

        /// <summary>Every triangle of every land under <paramref name="map"/>, seen from above; the highest wins.
        /// A land is a direct child of the map's root, named by its id.</summary>
        public static LandGrid From(Transform map)
        {
            var landRoots = new List<Transform>();
            foreach (var filter in map.GetComponentsInChildren<MeshFilter>())
            {
                var root = LandOf(map, filter.transform);
                if (root != null && !landRoots.Contains(root)) landRoots.Add(root);
            }
            var names = new string[landRoots.Count + 1];
            for (var i = 0; i < landRoots.Count; i++) names[i + 1] = landRoots[i].name;
            var grid = new LandGrid(names);

            foreach (var filter in map.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                var root = LandOf(map, filter.transform);
                if (mesh == null || root == null) continue;
                if (!mesh.isReadable)
                {
                    Debug.LogError($"Map: the mesh {mesh.name} is not readable, so its trees and foam can't be placed");
                    continue;
                }
                grid.Draw(mesh, filter.transform.localToWorldMatrix, (byte)(landRoots.IndexOf(root) + 1));
            }
            grid.CloseHoles();
            return grid;
        }

        // A cell under a face too steep to be seen from above gets no triangle: it belongs to the land around it.
        private void CloseHoles()
        {
            for (var z = 1; z < Depth - 1; z++)
            for (var x = 1; x < Width - 1; x++)
            {
                var i = z * Width + x;
                if (land[i] != 0 || land[i - 1] == 0 || land[i + 1] == 0 || land[i - Width] == 0 || land[i + Width] == 0) continue;
                land[i] = land[i - 1];
                height[i] = (ushort)((height[i - 1] + height[i + 1] + height[i - Width] + height[i + Width]) / 4);
            }
        }

        /// <summary>The ground's height and land at a world point; false over the sea.</summary>
        public bool Sample(float x, float z, out float y, out int landIndex)
        {
            int cx = Mathf.FloorToInt((x - Area.xMin) / Cell), cz = Mathf.FloorToInt((z - Area.yMin) / Cell);
            y = 0; landIndex = 0;
            if (cx < 0 || cz < 0 || cx >= Width || cz >= Depth) return false;
            var i = cz * Width + cx;
            landIndex = land[i];
            if (landIndex == 0) return false;
            y = Lowest + height[i] * HeightStep;
            return true;
        }

        /// <summary>The ground's height in a cell of the grid; 0 over the sea.</summary>
        internal float HeightAt(int cellX, int cellZ) => land[cellZ * Width + cellX] == 0 ? 0 : Lowest + height[cellZ * Width + cellX] * HeightStep;

        /// <summary>The ground's height between the cells' middles, without steps; the sea counts as 0.</summary>
        public float SmoothHeight(float x, float z)
        {
            float gx = (x - Area.xMin) / Cell - 0.5f, gz = (z - Area.yMin) / Cell - 0.5f;
            int cx = Mathf.Clamp(Mathf.FloorToInt(gx), 0, Width - 2), cz = Mathf.Clamp(Mathf.FloorToInt(gz), 0, Depth - 2);
            float fx = Mathf.Clamp01(gx - cx), fz = Mathf.Clamp01(gz - cz);
            return Mathf.Lerp(Mathf.Lerp(HeightAt(cx, cz), HeightAt(cx + 1, cz), fx), Mathf.Lerp(HeightAt(cx, cz + 1), HeightAt(cx + 1, cz + 1), fx), fz);
        }

        internal void Write(BinaryWriter w)
        {
            w.Write(Lands.Length);
            foreach (var id in Lands) w.Write(id ?? "");
            MapFile.Write(w, height);
            w.Write(land);
        }

        internal static LandGrid Read(BinaryReader r)
        {
            var lands = new string[r.ReadInt32()];
            for (var i = 0; i < lands.Length; i++) lands[i] = r.ReadString();
            lands[0] = null;
            var heights = MapFile.ReadShorts(r);
            var grid = new LandGrid(lands, heights);
            r.Read(grid.land, 0, grid.land.Length);
            return grid;
        }

        /// <summary>The id of the land at a world point, or null over the sea.</summary>
        public string LandAt(float x, float z) => Sample(x, z, out _, out var index) ? Lands[index] : null;

        /// <summary>The first land that a ray from above meets, or null if it goes into the sea.</summary>
        public string LandUnder(Ray ray)
        {
            if (ray.direction.y > -0.01f) return null;
            const float highest = 2.5f, step = 0.01f;            // no peak is higher; half a cell
            float from = Mathf.Max(0, (highest - ray.origin.y) / ray.direction.y), to = -ray.origin.y / ray.direction.y;
            for (var far = from; far <= to; far += step)
            {
                var p = ray.GetPoint(far);
                if (Sample(p.x, p.z, out var y, out var index) && p.y <= y) return Lands[index];
            }
            return null;
        }

        private static Transform LandOf(Transform map, Transform t)
        {
            while (t != null && t.parent != map) t = t.parent;
            return t;
        }

        private void Draw(Mesh mesh, Matrix4x4 toWorld, byte index)
        {
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            var p = new Vector2[vertices.Length];
            var ys = new float[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var w = toWorld.MultiplyPoint3x4(vertices[i]);
                p[i] = new Vector2((w.x - Area.xMin) / Cell, (w.z - Area.yMin) / Cell);
                ys[i] = w.y;
            }
            for (var k = 0; k < triangles.Length; k += 3)
            {
                int ia = triangles[k], ib = triangles[k + 1], ic = triangles[k + 2];
                Vector2 a = p[ia], b = p[ib], c = p[ic];
                var area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                if (Mathf.Abs(area) < 1e-6f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
                int x1 = Mathf.Min(Width - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int z0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
                int z1 = Mathf.Min(Depth - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                for (var z = z0; z <= z1; z++)
                for (var x = x0; x <= x1; x++)
                {
                    float qx = x + 0.5f, qz = z + 0.5f;
                    var w0 = ((b.x - qx) * (c.y - qz) - (b.y - qz) * (c.x - qx)) / area;
                    var w1 = ((c.x - qx) * (a.y - qz) - (c.y - qz) * (a.x - qx)) / area;
                    var w2 = 1 - w0 - w1;
                    if (w0 < Edge || w1 < Edge || w2 < Edge) continue;
                    var y = w0 * ys[ia] + w1 * ys[ib] + w2 * ys[ic];
                    var i = z * Width + x;
                    var step = (ushort)Mathf.Clamp(Mathf.RoundToInt((y - Lowest) / HeightStep), 0, 65535);
                    if (land[i] != 0 && height[i] >= step) continue;
                    height[i] = step;
                    land[i] = index;
                }
            }
        }
    }
}
