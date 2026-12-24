// The trees and stones of the map as a small set of shared shapes (#138). The map has about 13,300 trees and rocks;
// each used to be a mesh of its own, about 110 MB on the graphics card. Now a tree is a shape, a place, a size, a turn and a tint:
// near the camera the shape is drawn many times over (GPU instancing), and far away a few triangles stand for it.
using System.Collections.Generic;
using UnityEngine;

namespace Game.Map
{
    /// <summary>One tree or stone: which shape, where, and how it differs from the others of its shape.</summary>
    public struct Prop
    {
        public byte Shape;
        public Vector3 At;
        public float Yaw;      // degrees
        public float Wide;     // the shape's size sideways
        public float Tall;     // and upwards
        public Color Tint;     // multiplies the shape's colours (linear)
    }

    public sealed class PropShapes
    {
        public sealed class Shape
        {
            public string Kind;
            public PropMesh.Corner[] Near, Far;
            public ushort[] NearTriangles, FarTriangles;   // no far triangles: too small to see from far away
            public Mesh Mesh;
        }

        public const float Shine = 0.62f;   // the shapes' own colours are light and dark round this value; the tint brings the colour

        public readonly List<Shape> All = new();
        private readonly Dictionary<string, (int first, int count)> kinds = new();

        public PropShapes()
        {
            // The bark is tinted with the leaves, so it is made in the colour that comes out brown. Shapes with snow on
            // them hold their real colours, or the tint would colour the snow.
            Color leaf = new(Shine, Shine, Shine, 1), stone = new(Shine, Shine, Shine, 0);
            Color firBark = new(1f, 0.28f, 0.41f, 0.5f), leafyBark = new(0.54f, 0.22f, 0.76f, 0.5f), realBark = new(0.20f, 0.13f, 0.08f, 0.5f);
            Color snowyGreen = new(0.115f, 0.285f, 0.150f, 1), snowyStone = new(0.55f, 0.47f, 0.39f, 0);
            for (var i = 0; i < 4; i++)
                Add("pine", i, (m, r) => m.Fir(Vector3.zero, Lean(r), 0.035f, 0.116f, leaf, firBark, 0, r), (m, r) => m.FarFir(0.035f, 0.116f, leaf, 0));
            for (var i = 0; i < 2; i++)
                Add("snowpine", i, (m, r) => m.Fir(Vector3.zero, Lean(r), 0.035f, 0.116f, snowyGreen, realBark, 0.55f, r), (m, r) => m.FarFir(0.035f, 0.116f, snowyGreen, 0.55f));
            for (var i = 0; i < 4; i++)
                Add("leafy", i, (m, r) => m.Broadleaf(Vector3.zero, Lean(r), 0.044f, leaf, leafyBark, r), (m, r) => m.FarBroadleaf(0.044f, leaf, r));
            for (var i = 0; i < 3; i++)
                Add("bush", i, (m, r) => m.Clump(Vector3.up * 0.004f, Lean(r), new Vector3(0.018f, 0.014f, 0.017f), leaf, r), (m, r) => m.FarBush(new Vector3(0.018f, 0.016f, 0.017f), leaf));
            for (var i = 0; i < 6; i++)
                Add("crag", i, (m, r) => m.Crag(stone, 0, r), (m, r) => m.FarCrag(stone, 0, r));
            for (var i = 0; i < 2; i++)
                Add("snowcrag", i, (m, r) => m.Crag(snowyStone, 1, r), (m, r) => m.FarCrag(snowyStone, 1, r));
            for (var i = 0; i < 5; i++)
                Add("rock", i, (m, r) => m.Stone(Vector3.zero, Lean(r, 20), new Vector3(0.019f, 0.013f, 0.015f), stone, r, 0, true), (m, r) => m.FarRock(new Vector3(0.019f, 0.012f, 0.015f), stone));
            for (var i = 0; i < 4; i++)
                Add("tuft", i, (m, r) => m.Tuft(Vector3.zero, 0.03f, r), null);
        }

        public (int first, int count) Of(string kind) => kinds[kind];

