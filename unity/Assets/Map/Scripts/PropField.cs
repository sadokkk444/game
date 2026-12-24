// Draws the trees and stones of the map: each is a small picture of a detailed 3D model, painted once from the game camera's own
// angle (art/map/fantasy/3d/props). The game camera never turns, so a picture looks like the model, costs two triangles, and
// carries its own light and shade. The pictures are drawn from north to south, so the nearer tree covers the one behind it.
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Map
{
    /// <summary>One tree or stone: which picture, where, and how it differs from the others with the same picture.</summary>
    public struct Prop
    {
        public byte Sprite;
        public Vector3 At;
        public float Wide, Tall;   // times the picture's own size
        public Color32 Tint;       // times the picture's colours; PropSprite.Plain leaves them as they are
    }

    /// <summary>One picture in Data/trees.png, in map units at size 1, measured from the foot as the game camera sees it.</summary>
    public struct PropSprite
    {
        public const float Plain = 0.8f;   // the tint that changes nothing: there is room above it for lighter trees
        public string Kind;
        public Rect Uv;
        public Vector2 Low, Size;
        public bool Sways;
    }

    public sealed class PropField
    {
        public const int Columns = 8, Rows = 12;

        [StructLayout(LayoutKind.Sequential)]
        private struct Corner
        {
            public Vector3 Foot;
            public Color32 Tint;
            public ushort U, V;                     // shares of the picture
            public ushort X, Y, Below, Sway;        // half floats: from the foot, along the screen
        }

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm16, 2), new(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 4),
        };

        private readonly List<(Bounds bounds, int count)> cells = new();

        /// <param name="props">From north to south.</param>
        public PropField(Prop[] props, PropSprite[] sprites, System.Func<string, Mesh, MeshRenderer> add, System.Func<Mesh, Mesh> keep)
        {
            var grid = new List<int>[Columns * Rows];
            for (var i = 0; i < props.Length; i++)
            {
                var x = Mathf.Clamp((int)((props[i].At.x - LandGrid.Area.xMin) / LandGrid.Area.width * Columns), 0, Columns - 1);
                var z = Mathf.Clamp((int)((props[i].At.z - LandGrid.Area.yMin) / LandGrid.Area.height * Rows), 0, Rows - 1);
                (grid[z * Columns + x] ??= new List<int>()).Add(i);
            }
            for (var cell = 0; cell < grid.Length; cell++)
            {
                if (grid[cell] == null) continue;
                var mesh = Pictures(props, sprites, grid[cell], cell);
                add(mesh.name, keep(mesh)).sortingOrder = Rows - 1 - cell / Columns;   // the northern rows first
                cells.Add((mesh.bounds, grid[cell].Count));
            }
        }

        private static Mesh Pictures(Prop[] props, PropSprite[] sprites, List<int> chosen, int number)
        {
            var corners = new Corner[chosen.Count * 4];
            var triangles = new ushort[chosen.Count * 6];
            var bounds = new Bounds(props[chosen[0]].At, Vector3.zero);
            for (var i = 0; i < chosen.Count; i++)
            {
                ref var prop = ref props[chosen[i]];
                ref var sprite = ref sprites[prop.Sprite];
                bounds.Encapsulate(prop.At);
                var below = Mathf.FloatToHalf(Mathf.Max(0, -sprite.Low.y * prop.Tall));
                for (var k = 0; k < 4; k++)
                {
                    float right = k & 1, up = k >> 1;
                    corners[i * 4 + k] = new Corner
                    {
                        Foot = prop.At, Tint = prop.Tint,
                        U = Share(sprite.Uv.x + sprite.Uv.width * right), V = Share(sprite.Uv.y + sprite.Uv.height * up),
                        X = Mathf.FloatToHalf((sprite.Low.x + sprite.Size.x * right) * prop.Wide), Y = Mathf.FloatToHalf((sprite.Low.y + sprite.Size.y * up) * prop.Tall),
                        Below = below, Sway = Mathf.FloatToHalf(sprite.Sways ? up : 0),
                    };
                }
                int t = i * 6, c = i * 4;
                (triangles[t], triangles[t + 1], triangles[t + 2]) = ((ushort)c, (ushort)(c + 2), (ushort)(c + 1));
                (triangles[t + 3], triangles[t + 4], triangles[t + 5]) = ((ushort)(c + 1), (ushort)(c + 2), (ushort)(c + 3));
            }
            bounds.Expand(0.8f);   // the pictures stand up from their feet

            var mesh = new Mesh { name = "Trees and stones " + number };
            mesh.SetVertexBufferParams(corners.Length, Layout);
            mesh.SetVertexBufferData(corners, 0, 0, corners.Length, 0, MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetIndexBufferParams(triangles.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(triangles, 0, 0, triangles.Length, MeshUpdateFlags.DontRecalculateBounds);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, triangles.Length), MeshUpdateFlags.DontRecalculateBounds);
            mesh.bounds = bounds;
            if (Application.isPlaying) mesh.UploadMeshData(true);
            return mesh;
        }

        private static ushort Share(float s) => (ushort)Mathf.Clamp(Mathf.RoundToInt(s * 65535), 0, 65535);

        /// <summary>Triangles in the cells that a camera sees.</summary>
        public int TrianglesIn(Plane[] sides)
        {
            var count = 0;
            foreach (var (bounds, many) in cells) if (GeometryUtility.TestPlanesAABB(sides, bounds)) count += 2 * many;
            return count;
        }

        /// <summary>How many pixels one map unit takes on the screen, at the nearest point of a box.</summary>
        public static float PixelsPerUnit(Camera camera, float pixelsHigh, Bounds box)
        {
            if (camera.orthographic) return pixelsHigh / (2 * camera.orthographicSize);
            var away = Mathf.Sqrt(box.SqrDistance(camera.transform.position));
            return pixelsHigh / (2 * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Max(away, 0.1f));
        }
    }
}
