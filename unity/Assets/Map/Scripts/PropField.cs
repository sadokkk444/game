// Draws the trees and stones of the map (#138): in every cell of a grid either the shared shapes, many at a time (GPU
// instancing), when the camera is close, or one light mesh of far shapes for the whole cell.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Map
{
    public sealed class PropField
    {
        public const int Columns = 16, Rows = 10;
        private const int PerDraw = 250;                       // what one draw may hold on phones with 16 KB constant buffers
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        private sealed class Cell
        {
            public Bounds Bounds;
            public MeshRenderer Far;
            public int FarTriangles;
            public List<int>[] ByShape;
        }

        private sealed class Draw
        {
            public Mesh Mesh;
            public Matrix4x4[] Places;
            public MaterialPropertyBlock Tints;
        }

        private readonly Prop[] props;
        private readonly PropShapes shapes;
        private readonly Material material;
        private readonly List<Cell> cells = new();
        private readonly List<Draw> draws = new();
        private readonly HashSet<int> shown = new(), wanted = new();
        private Bounds shownBounds;

        public int FarTriangles { get; private set; }          // in view for the camera that drew last
        public int NearTriangles { get; private set; }

        public PropField(Prop[] props, PropShapes shapes, Material material, System.Func<string, Mesh, MeshRenderer> add, System.Func<Mesh, Mesh> keep)
        {
            (this.props, this.shapes, this.material) = (props, shapes, material);
            foreach (var shape in shapes.All) keep(shape.Mesh);

            var grid = new Cell[Columns * Rows];
            for (var i = 0; i < props.Length; i++)
            {
                var at = props[i].At;
                var x = Mathf.Clamp((int)((at.x - LandGrid.Area.xMin) / LandGrid.Area.width * Columns), 0, Columns - 1);
                var z = Mathf.Clamp((int)((at.z - LandGrid.Area.yMin) / LandGrid.Area.height * Rows), 0, Rows - 1);
                ref var cell = ref grid[z * Columns + x];
                if (cell == null)
                {
                    cell = new Cell { Bounds = new Bounds(at, Vector3.zero), ByShape = new List<int>[shapes.All.Count] };
                    cells.Add(cell);
                }
                cell.Bounds.Encapsulate(at);
                (cell.ByShape[props[i].Shape] ??= new List<int>()).Add(i);
            }
            for (var i = 0; i < cells.Count; i++)
            {
                cells[i].Bounds.Expand(0.3f);
                var mesh = FarMesh(cells[i], i);
                if (mesh != null) cells[i].Far = add("Far trees and stones " + i, keep(mesh));
            }
        }

        private Mesh FarMesh(Cell cell, int number)
        {
            int cornerCount = 0, indexCount = 0;
            for (var s = 0; s < cell.ByShape.Length; s++)
            {
                if (cell.ByShape[s] == null || shapes.All[s].Far == null) continue;
                cornerCount += shapes.All[s].Far.Length * cell.ByShape[s].Count;
                indexCount += shapes.All[s].FarTriangles.Length * cell.ByShape[s].Count;
            }
            if (indexCount == 0) return null;
            if (cornerCount > 65535) throw new System.InvalidOperationException($"Map: {cornerCount} corners in one cell; use more cells");
            var corners = new PropMesh.Corner[cornerCount];
            var triangles = new ushort[indexCount];
            int c = 0, t = 0;
            for (var s = 0; s < cell.ByShape.Length; s++)
            {
                var shape = shapes.All[s];
                if (cell.ByShape[s] == null || shape.Far == null) continue;
                var normals = new Vector3[shape.Far.Length];
                for (var k = 0; k < normals.Length; k++) normals[k] = Unpack(shape.Far[k].Normal);
                foreach (var i in cell.ByShape[s])
                {
                    ref var prop = ref props[i];
                    float sin = Mathf.Sin(prop.Yaw * Mathf.Deg2Rad), cos = Mathf.Cos(prop.Yaw * Mathf.Deg2Rad);
                    for (var k = 0; k < shape.FarTriangles.Length; k++) triangles[t++] = (ushort)(c + shape.FarTriangles[k]);
                    for (var k = 0; k < shape.Far.Length; k++)
                    {
                        var from = shape.Far[k];
                        float x = from.At.x * prop.Wide, z = from.At.z * prop.Wide;
                        var normal = normals[k];
                        corners[c++] = new PropMesh.Corner
                        {
                            At = new Vector3(prop.At.x + x * cos + z * sin, prop.At.y + from.At.y * prop.Tall, prop.At.z - x * sin + z * cos),
                            Normal = PropMesh.Pack(new Vector3(normal.x * cos + normal.z * sin, normal.y, -normal.x * sin + normal.z * cos)),
                            Tint = new Color32(Times(from.Tint.r, prop.Tint.r), Times(from.Tint.g, prop.Tint.g), Times(from.Tint.b, prop.Tint.b), from.Tint.a),
                        };
                    }
                }
            }
            cell.FarTriangles = indexCount / 3;
            return PropMesh.ToMesh("Far trees and stones " + number, corners, cornerCount, triangles, indexCount, cell.Bounds);
        }

        private static byte Times(byte a, float b) => (byte)Mathf.Clamp(Mathf.RoundToInt(a * b), 0, 255);
        private static Vector3 Unpack(uint n) => new Vector3((sbyte)(n & 255), (sbyte)(n >> 8 & 255), (sbyte)(n >> 16 & 255)) / 127f;

        /// <summary>Before a camera draws: the cells near enough get the real shapes, the others the far ones.</summary>
        public void Show(Camera camera, float pixelsHigh, float nearPixels, Plane[] sides, bool shadows)
        {
            if (!SystemInfo.supportsInstancing) nearPixels = float.MaxValue;   // a very old phone: far shapes only
            wanted.Clear();
            FarTriangles = 0;
            for (var i = 0; i < cells.Count; i++)
            {
                var near = PixelsPerUnit(camera, pixelsHigh, cells[i].Bounds) > nearPixels;
                if (cells[i].Far != null)
                {
                    cells[i].Far.forceRenderingOff = near;
                    cells[i].Far.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                }
                if (!GeometryUtility.TestPlanesAABB(sides, cells[i].Bounds)) continue;
                if (near) wanted.Add(i); else FarTriangles += cells[i].FarTriangles;
            }
            if (!wanted.SetEquals(shown)) Gather();
            foreach (var draw in draws)
            {
                var how = new RenderParams(material)
                {
                    camera = camera, matProps = draw.Tints, worldBounds = shownBounds, receiveShadows = shadows,
                    shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                };
                Graphics.RenderMeshInstanced(how, draw.Mesh, 0, draw.Places);
            }
        }

        /// <summary>How many pixels one map unit takes on the screen, at the nearest point of a box.</summary>
        public static float PixelsPerUnit(Camera camera, float pixelsHigh, Bounds box)
        {
            if (camera.orthographic) return pixelsHigh / (2 * camera.orthographicSize);
            var away = Mathf.Sqrt(box.SqrDistance(camera.transform.position));
            return pixelsHigh / (2 * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Max(away, 0.1f));
        }

        private void Gather()
        {
            shown.Clear();
            shown.UnionWith(wanted);
            draws.Clear();
            NearTriangles = 0;
            var places = new List<Matrix4x4>();
            var tints = new List<Vector4>();
            var first = true;
            foreach (var i in shown)
            {
                if (first) shownBounds = cells[i].Bounds; else shownBounds.Encapsulate(cells[i].Bounds);
                first = false;
            }
            for (var s = 0; s < shapes.All.Count; s++)
            {
                foreach (var i in shown)
                {
                    if (cells[i].ByShape[s] == null) continue;
                    foreach (var p in cells[i].ByShape[s])
                    {
                        places.Add(Matrix4x4.TRS(props[p].At, Quaternion.Euler(0, props[p].Yaw, 0), new Vector3(props[p].Wide, props[p].Tall, props[p].Wide)));
                        tints.Add(props[p].Tint);
                        if (places.Count == PerDraw) Flush(s, places, tints);
                    }
                }
                if (places.Count > 0) Flush(s, places, tints);
            }
        }

        private void Flush(int shape, List<Matrix4x4> places, List<Vector4> tints)
        {
            var block = new MaterialPropertyBlock();
            block.SetVectorArray(TintId, tints);
            draws.Add(new Draw { Mesh = shapes.All[shape].Mesh, Places = places.ToArray(), Tints = block });
            NearTriangles += shapes.All[shape].NearTriangles.Length / 3 * places.Count;
            places.Clear();
            tints.Clear();
        }
    }
}