        private void Add(string kind, int variant, System.Action<PropMesh, System.Random> near, System.Action<PropMesh, System.Random> far)
        {
            var shape = new Shape { Kind = kind };
            var seed = 1000 * kind.Length + 31 * kind[0] + variant;
            var mesh = new PropMesh();
            near(mesh, new System.Random(seed));
            (shape.Near, shape.NearTriangles) = mesh.Shared();
            shape.Mesh = mesh.ToMesh($"{kind}-{variant}");
            if (far != null)
            {
                var small = new PropMesh();
                far(small, new System.Random(seed));
                (shape.Far, shape.FarTriangles) = small.Shared();
            }
            kinds[kind] = kinds.TryGetValue(kind, out var known) ? (known.first, known.count + 1) : (All.Count, 1);
            All.Add(shape);
        }

        private static Quaternion Lean(System.Random r, float most = 5) => Quaternion.Euler(PropMesh.Rand(r, -most, most), PropMesh.Rand(r, 0, 360), PropMesh.Rand(r, -most, most));
    }

    // The shapes seen from far away, a few pixels high: the same outline and shading with 4 to 20 triangles.
    public sealed partial class PropMesh
    {
        private static readonly Color Snow = new(0.88f, 0.91f, 0.96f, 1);

        private void Cone(Vector3 at, float radius, float low, float top, int sides, float turn, Color foot, Color tip)
        {
            var peak = at + Vector3.up * top;
            for (var i = 0; i < sides; i++)
            {
                Vector3 d0 = Quaternion.Euler(0, turn + i * 360f / sides, 0) * Vector3.right, d1 = Quaternion.Euler(0, turn + (i + 1) * 360f / sides, 0) * Vector3.right;
                Vector3 n0 = (d0 + Vector3.up * 0.86f).normalized, n1 = (d1 + Vector3.up * 0.86f).normalized, up = (d0 + d1 + Vector3.up * 1.7f).normalized;
                Tri(at + d0 * radius + Vector3.up * low, peak, at + d1 * radius + Vector3.up * low, n0, up, n1, foot, tip, foot, up);
            }
        }

        public void FarFir(float radius, float height, Color col, float snow)
        {
            Cone(Vector3.zero, radius * 1.02f, height * 0.10f, height * 0.72f, 5, 0, Tone(col, 0.80f), Color.Lerp(Tone(col, 1.10f), Snow, snow * 0.7f));
            Cone(Vector3.zero, radius * 0.66f, height * 0.46f, height * 1.02f, 5, 36, Color.Lerp(Tone(col, 1.06f), Snow, snow * 0.8f), Color.Lerp(Tone(col, 1.60f), Snow, snow));
        }

        // A lump with a few sides, light on top and dark below; without its underside when it lies on something.
        private void Lump(Vector3 at, Vector3 size, Color col, bool under, int sides, float turn)
        {
            Color top = Tone(col, 1.36f), edge = Tone(col, 0.70f), foot = Tone(col, 0.36f);
            for (var i = 0; i < sides; i++)
            {
                Vector3 d0 = Quaternion.Euler(0, turn + i * 360f / sides, 0) * Vector3.right, d1 = Quaternion.Euler(0, turn + (i + 1) * 360f / sides, 0) * Vector3.right;
                Vector3 a = at + Vector3.Scale(d0, size), b = at + Vector3.Scale(d1, size);
                Vector3 n0 = (d0 + Vector3.up * 0.25f).normalized, n1 = (d1 + Vector3.up * 0.25f).normalized;
                Tri(a, at + Vector3.up * size.y, b, n0, Vector3.up, n1, edge, top, edge, d0 + d1 + Vector3.up);
                if (under) Tri(a, at - Vector3.up * size.y, b, d0, Vector3.down, d1, edge, foot, edge, d0 + d1 + Vector3.down);
            }
        }

        public void FarBroadleaf(float size, Color col, System.Random r)
        {
            var turn = Rand(r, 0, 360);
            Lump(Vector3.up * size * 1.10f, new Vector3(0.86f, 0.86f, 0.82f) * size, col, true, 5, turn);
            for (var k = 0; k < 2; k++)
            {
                var side = Quaternion.Euler(0, turn + 60 + k * Rand(r, 130, 210), 0) * new Vector3(size * 0.56f, size * (0.92f + 0.22f * k), 0);
                var s = size * Rand(r, 0.50f, 0.62f);
                Lump(side, new Vector3(s, s * 0.95f, s), Tone(col, k == 0 ? 0.90f : 1.08f), false, 5, turn + 36);
            }
        }

        public void FarBush(Vector3 size, Color col)
        {
            col.a = 1;
            Lump(Vector3.zero, size * 1.15f, col, false, 5, 0);
        }

        public void FarRock(Vector3 size, Color col)
        {
            // Four flat faces that meet a little beside the middle.
            var peak = new Vector3(size.x * 0.2f, size.y * 0.9f, -size.z * 0.15f);
            for (var i = 0; i < 4; i++)
            {
                Vector3 a = Vector3.Scale(Quaternion.Euler(0, 20 + i * 90, 0) * Vector3.right, size) - Vector3.up * size.y * 0.35f, b = Vector3.Scale(Quaternion.Euler(0, 110 + i * 90, 0) * Vector3.right, size) - Vector3.up * size.y * 0.35f;
                Flat(Vector3.down * size.y, a, peak, b, Tone(col, 1.12f), 0);
            }
        }

        // One flat face, turned away from a point inside the stone; snow lies on it when it looks up.
        private void Flat(Vector3 inside, Vector3 a, Vector3 b, Vector3 d, Color col, float snow)
        {
            var normal = Vector3.Cross(b - a, d - a).normalized;
            if (Vector3.Dot(normal, (a + b + d) / 3f - inside) < 0) normal = -normal;
            if (snow > 0 && normal.y > 0.45f) { col = Snow; col.a = 0.5f; }
            Tri(a, b, d, normal, normal, normal, col, col, col, normal);
        }

        /// <summary>Two or three slabs broken from one another, leaning the same way.</summary>
        public void Crag(Color col, float snow, System.Random r)
        {
            foreach (var (at, turn, size, tone) in Slabs(3, r)) Stone(at, turn, size, Tone(col, tone), r, snow, true);
        }

        public void FarCrag(Color col, float snow, System.Random r)
        {
            foreach (var (at, turn, size, tone) in Slabs(2, r))
            {
                // A broken pillar: four sides that narrow, and a slanted top.
                Vector3 P(int i, bool top)
                {
                    var d = Quaternion.Euler(0, 45 + i * 90, 0) * Vector3.right * 1.15f;
                    return at + turn * Vector3.Scale(new Vector3(d.x * (top ? 0.52f : 0.95f), top ? 0.74f + 0.2f * d.x : -0.4f, d.z * (top ? 0.52f : 0.95f)), size);
                }
                for (var i = 0; i < 4; i++)
                {
                    Flat(at, P(i, false), P(i, true), P(i + 1, true), Tone(col, tone * 1.05f), snow);
                    Flat(at, P(i, false), P(i + 1, true), P(i + 1, false), Tone(col, tone * 0.92f), snow);
                }
                var top = snow > 0 ? new Color(Snow.r, Snow.g, Snow.b, 0.5f) : Tone(col, tone * 1.28f);
                var up = Vector3.Cross(P(1, true) - P(0, true), P(2, true) - P(0, true)).normalized;
                if (up.y < 0) up = -up;
                Tri(P(0, true), P(1, true), P(2, true), up, up, up, top, top, top, up);
                Tri(P(0, true), P(2, true), P(3, true), up, up, up, top, top, top, up);
            }
        }

        private static List<(Vector3 at, Quaternion turn, Vector3 size, float tone)> Slabs(int many, System.Random r)
        {
            var slabs = new List<(Vector3, Quaternion, Vector3, float)>();
            for (var k = 0; k < many; k++)
            {
                var z = k == 0 ? 1f : Rand(r, 0.45f, 0.8f);
                var off = k == 0 ? Vector3.zero : Quaternion.Euler(0, Rand(r, 0, 360), 0) * new Vector3(0.036f, 0, 0);
                slabs.Add((off + Vector3.up * 0.012f * z, Quaternion.Euler(Rand(r, -14, 14), Rand(r, -30, 30), Rand(r, -14, 14)),
                    new Vector3(Rand(r, 0.034f, 0.050f), Rand(r, 0.062f, 0.107f), Rand(r, 0.026f, 0.040f)) * z, Rand(r, 0.85f, 1.12f)));
            }
            return slabs;
        }
    }
}
